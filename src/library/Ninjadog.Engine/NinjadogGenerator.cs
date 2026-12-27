using System.Globalization;
using Ninjadog.Engine.Core.Models;
using Ninjadog.Settings;

namespace Ninjadog.Engine;

/// <summary>
/// Turns settings into files. Pure: no disk, clock, process or network, and the same bytes on every machine.
/// </summary>
public static class NinjadogGenerator
{
    private const string TestCategory = "IntegrationTests";

    /// <summary>
    /// Generates every file of the project.
    /// </summary>
    /// <param name="settings">The settings, assumed valid.</param>
    /// <param name="manifest">The template set to run.</param>
    /// <returns>The files, ordered by path.</returns>
    /// <exception cref="InvalidOperationException">Two templates produce the same path.</exception>
    public static IReadOnlyList<GeneratedFile> Generate(NinjadogSettings settings, NinjadogTemplateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(manifest);

        // Templates format values with the ambient culture. Pin it here, once, for all of them.
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            var name = settings.Config.Name;
            var webProject = $"src/{name}.{manifest.Name}";
            var testProject = $"src/{name}.{TestCategory}";

            var files = manifest.Templates
                .SelectMany(template => template.GenerateMany(settings).Prepend(template.GenerateOne(settings)))
                .Where(content => !content.IsEmpty)
                .Select(content => new GeneratedFile(
                    content.Category == TestCategory
                        ? $"{testProject}/{content.FileName}"
                        : $"{webProject}/{content.Key}",
                    content.Content))
                .ToList();

            files.AddRange(ProjectScaffold.Create(settings, manifest, webProject));
            files.Add(ProjectScaffold.CreateSolution(name, files));

            var result = files
                .Select(Normalize)
                .OrderBy(file => file.Path, StringComparer.Ordinal)
                .ToList();

            // Two paths that differ only by case are one file on Windows and macOS.
            var collision = result
                .GroupBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(group => group.Count() > 1);

            return collision is null
                ? result
                : throw new InvalidOperationException(
                    $"Several generated files share the path '{collision.Key}'. Rename the entity or enum that causes it.");
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static GeneratedFile Normalize(GeneratedFile file)
    {
        return file with
        {
            Path = file.Path.Replace('\\', '/'),
            Content = file.Content.ReplaceLineEndings("\n").TrimEnd('\n') + "\n",
        };
    }
}
