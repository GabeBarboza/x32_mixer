using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace X32Mixer.Server.Tests;

public sealed class SingleAppStaticServingTests : IDisposable
{
    private readonly string _tempDir;
    private readonly WebApplicationFactory<Program> _factory;

    public SingleAppStaticServingTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"x32_singleapp_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
        string connectionsFile = Path.Combine(_tempDir, "connections.json");

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Production");
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Storage:ConnectionsFilePath"] = connectionsFile
                    });
                });
            });
    }

    public void Dispose()
    {
        _factory.Dispose();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task GetRoot_ReturnsIndexHtml_AndDoesNotInterceptApiOrHubs()
    {
        using var client = _factory.CreateClient();

        // 1. GET / retorna 200 OK com index.html
        var rootResponse = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, rootResponse.StatusCode);
        Assert.Equal("text/html", rootResponse.Content.Headers.ContentType?.MediaType);
        string rootHtml = await rootResponse.Content.ReadAsStringAsync();
        Assert.Contains("<!doctype html>", rootHtml, StringComparison.OrdinalIgnoreCase);

        // 2. GET /api/session retorna JSON (não cai no fallback HTML)
        var apiResponse = await client.GetAsync("/api/session");
        Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
        Assert.Equal("application/json", apiResponse.Content.Headers.ContentType?.MediaType);
        var sessionJson = await apiResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(sessionJson.TryGetProperty("mode", out _));

        // 3. POST /hubs/mixer/negotiate retorna JSON do SignalR (não cai no fallback HTML)
        var hubNegotiateResponse = await client.PostAsync("/hubs/mixer/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.OK, hubNegotiateResponse.StatusCode);
        Assert.Equal("application/json", hubNegotiateResponse.Content.Headers.ContentType?.MediaType);
        var negotiateJson = await hubNegotiateResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(negotiateJson.TryGetProperty("connectionId", out _));
    }
}
