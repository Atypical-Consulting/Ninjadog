using Ninjadog.Settings.Config;

namespace Ninjadog.Engine.Core.Models;

/// <summary>
/// Describes a template set: what it generates and the framework and packages the generated code targets.
/// </summary>
public abstract class NinjadogTemplateManifest
{
    /// <summary>
    /// The .NET version of the generated projects: their target framework, SDK and container images.
    /// </summary>
    public const string DotNetVersion = "10.0";

    /// <summary>
    /// The target framework of every generated project.
    /// </summary>
    public const string TargetFramework = "net" + DotNetVersion;

    /// <summary>
    /// Gets the name of the template set, used as the suffix of the generated web project.
    /// </summary>
    public abstract string Name { get; }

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

    /// <summary>
    /// Gets the packages that the generated web project needs, as "Id:Version".
    /// </summary>
    /// <param name="config">The configuration of the project.</param>
    /// <returns>The packages to reference.</returns>
    public abstract IReadOnlyList<string> GetPackages(NinjadogConfiguration config);
}
