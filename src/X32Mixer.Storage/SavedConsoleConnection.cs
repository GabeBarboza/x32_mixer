namespace X32Mixer.Storage;

public sealed class SavedConsoleConnection
{
    public Guid Id { get; set; }
    public string Label { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public int Port { get; set; } = 10023;
    public string? ConsoleModel { get; set; }
    public string? FirmwareVersion { get; set; }
    public DateTimeOffset LastConnectedAt { get; set; }
}
