namespace TcpLogServer.Models;

/// <summary>
/// Одно сообщение лога от клиента.
/// Используем readonly struct чтобы не создавать лишних объектов в памяти.
/// </summary>
internal readonly struct LogMessage
{
    /// <summary>Когда пришло сообщение</summary>
    public DateTime Timestamp { get; init; }

    /// <summary>Адрес клиента, например "127.0.0.1:54321"</summary>
    public string ClientEndPoint { get; init; }

    /// <summary>Текст сообщения от клиента</summary>
    public string Text { get; init; }

    public LogMessage(string clientEndPoint, string text)
    {
        Timestamp = DateTime.UtcNow;
        ClientEndPoint = clientEndPoint;
        Text = text;
    }

    /// <summary>
    /// Форматируем строку для записи в файл.
    /// Пример: [2026-05-23 10:30:01 UTC] [127.0.0.1:54321] Hello world
    /// </summary>
    public override string ToString()
        => $"[{Timestamp:yyyy-MM-dd HH:mm:ss} UTC] [{ClientEndPoint}] {Text}";
}
