using System.Text.Json;

namespace X32Mixer.Storage;

public sealed class JsonConnectionStore : IConnectionStore
{
    public const int DefaultPort = 10023;
    public const int MaxLabelLength = 40;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _filePath;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public JsonConnectionStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath)
            ? Path.Combine("data", "connections.json")
            : filePath;
    }

    public async Task<IReadOnlyList<SavedConsoleConnection>> ListAsync(CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var items = await ReadAllInternalAsync(cancellationToken).ConfigureAwait(false);
            return items
                .OrderByDescending(c => c.LastConnectedAt)
                .ToList();
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<SavedConsoleConnection?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var items = await ReadAllInternalAsync(cancellationToken).ConfigureAwait(false);
            return items.FirstOrDefault(c => c.Id == id);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<SavedConsoleConnection> UpsertAsync(SavedConsoleConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);

        var normalizedIp = connection.IpAddress?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedIp))
        {
            throw new ArgumentException("IpAddress cannot be empty.", nameof(connection));
        }

        if (connection.Port < 1 || connection.Port > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(connection), connection.Port, "Port must be between 1 and 65535.");
        }

        var normalizedLabel = NormalizeLabel(connection.Label, normalizedIp, connection.Port);
        var lastConnectedAt = connection.LastConnectedAt == default
            ? DateTimeOffset.UtcNow
            : connection.LastConnectedAt.ToUniversalTime();

        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var items = await ReadAllInternalAsync(cancellationToken).ConfigureAwait(false);
            var existing = items.FirstOrDefault(c =>
                string.Equals(c.IpAddress, normalizedIp, StringComparison.OrdinalIgnoreCase) &&
                c.Port == connection.Port);

            SavedConsoleConnection result;
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(connection.Label))
                {
                    existing.Label = normalizedLabel;
                }

                existing.IpAddress = normalizedIp;
                existing.Port = connection.Port;
                existing.ConsoleModel = connection.ConsoleModel;
                existing.FirmwareVersion = connection.FirmwareVersion;
                existing.LastConnectedAt = lastConnectedAt;
                result = existing;
            }
            else
            {
                result = new SavedConsoleConnection
                {
                    Id = connection.Id == Guid.Empty ? Guid.NewGuid() : connection.Id,
                    Label = normalizedLabel,
                    IpAddress = normalizedIp,
                    Port = connection.Port,
                    ConsoleModel = connection.ConsoleModel,
                    FirmwareVersion = connection.FirmwareVersion,
                    LastConnectedAt = lastConnectedAt
                };
                items.Add(result);
            }

            await WriteAllInternalAsync(items, cancellationToken).ConfigureAwait(false);
            return result;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var items = await ReadAllInternalAsync(cancellationToken).ConfigureAwait(false);
            var removed = items.RemoveAll(c => c.Id == id) > 0;
            if (removed)
            {
                await WriteAllInternalAsync(items, cancellationToken).ConfigureAwait(false);
            }

            return removed;
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static string NormalizeLabel(string? label, string ipAddress, int port)
    {
        var trimmed = label?.Trim();
        var value = string.IsNullOrEmpty(trimmed) ? $"{ipAddress}:{port}" : trimmed;
        return value.Length <= MaxLabelLength ? value : value[..MaxLabelLength];
    }

    private async Task<List<SavedConsoleConnection>> ReadAllInternalAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return [];
        }

        await using var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length == 0)
        {
            return [];
        }

        var items = await JsonSerializer.DeserializeAsync<List<SavedConsoleConnection>>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        return items ?? [];
    }

    private async Task WriteAllInternalAsync(List<SavedConsoleConnection> items, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempFile = Path.Combine(
            string.IsNullOrEmpty(directory) ? "." : directory,
            $"{Path.GetFileName(_filePath)}.{Guid.NewGuid():N}.tmp");

        await using (var stream = new FileStream(tempFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, items, JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        File.Move(tempFile, _filePath, overwrite: true);
    }
}
