namespace Ninjadog.Engine.Core.Models;

/// <summary>
/// Describes a template set: what it generates and the framework and packages the generated code targets.
/// </summary>
public abstract class NinjadogTemplateManifest
{
    /// <summary>
    /// The target framework of every generated project.
    /// </summary>
    public const string TargetFramework = "net10.0";

    /// <summary>
    /// Gets the name of the template set, used as the suffix of the generated web project.
    /// </summary>
    public abstract string Name { get; }

    /// <summary>
    /// Gets the packages referenced by the generated web project, as "Id:Version".
    /// </summary>
    public abstract IReadOnlyList<string> NuGetPackages { get; }

    /// <summary>
    /// Gets the templates of this set.
    /// </summary>
    public abstract NinjadogTemplates Templates { get; }

    /// <summary>
    /// Renders "Id:Version" entries as MSBuild package references, one per line.
    /// </summary>
    /// <param name="packages">The packages to reference.</param>
    /// <returns>The <c>PackageReference</c> lines, indented for an item group.</returns>
    public static string RenderPackageReferences(IEnumerable<string> packages)
    {
        return string.Join(
            "\n",
            packages
                .Select(package => package.Split(':', 2))
                .Select(parts => $"    <PackageReference Include=\"{parts[0]}\" Version=\"{parts[1]}\" />"));
    }
}
