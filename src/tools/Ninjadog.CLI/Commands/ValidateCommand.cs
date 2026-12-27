using Ninjadog.CLI.Utilities;
using Ninjadog.Engine;

namespace Ninjadog.CLI.Commands;

internal sealed class ValidateCommand : Command<ValidateCommandSettings>
{
    public override int Execute(CommandContext context, ValidateCommandSettings settings, CancellationToken cancellationToken)
    {
        var report = NinjadogBuild.Validate(settings.File, settings.Strict);

        if (settings.Json)
        {
            System.Console.Out.WriteLine(report.ToJson());
            return report.ExitCode;
        }

        SpectreWriteHelpers.WriteDiagnostics(report.Diagnostics);
        MarkupLine(report.Success
            ? "[green]Configuration is valid.[/]"
            : $"[red]Validation failed[/]{(settings.Strict ? " (warnings count as errors)" : string.Empty)}.");

        return report.ExitCode;
    }
}
