using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Ninjadog.CLI.Mcp;

internal sealed class McpCommand : AsyncCommand
{
    private const string Instructions =
        """
        Ninjadog generates a complete .NET CRUD Web API (endpoints, validation, repositories, database, tests) from one ninjadog.json. Write the config, never the boilerplate.
        New API: ninjadog_schema, write the config, ninjadog_validate until valid, ninjadog_build.
        Existing API: read ninjadog.json, change it, ninjadog_build with the whole new config. Never edit a generated file: put custom code in new files next to it (most generated types are partial).
        """;

    public override async Task<int> ExecuteAsync(CommandContext context, CancellationToken cancellationToken)
    {
        // Standard output carries the protocol only. The transport opens the raw stream; anything else goes to stderr.
        System.Console.SetOut(System.Console.Error);

        using var loggerFactory = LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Warning)
            .AddConsole(console => console.LogToStandardErrorThreshold = LogLevel.Trace));

        var version = typeof(McpCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

        // The config is a JsonNode because some models send the object as a string, but ask for an object.
        var toolOptions = new McpServerToolCreateOptions
        {
            SchemaCreateOptions = new AIJsonSchemaCreateOptions
            {
                TransformSchemaNode = (schema, node) =>
                {
                    if (schema.TypeInfo.Type == typeof(JsonNode) && node is JsonObject config)
                    {
                        config["type"] = "object";
                    }

                    return node;
                },
            },
        };

        var options = new McpServerOptions
        {
            ServerInfo = new Implementation { Name = "ninjadog", Version = version },
            ServerInstructions = Instructions,
            ToolCollection =
            [
                McpServerTool.Create(NinjadogTools.Schema, toolOptions),
                McpServerTool.Create(NinjadogTools.Validate, toolOptions),
                McpServerTool.Create(NinjadogTools.Preview, toolOptions),
                McpServerTool.Create(NinjadogTools.Build, toolOptions),
                McpServerTool.Create(NinjadogTools.Evolve, toolOptions),
            ],
        };
        options.Filters.Request.CallToolFilters.Add(ReportExceptions);

        await using var transport = new StdioServerTransport(options, loggerFactory);
        await using var server = McpServer.Create(transport, options, loggerFactory);
        await server.RunAsync(cancellationToken);
        return 0;
    }

    /// <summary>
    /// Gives the model the message of an exception, such as a refused path or a missing argument. The SDK hides it.
    /// </summary>
    private static McpRequestHandler<CallToolRequestParams, CallToolResult> ReportExceptions(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next)
    {
        return async (request, cancellationToken) =>
        {
            try
            {
                return await next(request, cancellationToken);
            }
            catch (Exception ex) when (ex is not (OperationCanceledException or McpProtocolException))
            {
                return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = ex.Message }] };
            }
        };
    }
}
