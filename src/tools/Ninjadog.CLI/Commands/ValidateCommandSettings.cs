using System.ComponentModel;

namespace Ninjadog.CLI.Commands;

internal sealed class ValidateCommandSettings : CommandSettings
{
    [CommandOption("-f|--file")]
    [Description("Path to the ninjadog.json file to validate.")]
    [DefaultValue("ninjadog.json")]
    public string File { get; init; } = "ninjadog.json";

    [CommandOption("--strict")]
    [Description("Treat warnings as errors.")]
    public bool Strict { get; init; }

    [CommandOption("--json")]
    [Description("Print the result as one JSON document.")]
    public bool Json { get; init; }
}
