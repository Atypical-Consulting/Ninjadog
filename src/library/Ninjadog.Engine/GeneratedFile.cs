namespace Ninjadog.Engine;

/// <summary>
/// A file produced by the generator.
/// </summary>
/// <param name="Path">The path relative to the output directory, with '/' separators.</param>
/// <param name="Content">The text, with LF line endings and a final newline.</param>
/// <param name="ScaffoldOnce">Whether the file is only created when missing, and then belongs to the user.</param>
public sealed record GeneratedFile(string Path, string Content, bool ScaffoldOnce = false);
