using System.Reflection;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Ninjadog.CLI;
using Shouldly;

namespace Ninjadog.Tests.Mcp;

public sealed class McpServerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("ninjadog-mcp-").FullName;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task Server_OverStdio_FollowsTheWholeWorkflow()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        await using var client = await McpClient.CreateAsync(
            new StdioClientTransport(new StdioClientTransportOptions
            {
                Command = "dotnet",
                Arguments = [Path.Combine(AppContext.BaseDirectory, "Ninjadog.dll"), "mcp"],
                WorkingDirectory = _root,
            }),
            cancellationToken: timeout.Token);

        client.ServerInfo!.Name.ShouldBe("ninjadog");
        client.ServerInfo.Version.ShouldBe(typeof(CliInvocation).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0]);
        client.ServerInstructions.ShouldNotBeNullOrEmpty();

        var tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
        tools.Select(tool => tool.Name).Order().ShouldBe(["ninjadog_build", "ninjadog_evolve", "ninjadog_preview", "ninjadog_schema", "ninjadog_validate"]);
        foreach (var tool in tools)
        {
            var annotations = tool.ProtocolTool.Annotations!;
            annotations.ReadOnlyHint.ShouldBe(tool.Name is not ("ninjadog_build" or "ninjadog_evolve"));
            annotations.OpenWorldHint.ShouldBe(false);
        }

        var build = tools.Single(tool => tool.Name == "ninjadog_build").ProtocolTool;
        build.Annotations!.DestructiveHint.ShouldBe(true);
        build.Annotations.IdempotentHint.ShouldBe(true);
        build.InputSchema.GetProperty("properties").GetProperty("config").GetProperty("type").GetString().ShouldBe("object");

        var schema = await Call("ninjadog_schema", []);
        Text(schema).ShouldContain("JSON schema:");
        var config = NinjadogToolsTests.ExampleConfig();

        var validation = await Call("ninjadog_validate", new() { ["config"] = config });
        Json(validation)["valid"]!.GetValue<bool>().ShouldBeTrue();

        // Some models send the object as a string.
        validation = await Call("ninjadog_validate", new() { ["config"] = config.ToJsonString() });
        Json(validation)["valid"]!.GetValue<bool>().ShouldBeTrue();

        var project = Path.Combine(_root, "library");
        var first = await Call("ninjadog_build", new() { ["projectDirectory"] = project, ["config"] = config });
        first.IsError.ShouldNotBe(true);
        var created = Json(first)["created"]!.AsArray();
        created.Count.ShouldBeGreaterThan(50);
        var run = (string)Json(first)["nextSteps"]![0]!;
        File.Exists(run.Split('"')[1]).ShouldBeTrue(run);

        var second = await Call("ninjadog_build", new() { ["projectDirectory"] = project });
        Json(second)["unchanged"]!.GetValue<int>().ShouldBe(created.Count);
        Json(second)["created"]!.AsArray().ShouldBeEmpty();
        Json(second)["updated"]!.AsArray().ShouldBeEmpty();

        config["entities"]!["Book"]!["properties"]!["Isbn"] = JsonNode.Parse("""{ "type": "string" }""");
        var changed = await Call("ninjadog_build", new() { ["projectDirectory"] = project, ["config"] = config });
        Text(changed).ShouldContain("ninjadog_evolve");
        var evolved = await Call("ninjadog_evolve", new() { ["projectDirectory"] = project });
        ((string)Json(evolved)["operations"]!.AsArray().ShouldHaveSingleItem()!["sql"]!).ShouldContain("Isbn");
        File.Exists((string)Json(evolved)["file"]!).ShouldBeTrue();

        var edited = created.Select(path => (string)path!).First(path => path.EndsWith("/Book.cs", StringComparison.Ordinal));
        await File.AppendAllTextAsync(Path.Combine(project, edited), "// mine\n", timeout.Token);
        var conflict = await Call("ninjadog_build", new() { ["projectDirectory"] = project });
        conflict.IsError.ShouldBe(true);
        ((string)Json(conflict)["conflicts"]!.AsArray().ShouldHaveSingleItem()!).ShouldBe(edited);
        Text(conflict).ShouldContain("partial");

        var missing = await Call("ninjadog_build", []);
        missing.IsError.ShouldBe(true);
        Text(missing).ShouldContain("projectDirectory");

        var refused = await Call("ninjadog_build", new() { ["projectDirectory"] = "library" });
        refused.IsError.ShouldBe(true);
        Text(refused).ShouldContain("absolute");

        async Task<CallToolResult> Call(string name, Dictionary<string, object?> arguments)
            => await client.CallToolAsync(name, arguments, cancellationToken: timeout.Token);
    }

    private static string Text(CallToolResult result)
    {
        return result.Content.ShouldHaveSingleItem().ShouldBeOfType<TextContentBlock>().Text;
    }

    private static JsonNode Json(CallToolResult result)
    {
        return JsonNode.Parse(Text(result))!;
    }
}
