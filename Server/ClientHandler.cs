using System.Net.Sockets;
using TcpLogServer.Models;

namespace TcpLogServer.Server;

/// <summary>
/// Обрабатывает одного подключённого клиента.
/// 
/// Каждый клиент обрабатывается в своей задаче (Task).
/// Читаем строки которые присылает клиент и кладём их в очередь.
/// </summary>
internal sealed class ClientHandler
{
    // Само TCP-соединение с клиентом
    private readonly TcpClient _tcpClient;

    // Сервис записи (очередь) — туда отправляем сообщения
    private readonly FileWriterService _writerService;

    // Адрес клиента для логов, например "192.168.1.5:43210"
    private readonly string _endPoint;

    // Через сколько секунд без активности считаем клиента мёртвым
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(30);

    public ClientHandler(TcpClient tcpClient, FileWriterService writerService)
    {
        _tcpClient = tcpClient;
        _writerService = writerService;

        // Запоминаем адрес клиента сразу — потом соединение может закрыться
        _endPoint = tcpClient.Client.RemoteEndPoint?.ToString() ?? "unknown";
    }

    /// <summary>
    /// Главный метод — читаем данные от клиента в цикле.
    /// Запускается как отдельная Task для каждого клиента.
    /// </summary>
    public async Task HandleAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine($"[+] Клиент подключился: {_endPoint}");

        try
        {
            // Настройка TCP keep-alive: сервер будет проверять жив ли клиент
            // каждые 15 секунд. Если клиент упал — мы об этом узнаем.
            _tcpClient.Client.SetSocketOption(
                SocketOptionLevel.Socket,
                SocketOptionName.KeepAlive,
                true);

            // Таймаут на получение данных: если 30 сек нет данных — ошибка
            _tcpClient.ReceiveTimeout = (int)ReadTimeout.TotalMilliseconds;

            // Получаем поток байт от клиента
            await using var networkStream = _tcpClient.GetStream();

            // StreamReader читает байты и конвертирует их в строки (текст)
            // bufferSize: 4096 — читаем кусками по 4KB (эффективно)
            // leaveOpen: true — не закрывать networkStream когда закрываем reader
            using var reader = new StreamReader(
                stream: networkStream,
                encoding: System.Text.Encoding.UTF8,
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 4096,
                leaveOpen: true
            );

            // Читаем строки одну за другой пока клиент не отключится
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line;

                try
                {
                    // Читаем одну строку асинхронно (не блокируем поток)
                    line = await reader.ReadLineAsync(cancellationToken);
                }
                catch (IOException)
                {
                    // Клиент внезапно отключился (закрыл программу, упал интернет)
                    // Это нормально — просто выходим из цикла
                    break;
                }
                catch (OperationCanceledException)
                {
                    // Сервер останавливается
                    break;
                }

                // ReadLine вернул null — клиент нормально закрыл соединение
                if (line is null) break;

                // Пустые строки игнорируем
                if (line.Length == 0) continue;

                // Создаём сообщение и отправляем в очередь для записи в файл
                var message = new LogMessage(_endPoint, line);
                await _writerService.EnqueueAsync(message);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Любая другая ошибка — битые байты, неожиданный обрыв и т.д.
            // Мы НЕ падаем — просто логируем ошибку и идём дальше.
            // Это выполняет требование "устойчивость".
            Console.Error.WriteLine($"[!] Ошибка клиента {_endPoint}: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            // Закрываем соединение с клиентом в любом случае
            _tcpClient.Close();
            Console.WriteLine($"[-] Клиент отключился: {_endPoint}");
        }
    }
}
