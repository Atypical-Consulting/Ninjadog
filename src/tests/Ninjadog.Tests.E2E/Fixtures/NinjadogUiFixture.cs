using System.Diagnostics;
using System.Net;
using System.Text.Json;

namespace Ninjadog.Tests.E2E.Fixtures;

/// <summary>
/// Starts the real <c>ninjadog ui</c> in a process of its own.
/// Each test class gets its own isolated temp directory and port.
/// </summary>
public sealed class NinjadogUiFixture : IAsyncLifetime
{
    private const string ConfigFileName = "ninjadog.json";
    private static readonly JsonSerializerOptions _indentedJsonOptions = new() { WriteIndented = true };

    private readonly Process _process = new();
    private int _port;

    public string BaseUrl => $"http://localhost:{_port}";
    public string TempDir { get; private set; } = null!;
    public string ConfigPath => Path.Combine(TempDir, ConfigFileName);

    public async Task InitializeAsync()
    {
        TempDir = Directory.CreateTempSubdirectory("ninjadog-e2e-").FullName;
        _port = GetAvailablePort();

        string[] args = [Path.Combine(AppContext.BaseDirectory, "Ninjadog.dll"), "ui", "--port", $"{_port}", "--no-browser"];
        _process.StartInfo = new ProcessStartInfo("dotnet", args) { WorkingDirectory = TempDir };
        _process.Start();

        using var client = new HttpClient();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var response = await client.GetAsync($"{BaseUrl}/api/schema");
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch (HttpRequestException) when (attempt < 100 && !_process.HasExited)
            {
                // Not listening yet.
            }

            await Task.Delay(100);
        }
    }

    public async Task DisposeAsync()
    {
        _process.Kill(entireProcessTree: true);
        await _process.WaitForExitAsync();
        _process.Dispose();
        Directory.Delete(TempDir, recursive: true);
    }

    /// <summary>
    /// Deletes the config file to reset state between tests.
    /// </summary>
    public void ResetConfig()
    {
        if (File.Exists(ConfigPath))
        {
            File.Delete(ConfigPath);
        }
    }

    /// <summary>
    /// Seeds a ninjadog.json config file in the temp directory before a test runs.
    /// </summary>
    public void SeedConfig(object config)
    {
        var json = JsonSerializer.Serialize(config, _indentedJsonOptions);
        File.WriteAllText(ConfigPath, json);
    }

    /// <summary>
    /// Seeds a ninjadog.json from a raw JSON string.
    /// </summary>
    public void SeedConfigJson(string json)
    {
        File.WriteAllText(ConfigPath, json);
    }

    /// <summary>
    /// Reads the current ninjadog.json content from disk.
    /// </summary>
    public string? ReadSavedConfig()
    {
        return File.Exists(ConfigPath) ? File.ReadAllText(ConfigPath) : null;
    }

    private static int GetAvailablePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
