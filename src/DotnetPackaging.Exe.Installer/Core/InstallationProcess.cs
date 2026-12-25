using CSharpFunctionalExtensions;
using Serilog;
using Zafiro.DivineBytes;
using Zafiro.ProgressReporting;
using Path = System.IO.Path;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// Installs the application of a payload: copies its files, and registers it in Windows.
/// </summary>
internal static class InstallationProcess
{
    public static async Task<Result<InstallationResult>> Run(IInstallerPayload payload, InstallerMetadata metadata, string directory, IObserver<Progress>? progress = null)
    {
        Log.Information("Starting installation to {InstallDirectory}", directory);

        var size = (await payload.GetContentSize().ConfigureAwait(false))
            .TapError(error => Log.Warning("Failed to determine payload size: {Error}", error))
            .GetValueOrDefault(0L);
        var logo = (await payload.GetLogo().ConfigureAwait(false))
            .TapError(error => Log.Warning("Failed to load logo from payload: {Error}", error))
            .GetValueOrDefault(Maybe<IByteSource>.None);

        return await payload.CopyContents(directory, progress)
            .Bind(() => payload.MaterializeUninstaller(Path.Combine(directory, InstallDirectory.UninstallFolderName)))
            .Bind(uninstaller => Installer.Install(directory, metadata, size, logo, uninstaller))
            .Map(executable => new InstallationResult(metadata, directory, executable))
            .Bind(result => InstallationRegistry.Register(result).Map(() => result))
            .Tap(_ => Log.Information("Installation completed successfully"))
            .TapError(error => Log.Error("Installation failed: {Error}", error))
            .ConfigureAwait(false);
    }
}
