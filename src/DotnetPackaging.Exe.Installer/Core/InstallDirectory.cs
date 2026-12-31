using System.Text.Json;
using CSharpFunctionalExtensions;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// Knows which folders an application is installed to, and which of their files belong to it.
/// </summary>
internal static class InstallDirectory
{
    public const string UninstallFolderName = "Uninstall";
    public const string MetadataFileName = "metadata.json";
    public const string LogoFileName = "logo.png";

    public static string DefaultFor(InstallerMetadata metadata)
    {
        var baseDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs");
        var vendorPart = SanitizePathPart(metadata.Vendor);
        var appPart = SanitizePathPart(metadata.ApplicationName);

        return string.Equals(vendorPart, appPart, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(baseDir, appPart)
            : Path.Combine(baseDir, vendorPart, appPart);
    }

    /// <summary>
    /// The folder where the application is already installed or, when it is not, the default one.
    /// </summary>
    public static string CurrentOrDefaultFor(InstallerMetadata metadata)
    {
        return InstallationRegistry.Get(metadata.AppId)
            .Map(installation => installation.InstallDirectory)
            .GetValueOrDefault(DefaultFor(metadata));
    }

    /// <summary>
    /// Turns the folder that the user picked into the one to install to: a folder of its own inside the
    /// picked one, unless that is empty or already holds the application.
    /// </summary>
    public static string ForPickedFolder(string picked, InstallerMetadata metadata)
    {
        var isAvailable = !Directory.Exists(picked)
                          || !Directory.EnumerateFileSystemEntries(picked).Any()
                          || BelongsTo(picked, metadata);

        return isAvailable ? picked : Path.Combine(picked, SanitizePathPart(metadata.ApplicationName));
    }

    /// <summary>
    /// Makes room for the files of the application. Files that no installation of it put there are never touched:
    /// when one is in the way, this fails without changing anything.
    /// </summary>
    public static Result Prepare(string directory, InstallerMetadata metadata, IReadOnlyCollection<string> contentFiles)
    {
        var files = contentFiles.Append(MetadataFileName).Append(LogoFileName).ToList();

        return EnsureNothingInTheWay(directory, metadata, files)
            .Bind(() => Result.Try(() =>
            {
                var previous = InstalledFiles.Load(directory).GetValueOrDefault(InstalledFiles.None);
                var leftovers = previous.With(files).MakeRoom(directory);

                Directory.CreateDirectory(Path.Combine(directory, UninstallFolderName));
                WriteMetadata(Path.Combine(directory, UninstallFolderName), metadata);
                new InstalledFiles(files).With(leftovers).Save(directory);
            }, ex => $"Could not prepare the folder '{directory}'. Close any program that uses it and try again: {ex.Message}"));
    }

    public static void WriteMetadata(string directory, InstallerMetadata metadata)
    {
        File.WriteAllText(Path.Combine(directory, MetadataFileName), JsonSerializer.Serialize(metadata));
    }

    private static Result EnsureNothingInTheWay(string directory, InstallerMetadata metadata, IEnumerable<string> files)
    {
        var owner = OwnerOf(directory);
        if (owner.HasValue && owner.Value.AppId != metadata.AppId && !IsDefaultFor(directory, metadata))
        {
            return Result.Failure($"'{owner.Value.ApplicationName}' is already installed in '{directory}'. Choose another folder.");
        }

        if (BelongsTo(directory, metadata))
        {
            return Result.Success();
        }

        return files
            .TryFirst(file => Path.Exists(Path.Combine(directory, file)))
            .Match(
                file => Result.Failure($"The folder '{directory}' already contains '{file}', which is not part of a previous installation. Choose another folder."),
                Result.Success);
    }

    private static bool BelongsTo(string directory, InstallerMetadata metadata)
    {
        return IsDefaultFor(directory, metadata) || OwnerOf(directory).Map(owner => owner.AppId == metadata.AppId).GetValueOrDefault(false);
    }

    private static bool IsDefaultFor(string directory, InstallerMetadata metadata)
    {
        return string.Equals(Normalize(directory), Normalize(DefaultFor(metadata)), StringComparison.OrdinalIgnoreCase);
    }

    private static Maybe<InstallerMetadata> OwnerOf(string directory)
    {
        var path = Path.Combine(directory, UninstallFolderName, MetadataFileName);
        if (!File.Exists(path))
        {
            return Maybe<InstallerMetadata>.None;
        }

        return Result.Try(() => JsonSerializer.Deserialize<InstallerMetadata>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }))
            .Match(owner => Maybe.From(owner!), _ => Maybe<InstallerMetadata>.None);
    }

    private static string Normalize(string directory) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));

    private static string SanitizePathPart(string? text)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string((text ?? string.Empty).Where(c => !invalid.Contains(c)).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "App" : sanitized;
    }
}
