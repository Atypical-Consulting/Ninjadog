using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ninjadog.Engine.Core.ValueObjects;
using Ninjadog.Settings.Validation;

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

    private const string TemporarySuffix = ".ninjadog.tmp";

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Brings a directory in line with the generated files.
    /// </summary>
    /// <param name="files">The files to write.</param>
    /// <param name="outputDirectory">The directory to write to. It is created when missing.</param>
    /// <param name="force">Whether to overwrite files edited by hand instead of reporting a conflict.</param>
    /// <param name="dryRun">Whether to only compute the result.</param>
    /// <returns>What changed. If there is a conflict, nothing was written. If there is an error, a part was.</returns>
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

        // What Ninjadog wrote there: more than one hash per path after an interrupted build. The lookup ignores case
        // so that renaming an entity from "Todoitem" to "TodoItem" is seen as one file moving on a case-insensitive disk.
        var oldEntries = ReadLock(root, force);
        var known = oldEntries.ToLookup(entry => entry.Path, entry => entry.Hash, StringComparer.OrdinalIgnoreCase);

        var paths = files.Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        List<string> stale = [.. oldEntries.Select(entry => entry.Path).Where(path => !paths.Contains(path)).Distinct().Order(StringComparer.Ordinal)];
        var movedPaths = stale.ToHashSet(StringComparer.OrdinalIgnoreCase);
        movedPaths.IntersectWith(paths);

        List<string> created = [], updated = [], unchanged = [], deleted = [], conflicts = [];
        List<ValidationDiagnostic> warnings = [];

        foreach (var file in files)
        {
            var current = Read(root, file.Path);
            if (IsBlocked(root, file.Path))
            {
                conflicts.Add(file.Path);
            }
            else if (file.ScaffoldOnce && file.Path.EndsWith(".slnx", StringComparison.Ordinal))
            {
                PlanSolution(file, current is not null);
            }
            else if (current is null)
            {
                created.Add(file.Path);
            }
            else if (file.ScaffoldOnce || (current == file.Content && !movedPaths.Contains(file.Path)))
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

        foreach (var path in stale)
        {
            var current = Read(root, path);
            if (current is null)
            {
                continue;
            }

            if (IsUnmodified(path, current) || (force && (movedPaths.Contains(path) || IsGenerated(current))))
            {
                deleted.Add(path);
            }
            else if (!force)
            {
                conflicts.Add(path);
            }
            else
            {
                Warn("LEFTOVER", $"'{path}' is not needed any more, but it was edited: --force did not delete it. Delete it if you do not want it.");
            }
        }

        var lockText = newLock.ToJson();
        var currentLockText = Read(root, LockFileName);
        (currentLockText is null ? created : currentLockText == lockText ? unchanged : updated).Add(LockFileName);

        if (conflicts.Count > 0)
        {
            return new WriteResult(newLock.Digest, [], [], [], [], [.. conflicts.Order(StringComparer.Ordinal)]);
        }

        CheckRemovedProjects();

        var result = new WriteResult(newLock.Digest, created, updated, unchanged, deleted, []) { Warnings = warnings };
        if (dryRun)
        {
            return result;
        }

        var contents = files.ToDictionary(file => file.Path, file => file.Content, StringComparer.Ordinal);
        contents[LockFileName] = lockText;
        List<string> writes = [.. created.Concat(updated).OrderBy(path => path == LockFileName).ThenBy(path => path, StringComparer.Ordinal)];
        var done = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            // Until the last file is written, the lock file knows the old and the new content. So an interrupted build
            // can simply be run again, even with another configuration.
            if (currentLockText != lockText && deleted.Count + writes.Count > 1)
            {
                Write(root, LockFileName, (newLock with { Pending = GetPending(oldEntries, newLock) }).ToJson());
                done.Add(LockFileName);
            }

            foreach (var path in deleted)
            {
                Delete(root, path);
                done.Add(path);
            }

            foreach (var path in writes)
            {
                Write(root, path, contents[path]);
                done.Add(path);
            }

            DeleteTemporaryFiles(root, paths.Concat(stale));
        }
        catch (Exception ex) when (done.Count > 0)
        {
            return result with
            {
                Created = [.. created.Where(done.Contains)],
                Updated = [.. updated.Where(done.Contains)],
                Deleted = [.. deleted.Where(done.Contains)],
                Error = ex.Message,
            };
        }

        return result;

        bool IsUnmodified(string path, string current) => known[path].Contains(Hash(current));

        void Warn(string code, string message) => warnings.Add(new ValidationDiagnostic(code, message, ValidationSeverity.Warning, "$"));

        // A solution belongs to the user, who may have renamed it: a second one would break 'dotnet build'.
        // But the one that Ninjadog wrote for the previous name of the project, and nobody touched, is replaced.
        void PlanSolution(GeneratedFile solution, bool exists)
        {
            var solutions = GetSolutions(root);
            var old = solutions.Find(name => IsUntouchedSolution(name, Read(root, name)!));
            if (old is not null)
            {
                deleted.Add(old);
            }

            if (old is not null || solutions.Count == 0)
            {
                created.Add(solution.Path);
                return;
            }

            if (exists)
            {
                unchanged.Add(solution.Path);
            }

            var texts = solutions.ToDictionary(name => name, name => Read(root, name)!.Replace('\\', '/'));
            var missing = paths.Where(path => IsProject(path) && !texts.Values.Any(text => Lists(text, path))).Order(StringComparer.Ordinal).ToList();
            var target = solutions.Find(name => stale.Exists(path => IsProject(path) && Lists(texts[name], path))) ?? solutions[0];
            var obsolete = stale.Where(path => IsProject(path) && !movedPaths.Contains(path) && Lists(texts[target], path)).ToList();
            if (missing.Count + obsolete.Count > 0)
            {
                // With the references, 'add' finds the web project twice and adds nothing.
                var commands = new[] { ("remove", obsolete), ("add --include-references false", missing) }
                    .Where(x => x.Item2.Count > 0)
                    .Select(x => $"dotnet sln \"{target}\" {x.Item1} {string.Join(' ', x.Item2.Select(path => $"\"{path}\""))}");
                Warn("SOLUTION", $"'{target}' does not list the generated projects, and Ninjadog does not change your solution. In {root}, run: {string.Join(" && ", commands)}");
            }

            static bool Lists(string text, string project) => text.Contains(project, StringComparison.OrdinalIgnoreCase);
        }

        bool IsUntouchedSolution(string name, string text)
        {
            var prefix = $"{Path.GetFileNameWithoutExtension(name)}.";
            var projects = stale
                .Where(path => IsProject(path) && Path.GetFileName(path).StartsWith(prefix, StringComparison.Ordinal))
                .Select(path => new GeneratedFile(path, string.Empty))
                .ToList();
            return projects.Count > 0
                && ProjectScaffold.CreateSolution(string.Empty, projects).Content.ReplaceLineEndings("\n") == text.TrimEnd('\n');
        }

        // A project that was renamed leaves its directory behind when the user has files in it.
        void CheckRemovedProjects()
        {
            foreach (var directory in stale.Where(path => IsProject(path) && !movedPaths.Contains(path)).Select(path => Path.GetDirectoryName(path)!.Replace('\\', '/')))
            {
                var remaining = GetFiles(root, directory).Except(deleted).ToList();

                // Such as appsettings.Development.json: written once, and never touched.
                var untouched = remaining.Where(path => files.Any(file =>
                    file.ScaffoldOnce && Path.GetFileName(file.Path) == Path.GetFileName(path) && file.Content == Read(root, path))).ToList();
                deleted.AddRange(untouched);
                remaining.RemoveAll(untouched.Contains);

                if (remaining.Count > 0)
                {
                    var more = remaining.Count > 10 ? $" and {remaining.Count - 10} more" : string.Empty;
                    Warn("LEFTOVER", $"The project in '{directory}' is gone, but Ninjadog did not generate these files and kept them: {string.Join(", ", remaining.Take(10))}{more}. Move them to the new project, or delete them.");
                }
            }
        }
    }

    private static bool IsProject(string path)
    {
        return path.EndsWith(".csproj", StringComparison.Ordinal);
    }

    private static bool IsGenerated(string content)
    {
        return content.StartsWith(string.Join('\n', NinjadogContentFile.Header.ReplaceLineEndings("\n").Split('\n').Take(2)), StringComparison.Ordinal);
    }

    private static string Hash(string content)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static List<string> GetSolutions(string root)
    {
        return Directory.Exists(root)
            ? [.. Directory.EnumerateFiles(root, "*.sln").Concat(Directory.EnumerateFiles(root, "*.slnx")).Select(path => Path.GetFileName(path)).Distinct().Order(StringComparer.Ordinal)]
            : [];
    }

    /// <summary>
    /// Lists the files of a project directory, without what the compiler wrote.
    /// </summary>
    private static IEnumerable<string> GetFiles(string root, string directory)
    {
        var fullPath = Resolve(root, directory);
        var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return !Directory.Exists(fullPath)
            ? []
            : Directory.EnumerateFiles(fullPath, "*", options)
                .Select(path => Path.GetRelativePath(fullPath, path).Replace('\\', '/'))
                .Where(path => path.Split('/')[0] is not ("bin" or "obj") && !path.EndsWith(TemporarySuffix, StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)
                .Select(path => $"{directory}/{path}");
    }

    /// <summary>
    /// Determines whether a directory has the path of the file, or a file the path of one of its directories.
    /// </summary>
    private static bool IsBlocked(string root, string path)
    {
        var fullPath = Resolve(root, path);
        if (Directory.Exists(fullPath))
        {
            return true;
        }

        var parent = Path.GetDirectoryName(fullPath)!;
        while (parent.Length > root.Length && !File.Exists(parent))
        {
            parent = Path.GetDirectoryName(parent)!;
        }

        return parent.Length > root.Length;
    }

    /// <summary>
    /// Reads the path and the hash of every file that Ninjadog wrote, or was about to write when it was interrupted.
    /// </summary>
    private static List<(string Path, string Hash)> ReadLock(string root, bool force)
    {
        var json = Read(root, LockFileName);
        if (json is null)
        {
            return [];
        }

        try
        {
            var read = JsonSerializer.Deserialize<Lock>(json, _jsonOptions);
            return read?.Files is null
                ? throw new JsonException("The 'files' object is missing.")
                :
                [
                    .. read.Files.Select(entry => (entry.Key, entry.Value))
                        .Concat((read.Pending ?? []).SelectMany(entry => (entry.Value ?? []).Select(hash => (entry.Key, hash))))

                        // Never generated, so never deleted either.
                        .Where(entry => Path.GetFileName(entry.Key) != "ninjadog.json")
                ];
        }
        catch (JsonException ex)
        {
            return force
                ? []
                : throw new InvalidOperationException(
                    $"{LockFileName} is unreadable ({ex.Message}) Restore it, or use --force to overwrite the generated files.", ex);
        }
    }

    private static SortedDictionary<string, string[]> GetPending(List<(string Path, string Hash)> oldEntries, Lock newLock)
    {
        return new SortedDictionary<string, string[]>(
            oldEntries.Where(entry => newLock.Files.GetValueOrDefault(entry.Path) != entry.Hash)
                .GroupBy(entry => entry.Path, entry => entry.Hash)
                .ToDictionary(group => group.Key, group => group.Distinct().Order(StringComparer.Ordinal).ToArray()),
            StringComparer.Ordinal);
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

        var temporaryPath = $"{fullPath}.{Path.GetRandomFileName()}{TemporarySuffix}";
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

    /// <summary>
    /// Deletes what a killed build left. The files of a build that is still running are younger.
    /// </summary>
    private static void DeleteTemporaryFiles(string root, IEnumerable<string> paths)
    {
        foreach (var directory in paths.Select(path => Path.GetDirectoryName(Resolve(root, path))!).Distinct().Where(Directory.Exists))
        {
            foreach (var file in Directory.EnumerateFiles(directory, $"*{TemporarySuffix}"))
            {
                if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddMinutes(-1))
                {
                    File.Delete(file);
                }
            }
        }
    }

    private static void Delete(string root, string path)
    {
        var fullPath = Resolve(root, path);
        if (!File.Exists(fullPath))
        {
            return;
        }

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

    /// <summary>
    /// The lock file. Pending has the hashes that a file can still have because the build did not finish.
    /// </summary>
    private sealed record Lock(string Digest, SortedDictionary<string, string> Files, SortedDictionary<string, string[]>? Pending = null)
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
