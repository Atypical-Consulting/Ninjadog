#!/usr/bin/env dotnet
#:package Isotope.DotNet
// Ninjadog's build: `dotnet run build.cs` lists the targets, `dotnet run build.cs -- test pack` runs two.
// CI and the release run this file, so what they do can be run here.
using Isotope;

return await new NinjadogBuild(args).Run();

internal sealed partial class NinjadogBuild(string[] args) : IsotopeBuild(args)
{
    private const string Solution = "Ninjadog.sln";
    private const string Cli = "src/tools/Ninjadog.CLI";
    private const string WebUiFolder = Cli + "/WebUI";
    private const string UnitTests = "src/tests/Ninjadog.Tests";
    private const string E2eTests = "src/tests/Ninjadog.Tests.E2E";
    private const string Packages = "artifacts/pkg";

    private string Configuration => Option("Release"); // --configuration

    [Target]
    private static Cmd Restore() => DotNet.Restore(Solution);

    // The CLI embeds the committed WebUI/dist, so a JavaScript bump ships only once dist is rebuilt.
    // --porcelain also lists untracked files: vite names its assets by hash, and `git diff` misses a new one.
    [Target]
    private static async Task<Step> WebUi(CancellationToken ct)
    {
        var build = await Sh.Run([new("npm", "--prefix", WebUiFolder, "ci"), new("npm", "--prefix", WebUiFolder, "run", "build")], ct);
        if (build is not Ok)
        {
            return build;
        }

        var (status, changes) = await Sh.Capture("git", ["status", "--porcelain", "--", WebUiFolder + "/dist"], ct);
        return status is not Ok ? status
            : changes.Count == 0 ? new Ok()
            : new CheckFailed($"{WebUiFolder}/dist did not match its sources; it is rebuilt now, commit it: {string.Join(", ", changes)}");
    }

    // After web-ui when both run: it embeds the dist that web-ui writes.
    [Target, After(nameof(Restore)), RunsAfter(nameof(WebUi))]
    private Cmd Compile() => DotNet.Build(Solution, Configuration, noRestore: true);

    [Target, After(nameof(Compile))]
    private Cmd Test() => DotNet.Test(UnitTests, Configuration, noBuild: true);

    [Target, After(nameof(Compile))]
    private Cmd[] TestE2e() =>
    [
        new("pwsh", $"{E2eTests}/bin/{Configuration}/net11.0/playwright.ps1", "install", "chromium"),
        DotNet.Test(E2eTests, Configuration, noBuild: true),
    ];

    // What a user gets: each sample is generated twice, compared, compiled, then its own tests call the API over HTTP.
    // Outside the repository, whose Directory.Build.props would apply to the generated projects.
    [Target, After(nameof(Compile))]
    private async Task<Step> TestGenerated(CancellationToken ct)
    {
        string[] samples =
        [
            "src/tests/Samples/everything.json",
            "src/templates/Ninjadog.Templates.CrudWebApi/UseCases/TodoApp/ninjadog.json",
            "src/templates/Ninjadog.Templates.CrudWebApi/UseCases/RestaurantBooking/ninjadog.json",
        ];
        var work = Directory.CreateTempSubdirectory("ninjadog-");
        try
        {
            var steps = await Task.WhenAll(samples.Select((sample, index) => TestSample(sample, Path.Combine(work.FullName, $"{index}"), ct)));
            return steps.FirstOrDefault(step => step is not Ok, new Ok());
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private async Task<Step> TestSample(string sample, string folder, CancellationToken ct)
    {
        var cli = Path.GetFullPath($"{Cli}/bin/{Configuration}/net11.0/Ninjadog.dll");
        List<string> locks = [];
        foreach (var copy in new[] { "first", "second" })
        {
            var output = Directory.CreateDirectory(Path.Combine(folder, copy)).FullName;
            File.Copy(sample, Path.Combine(output, "ninjadog.json"));
            foreach (var seed in Directory.GetFiles(Path.GetDirectoryName(sample)!, "*.csv"))
            {
                File.Copy(seed, Path.Combine(output, Path.GetFileName(seed)));
            }

            foreach (var args in new string[][] { ["build"], ["build", "--check"] })
            {
                var step = await Sh.Run("dotnet", [cli, .. args], ct, workingDirectory: output);
                if (step is not Ok)
                {
                    return step;
                }
            }

            if (sample.EndsWith("everything.json", StringComparison.Ordinal))
            {
                File.Copy("src/tests/Samples/EverythingTests.cs", Path.Combine(output, "src/Everything.IntegrationTests/EverythingTests.cs"));
                var rebuild = await Sh.Run("dotnet", [cli, "build", "--check"], ct, workingDirectory: output);
                if (rebuild is not Ok)
                {
                    return rebuild;
                }
            }

            // The lock file holds the hash of every generated file.
            locks.Add(await File.ReadAllTextAsync(Path.Combine(output, "ninjadog.lock.json"), ct));
        }

        return locks[0] != locks[1]
            ? new CheckFailed($"{sample} gave different files the second time")
            : await Sh.Run("dotnet", ["test", "-c", Configuration], ct, workingDirectory: Path.Combine(folder, "first"));
    }

    // Emptied first: the release pushes every package in it.
    [Target, After(nameof(Compile))]
    private Cmd Pack()
    {
        if (Directory.Exists(Packages))
        {
            Directory.Delete(Packages, recursive: true);
        }

        return DotNet.Pack(Cli, Configuration, noBuild: true, output: Packages);
    }

    // A version of its own each time: NuGet caches a package by version and would install the old one again.
    [Target, RunsAfter(nameof(Pack))]
    private Cmd[] Install()
    {
        var version = $"0.0.0-local.{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
        return
        [
            DotNet.Pack(Cli, Configuration, output: "artifacts/local", extra: [$"-p:Version={version}"]),
            new("dotnet", "tool", "update", "--global", "Ninjadog", "--source", "artifacts/local", "--version", version, "--allow-downgrade"),
        ];
    }
}
