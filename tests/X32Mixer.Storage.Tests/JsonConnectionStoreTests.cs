using System.Text.Json;
using Xunit;

namespace X32Mixer.Storage.Tests;

public sealed class JsonConnectionStoreTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _connectionsPath;

    public JsonConnectionStoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"x32-storage-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        _connectionsPath = Path.Combine(_tempDir, "data", "connections.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task CA1_ListAsync_WhenFileDoesNotExist_ReturnsEmptyListWithoutError()
    {
        var store = new JsonConnectionStore(_connectionsPath);

        var connections = await store.ListAsync();

        Assert.Empty(connections);
    }

    [Fact]
    public async Task CA2_UpsertAsync_SameIpAndPort_PreservesOriginalIdAndUpdatesFields()
    {
        var store1 = new JsonConnectionStore(_connectionsPath);
        var firstTime = new DateTimeOffset(2026, 1, 10, 12, 0, 0, TimeSpan.Zero);
        var secondTime = new DateTimeOffset(2026, 1, 11, 15, 30, 0, TimeSpan.Zero);

        var created = await store1.UpsertAsync(new SavedConsoleConnection
        {
            Label = "FOH",
            IpAddress = "192.168.0.64",
            Port = 10023,
            ConsoleModel = "X32",
            FirmwareVersion = "4.04",
            LastConnectedAt = firstTime
        });

        await store1.UpsertAsync(new SavedConsoleConnection
        {
            Label = "FOH Main",
            IpAddress = " 192.168.0.64 ",
            Port = 10023,
            ConsoleModel = "M32",
            FirmwareVersion = "4.06",
            LastConnectedAt = secondTime
        });

        var store2 = new JsonConnectionStore(_connectionsPath);
        var connections = await store2.ListAsync();

        var item = Assert.Single(connections);
        Assert.Equal(created.Id, item.Id);
        Assert.Equal("FOH Main", item.Label);
        Assert.Equal("M32", item.ConsoleModel);
        Assert.Equal("4.06", item.FirmwareVersion);
        Assert.Equal(secondTime, item.LastConnectedAt);
    }

    [Fact]
    public async Task CA3_ListAsync_ReturnsConnectionsOrderedByLastConnectedAtDescending()
    {
        var store = new JsonConnectionStore(_connectionsPath);
        var t1 = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2026, 1, 3, 10, 0, 0, TimeSpan.Zero);
        var t3 = new DateTimeOffset(2026, 1, 2, 10, 0, 0, TimeSpan.Zero);

        await store.UpsertAsync(new SavedConsoleConnection { IpAddress = "10.0.0.1", Port = 10023, LastConnectedAt = t1 });
        await store.UpsertAsync(new SavedConsoleConnection { IpAddress = "10.0.0.2", Port = 10023, LastConnectedAt = t2 });
        await store.UpsertAsync(new SavedConsoleConnection { IpAddress = "10.0.0.3", Port = 10023, LastConnectedAt = t3 });

        var connections = await store.ListAsync();

        Assert.Equal(3, connections.Count);
        Assert.Equal("10.0.0.2", connections[0].IpAddress);
        Assert.Equal("10.0.0.3", connections[1].IpAddress);
        Assert.Equal("10.0.0.1", connections[2].IpAddress);
    }

    [Fact]
    public async Task CA4_UpsertAsync_TruncatesLongLabelAndRejectsInvalidPorts()
    {
        var store = new JsonConnectionStore(_connectionsPath);
        var longLabel = new string('A', 60);

        var saved = await store.UpsertAsync(new SavedConsoleConnection
        {
            Label = longLabel,
            IpAddress = "192.168.1.10",
            Port = 10023
        });

        Assert.Equal(40, saved.Label.Length);
        Assert.Equal(new string('A', 40), saved.Label);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.UpsertAsync(new SavedConsoleConnection
        {
            IpAddress = "192.168.1.10",
            Port = 0
        }));

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.UpsertAsync(new SavedConsoleConnection
        {
            IpAddress = "192.168.1.10",
            Port = 70000
        }));
    }

    [Fact]
    public async Task CA5_ConcurrentUpsertAndDelete_ProducesValidJsonWithoutExceptions()
    {
        var store = new JsonConnectionStore(_connectionsPath);
        var seed = await store.UpsertAsync(new SavedConsoleConnection
        {
            Label = "Seed",
            IpAddress = "192.168.0.1",
            Port = 10023
        });

        var tasks = new List<Task>();
        for (var i = 0; i < 9; i++)
        {
            var index = i;
            tasks.Add(store.UpsertAsync(new SavedConsoleConnection
            {
                Label = $"Console {index}",
                IpAddress = $"192.168.0.{10 + index}",
                Port = 10023,
                LastConnectedAt = DateTimeOffset.UtcNow.AddSeconds(index)
            }));
        }

        tasks.Add(store.DeleteAsync(seed.Id));

        await Task.WhenAll(tasks);

        Assert.True(File.Exists(_connectionsPath));
        var rawJson = await File.ReadAllTextAsync(_connectionsPath);
        using var doc = JsonDocument.Parse(rawJson);
        Assert.Equal(JsonValueKind.Array, doc.RootElement.ValueKind);

        var items = await store.ListAsync();
        Assert.Equal(9, items.Count);
        Assert.Null(await store.GetByIdAsync(seed.Id));
    }
}
