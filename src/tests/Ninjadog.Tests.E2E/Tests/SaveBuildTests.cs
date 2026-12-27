using System.Text.Json;
using Ninjadog.Tests.E2E.Fixtures;
using Shouldly;

namespace Ninjadog.Tests.E2E.Tests;

/// <summary>
/// Tests for save, build, and export functionality.
/// </summary>
public sealed class SaveBuildTests(NinjadogUiFixture server, PlaywrightFixture pw) : UiTestBase(server, pw)
{
    [Fact]
    public async Task Save_WritesConfigToFile()
    {
        await NavigateToUiAsync();

        await FillFieldAsync("name", "SaveTest");
        await Page.ClickAsync("#btn-save");

        await WaitForToastAsync("Configuration saved");

        File.Exists(Server.ConfigPath).ShouldBeTrue();
        var content = File.ReadAllText(Server.ConfigPath);
        content.ShouldContain("SaveTest");
    }

    [Fact]
    public async Task Save_ClearsDirtyIndicator()
    {
        await NavigateToUiAsync();

        await FillFieldAsync("name", "DirtyTest");

        var isDirty = await IsDirtyAsync();
        isDirty.ShouldBeTrue();

        await SaveAndWaitAsync();

        isDirty = await IsDirtyAsync();
        isDirty.ShouldBeFalse();
    }

    [Fact]
    public async Task Build_InvalidConfig_ShowsTheError()
    {
        await NavigateToUiAsync();
        await FillFieldAsync("name", "NoEntities");
        await Page.ClickAsync("#btn-build");

        await WaitForToastAsync("Build failed");
    }

    [Fact]
    public async Task Build_WithConfig_WritesTheProject()
    {
        await NavigateToUiAsync();
        await Page.ClickAsync("#btn-start-template");
        await Page.ClickAsync("[data-template='todo']");
        await WaitForToastAsync("Template applied");

        await Page.ClickAsync("#btn-build");

        await WaitForToastAsync("Build succeeded");
        (await Page.WaitForSelectorAsync("#build-console:not(.hidden)")).ShouldNotBeNull();
        File.Exists(Path.Combine(Server.TempDir, "ninjadog.lock.json")).ShouldBeTrue();

        await Page.ClickAsync("#build-console-close");
        (await Page.EvalOnSelectorAsync<bool>("#build-console", "el => el.classList.contains('hidden')")).ShouldBeTrue();
    }

    [Fact]
    public async Task Save_ValidJson_RoundTrips()
    {
        await NavigateToUiAsync();

        // Setup a full config through the template
        await Page.ClickAsync("#btn-start-template");
        await Page.ClickAsync("[data-template='todo']");
        await WaitForToastAsync("Template applied");

        await SaveAndWaitAsync();

        var saved = Server.ReadSavedConfig();
        saved.ShouldNotBeNull();

        // Verify it's valid JSON
        var action = () => JsonDocument.Parse(saved);
        action.ShouldNotThrow();
    }

    [Fact]
    public async Task MultipleSaves_OverwriteCorrectly()
    {
        await NavigateToUiAsync();

        await FillFieldAsync("name", "First");
        await SaveAndWaitAsync();

        var first = Server.ReadSavedConfig();
        first.ShouldNotBeNull();
        first.ShouldContain("First");

        await FillFieldAsync("name", "Second");
        await SaveAndWaitAsync();

        var second = Server.ReadSavedConfig();
        second.ShouldNotBeNull();
        second.ShouldContain("Second");
        second.ShouldNotContain("\"First\"");
    }
}
