using Ninjadog.Engine;
using Ninjadog.Evolution;
using Ninjadog.Settings;
using Ninjadog.Templates.CrudWebAPI.Setup;
using Shouldly;

namespace Ninjadog.Tests.Engine;

public class SampleTests
{
    private static readonly string _sample = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "everything.json"));

    [Fact]
    public Task Every_machine_generates_the_same_bytes()
    {
        var files = NinjadogGenerator.Generate(NinjadogSettings.FromJsonString(_sample), new CrudTemplateManifest());

        // Recorded on macOS, compared on Linux in CI. It changes with every template and package version.
        return Verify(ProjectWriter.Apply(files, Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), dryRun: true).Digest);
    }

    [Fact]
    public void The_same_config_has_no_changes_to_migrate()
    {
        SchemaDiffer.Compare(NinjadogSettings.FromJsonString(_sample), NinjadogSettings.FromJsonString(_sample))
            .HasChanges.ShouldBeFalse();
    }
}
