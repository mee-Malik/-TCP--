# Высоконагруженный асинхронный TCP-сервер логирования

## Структура проекта

```
TcpLogServer/
├── Program.cs                  # Точка входа, запуск сервера
├── TcpLogServer.csproj         # Файл проекта .NET 8
├── Models/
│   └── LogMessage.cs           # Модель одного лог-сообщения
├── Server/
│   ├── TcpLogListener.cs       # Принимает TCP-подключения
│   ├── ClientHandler.cs        # Читает данные от одного клиента
│   └── FileWriterService.cs    # Единственный поток записи в файл
└── TestClient.cs               # Тестовый клиент (50 одновременных устройств)
```

## Требования

- .NET 8 SDK или новее
- Скачать: https://dotnet.microsoft.com/download/dotnet/8.0

## Как запустить

### 1. Запустить сервер

```bash
cd TcpLogServer
dotnet run
```

Вывод:
```
╔══════════════════════════════════════╗
║   Высоконагруженный TCP Лог-Сервер   ║
╚══════════════════════════════════════╝

[FileWriter] Запись логов в файл: /path/to/logs.txt
[Server] Сервер запущен. Слушаем порт 5000
[Server] Нажмите Ctrl+C для остановки...
```

### 2. Запустить тестовый клиент (в другом терминале)

Создайте отдельный проект для клиента или просто запустите TestClient.cs как скрипт:

```bash
# Создать отдельный проект клиента
mkdir TestClient && cd TestClient
dotnet new console
# Скопировать содержимое TestClient.cs в Program.cs
dotnet run
```

### 3. Проверить результат

После завершения теста откройте `logs.txt`:
```
[2026-05-23 10:30:01 UTC] [127.0.0.1:54321] Device-001 | Message #0001 | Temperature=45°C | Status=OK
[2026-05-23 10:30:01 UTC] [127.0.0.1:54322] Device-002 | Message #0001 | Temperature=62°C | Status=OK
...
```

### 4. Остановить сервер

Нажмите `Ctrl+C`. Сервер корректно завершится и допишет все оставшиеся сообщения в файл.

## Подключение вручную (для проверки)

```bash
# Linux/Mac
echo "Hello from manual client" | nc localhost 5000

# Windows (PowerShell)
$client = New-Object System.Net.Sockets.TcpClient("localhost", 5000)
$stream = $client.GetStream()
$writer = New-Object System.IO.StreamWriter($stream)
$writer.WriteLine("Hello from PowerShell")
$writer.Flush()
$client.Close()
```

## Архитектурные решения

| Требование | Решение |
|---|---|
| Много клиентов одновременно | `async/await` + отдельная `Task` на каждого клиента |
| Безопасная запись из нескольких потоков | `Channel<T>` — все пишут в канал, один читает |
| Производительность | `bufferSize` для чтения/записи, `AutoFlush=false`, батчинг |
| Устойчивость | `try/catch` на каждом клиенте — ошибка одного не роняет сервер |
| Внезапное отключение | `keep-alive`, `ReceiveTimeout`, обработка `IOException` |
| Корректное завершение | `CancellationToken` + `await using` + дозапись очереди |
