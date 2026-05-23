// ============================================================
//  ТЕСТОВЫЙ КЛИЕНТ — симулирует много IoT-устройств
//  
//  Запускать ОТДЕЛЬНО пока работает сервер:
//  dotnet run --project TestClient
// ============================================================

using System.Net.Sockets;
using System.Text;

const string Host = "127.0.0.1";
const int Port = 5000;
const int ClientCount = 50;       // Сколько одновременных "устройств"
const int MessagesPerClient = 100; // Сколько сообщений каждое устройство отправит

Console.WriteLine($"Запускаем {ClientCount} клиентов, каждый отправит {MessagesPerClient} сообщений");
Console.WriteLine($"Итого сообщений: {ClientCount * MessagesPerClient}\n");

// Запускаем всех клиентов одновременно
var tasks = Enumerable.Range(1, ClientCount)
    .Select(id => RunClientAsync(id))
    .ToArray();

await Task.WhenAll(tasks);

Console.WriteLine("\nВсе клиенты завершили работу!");
Console.WriteLine($"Проверьте файл logs.txt на сервере");

static async Task RunClientAsync(int clientId)
{
    try
    {
        using var client = new TcpClient();
        await client.ConnectAsync(Host, Port);

        await using var stream = client.GetStream();
        await using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = false };

        for (int i = 1; i <= MessagesPerClient; i++)
        {
            var message = $"Device-{clientId:D3} | Message #{i:D4} | Temperature={Random.Shared.Next(20, 80)}°C | Status=OK";
            await writer.WriteLineAsync(message);

            // Небольшая задержка между сообщениями (10мс)
            await Task.Delay(10);
        }

        // Отправляем всё что накопилось в буфере
        await writer.FlushAsync();

        Console.WriteLine($"  [Client {clientId:D3}] Отправил {MessagesPerClient} сообщений ✓");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"  [Client {clientId:D3}] Ошибка: {ex.Message}");
    }
}
