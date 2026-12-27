using Ninjadog.Engine.Core.Models;
using Ninjadog.Evolution;
using Ninjadog.Settings;
using Ninjadog.Settings.Validation;

namespace Ninjadog.Engine;

/// <summary>
/// The one way to validate and build a ninjadog.json file, shared by the command line and the web UI.
/// Failures are part of the report: these methods do not throw on bad input.
/// </summary>
public static class NinjadogBuild
{
    /// <summary>
    /// Validates a configuration file.
    /// </summary>
    /// <param name="configPath">The path of the ninjadog.json file.</param>
    /// <param name="strict">Whether warnings count as errors.</param>
    /// <returns>A report with the diagnostics.</returns>
    public static BuildReport Validate(string configPath, bool strict = false)
    {
        return Guard(() => Load(configPath, strict, out _));
    }

    /// <summary>
    /// Validates a configuration file, generates the project and writes it.
    /// </summary>
    /// <param name="configPath">The path of the ninjadog.json file. The output path is relative to its directory.</param>
    /// <param name="manifest">The template set to run.</param>
    /// <param name="check">Whether to write nothing and fail when the directory is not up to date.</param>
    /// <param name="force">Whether to overwrite files edited by hand.</param>
    /// <returns>A report of what was, or would be, written.</returns>
    public static BuildReport Run(
        string configPath,
        NinjadogTemplateManifest manifest,
        bool check = false,
        bool force = false)
    {
        return Guard(() =>
        {
            var report = Load(configPath, strict: false, out var settings);
            if (settings is null)
            {
                return report;
            }

            var root = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
            var outputDirectory = Path.GetFullPath(Path.Combine(root, settings.Config.OutputPath));
            var dryRun = check || !settings.Config.SaveGeneratedFiles;
            var files = NinjadogGenerator.Generate(settings, manifest);
            var result = ProjectWriter.Apply(files, outputDirectory, force, dryRun);

            var diagnostics = report.Diagnostics.Concat(result.Warnings);
            if (result.Error is not null)
            {
                diagnostics = diagnostics.Append(new ValidationDiagnostic(
                    "INCOMPLETE",
                    $"The build stopped halfway: {result.Error} Some files were written. Fix the cause and run it again.",
                    ValidationSeverity.Error,
                    "$"));
            }
            else if (result.Conflicts.Count == 0)
            {
                diagnostics = diagnostics.Concat(CheckDatabase(root, configPath, settings, dryRun));
            }

            return report with
            {
                ExitCode = result.Error is not null ? BuildReport.Failed
                    : result.Conflicts.Count > 0 || (check && result.HasDrift) ? BuildReport.Drift
                    : BuildReport.Ok,
                Diagnostics = [.. diagnostics],
                Digest = result.Error is null ? result.Digest : null,
                OutputDirectory = outputDirectory,
                DryRun = dryRun,
                Created = result.Created,
                Updated = result.Updated,
                Unchanged = result.Unchanged.Count,
                Deleted = result.Deleted,
                Conflicts = result.Conflicts,
                Files = files,
            };
        });
    }

    /// <summary>
    /// The first build saves the configuration as the one of the database. The next ones tell when the tables differ.
    /// </summary>
    private static IEnumerable<ValidationDiagnostic> CheckDatabase(string root, string configPath, NinjadogSettings settings, bool dryRun)
    {
        string message;
        try
        {
            var migration = PendingMigration.Find(root, settings);
            if (migration is null && !dryRun)
            {
                SchemaState.Save(root, File.ReadAllText(configPath));
            }

            if (migration is not { Operations.Count: > 0 })
            {
                return [];
            }

            var changes = string.Join("; ", migration.Operations.Select(operation => operation.Description));
            message = $"The tables changed: {changes}. A build does not change a database that exists, and the API fails on the old tables. 'ninjadog evolve' writes the SQL.";
        }
        catch (Exception ex)
        {
            // The files are written: the build is done, only the comparison is not.
            message = $"The changes of the tables are unknown, because {SchemaState.StateDirectoryName}/{SchemaState.StateFileName} cannot be used: {ex.Message}";
        }

        return [new ValidationDiagnostic("MIGRATION", message, ValidationSeverity.Warning, "$.entities")];
    }

    private static BuildReport Load(string configPath, bool strict, out NinjadogSettings? settings)
    {
        settings = null;
        if (!File.Exists(configPath))
        {
            return Failure(BuildReport.ConfigNotFound, "NOT_FOUND", $"File not found: {configPath}. Run 'ninjadog init' to create one.");
        }

        var json = File.ReadAllText(configPath);
        var basePath = Path.GetDirectoryName(Path.GetFullPath(configPath));
        var result = NinjadogConfigValidator.Validate(json, basePath);
        if (!result.IsValid || (strict && result.Warnings.Count > 0))
        {
            return new BuildReport { ExitCode = BuildReport.Failed, Diagnostics = result.Diagnostics };
        }

        settings = NinjadogSettings.FromJsonString(json, basePath);
        return new BuildReport { Diagnostics = result.Diagnostics };
    }

    private static BuildReport Guard(Func<BuildReport> action)
    {
        try
        {
            return action();
        }
        catch (Exception ex)
        {
            return Failure(BuildReport.Failed, "ERROR", ex.Message);
        }
    }

    private static BuildReport Failure(int exitCode, string code, string message)
    {
        return new BuildReport
        {
            ExitCode = exitCode,
            Diagnostics = [new ValidationDiagnostic(code, message, ValidationSeverity.Error, "$")],
        };
    }
}
