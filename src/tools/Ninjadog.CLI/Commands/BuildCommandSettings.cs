using System.ComponentModel;

namespace Ninjadog.CLI.Commands;

internal sealed class BuildCommandSettings : CommandSettings
{
    [CommandOption("--check")]
    [Description("Write nothing, and exit with code 3 when the files on disk are not what a build would produce.")]
    public bool Check { get; init; }

    [CommandOption("--force")]
    [Description("Overwrite generated files that were edited by hand, and delete those that are no longer needed.")]
    public bool Force { get; init; }

    [CommandOption("--json")]
    [Description("Print the result as one JSON document.")]
    public bool Json { get; init; }

    [CommandOption("-v|--verbose")]
    [Description("List every generated file, not only the ones that changed.")]
    public bool Verbose { get; init; }
}
