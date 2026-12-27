using System.ComponentModel;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ninjadog.Engine;
using Ninjadog.Evolution;
using Ninjadog.Evolution.Migrations;
using Ninjadog.Settings.Schema;
using Ninjadog.Settings.Validation;
using Ninjadog.Templates.CrudWebAPI.Setup;

namespace Ninjadog.CLI.Mcp;

/// <summary>
/// The tools of the MCP server. The arguments come from a model, so paths are untrusted. A refusal is an exception
/// whose message the server gives back to the model, see <see cref="McpCommand"/>.
/// </summary>
public static class NinjadogTools
{
    private const string ConfigFileName = "ninjadog.json";

    private const string ConfigDescription = "The whole ninjadog.json content, as a JSON object (see ninjadog_schema).";

    /// <summary>
    /// What the JSON schema cannot say.
    /// </summary>
    private const string Rules =
        """
        Rules:
        - Property types: string, int, long, float, double, decimal, bool, Guid, DateTime, DateTimeOffset, DateOnly, TimeOnly, byte[], or a name from "enums". No lists: use a relationship.
        - Exactly one property per entity has "isKey": true. int and long keys are assigned by the database, Guid keys by the API.
        - A OneToMany relationship goes on the parent, and the child needs a foreign key property: the parent's name then its key's name ("BookId" for Book.Id, "CategoryName" for Category.Name, "OrderId" for Order.OrderId), of the type of that key.
        - An enum is stored as the position of its value: add new values at the end, and never reorder them.
        - Seed rows only refer to parents that are in the seed data; a row of the same entity comes after its parent.
        - minLength, maxLength and pattern are for strings; min and max are for numbers.
        - Entity names are singular PascalCase.
        - outputPath and .csv seed files stay inside the project directory.
        - Every entity is private by default: a signed-in user only sees and changes the rows they created. "access" changes that. Shared reference data: { "read": "users", "write": "admin" }. A public catalogue: { "read": "public", "write": "admin" }. Personal data is never public.
        - The API has accounts already (/api/auth/register, /api/auth/login, hashed passwords). Never add an entity with a password. The settings Admin:Email and Admin:Password create the first admin.
        """;

    private const string Example =
        """
        {
          "config": { "name": "Library", "version": "1.0.0", "description": "Library API", "rootNamespace": "Library", "features": { "auditing": true } },
          "enums": { "Genre": ["Fiction", "Science"] },
          "entities": {
            "Author": {
              "access": { "read": "public", "write": "admin" },
              "properties": { "Id": { "type": "Guid", "isKey": true }, "Name": { "type": "string", "required": true, "maxLength": 100 } },
              "relationships": { "Books": { "relatedEntity": "Book", "relationshipType": "OneToMany" } },
              "seedData": [{ "Id": "6f1c0a52-3f0e-4d53-9a55-0c4f6d1b7e01", "Name": "Ada" }]
            },
            "Book": {
              "access": { "read": "public", "write": "admin" },
              "properties": {
                "Id": { "type": "int", "isKey": true },
                "Title": { "type": "string", "required": true },
                "AuthorId": { "type": "Guid", "required": true },
                "Genre": { "type": "Genre" },
                "Price": { "type": "decimal", "min": 0 },
                "PublishedOn": { "type": "DateOnly" }
              },
              "relationships": { "Loans": { "relatedEntity": "Loan", "relationshipType": "OneToMany" } }
            },
            "Loan": {
              "properties": { "Id": { "type": "int", "isKey": true }, "BookId": { "type": "int", "required": true }, "Due": { "type": "DateOnly" } }
            }
          }
        }
        """;

    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private static readonly JsonSerializerOptions _configFileJson = new(_json) { WriteIndented = true, NewLine = "\n" };

    // Every reader of the config sees the same document only when no key appears twice.
    private static readonly JsonDocumentOptions _strict = new() { AllowDuplicateProperties = false };

    private static readonly Lock _buildLock = new();

    /// <summary>
    /// Returns the rules, an example and the JSON schema of the configuration.
    /// </summary>
    /// <returns>The text to read before writing a configuration.</returns>
    [McpServerTool(Name = "ninjadog_schema", Title = "Ninjadog config format", ReadOnly = true, OpenWorld = false)]
    [Description("Returns how to write a ninjadog.json: rules, a complete valid example and the JSON schema (about 3,500 tokens). Call it once, before writing your first config.")]
    public static string Schema()
    {
        using var schema = JsonDocument.Parse(SchemaProvider.GetSchemaText());
        return $"{Rules}\n\nExample:\n{Example}\n\nJSON schema:\n{JsonSerializer.Serialize(schema, _json)}";
    }

    /// <summary>
    /// Validates a configuration without touching the disk.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>Whether it is valid, and the diagnostics.</returns>
    [McpServerTool(Name = "ninjadog_validate", Title = "Validate a Ninjadog config", ReadOnly = true, OpenWorld = false)]
    [Description("Checks a config and returns { valid, diagnostics: [{ code, message, severity, path }] }. Fix every error, then call ninjadog_build. Reads and writes no file: with a .csv seed file, the seed data is only checked by ninjadog_build.")]
    public static CallToolResult Validate([Description(ConfigDescription)] JsonNode config)
    {
        var (_, valid, diagnostics) = Check(ToText(config), directory: null);
        return Result(new { valid, diagnostics });
    }

    /// <summary>
    /// Generates the project in memory.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <param name="paths">The files whose content is wanted.</param>
    /// <returns>The files.</returns>
    [McpServerTool(Name = "ninjadog_preview", Title = "Preview the generated files", ReadOnly = true, OpenWorld = false)]
    [Description("Generates in memory and writes nothing. Without paths: { digest, fileCount, files: { path: size in bytes } }. With paths: their content instead of the list. Optional step: use it to see the generated code before building, for instance to write a partial class against it.")]
    public static CallToolResult Preview(
        [Description(ConfigDescription)] JsonNode config,
        [Description("Exact paths, taken from the file list of a first call, whose content to return. Ask for a few at a time.")] string[]? paths = null)
    {
        var (json, valid, diagnostics) = Check(ToText(config), directory: null);
        if (!valid)
        {
            return Result(new { diagnostics }, isError: true);
        }

        var files = NinjadogGenerator.Generate(NinjadogSettings.FromJsonString(json), new CrudTemplateManifest());
        var unknown = (paths ?? []).Except(files.Select(file => file.Path)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"Not generated by this config: {string.Join(", ", unknown)}. Call ninjadog_preview without paths to list the files.");
        }

        // A dry run on a directory that does not exist: only the digest is wanted, the same as the one of a build.
        var nowhere = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        return Result(new
        {
            ProjectWriter.Apply(files, nowhere, dryRun: true).Digest,
            FileCount = files.Count,
            Files = paths is { Length: > 0 } ? null : files.ToDictionary(file => file.Path, file => Encoding.UTF8.GetByteCount(file.Content)),
            Contents = paths is { Length: > 0 } ? files.Where(file => paths.Contains(file.Path)).ToDictionary(file => file.Path, file => file.Content) : null,
            diagnostics,
        });
    }

    /// <summary>
    /// Writes the project.
    /// </summary>
    /// <param name="projectDirectory">The directory that holds ninjadog.json.</param>
    /// <param name="config">The configuration to write first, or null to use the one on disk.</param>
    /// <param name="force">Whether to overwrite files edited by hand.</param>
    /// <param name="check">Whether to write nothing and report the differences.</param>
    /// <returns>The build report and the next steps.</returns>
    [McpServerTool(Name = "ninjadog_build", Title = "Build a Ninjadog project", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("""
        Writes the generated project and returns { success, digest, outputDirectory, dryRun, created, updated, unchanged, deleted, conflicts, diagnostics, nextSteps }. Building twice changes nothing.
        With config, it replaces ninjadog.json (the source of truth, keep it in git) once it is valid, and entities missing from it lose their generated files: to extend a project, read ninjadog.json and send all of it back with your change. Without config, it builds the ninjadog.json on disk.
        If a generated file was edited by hand, nothing at all is written and conflicts lists it: move that code to a separate partial file, then build again.
        If diagnostics has INCOMPLETE, a part was written: fix the cause and build again.
        """)]
    public static CallToolResult Build(
        [Description("Absolute path of the project directory. It is created when only its last segment is missing.")] string projectDirectory,
        [Description("The whole new ninjadog.json content, as a JSON object. Omit it to use the file on disk.")] JsonNode? config = null,
        [Description("Overwrite files edited by hand, and delete those that are no longer needed. Those edits are lost: only when the user agrees.")] bool force = false,
        [Description("Write nothing, only report what differs from the ninjadog.json on disk. Not with config.")] bool check = false)
    {
        if (check && config is not null)
        {
            throw new InvalidOperationException("check compares a project with its own ninjadog.json. Omit config, or use ninjadog_preview to see what a new config generates.");
        }

        var root = ResolveProjectDirectory(projectDirectory);
        var configPath = Path.Combine(root, ConfigFileName);
        if (PathProblem(ConfigFileName, root) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var newConfig = config is null ? null : ToText(config);
        if (newConfig is null && !File.Exists(configPath))
        {
            throw new InvalidOperationException($"There is no {ConfigFileName} in {root}. Pass config to create it (see ninjadog_schema).");
        }

        // Written by the build, next to ninjadog.json.
        if (PathProblem($"{SchemaState.StateDirectoryName}/{SchemaState.StateFileName}", root) is { } stateProblem)
        {
            throw new InvalidOperationException(stateProblem);
        }

        // One at a time: a refused build puts the previous ninjadog.json back.
        lock (_buildLock)
        {
            var (json, valid, diagnostics) = Check(newConfig ?? File.ReadAllText(configPath), root);
            var report = valid
                ? Run(root, configPath, newConfig is null ? null : json, check, force)
                : new BuildReport { ExitCode = BuildReport.Failed, Diagnostics = diagnostics };

            var result = JsonNode.Parse(report.ToJson())!.AsObject();
            result["nextSteps"] = JsonSerializer.SerializeToNode(NextSteps(report), _json);
            return Result(result, isError: !report.Success && !(check && report.ExitCode == BuildReport.Drift));
        }
    }

    /// <summary>
    /// Writes the SQL that takes the database to the current configuration.
    /// </summary>
    /// <param name="projectDirectory">The directory that holds ninjadog.json.</param>
    /// <returns>The path of the migration and its operations.</returns>
    [McpServerTool(Name = "ninjadog_evolve", Title = "Write a database migration", ReadOnly = false, Destructive = false, OpenWorld = false)]
    [Description("""
        Call it when ninjadog_build reports MIGRATION and the project has a database to keep. Writes .ninjadog/migrations/NNN_evolution.sql and returns { file, operations: [{ description, sql, isWarning }] }: the changes since the last call.
        It runs no SQL. Show the operations with isWarning to the user before anyone runs them: they can lose data or need work. Without data to keep, delete the development database instead, and still call this tool: it marks the change as handled.
        """)]
    public static CallToolResult Evolve(
        [Description("Absolute path of the project directory.")] string projectDirectory)
    {
        var root = ResolveProjectDirectory(projectDirectory);
        var configPath = Path.Combine(root, ConfigFileName);
        if ((PathProblem(ConfigFileName, root)
            ?? PathProblem($"{SchemaState.StateDirectoryName}/{SchemaState.StateFileName}", root)
            ?? PathProblem($"{SchemaState.StateDirectoryName}/{MigrationFileWriter.MigrationsDirectoryName}", root)) is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        lock (_buildLock)
        {
            if (!File.Exists(configPath) || !SchemaState.Exists(root))
            {
                throw new InvalidOperationException($"{root} was never built. Call ninjadog_build first.");
            }

            var (json, valid, diagnostics) = Check(File.ReadAllText(configPath), root);
            if (!valid)
            {
                return Result(new { diagnostics }, isError: true);
            }

            var (_, operations) = PendingMigration.Find(root, NinjadogSettings.FromJsonString(json, root))!;
            var file = MigrationFileWriter.Write(root, operations);
            SchemaState.Save(root, json);
            return Result(new { File = file, operations });
        }
    }

    private static BuildReport Run(string root, string configPath, string? newConfig, bool check, bool force)
    {
        var previous = File.Exists(configPath) ? File.ReadAllBytes(configPath) : null;
        var writes = newConfig is not null && !(previous is not null && IsSameJson(previous, newConfig));
        var keep = false;
        try
        {
            if (writes)
            {
                Directory.CreateDirectory(root);
                File.WriteAllText(configPath, newConfig);
            }

            var report = NinjadogBuild.Run(configPath, new CrudTemplateManifest(), check, force);

            // Files of the new config next to the old config would be worse than a build to run again.
            keep = report.Success || report.IsIncomplete;
            return report;
        }
        finally
        {
            if (writes && !keep)
            {
                if (previous is null)
                {
                    File.Delete(configPath);
                }
                else
                {
                    File.WriteAllBytes(configPath, previous);
                }
            }
        }
    }

    private static bool IsSameJson(byte[] current, string newConfig)
    {
        try
        {
            return JsonNode.DeepEquals(JsonNode.Parse(current, documentOptions: _strict), JsonNode.Parse(newConfig));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static List<string> NextSteps(BuildReport report)
    {
        if (report.Conflicts.Count > 0)
        {
            return
            [
                $"Nothing was written, {ConfigFileName} included. Someone edited the files in conflicts, or wrote them without Ninjadog.",
                "Most generated types are partial: move the custom code to a separate file (Foo.Custom.cs next to Foo.cs), delete the generated file, and run the same build again.",
                "force=true overwrites these files and loses the edits. Ask the user first.",
            ];
        }

        if (report.OutputDirectory is not { } output)
        {
            return ["Nothing was written. Fix the diagnostics, then build again."];
        }

        if (report.IsIncomplete)
        {
            return
            [
                $"The build stopped halfway. {ConfigFileName} and the files in created, updated and deleted were written, the others were not.",
                "Fix the cause given in diagnostics, then call ninjadog_build again, without config. Nothing else needs a repair.",
            ];
        }

        if (report.DryRun)
        {
            return [report.Success && report.Created.Count + report.Updated.Count + report.Deleted.Count == 0
                ? "The project is up to date."
                : "Nothing was written. To write these changes, call ninjadog_build without check, and with saveGeneratedFiles set to true in the config."];
        }

        var project = report.Files.First(file => file.Path.EndsWith(".CrudWebAPI.csproj", StringComparison.Ordinal)).Path;
        return
        [
            $"Run the API: dotnet run --project \"{Path.Combine(output, project)}\"",
            $"Run its tests: dotnet test \"{output}\"",
            "Put custom code in new files, never in a generated one: most generated types are partial.",
            $"Commit {ConfigFileName}, {ProjectWriter.LockFileName} and {SchemaState.StateDirectoryName}/ with the code.",
            .. report.Diagnostics.Any(diagnostic => diagnostic.Code == "MIGRATION")
                ? ["If the project has a database already, call ninjadog_evolve before you run the API: the tables changed."]
                : Array.Empty<string>(),
        ];
    }

    /// <summary>
    /// Validates a configuration, and the paths in it. Without a directory, .csv files are taken out: reading them
    /// would give the caller any file of the machine.
    /// </summary>
    private static (string Json, bool Valid, IReadOnlyList<ValidationDiagnostic> Diagnostics) Check(string json, string? directory)
    {
        JsonNode? config;
        try
        {
            config = JsonNode.Parse(json, documentOptions: _strict);
        }
        catch (JsonException ex)
        {
            return (json, false, [new ValidationDiagnostic("PARSE", $"Invalid JSON: {ex.Message}", ValidationSeverity.Error, "$")]);
        }

        List<ValidationDiagnostic> diagnostics = [];
        if (AsText((config as JsonObject)?["config"] is JsonObject section ? section["outputPath"] : null) is { } outputPath
            && PathProblem(outputPath, directory) is { } outputProblem)
        {
            Add(outputProblem, ValidationSeverity.Error, "$.config.outputPath");
        }

        var entities = (config as JsonObject)?["entities"] as JsonObject ?? [];
        var hasUnreadSeed = false;
        foreach (var (name, node) in entities)
        {
            if (node is not JsonObject entity || AsText(entity["seedData"]) is not { } csv)
            {
                continue;
            }

            var path = $"$.entities.{name}.seedData";
            if (PathProblem(csv, directory) is { } csvProblem)
            {
                Add(csvProblem, ValidationSeverity.Error, path);
            }
            else if (directory is null)
            {
                hasUnreadSeed = true;
                Add($"'{csv}' was not read, so all seed data is ignored here. ninjadog_build reads and checks it.", ValidationSeverity.Warning, path);
            }
        }

        // Other rows may refer to the ones that were not read.
        foreach (var entity in entities.Select(entry => entry.Value).OfType<JsonObject>().Where(_ => hasUnreadSeed))
        {
            entity.Remove("seedData");
        }

        if (diagnostics.Exists(diagnostic => diagnostic.Severity == ValidationSeverity.Error))
        {
            return (json, false, diagnostics);
        }

        json = (config?.ToJsonString(_configFileJson) ?? "null") + "\n";
        var result = NinjadogConfigValidator.Validate(json, directory);
        return (json, result.IsValid, [.. diagnostics, .. result.Diagnostics]);

        void Add(string message, ValidationSeverity severity, string path)
            => diagnostics.Add(new ValidationDiagnostic("PATH", message, severity, path));
    }

    private static string? AsText(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
    }

    /// <summary>
    /// Models sometimes send the object as a string.
    /// </summary>
    private static string ToText(JsonNode config)
    {
        return AsText(config) ?? config.ToJsonString(_json);
    }

    /// <summary>
    /// Tells why a path from the configuration is not surely inside the project, or null when it is.
    /// </summary>
    private static string? PathProblem(string path, string? directory)
    {
        var segments = path.Split('/', '\\');
        if (segments[0].Length == 0 || path.Contains(':', StringComparison.Ordinal) || segments.Contains(".."))
        {
            return $"'{path}' must be a relative path inside the project directory, without '..'.";
        }

        var current = directory;
        foreach (var segment in directory is null ? [] : segments)
        {
            current = Path.Combine(current!, segment);
            if (new FileInfo(current).LinkTarget is not null)
            {
                return $"'{path}' goes through the symbolic link '{current}'. Ninjadog does not follow links.";
            }
        }

        return null;
    }

    private static string ResolveProjectDirectory(string path)
    {
        if (!Path.IsPathFullyQualified(path))
        {
            throw new InvalidOperationException($"projectDirectory must be an absolute path, not '{path}'.");
        }

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (File.Exists(root))
        {
            throw new InvalidOperationException($"'{root}' is a file, not a directory.");
        }

        // Also refuses the parents of the home directory.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var target = Directory.Exists(root)
            ? new DirectoryInfo(root).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? root
            : root;
        if (Path.GetDirectoryName(root) is not { } parent
            || new[] { root, target }.Any(directory => Path.GetRelativePath(directory, home) is var toHome
                && !Path.IsPathRooted(toHome) && toHome.Split(Path.DirectorySeparatorChar)[0] != ".."))
        {
            throw new InvalidOperationException($"'{root}' is not a project directory. Use a directory of its own, for example '{Path.Combine(home, "MyApi")}'.");
        }

        return Directory.Exists(root) || Directory.Exists(parent)
            ? root
            : throw new InvalidOperationException($"'{parent}' does not exist. Create it first, or fix the path.");
    }

    private static CallToolResult Result(object value, bool isError = false)
    {
        var json = JsonSerializer.SerializeToElement(value, _json);
        return new CallToolResult
        {
            IsError = isError,
            Content = [new TextContentBlock { Text = JsonSerializer.Serialize(json, _json) }],
            StructuredContent = json,
        };
    }
}
