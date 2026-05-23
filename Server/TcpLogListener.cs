using System.Net;
using System.Net.Sockets;

namespace TcpLogServer.Server;

/// <summary>
/// Главный TCP-сервер.
/// 
/// Слушает порт, принимает подключения клиентов,
/// и для каждого запускает отдельную задачу (Task).
/// </summary>
internal sealed class TcpLogListener
{
    private readonly int _port;
    private readonly FileWriterService _writerService;

    // Счётчик активных клиентов (для статистики)
    private int _activeClients = 0;

    public TcpLogListener(int port, FileWriterService writerService)
    {
        _port = port;
        _writerService = writerService;
    }

    /// <summary>
    /// Запустить сервер и слушать подключения.
    /// Работает пока не получим сигнал остановки (CancellationToken).
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        // TcpListener — это "ухо" сервера.
        // IPAddress.Any — слушаем на всех сетевых интерфейсах (0.0.0.0)
        var listener = new TcpListener(IPAddress.Any, _port);

        // Чтобы после перезапуска сервера сразу занять порт (без ожидания)
        listener.Server.SetSocketOption(
            SocketOptionLevel.Socket,
            SocketOptionName.ReuseAddress,
            true);

        listener.Start();
        Console.WriteLine($"[Server] Сервер запущен. Слушаем порт {_port}");
        Console.WriteLine("[Server] Нажмите Ctrl+C для остановки...\n");

        // Когда получим сигнал остановки — остановим listener
        cancellationToken.Register(() =>
        {
            Console.WriteLine("\n[Server] Получен сигнал остановки...");
            listener.Stop();
        });

        try
        {
            // Бесконечный цикл принятия новых клиентов
            while (!cancellationToken.IsCancellationRequested)
            {
                TcpClient client;

                try
                {
                    // Ждём следующего клиента (асинхронно — не блокируем поток)
                    client = await listener.AcceptTcpClientAsync(cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    // Нормальная остановка сервера
                    break;
                }
                catch (SocketException)
                {
                    // Listener был остановлен — выходим
                    break;
                }

                // Запускаем обработку клиента в отдельной Task.
                // _ = означает "запустить и не ждать" — сервер сразу идёт
                // принимать следующего клиента пока этот ещё работает.
                _ = HandleClientAsync(client, cancellationToken);
            }
        }
        finally
        {
            Console.WriteLine($"[Server] Сервер остановлен. Активных клиентов: {_activeClients}");
        }
    }

    /// <summary>
    /// Обёртка над ClientHandler — считает активных клиентов.
    /// </summary>
    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        // Увеличиваем счётчик атомарно (потокобезопасно)
        var count = Interlocked.Increment(ref _activeClients);
        Console.WriteLine($"[Server] Активных клиентов: {count}");

        try
        {
            var handler = new ClientHandler(client, _writerService);
            await handler.HandleAsync(cancellationToken);
        }
        finally
        {
            // Уменьшаем счётчик когда клиент отключился
            count = Interlocked.Decrement(ref _activeClients);
            Console.WriteLine($"[Server] Активных клиентов: {count}");
        }
    }
}
