using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ninjadog.Settings.Validation;

namespace Ninjadog.Engine;

/// <summary>
/// The outcome of a build or a validation, in the shape printed by <c>--json</c>.
/// </summary>
public sealed record BuildReport
{
    /// <summary>
    /// The exit code when all went well.
    /// </summary>
    public const int Ok = 0;

    /// <summary>
    /// The exit code when the configuration is invalid or the build failed.
    /// </summary>
    public const int Failed = 1;

    /// <summary>
    /// The exit code when there is no configuration file.
    /// </summary>
    public const int ConfigNotFound = 2;

    /// <summary>
    /// The exit code when a check finds a difference, or when a file edited by hand blocks the build.
    /// </summary>
    public const int Drift = 3;

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Gets a value indicating whether the command succeeded.
    /// </summary>
    public bool Success => ExitCode == Ok;

    /// <summary>
    /// Gets a value indicating whether the build stopped halfway, after it had written some of the files.
    /// </summary>
    [JsonIgnore]
    public bool IsIncomplete => ExitCode == Failed && OutputDirectory is not null;

    /// <summary>
    /// Gets the digest of the generated files, or null when nothing was generated or the build stopped halfway.
    /// </summary>
    public string? Digest { get; init; }

    /// <summary>
    /// Gets the absolute path of the output directory, or null when nothing was generated.
    /// </summary>
    public string? OutputDirectory { get; init; }

    /// <summary>
    /// Gets a value indicating whether the changes are only what a build would do.
    /// </summary>
    public bool DryRun { get; init; }

    /// <summary>
    /// Gets the files that did not exist.
    /// </summary>
    public IReadOnlyList<string> Created { get; init; } = [];

    /// <summary>
    /// Gets the files whose content changed.
    /// </summary>
    public IReadOnlyList<string> Updated { get; init; } = [];

    /// <summary>
    /// Gets the number of files already up to date.
    /// </summary>
    public int Unchanged { get; init; }

    /// <summary>
    /// Gets the files that are no longer generated.
    /// </summary>
    public IReadOnlyList<string> Deleted { get; init; } = [];

    /// <summary>
    /// Gets the files edited by hand. When there is one, nothing was written.
    /// </summary>
    public IReadOnlyList<string> Conflicts { get; init; } = [];

    /// <summary>
    /// Gets the validation messages and errors.
    /// </summary>
    public IReadOnlyList<ValidationDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets the process exit code that matches this outcome.
    /// </summary>
    [JsonIgnore]
    public int ExitCode { get; init; }

    /// <summary>
    /// Gets the generated files, empty when nothing was generated.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<GeneratedFile> Files { get; init; } = [];

    /// <summary>
    /// Serializes the report as one JSON document.
    /// </summary>
    /// <returns>The JSON text.</returns>
    public string ToJson()
    {
        return JsonSerializer.Serialize(this, _jsonOptions);
    }
}
