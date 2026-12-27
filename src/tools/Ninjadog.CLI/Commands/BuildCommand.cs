using Ninjadog.CLI.Utilities;
using Ninjadog.Engine;
using Ninjadog.Templates.CrudWebAPI.Setup;

namespace Ninjadog.CLI.Commands;

internal sealed class BuildCommand : Command<BuildCommandSettings>
{
    public override int Execute(CommandContext context, BuildCommandSettings settings, CancellationToken cancellationToken)
    {
        var report = NinjadogBuild.Run("ninjadog.json", new CrudTemplateManifest(), settings.Check, settings.Force);

        if (settings.Json)
        {
            System.Console.Out.WriteLine(report.ToJson());
        }
        else
        {
            Render(report, settings);
        }

        return report.ExitCode;
    }

    private static void Render(BuildReport report, BuildCommandSettings settings)
    {
        SpectreWriteHelpers.WriteDiagnostics(report.Diagnostics);

        if (report.OutputDirectory is null)
        {
            MarkupLine("[red]Build failed:[/] nothing was written.");
            return;
        }

        if (settings.Verbose)
        {
            WritePaths("dim", " ", report.Files.Select(file => file.Path));
        }

        WritePaths("green", "+", report.Created);
        WritePaths("yellow", "~", report.Updated);
        WritePaths("red", "-", report.Deleted);
        WritePaths("red", "!", report.Conflicts);

        if (report.Conflicts.Count > 0)
        {
            MarkupLine($"[red]Build stopped:[/] {report.Conflicts.Count} file(s) above were not written by Ninjadog, or were edited since. Nothing was written.");
            MarkupLine("Move your code to separate files (most generated types are partial), or use [bold]--force[/] to overwrite.");
            return;
        }

        if (report.IsIncomplete)
        {
            MarkupLine($"[red]Build stopped halfway[/] in {report.OutputDirectory.EscapeMarkup()}: only the files above were written. Fix the cause and run it again.");
            return;
        }

        var summary = $"{report.Created.Count} created, {report.Updated.Count} updated, {report.Deleted.Count} deleted, {report.Unchanged} unchanged";
        var title = !report.DryRun
            ? "[green]Build completed[/]"
            : !settings.Check
                ? "[yellow]Dry run, nothing written[/] (saveGeneratedFiles is false)"
                : report.Success ? "[green]Up to date[/]" : "[red]Out of date[/]";

        MarkupLine($"{title}: {summary} in {report.OutputDirectory.EscapeMarkup()}");
    }

    private static void WritePaths(string color, string sign, IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            MarkupLine($"  [{color}]{sign} {path.EscapeMarkup()}[/]");
        }
    }
}
