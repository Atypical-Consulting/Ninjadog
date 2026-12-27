using Ninjadog.Settings.Validation;

namespace Ninjadog.CLI.Utilities;

internal static class SpectreWriteHelpers
{
    public static void WriteNinjadog()
    {
        Write(
            new FigletText("Ninjadog")
                .LeftJustified()
                .Color(Color.Red));

        MarkupLine("[bold]by Atypical Consulting SRL[/]");
        WriteLine();
    }

    public static void WriteDiagnostics(IEnumerable<ValidationDiagnostic> diagnostics)
    {
        foreach (var diagnostic in diagnostics.OrderBy(diagnostic => diagnostic.Severity))
        {
            var (color, icon) = diagnostic.Severity switch
            {
                ValidationSeverity.Error => ("red", "x"),
                ValidationSeverity.Warning => ("yellow", "!"),
                _ => ("blue", "i"),
            };

            MarkupLine($"  [{color}][[{icon}]] {diagnostic.Code}[/]: {diagnostic.Message.EscapeMarkup()} [dim]at {diagnostic.Path.EscapeMarkup()}[/]");
        }
    }
}
