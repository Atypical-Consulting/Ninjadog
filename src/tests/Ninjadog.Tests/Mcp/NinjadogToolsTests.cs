using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using Ninjadog.CLI.Mcp;
using Shouldly;

namespace Ninjadog.Tests.Mcp;

public sealed class NinjadogToolsTests : IDisposable
{
    private const string Secret = "TOPSECRET";
    private const string Entity = "src/Shop.CrudWebAPI/Domain/Item.cs";

    private readonly string _root = Directory.CreateTempSubdirectory("ninjadog-mcp-").FullName;
    private readonly string _project;

    public NinjadogToolsTests()
    {
        _project = Path.Combine(_root, "shop");
        File.WriteAllText(Path.Combine(_root, "secret.csv"), $"Id,Name\n1,{Secret}\n");
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Schema_ExampleIsValidWithoutAnyDiagnostic()
    {
        var result = NinjadogTools.Validate(ExampleConfig());

        Json(result)["valid"]!.GetValue<bool>().ShouldBeTrue();
        Json(result)["diagnostics"]!.AsArray().ShouldBeEmpty();
        NinjadogTools.Schema().Length.ShouldBeLessThan(15_000);
    }

    [Fact]
    public void Validate_InvalidConfig_ReportsCodePathAndSeverity()
    {
        var config = Config();
        config["entities"]!["Item"]!["properties"]!["Id"]!["isKey"] = false;

        var result = NinjadogTools.Validate(config);

        result.IsError.ShouldBe(false);
        Json(result)["valid"]!.GetValue<bool>().ShouldBeFalse();
        var diagnostic = Json(result)["diagnostics"]!.AsArray().ShouldHaveSingleItem()!;
        ((string)diagnostic["code"]!).ShouldBe("NINJ001");
        ((string)diagnostic["severity"]!).ShouldBe("error");
        ((string)diagnostic["path"]!).ShouldBe("$.entities.Item.properties");
    }

    [Theory]
    [InlineData("not json", "PARSE")]
    [InlineData("[]", "SCHEMA")]
    [InlineData("null", "SCHEMA")]
    [InlineData("""{ "config": { "outputPath": "x", "outputPath": "../y" } }""", "PARSE")]
    [InlineData("""{ "config": 1, "entities": [ { "seedData": "../a.csv" } ] }""", "SCHEMA")]
    public void Validate_NotAConfig_IsADiagnostic(string text, string code)
    {
        Codes(NinjadogTools.Validate(JsonValue.Create(text))).ShouldContain(code);
    }

    [Theory]
    [InlineData("/etc")]
    [InlineData("..")]
    [InlineData("src/../../x")]
    [InlineData("""..\\x""")]
    [InlineData("C:/x")]
    public void OutputPathOutsideTheProject_IsRefusedEverywhere(string outputPath)
    {
        var config = Config();
        config["config"]!["outputPath"] = outputPath;

        Codes(NinjadogTools.Validate(config)).ShouldBe(["PATH"]);
        NinjadogTools.Preview(config).IsError.ShouldBe(true);
        var build = NinjadogTools.Build(_project, config);
        build.IsError.ShouldBe(true);
        Codes(build).ShouldBe(["PATH"]);
        Directory.Exists(_project).ShouldBeFalse();
    }

    [Fact]
    public void SeedFileOutsideTheProject_IsNeverRead()
    {
        foreach (var path in new[] { Path.Combine(_root, "secret.csv"), "../secret.csv" })
        {
            var config = Config(seedData: path);

            foreach (var result in new[] { NinjadogTools.Validate(config), NinjadogTools.Preview(config), NinjadogTools.Build(_project, config) })
            {
                Codes(result).ShouldBe(["PATH"]);
                Text(result).ShouldNotContain(Secret);
            }
        }

        Directory.Exists(_project).ShouldBeFalse();
    }

    [Fact]
    public void SeedFileOnDisk_IsReadByBuildOnly()
    {
        Directory.CreateDirectory(_project);
        File.WriteAllText(Path.Combine(_project, "items.csv"), "Id,Name\n1,Hammer\n");
        var config = Config(seedData: "items.csv");

        var validate = NinjadogTools.Validate(config);
        Json(validate)["valid"]!.GetValue<bool>().ShouldBeTrue();
        Codes(validate).ShouldBe(["PATH"]);

        // Rows that refer to the ones of the file are not an error either.
        var related = Config(seedData: "items.csv");
        related["entities"]!["Item"]!["relationships"] = JsonNode.Parse("""{ "Parts": { "relatedEntity": "Part", "relationshipType": "OneToMany" } }""");
        related["entities"]!["Part"] = JsonNode.Parse("""{ "properties": { "Id": { "type": "int", "isKey": true }, "ItemId": { "type": "int" } }, "seedData": [{ "Id": 1, "ItemId": 1 }] }""");
        Codes(NinjadogTools.Validate(related)).ShouldBe(["PATH"]);

        // A file that exists in the current directory of the server is not read either.
        var local = Path.Combine(Directory.GetCurrentDirectory(), "ninjadog-mcp-test.csv");
        File.WriteAllText(local, $"Id,Name\n1,{Secret}\n");
        try
        {
            const string seeder = "src/Shop.CrudWebAPI/Database/DatabaseSeeder.cs";
            Json(NinjadogTools.Preview(Config(seedData: "ninjadog-mcp-test.csv")))["files"]!.AsObject().ContainsKey(seeder).ShouldBeFalse();
        }
        finally
        {
            File.Delete(local);
        }

        NinjadogTools.Build(_project, config).IsError.ShouldBe(false);
        Directory.EnumerateFiles(_project, "*.cs", SearchOption.AllDirectories)
            .ShouldContain(file => File.ReadAllText(file).Contains("Hammer"));
    }

    [Fact]
    public void Links_AreNotFollowed()
    {
        Directory.CreateDirectory(_project);
        File.CreateSymbolicLink(Path.Combine(_project, "seed.csv"), Path.Combine(_root, "secret.csv"));
        Directory.CreateSymbolicLink(Path.Combine(_project, "out"), _root);

        Codes(NinjadogTools.Build(_project, Config(seedData: "seed.csv"))).ShouldBe(["PATH"]);

        var config = Config();
        config["config"]!["outputPath"] = "out/x";
        Codes(NinjadogTools.Build(_project, config)).ShouldBe(["PATH"]);

        File.CreateSymbolicLink(Path.Combine(_project, "ninjadog.json"), Path.Combine(_root, "elsewhere.json"));
        Refusal(() => NinjadogTools.Build(_project, Config())).ShouldContain("symbolic link");
        File.Exists(Path.Combine(_root, "elsewhere.json")).ShouldBeFalse();
    }

    [Fact]
    public void Build_NotAProjectDirectory_IsRefused()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var link = Path.Combine(_root, "home");
        Directory.CreateSymbolicLink(link, home);

        // check, so that a missing refusal cannot write to these directories.
        foreach (var directory in new[] { string.Empty, "shop", "./shop", Path.GetPathRoot(home)!, home, home + "/", Path.GetDirectoryName(home)!, Path.Combine(home, "x", ".."), link })
        {
            Refusal(() => NinjadogTools.Build(directory, check: true))
                .ShouldMatch("must be an absolute path|is not a project directory", directory);
        }

        Refusal(() => NinjadogTools.Build(Path.Combine(_root, "secret.csv"), Config())).ShouldContain("is a file");
        Refusal(() => NinjadogTools.Build(Path.Combine(_root, "a", "b"), Config())).ShouldContain("does not exist");
    }

    [Fact]
    public void Preview_ListsFilesThenReturnsTheContentAskedFor()
    {
        var list = Json(NinjadogTools.Preview(Config()));
        list["contents"].ShouldBeNull();
        var size = list["files"]![Entity]!.GetValue<int>();

        var preview = Json(NinjadogTools.Preview(Config(), [Entity]));
        preview["files"].ShouldBeNull();
        var content = (string)preview["contents"]!.AsObject().ShouldHaveSingleItem().Value!;
        content.ShouldContain("class Item");
        content.Length.ShouldBe(size);

        Refusal(() => NinjadogTools.Preview(Config(), ["../secret.csv"])).ShouldContain("Not generated");

        var build = Json(NinjadogTools.Build(_project, Config()));
        ((string)build["digest"]!).ShouldBe((string)list["digest"]!);
        build["created"]!.AsArray().Count.ShouldBe(list["fileCount"]!.GetValue<int>() + 1);
    }

    [Fact]
    public void Build_NewConfig_ReplacesTheFileOnlyWhenTheBuildSucceeds()
    {
        NinjadogTools.Build(_project, Config()).IsError.ShouldBe(false);
        var before = ReadConfig();

        var invalid = Config();
        invalid["config"]!["name"] = "not a name";
        NinjadogTools.Build(_project, invalid).IsError.ShouldBe(true);
        ReadConfig().ShouldBe(before);

        var extended = Config();
        extended["entities"]!["Shelf"] = extended["entities"]!["Item"]!.DeepClone();
        var entityFile = Path.Combine(_project, Entity);
        var generated = File.ReadAllText(entityFile);
        File.WriteAllText(entityFile, "// mine");
        var conflict = NinjadogTools.Build(_project, extended);
        conflict.IsError.ShouldBe(true);
        ((string)Json(conflict)["conflicts"]!.AsArray().ShouldHaveSingleItem()!).ShouldBe(Entity);
        Json(conflict)["nextSteps"]!.ToJsonString().ShouldContain("partial");
        ReadConfig().ShouldBe(before);
        File.ReadAllText(entityFile).ShouldBe("// mine");

        NinjadogTools.Build(_project, extended, force: true).IsError.ShouldBe(false);
        ReadConfig().ShouldContain("Shelf");
        File.ReadAllText(entityFile).ShouldBe(generated);
    }

    [Fact]
    public void Build_StoppedHalfway_KeepsTheNewConfig()
    {
        NinjadogTools.Build(_project, Config()).IsError.ShouldBe(false);
        var config = Config();
        config["entities"]![new string('Z', 250)] = config["entities"]!["Item"]!.DeepClone();

        var result = NinjadogTools.Build(_project, config);

        result.IsError.ShouldBe(true);
        Codes(result).ShouldBe(["INCOMPLETE"]);
        Json(result)["nextSteps"]!.ToJsonString().ShouldContain("stopped halfway");
        ReadConfig().ShouldContain("ZZZ");
    }

    [Fact]
    public void Build_SameConfig_KeepsTheFormattingOfTheFile()
    {
        Directory.CreateDirectory(_project);
        var text = Config().ToJsonString();
        File.WriteAllText(Path.Combine(_project, "ninjadog.json"), text);

        NinjadogTools.Build(_project, Config()).IsError.ShouldBe(false);

        ReadConfig().ShouldBe(text);
    }

    [Fact]
    public void Build_Check_WritesNothingAndIsNotAnError()
    {
        Refusal(() => NinjadogTools.Build(_project, check: true)).ShouldContain("There is no ninjadog.json");
        Refusal(() => NinjadogTools.Build(_project, Config(), check: true)).ShouldContain("Omit config");
        Directory.Exists(_project).ShouldBeFalse();

        Directory.CreateDirectory(_project);
        File.WriteAllText(Path.Combine(_project, "ninjadog.json"), Config().ToJsonString());
        var drift = NinjadogTools.Build(_project, check: true);

        drift.IsError.ShouldBe(false);
        Json(drift)["success"]!.GetValue<bool>().ShouldBeFalse();
        Json(drift)["created"]!.AsArray().ShouldNotBeEmpty();
        Directory.EnumerateFileSystemEntries(_project).ShouldHaveSingleItem();
    }

    internal static JsonNode ExampleConfig()
    {
        var text = NinjadogTools.Schema();
        var start = text.IndexOf("Example:\n", StringComparison.Ordinal) + "Example:\n".Length;
        return JsonNode.Parse(text[start..text.IndexOf("\n\nJSON schema:", StringComparison.Ordinal)])!;
    }

    private static JsonNode Config(string? seedData = null)
    {
        var config = JsonNode.Parse(
            """
            {
              "config": { "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop" },
              "entities": { "Item": { "properties": { "Id": { "type": "int", "isKey": true }, "Name": { "type": "string" } } } }
            }
            """)!;
        if (seedData is not null)
        {
            config["entities"]!["Item"]!["seedData"] = seedData;
        }

        return config;
    }

    private static string Refusal(Func<CallToolResult> call)
    {
        return Should.Throw<InvalidOperationException>(call).Message;
    }

    private static string Text(CallToolResult result)
    {
        return result.Content.ShouldHaveSingleItem().ShouldBeOfType<TextContentBlock>().Text;
    }

    private static JsonObject Json(CallToolResult result)
    {
        JsonElement.DeepEquals(result.StructuredContent!.Value, JsonElement.Parse(Text(result))).ShouldBeTrue();
        return JsonNode.Parse(Text(result))!.AsObject();
    }

    private static IEnumerable<string> Codes(CallToolResult result)
    {
        return Json(result)["diagnostics"]!.AsArray().Select(diagnostic => (string)diagnostic!["code"]!);
    }

    private string ReadConfig()
    {
        return File.ReadAllText(Path.Combine(_project, "ninjadog.json"));
    }
}
