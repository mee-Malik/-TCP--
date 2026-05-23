using System.Threading.Channels;
using TcpLogServer.Models;

namespace TcpLogServer.Server;

/// <summary>
/// Единственный поток записи в файл.
/// 
/// ИДЕЯ: Все клиенты кидают сообщения в очередь (Channel).
/// Этот класс читает из очереди и пишет в файл — один за другим.
/// Так никогда не бывает конфликта при записи.
/// </summary>
internal sealed class FileWriterService : IAsyncDisposable
{
    // Очередь сообщений. Channel — это как труба:
    // с одной стороны клиенты кладут сообщения,
    // с другой стороны мы их читаем и пишем в файл.
    private readonly Channel<LogMessage> _channel;

    // Объект для записи в файл
    private readonly StreamWriter _writer;

    // Токен для остановки сервиса
    private readonly CancellationToken _cancellationToken;

    // Фоновая задача которая читает очередь и пишет в файл
    private readonly Task _writerTask;

    public FileWriterService(string logFilePath, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;

        // Создаём канал (очередь).
        // BoundedCapacity = 100_000 — очередь не может быть больше 100 тысяч сообщений.
        // Если переполнится — новые сообщения будут ждать (backpressure).
        // Это защита от переполнения памяти при перегрузке.
        _channel = Channel.CreateBounded<LogMessage>(new BoundedChannelOptions(100_000)
        {
            // Один читатель (наш FileWriter)
            SingleReader = true,
            // Много писателей (все клиенты)
            SingleWriter = false,
            // Если очередь полна — ждать места (не терять сообщения)
            FullMode = BoundedChannelFullMode.Wait
        });

        // Открываем файл для записи
        // append: true — дописываем в конец, не стираем старые логи
        // bufferSize: 65536 — пишем кусками по 64KB, не по каждой строке (быстрее)
        _writer = new StreamWriter(
            path: logFilePath,
            append: true,
            encoding: System.Text.Encoding.UTF8,
            bufferSize: 65536
        )
        {
            // AutoFlush = false — не сбрасываем на диск после каждой строки.
            // Мы будем делать это сами периодически (быстрее).
            AutoFlush = false
        };

        // Запускаем фоновую задачу записи
        _writerTask = Task.Run(WriteLoopAsync, cancellationToken);

        Console.WriteLine($"[FileWriter] Запись логов в файл: {Path.GetFullPath(logFilePath)}");
    }

    /// <summary>
    /// Добавить сообщение в очередь.
    /// Вызывается из потоков клиентов.
    /// </summary>
    public async ValueTask EnqueueAsync(LogMessage message)
    {
        // WriteAsync ждёт если очередь полна — не теряем сообщения
        await _channel.Writer.WriteAsync(message, _cancellationToken);
    }

    /// <summary>
    /// Главный цикл записи — работает в фоне всё время пока сервер жив.
    /// Читает из очереди и пишет в файл.
    /// </summary>
    private async Task WriteLoopAsync()
    {
        Console.WriteLine("[FileWriter] Фоновый писатель запущен.");

        try
        {
            // Читаем все сообщения из канала пока он открыт
            await foreach (var message in _channel.Reader.ReadAllAsync(_cancellationToken))
            {
                // Пишем строку в файл (пока в буфер, не на диск)
                await _writer.WriteLineAsync(message.ToString());

                // Если в канале больше нет сообщений — сбрасываем буфер на диск.
                // Это батчинг: пишем много строк за раз, потом один Flush.
                if (_channel.Reader.Count == 0)
                {
                    await _writer.FlushAsync();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Нормальная остановка — просто выходим
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[FileWriter] Критическая ошибка: {ex.Message}");
        }
        finally
        {
            // Записываем всё что осталось в буфере перед выходом
            await _writer.FlushAsync();
            Console.WriteLine("[FileWriter] Фоновый писатель остановлен.");
        }
    }

    /// <summary>
    /// Остановить сервис: закрыть канал и дождаться записи всех оставшихся сообщений.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        // Говорим каналу: больше новых сообщений не будет
        _channel.Writer.TryComplete();

        // Ждём пока фоновый поток допишет все оставшиеся сообщения
        await _writerTask;

        // Закрываем файл
        await _writer.DisposeAsync();
    }
}
