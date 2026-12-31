using CSharpFunctionalExtensions;
using Serilog;

namespace DotnetPackaging.Exe.Installer.Core;

internal static class Uninstaller
{
    public static Result<UninstallationResult> Uninstall(InstallerMetadata metadata, RegisteredInstallation installation)
    {
        return Result.Try(() =>
            {
                RemoveInstalledFiles(installation.InstallDirectory);
                ShortcutService.TryDeleteDesktopShortcut(metadata.ApplicationName, installation.ExecutablePath);
                ShortcutService.TryDeleteStartMenuShortcut(metadata.ApplicationName, installation.ExecutablePath);
                return new UninstallationResult(metadata, installation.InstallDirectory);
            }, ex => $"Failed to uninstall application: {ex.Message}")
            .Bind(result => InstallationRegistry.Remove(metadata.AppId).Map(() => result))
            .Tap(() => WindowsRegistryService.Remove(metadata.AppId)
                .TapError(error => Log.Warning("{Error}", error)));
    }

    private static void RemoveInstalledFiles(string directory)
    {
        InstalledFiles.Load(directory).Match(
            files => files.Delete(directory),
            () => Log.Warning("There is no list of installed files in {Directory}, so its files are kept", directory));

        // When the uninstaller runs from this folder, SelfDestruct deletes it afterwards
        var uninstallFolder = Path.Combine(directory, InstallDirectory.UninstallFolderName);
        if (!string.Equals(Path.GetDirectoryName(Environment.ProcessPath), Path.GetFullPath(uninstallFolder), StringComparison.OrdinalIgnoreCase))
        {
            DeleteFolder(uninstallFolder, recursive: true);
            DeleteFolder(directory, recursive: false);
        }
    }

    private static void DeleteFolder(string folder, bool recursive)
    {
        if (!Directory.Exists(folder) || (!recursive && Directory.EnumerateFileSystemEntries(folder).Any()))
        {
            return;
        }

        Result.Try(() => Directory.Delete(folder, recursive))
            .TapError(error => Log.Warning("Could not delete {Folder}: {Error}", folder, error));
    }
}
