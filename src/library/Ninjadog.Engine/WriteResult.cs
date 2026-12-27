using Ninjadog.Settings.Validation;

namespace Ninjadog.Engine;

/// <summary>
/// What <see cref="ProjectWriter"/> did, or would do in a dry run. Paths are relative to the output directory.
/// </summary>
/// <param name="Digest">The SHA-256 digest of all generated files, scaffold-once files excluded.</param>
/// <param name="Created">The files that did not exist.</param>
/// <param name="Updated">The files whose content changed.</param>
/// <param name="Unchanged">The files already up to date.</param>
/// <param name="Deleted">The files that are no longer generated.</param>
/// <param name="Conflicts">The files that hold content Ninjadog did not write. When there is one, nothing is written.</param>
public sealed record WriteResult(
    string Digest,
    IReadOnlyList<string> Created,
    IReadOnlyList<string> Updated,
    IReadOnlyList<string> Unchanged,
    IReadOnlyList<string> Deleted,
    IReadOnlyList<string> Conflicts)
{
    /// <summary>
    /// Gets what the user should look at, although nothing is wrong with the generated files.
    /// </summary>
    public IReadOnlyList<ValidationDiagnostic> Warnings { get; init; } = [];

    /// <summary>
    /// Gets the reason why the writing stopped halfway, or null when it did not. The lists then have what was done.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets a value indicating whether the directory differs from what is generated.
    /// </summary>
    public bool HasDrift => Created.Count + Updated.Count + Deleted.Count + Conflicts.Count > 0;
}
