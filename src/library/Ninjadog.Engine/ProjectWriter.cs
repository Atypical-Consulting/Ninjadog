using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Ninjadog.Engine;

/// <summary>
/// Writes generated files into a directory without ever losing what the user put there.
/// </summary>
public static class ProjectWriter
{
    /// <summary>
    /// The file that records the hash of every generated file, so hand edits can be told from old output.
    /// </summary>
    public const string LockFileName = "ninjadog.lock.json";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Brings a directory in line with the generated files.
    /// </summary>
    /// <param name="files">The files to write.</param>
    /// <param name="outputDirectory">The directory to write to. It is created when missing.</param>
    /// <param name="force">Whether to overwrite files edited by hand instead of reporting a conflict.</param>
    /// <param name="dryRun">Whether to only compute the result.</param>
    /// <returns>What changed. If there is a conflict, nothing was written.</returns>
    /// <exception cref="InvalidOperationException">A path leaves the directory, or the lock file is unreadable.</exception>
    public static WriteResult Apply(
        IReadOnlyList<GeneratedFile> files,
        string outputDirectory,
        bool force = false,
        bool dryRun = false)
    {
        ArgumentNullException.ThrowIfNull(files);

        var root = Path.GetFullPath(outputDirectory);
        var newLock = Lock.For(files.Where(file => !file.ScaffoldOnce));
        var oldLock = ReadLock(root, force);

        // Entries that are no longer generated. The lookup ignores case so that renaming an entity from
        // "Todoitem" to "TodoItem" is seen as one file moving on a case-insensitive disk.
        var paths = files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        var stale = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, hash) in oldLock.Where(entry => !paths.Contains(entry.Key)))
        {
            stale[path] = hash;
        }

        List<string> created = [], updated = [], unchanged = [], deleted = [], conflicts = [];

        foreach (var file in files)
        {
            var current = Read(root, file.Path);
            if (current is null)
            {
                // A solution the user renamed is still their solution: a second one would break 'dotnet build'.
                if (!file.ScaffoldOnce || !file.Path.EndsWith(".slnx", StringComparison.Ordinal) || !HasSolution(root))
                {
                    created.Add(file.Path);
                }
            }
            else if (file.ScaffoldOnce)
            {
                unchanged.Add(file.Path);
            }
            else if (current == file.Content && !stale.ContainsKey(file.Path))
            {
                unchanged.Add(file.Path);
            }
            else if (force || current == file.Content || IsUnmodified(file.Path, current))
            {
                updated.Add(file.Path);
            }
            else
            {
                conflicts.Add(file.Path);
            }
        }

        foreach (var (path, hash) in stale)
        {
            var current = Read(root, path);
            if (current is not null)
            {
                (force || Hash(current) == hash ? deleted : conflicts).Add(path);
            }
        }

        var lockText = newLock.ToJson();
        var currentLockText = Read(root, LockFileName);
        (currentLockText is null ? created : currentLockText == lockText ? unchanged : updated).Add(LockFileName);

        if (conflicts.Count > 0)
        {
            return new WriteResult(newLock.Digest, [], [], [], [], [.. conflicts.Order(StringComparer.Ordinal)]);
        }

        if (!dryRun)
        {
            foreach (var path in deleted)
            {
                Delete(root, path);
            }

            var contents = files.ToDictionary(file => file.Path, file => file.Content, StringComparer.Ordinal);
            contents[LockFileName] = lockText;

            // The lock file was added last, and is written last: an interrupted build can simply be run again.
            foreach (var path in created.Concat(updated).OrderBy(path => path == LockFileName))
            {
                Write(root, path, contents[path]);
            }
        }

        return new WriteResult(newLock.Digest, created, updated, unchanged, deleted, []);

        bool IsUnmodified(string path, string current)
            => (oldLock.TryGetValue(path, out var hash) || stale.TryGetValue(path, out hash))
                && hash == Hash(current);
    }

    private static string Hash(string content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static bool HasSolution(string root)
    {
        return Directory.Exists(root)
            && (Directory.EnumerateFiles(root, "*.sln").Any() || Directory.EnumerateFiles(root, "*.slnx").Any());
    }

    private static Dictionary<string, string> ReadLock(string root, bool force)
    {
        var json = Read(root, LockFileName);
        if (json is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<Lock>(json, _jsonOptions)?.Files is { } files
                ? new Dictionary<string, string>(files, StringComparer.Ordinal)
                : throw new JsonException("The 'files' object is missing.");
        }
        catch (JsonException ex)
        {
            return force
                ? []
                : throw new InvalidOperationException(
                    $"{LockFileName} is unreadable ({ex.Message}) Restore it, or use --force to overwrite the generated files.", ex);
        }
    }

    /// <summary>
    /// Reads a text file with LF line endings, so a CRLF checkout is not taken for a hand edit.
    /// </summary>
    private static string? Read(string root, string path)
    {
        var fullPath = Resolve(root, path);
        return File.Exists(fullPath) ? File.ReadAllText(fullPath).Replace("\r\n", "\n", StringComparison.Ordinal) : null;
    }

    private static void Write(string root, string path, string content)
    {
        var fullPath = Resolve(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        var temporaryPath = $"{fullPath}.{Path.GetRandomFileName()}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, content);
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    private static void Delete(string root, string path)
    {
        var fullPath = Resolve(root, path);
        File.Delete(fullPath);

        for (var directory = Path.GetDirectoryName(fullPath)!;
             directory.Length > root.Length && !Directory.EnumerateFileSystemEntries(directory).Any();
             directory = Path.GetDirectoryName(directory)!)
        {
            Directory.Delete(directory);
        }
    }

    /// <summary>
    /// Maps a relative path to the disk. The lock file is as untrusted as the settings, so every path goes through here.
    /// </summary>
    private static string Resolve(string root, string path)
    {
        var segments = path.Split('/');
        if (Path.IsPathRooted(path)
            || path.Contains('\\', StringComparison.Ordinal)
            || path.Contains(':', StringComparison.Ordinal)
            || segments.Any(segment => segment is "" or "." or ".."))
        {
            throw new InvalidOperationException($"The path '{path}' is not inside the output directory.");
        }

        var current = root;
        foreach (var segment in segments)
        {
            current = Path.Combine(current, segment);
            if (new FileInfo(current).LinkTarget is not null)
            {
                throw new InvalidOperationException($"'{current}' is a symbolic link. Ninjadog does not write through links.");
            }
        }

        return current;
    }

    private sealed record Lock(string Digest, SortedDictionary<string, string> Files)
    {
        internal static Lock For(IEnumerable<GeneratedFile> files)
        {
            var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                hashes.Add(file.Path, Hash(file.Content));
            }

            return new Lock(Hash(string.Concat(hashes.Select(entry => $"{entry.Value}  {entry.Key}\n"))), hashes);
        }

        internal string ToJson()
        {
            return JsonSerializer.Serialize(this, _jsonOptions).ReplaceLineEndings("\n") + "\n";
        }
    }
}
