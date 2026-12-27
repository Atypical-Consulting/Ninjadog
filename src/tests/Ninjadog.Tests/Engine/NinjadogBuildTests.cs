using System.Globalization;
using System.Text.Json;
using Ninjadog.CLI.Mcp;
using Ninjadog.Engine;
using Ninjadog.Settings;
using Ninjadog.Templates.CrudWebAPI.Setup;
using Ninjadog.Templates.CrudWebAPI.UseCases;
using Shouldly;

namespace Ninjadog.Tests.Engine;

public sealed class NinjadogBuildTests : IDisposable
{
    private const string Domain = "src/Shop.CrudWebAPI/Domain";

    private readonly string _directory = Directory.CreateTempSubdirectory("ninjadog-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Generate_IsTheSameUnderAnyCultureAndTimeZone()
    {
        const string script =
            """
            {
              "config": { "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop" },
              "entities": {
                "Item": {
                  "properties": { "Id": { "type": "int", "isKey": true }, "Price": { "type": "decimal" } },
                  "seedData": [ { "Id": 1, "Price": 1234.5 } ]
                }
              }
            }
            """;
        var settings = NinjadogSettings.FromJsonString(script);
        var expected = NinjadogGenerator.Generate(settings, new CrudTemplateManifest());

        var culture = CultureInfo.CurrentCulture;
        var timeZone = Environment.GetEnvironmentVariable("TZ");
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Environment.SetEnvironmentVariable("TZ", "Pacific/Kiritimati");
            TimeZoneInfo.ClearCachedData();

            NinjadogGenerator.Generate(settings, new CrudTemplateManifest()).ShouldBe(expected);
            CultureInfo.CurrentCulture.Name.ShouldBe("tr-TR");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            Environment.SetEnvironmentVariable("TZ", timeZone);
            TimeZoneInfo.ClearCachedData();
        }
    }

    [Fact]
    public void Generate_BothUseCases_ProducesNormalizedFiles()
    {
        foreach (var settings in new[] { UseCaseSettings.TodoApp(), UseCaseSettings.RestaurantBooking() })
        {
            var files = NinjadogGenerator.Generate(settings, new CrudTemplateManifest());

            files.Count.ShouldBeGreaterThan(90);
            files.Select(file => file.Path).ShouldBe(files.Select(file => file.Path).Order(StringComparer.Ordinal));
            files.ShouldAllBe(file => !file.Path.Contains('\\') && !file.Content.Contains('\r') && file.Content.EndsWith('\n'));
            files.ShouldContain(file => file.Path == $"{settings.Config.Name}.slnx");
        }
    }

    [Fact]
    public void Run_EnumNamedLikeAnEntity_WritesNothing()
    {
        WriteConfig(["Item"], enums: """{ "Item": ["A"] }""");

        var report = Build();

        report.ExitCode.ShouldBe(BuildReport.Failed);
        report.Diagnostics.ShouldHaveSingleItem().Code.ShouldBe("NINJ012");
        Directory.Exists(PathOf("src")).ShouldBeFalse();
    }

    [Fact]
    public void Run_Twice_ChangesNothing()
    {
        WriteConfig(["Item"]);

        var first = Build();
        var lockText = Read(ProjectWriter.LockFileName);
        var second = Build();

        first.Success.ShouldBeTrue();
        first.Created.ShouldContain($"{Domain}/Item.cs");
        first.Created.ShouldContain(ProjectWriter.LockFileName);
        second.Success.ShouldBeTrue();
        second.Digest.ShouldBe(first.Digest);
        second.Created.Concat(second.Updated).Concat(second.Deleted).ShouldBeEmpty();
        second.Unchanged.ShouldBe(first.Created.Count);
        Read(ProjectWriter.LockFileName).ShouldBe(lockText);
        Directory.EnumerateFiles(_directory, "*.tmp", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public void Run_KeepsUserFilesAndScaffoldOnceFiles()
    {
        WriteConfig(["Item"]);
        Build();
        Write($"{Domain}/Item.Custom.cs", "// mine");
        Write(".gitignore", "mine");
        File.Move(PathOf("Shop.slnx"), PathOf("Renamed.slnx"));

        WriteConfig(["Item", "Other"]);
        var report = Build();

        report.Success.ShouldBeTrue();
        Read($"{Domain}/Item.Custom.cs").ShouldBe("// mine");
        Read(".gitignore").ShouldBe("mine");
        File.Exists(PathOf("Shop.slnx")).ShouldBeFalse();
    }

    [Fact]
    public void Run_KeepsTheFilesOfEvolve()
    {
        WriteConfig(["Item"]);
        Build();
        Write(".ninjadog/state.json", "{}");
        Write(".ninjadog/migrations/001_add-order.sql", "-- up");

        var report = Build(force: true);

        report.Success.ShouldBeTrue();
        report.Deleted.ShouldBeEmpty();
        report.Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("state.json cannot be used");
        Read(".ninjadog/state.json").ShouldBe("{}");
        Read(".ninjadog/migrations/001_add-order.sql").ShouldBe("-- up");
    }

    [Fact]
    public void Run_TablesChangedSinceTheFirstBuild_WarnsUntilEvolve()
    {
        WriteConfig(["Item"]);
        Build(check: true);
        File.Exists(PathOf(".ninjadog/state.json")).ShouldBeFalse();
        Build().Diagnostics.ShouldBeEmpty();

        WriteConfig(["Item", "Other"]);
        for (var i = 0; i < 2; i++)
        {
            var warning = Build().Diagnostics.ShouldHaveSingleItem();
            warning.Code.ShouldBe("MIGRATION");
            warning.Message.ShouldContain("Others");
        }

        NinjadogTools.Evolve(_directory).IsError.ShouldNotBe(true);
        Read(".ninjadog/migrations/001_evolution.sql").ShouldContain("CreatedBy");
        Build().Diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void Run_CsvSeedData_ReadsCellsAsThePropertyTypes()
    {
        Write("zips.csv", "Id,Code,City,Active\n007,007,true,1\n8,1.50,,FALSE\n");
        const string json =
            """
            {
              "config": { "name": "Shop", "version": "1.0.0", "description": "d", "rootNamespace": "Shop" },
              "entities": {
                "Zip": {
                  "properties": {
                    "Id": { "type": "int", "isKey": true }, "Code": { "type": "string" }, "City": { "type": "string" }, "Active": { "type": "bool" }
                  },
                  "seedData": "zips.csv"
                }
              }
            }
            """;
        Write("ninjadog.json", json);

        Build().Success.ShouldBeTrue();

        var seeder = Read("src/Shop.CrudWebAPI/Database/DatabaseSeeder.cs");
        seeder.ShouldContain("new { Id = 7, Code = \"007\", City = \"true\", Active = true }");
        seeder.ShouldContain("new { Id = 8, Code = \"1.50\", Active = false }");
    }

    [Theory]
    [InlineData("", "Microsoft.Data.Sqlite FastEndpoints.Swagger BCrypt.Net-Next", "Npgsql Microsoft.Data.SqlClient Dapper.AOT PublishAot")]
    [InlineData(", \"database\": { \"provider\": \"postgresql\" }, \"auth\": {}", "Npgsql BCrypt.Net-Next", "Microsoft.Data.Sqlite Microsoft.Data.SqlClient")]
    [InlineData(", \"database\": { \"provider\": \"sqlserver\" }, \"features\": { \"aot\": true }", "Microsoft.Data.SqlClient Dapper.AOT PublishAot", "Npgsql FastEndpoints.Swagger")]
    public void Run_ReferencesOnlyThePackagesOfTheConfiguration(string config, string present, string absent)
    {
        WriteConfig(["Item"], config);
        Build();

        var project = Read("src/Shop.CrudWebAPI/Shop.CrudWebAPI.csproj");

        present.Split(' ').ShouldAllBe(name => project.Contains(name, StringComparison.Ordinal));
        absent.Split(' ').ShouldAllBe(name => !project.Contains(name, StringComparison.Ordinal));
    }

    [Fact]
    public void Run_FileEditedByHand_WritesNothingUnlessForced()
    {
        WriteConfig(["Item"]);
        Build();
        var generated = Read($"{Domain}/Item.cs");
        Write($"{Domain}/Item.cs", "// mine");
        WriteConfig(["Item", "Other"]);
        var lockText = Read(ProjectWriter.LockFileName);

        var report = Build();

        report.ExitCode.ShouldBe(BuildReport.Drift);
        report.Conflicts.ShouldBe([$"{Domain}/Item.cs"]);
        report.Created.ShouldBeEmpty();
        Read($"{Domain}/Item.cs").ShouldBe("// mine");
        Read(ProjectWriter.LockFileName).ShouldBe(lockText);
        File.Exists(PathOf($"{Domain}/Other.cs")).ShouldBeFalse();

        Build(force: true).Success.ShouldBeTrue();
        Read($"{Domain}/Item.cs").ShouldBe(generated);
        File.Exists(PathOf($"{Domain}/Other.cs")).ShouldBeTrue();
    }

    [Fact]
    public void Run_UnknownFileInTheWay_IsAConflict()
    {
        WriteConfig(["Item"]);
        Write($"{Domain}/Item.cs", "// mine");

        Build().Conflicts.ShouldBe([$"{Domain}/Item.cs"]);

        File.Exists(PathOf(ProjectWriter.LockFileName)).ShouldBeFalse();
    }

    [Fact]
    public void Run_EntityRemoved_DeletesOnlyItsFiles()
    {
        WriteConfig(["Item", "Other"]);
        Build();
        Write("src/Shop.CrudWebAPI/Endpoints/Other/Mine.cs", "// mine");

        WriteConfig(["Item"]);
        var report = Build();

        report.Success.ShouldBeTrue();
        report.Deleted.ShouldContain($"{Domain}/Other.cs");
        report.Deleted.ShouldAllBe(path => path.Contains("Other"));
        File.Exists(PathOf($"{Domain}/Other.cs")).ShouldBeFalse();
        Directory.GetFileSystemEntries(PathOf("src/Shop.CrudWebAPI/Endpoints/Other")).Length.ShouldBe(1);
        File.Exists(PathOf($"{Domain}/Item.cs")).ShouldBeTrue();

        File.Delete(PathOf("src/Shop.CrudWebAPI/Endpoints/Other/Mine.cs"));
        WriteConfig(["Item", "Other"]);
        Build();
        WriteConfig(["Item"]);
        Build();
        Directory.Exists(PathOf("src/Shop.CrudWebAPI/Endpoints/Other")).ShouldBeFalse();
    }

    [Fact]
    public void Run_RemovedEntityEditedByHand_IsAConflict()
    {
        WriteConfig(["Item", "Other"]);
        Build();
        Write($"{Domain}/Other.cs", "// mine");

        WriteConfig(["Item"]);

        Build().Conflicts.ShouldBe([$"{Domain}/Other.cs"]);
        Read($"{Domain}/Other.cs").ShouldBe("// mine");
    }

    [Fact]
    public void Run_EntityRenamedByCaseOnly_KeepsItsFiles()
    {
        WriteConfig(["Lineitem"]);
        Build();

        WriteConfig(["LineItem"]);
        Build().Success.ShouldBeTrue();

        Directory.GetFiles(PathOf(Domain)).Select(Path.GetFileName).ShouldBe(["LineItem.cs"]);
        Read($"{Domain}/LineItem.cs").ShouldContain("class LineItem");
        Build(check: true).ExitCode.ShouldBe(BuildReport.Ok);
    }

    [Fact]
    public void Run_CrlfCheckout_IsNotAnEdit()
    {
        WriteConfig(["Item"]);
        Build();
        foreach (var file in Directory.EnumerateFiles(PathOf("src"), "*", SearchOption.AllDirectories))
        {
            File.WriteAllText(file, File.ReadAllText(file).Replace("\n", "\r\n"));
        }

        Build(check: true).ExitCode.ShouldBe(BuildReport.Ok);
    }

    [Fact]
    public void Run_Check_ReportsDriftAndWritesNothing()
    {
        WriteConfig(["Item"]);
        var before = Build(check: true);
        before.ExitCode.ShouldBe(BuildReport.Drift);
        before.DryRun.ShouldBeTrue();
        before.Created.ShouldNotBeEmpty();
        Directory.GetFileSystemEntries(_directory).Length.ShouldBe(1);

        Build();
        Build(check: true).ExitCode.ShouldBe(BuildReport.Ok);

        Write($"{Domain}/Item.cs", "// mine");
        Build(check: true).ExitCode.ShouldBe(BuildReport.Drift);
    }

    [Fact]
    public void Run_SaveGeneratedFilesFalse_IsADryRun()
    {
        WriteConfig(["Item"], extraConfig: """, "saveGeneratedFiles": false""");

        var report = Build();

        report.ExitCode.ShouldBe(BuildReport.Ok);
        report.DryRun.ShouldBeTrue();
        Directory.GetFileSystemEntries(_directory).Length.ShouldBe(1);
    }

    [Fact]
    public void Run_NoConfig_ExitsWithItsOwnCode()
    {
        Build().ExitCode.ShouldBe(BuildReport.ConfigNotFound);
        Directory.GetFileSystemEntries(_directory).ShouldBeEmpty();
    }

    [Fact]
    public void Run_InvalidConfig_FailsWithDiagnostics()
    {
        Write("ninjadog.json", "{");

        var report = Build();

        report.ExitCode.ShouldBe(BuildReport.Failed);
        report.Diagnostics.ShouldNotBeEmpty();
    }

    [Fact]
    public void Run_UnreadableLock_FailsUnlessForced()
    {
        WriteConfig(["Item"]);
        Build();
        Write(ProjectWriter.LockFileName, "<<<<<<< HEAD");

        Build().ExitCode.ShouldBe(BuildReport.Failed);
        Build(force: true).Success.ShouldBeTrue();
        Build(check: true).ExitCode.ShouldBe(BuildReport.Ok);
    }

    [Theory]
    [InlineData("../outside.cs")]
    [InlineData("/etc/outside.cs")]
    [InlineData("a//b.cs")]
    [InlineData("a/./b.cs")]
    [InlineData("a\\..\\b.cs")]
    [InlineData("C:b.cs")]
    [InlineData("")]
    public void Apply_PathOutsideTheDirectory_Throws(string path)
    {
        Should.Throw<InvalidOperationException>(
            () => ProjectWriter.Apply([new GeneratedFile(path, "x\n")], _directory, force: true));
    }

    [Fact]
    public void Apply_LockEntryOutsideTheDirectory_Throws()
    {
        var output = Directory.CreateDirectory(PathOf("output")).FullName;
        Write("victim.txt", "x\n");
        Write($"output/{ProjectWriter.LockFileName}", """{ "digest": "", "files": { "../victim.txt": "" } }""");

        Should.Throw<InvalidOperationException>(() => ProjectWriter.Apply([], output, force: true));
        File.Exists(PathOf("victim.txt")).ShouldBeTrue();
    }

    [Fact]
    public void Apply_SymbolicLink_Throws()
    {
        var target = Directory.CreateDirectory(PathOf("target")).FullName;
        var output = Directory.CreateDirectory(PathOf("output")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(output, "src"), target);

        Should.Throw<InvalidOperationException>(
            () => ProjectWriter.Apply([new GeneratedFile("src/a.cs", "x\n")], output, force: true));
        Directory.GetFileSystemEntries(target).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("a.cs", "new")]
    [InlineData("a.cs", "newer")]
    [InlineData("a.cs", "old")]
    [InlineData("A.cs", "new")]
    public void Apply_InterruptedBuild_CanBeRunAgain(string path, string content)
    {
        ProjectWriter.Apply([new("src/a.cs", "old"), new("src/gone.cs", "x")], _directory).Error.ShouldBeNull();

        // No file system accepts this name, so the writing stops there.
        var interrupted = ProjectWriter.Apply(
            [new($"src/{path}", "new"), new($"src/{new string('z', 300)}", "x"), new("src/~.cs", "x")], _directory);

        interrupted.Error.ShouldNotBeNull();
        interrupted.Created.Concat(interrupted.Updated).ShouldContain($"src/{path}");
        interrupted.Deleted.ShouldContain("src/gone.cs");
        interrupted.Created.ShouldNotContain("src/~.cs");

        GeneratedFile[] files = [new($"src/{path}", content)];
        ProjectWriter.Apply(files, _directory, dryRun: true).HasDrift.ShouldBeTrue();
        var result = ProjectWriter.Apply(files, _directory);

        result.Conflicts.ShouldBeEmpty();
        Read($"src/{path}").ShouldBe(content);
        ProjectWriter.Apply(files, _directory, dryRun: true).HasDrift.ShouldBeFalse();
        Read(ProjectWriter.LockFileName).ShouldNotContain("pending");
    }

    [Fact]
    public void Run_WriteFailsHalfway_SaysWhatWasWritten()
    {
        WriteConfig(["Item"]);
        Build();
        WriteConfig(["Item", new string('Z', 250)]);

        var report = Build();

        report.ExitCode.ShouldBe(BuildReport.Failed);
        report.IsIncomplete.ShouldBeTrue();
        report.Digest.ShouldBeNull();
        report.Diagnostics.ShouldHaveSingleItem().Code.ShouldBe("INCOMPLETE");
        report.Updated.ShouldContain(ProjectWriter.LockFileName);

        WriteConfig(["Item"]);
        Build().Success.ShouldBeTrue();
    }

    [Theory]
    [InlineData($"{Domain}/Item.cs/mine.txt", $"{Domain}/Item.cs")]
    [InlineData(Domain, $"{Domain}/Item.cs")]
    public void Run_SomethingElseInTheWay_IsAConflictEvenWhenForced(string userFile, string conflict)
    {
        WriteConfig(["Item"]);
        Write(userFile, "mine");

        Build(force: true).Conflicts.ShouldBe([conflict]);
        File.Exists(PathOf(ProjectWriter.LockFileName)).ShouldBeFalse();
    }

    [Fact]
    public void Run_ProjectRenamed_ReplacesTheSolutionAndNamesTheFilesOfTheUser()
    {
        WriteConfig(["Item"]);
        Build();
        WriteConfig(["Item"], name: "Store");

        Build().Diagnostics.ShouldBeEmpty();

        File.Exists(PathOf("Shop.slnx")).ShouldBeFalse();
        Read("Store.slnx").ShouldContain("src/Store.CrudWebAPI/Store.CrudWebAPI.csproj");
        Directory.GetDirectories(PathOf("src")).Select(Path.GetFileName).Order().ShouldBe(["Store.CrudWebAPI", "Store.IntegrationTests"]);

        Write("src/Store.CrudWebAPI/Domain/Item.Custom.cs", "// mine");
        Write("src/Store.CrudWebAPI/obj/x.json", "{}");
        File.AppendAllText(PathOf("Store.slnx"), "<!-- mine -->");
        WriteConfig(["Item"], name: "Boutique");
        var report = Build();

        report.Success.ShouldBeTrue();
        report.Diagnostics.Select(d => d.Code).ShouldBe(["SOLUTION", "LEFTOVER"]);
        report.Diagnostics[0].Message.ShouldContain("dotnet sln \"Store.slnx\" remove \"src/Store.CrudWebAPI/Store.CrudWebAPI.csproj\"");
        report.Diagnostics[0].Message.ShouldContain("dotnet sln \"Store.slnx\" add --include-references false \"src/Boutique.CrudWebAPI/Boutique.CrudWebAPI.csproj\"");
        report.Diagnostics[1].Message.ShouldContain(": src/Store.CrudWebAPI/Domain/Item.Custom.cs. Move");
        Read("Store.slnx").ShouldEndWith("<!-- mine -->");
        File.Exists(PathOf("Boutique.slnx")).ShouldBeFalse();
    }

    [Fact]
    public void Run_SolutionWithoutTheTests_IsAWarning()
    {
        WriteConfig(["Item"]);
        Write("Old.sln", """Project("{0}") = "Shop", "src\Shop.CrudWebAPI\Shop.CrudWebAPI.csproj", "{1}" """);

        var report = Build();

        report.Success.ShouldBeTrue();
        report.Diagnostics.ShouldHaveSingleItem().Message
            .ShouldEndWith("run: dotnet sln \"Old.sln\" add --include-references false \"src/Shop.IntegrationTests/Shop.IntegrationTests.csproj\"");
    }

    [Fact]
    public void Run_ForcedWithALockThatNamesOtherFiles_KeepsThem()
    {
        WriteConfig(["Item", "Other"]);
        Build();
        Write("notes.txt", "mine");
        File.AppendAllText(PathOf($"{Domain}/Other.cs"), "// edited");
        Write(ProjectWriter.LockFileName, Read(ProjectWriter.LockFileName).Replace("\"files\": {", "\"files\": { \"notes.txt\": \"0\", \"ninjadog.json\": \"0\","));
        WriteConfig(["Item"]);

        Build().Conflicts.ShouldBe(["notes.txt", $"{Domain}/Other.cs"]);
        var report = Build(force: true);

        report.Success.ShouldBeTrue();
        report.Deleted.ShouldContain($"{Domain}/Other.cs");
        report.Diagnostics.Select(d => d.Code).ShouldBe(["LEFTOVER", "MIGRATION"]);
        report.Diagnostics[0].Message.ShouldContain("notes.txt");
        Read("notes.txt").ShouldBe("mine");
        File.Exists(PathOf("ninjadog.json")).ShouldBeTrue();
    }

    [Fact]
    public void ToJson_HasAStableShape()
    {
        WriteConfig(["Item"]);

        using var json = JsonDocument.Parse(Build().ToJson());

        json.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ShouldBe(
        [
            "conflicts", "created", "deleted", "diagnostics", "digest", "dryRun",
            "outputDirectory", "success", "unchanged", "updated",
        ]);

        using var failure = JsonDocument.Parse(NinjadogBuild.Validate(PathOf("missing.json")).ToJson());
        failure.RootElement.GetProperty("diagnostics")[0].GetProperty("severity").GetString().ShouldBe("error");
    }

    private BuildReport Build(bool check = false, bool force = false)
    {
        return NinjadogBuild.Run(PathOf("ninjadog.json"), new CrudTemplateManifest(), check, force);
    }

    private void WriteConfig(string[] entities, string extraConfig = "", string enums = "{}", string name = "Shop")
    {
        var definitions = entities.Select(entity =>
            $$"""
              "{{entity}}": { "properties": { "Id": { "type": "Guid", "isKey": true }, "Name": { "type": "string" } } }
              """);

        var json =
            $$"""
              {
                "config": { "name": "{{name}}", "version": "1.0.0", "description": "A shop", "rootNamespace": "Shop"{{extraConfig}} },
                "entities": { {{string.Join(", ", definitions)}} },
                "enums": {{enums}}
              }
              """;

        Write("ninjadog.json", json);
    }

    private string PathOf(string path)
    {
        return Path.Combine(_directory, path);
    }

    private string Read(string path)
    {
        return File.ReadAllText(PathOf(path));
    }

    private void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        File.WriteAllText(PathOf(path), content);
    }
}
