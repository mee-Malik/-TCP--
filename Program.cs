using TcpLogServer.Server;

// ============================================================
//  TCP LOG SERVER — точка входа
// ============================================================

const int Port = 5000;
const string LogFilePath = "logs.txt";

Console.WriteLine("╔══════════════════════════════════════╗");
Console.WriteLine("║   Высоконагруженный TCP Лог-Сервер   ║");
Console.WriteLine("╚══════════════════════════════════════╝");
Console.WriteLine();

// CancellationTokenSource — источник сигнала остановки.
// Когда пользователь нажмёт Ctrl+C, мы вызовем Cancel()
// и все компоненты начнут корректно завершаться.
using var cts = new CancellationTokenSource();

// Подписываемся на Ctrl+C — при нажатии вызываем Cancel()
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true; // Не убивать процесс сразу — дадим завершиться корректно
    cts.Cancel();
};

// Подписываемся на сигнал SIGTERM (когда Docker/systemd останавливает процесс)
AppDomain.CurrentDomain.ProcessExit += (_, _) => cts.Cancel();

// ---- Запуск ----

// 1. Создаём сервис записи в файл (запускает фоновый поток)
await using var fileWriter = new FileWriterService(LogFilePath, cts.Token);

// 2. Создаём и запускаем TCP-сервер
var server = new TcpLogListener(Port, fileWriter);

try
{
    // Запускаем сервер — он будет работать пока не нажмут Ctrl+C
    await server.RunAsync(cts.Token);
}
catch (OperationCanceledException)
{
    // Нормальное завершение
}

Console.WriteLine("[Main] Ожидаем запись оставшихся логов...");
// FileWriterService.DisposeAsync() допишет все сообщения из очереди
// (вызывается автоматически благодаря "await using")

Console.WriteLine("[Main] Сервер завершён. До свидания!");
