using System.Text.Json;
using CSharpFunctionalExtensions;
using Serilog;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// The files that an installation put in its folder, as paths relative to it. Upgrading and uninstalling
/// remove these and nothing else, so whatever the user keeps in the folder survives.
/// </summary>
internal sealed record InstalledFiles(IReadOnlyCollection<string> Files)
{
    private const string FileName = "installed-files.json";

    public static InstalledFiles None { get; } = new([]);

    public static Maybe<InstalledFiles> Load(string directory)
    {
        var path = PathIn(directory);
        if (!File.Exists(path))
        {
            return Maybe<InstalledFiles>.None;
        }

        return Result.Try(() => JsonSerializer.Deserialize<string[]>(File.ReadAllText(path)) ?? [])
            .TapError(error => Log.Warning("Could not read the list of installed files {Path}: {Error}", path, error))
            .Match(files => new InstalledFiles(files), _ => Maybe<InstalledFiles>.None);
    }

    public void Save(string directory) => File.WriteAllText(PathIn(directory), JsonSerializer.Serialize(Files));

    public InstalledFiles With(IEnumerable<string> files) => new(Files.Union(files, StringComparer.OrdinalIgnoreCase).ToList());

    /// <summary>
    /// Deletes the files, or renames the ones in use, which Windows allows for running executables.
    /// </summary>
    /// <returns>The new names of the files that were in use.</returns>
    public IReadOnlyList<string> MakeRoom(string directory)
    {
        var renamed = new List<string>();
        foreach (var path in ExistingPaths(directory))
        {
            if (TryDelete(path).IsFailure)
            {
                var newPath = $"{path}.{Guid.NewGuid():N}.old";
                File.Move(path, newPath);
                renamed.Add(Path.GetRelativePath(directory, newPath));
            }
        }

        DeleteEmptyFolders(directory);
        return renamed;
    }

    public void Delete(string directory)
    {
        foreach (var path in ExistingPaths(directory))
        {
            TryDelete(path).TapError(error => Log.Warning("Could not delete {Path}: {Error}", path, error));
        }

        DeleteEmptyFolders(directory);
    }

    private static string PathIn(string directory) => Path.Combine(directory, InstallDirectory.UninstallFolderName, FileName);

    private IReadOnlyList<string> ExistingPaths(string directory)
    {
        return PathsInside(directory).Where(File.Exists).ToList();
    }

    private IEnumerable<string> PathsInside(string directory)
    {
        var root = RootOf(directory);
        return Files
            .Select(file => Path.GetFullPath(Path.Combine(root, file)))
            .Where(path => path.StartsWith(root, StringComparison.OrdinalIgnoreCase));
    }

    private static string RootOf(string directory) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)) + Path.DirectorySeparatorChar;

    private static Result TryDelete(string path)
    {
        return Result.Try(() =>
        {
            File.SetAttributes(path, FileAttributes.Normal);
            File.Delete(path);
        });
    }

    private void DeleteEmptyFolders(string directory)
    {
        var root = RootOf(directory);
        var folders = PathsInside(directory)
            .SelectMany(path => FoldersBetween(root, path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(folder => folder.Length);

        foreach (var folder in folders.Where(folder => Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()))
        {
            Result.Try(() => Directory.Delete(folder))
                .TapError(error => Log.Warning("Could not delete the empty folder {Folder}: {Error}", folder, error));
        }
    }

    private static IEnumerable<string> FoldersBetween(string root, string path)
    {
        for (var folder = Path.GetDirectoryName(path); folder is not null && folder.Length > root.Length; folder = Path.GetDirectoryName(folder))
        {
            yield return folder;
        }
    }
}
