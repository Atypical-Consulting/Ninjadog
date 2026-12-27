using System.Reflection;
using Ninjadog.CLI;
using Ninjadog.CLI.Commands;
using Ninjadog.CLI.Mcp;
using Ninjadog.CLI.Utilities;
using Ninjadog.Engine;

if (System.Console.IsOutputRedirected)
{
    // Nothing to wrap for: a file or a pipe has no width.
    AnsiConsole.Profile.Width = 4096;
}

if (CliInvocation.ShowsBanner(args, System.Console.IsOutputRedirected))
{
    SpectreWriteHelpers.WriteNinjadog();
}

var app = new CommandApp();

app.Configure(config =>
{
    config.PropagateExceptions();
    config.UseStrictParsing();
    config.SetApplicationName("ninjadog");
    config.SetApplicationVersion(typeof(CliInvocation).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]);

#if DEBUG
    config.ValidateExamples();
#endif

    config.AddCommand<InitCommand>("init")
        .WithDescription("Initializes a new Ninjadog project.")
        .WithExample(["init"])
        .WithExample(["init", "--use-case", "TodoApp"])
        .WithExample(["init", "-u", "RestaurantBooking"]);

    config.AddCommand<BuildCommand>("build")
        .WithDescription("Generates the project described by ninjadog.json.")
        .WithExample(["build"])
        .WithExample(["build", "--check"])
        .WithExample(["build", "--json"]);

    config.AddCommand<AddEntityCommand>("add-entity")
        .WithDescription("Adds a new entity to the ninjadog.json file.")
        .WithExample(["add-entity", "Product"]);

    config.AddCommand<ValidateCommand>("validate")
        .WithDescription("Validates a ninjadog.json configuration file.")
        .WithExample(["validate"])
        .WithExample(["validate", "--file", "path/to/ninjadog.json"])
        .WithExample(["validate", "--strict"]);

    config.AddCommand<EvolveCommand>("evolve")
        .WithDescription("Detects schema changes and generates SQL migrations.")
        .WithExample(["evolve"])
        .WithExample(["evolve", "--dry-run"])
        .WithExample(["evolve", "--name", "add-priority-field"]);

    config.AddCommand<UpdateCommand>("update")
        .WithDescription("Updates the ninjadog.schema.json file to the latest version.")
        .WithExample(["update"]);

    config.AddCommand<UiCommand>("ui")
        .WithDescription("Opens a web-based configuration builder.")
        .WithExample(["ui"]);

    config.AddCommand<DocsCommand>("docs")
        .WithDescription("Opens the Ninjadog documentation website.")
        .WithExample(["docs"]);

    config.AddCommand<McpCommand>("mcp")
        .WithDescription("Runs an MCP server on standard input and output, for AI agents.")
        .WithExample(["mcp"]);
});

try
{
    return await app.RunAsync(args);
}
catch (Exception ex)
{
    // On standard error, so that it never mixes with a JSON document.
    System.Console.Error.WriteLine($"Error: {ex.Message}");
    return BuildReport.Failed;
}
