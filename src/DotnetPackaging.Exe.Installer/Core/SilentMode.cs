using CSharpFunctionalExtensions;
using Serilog;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// Installs or uninstalls without showing any window. The outcome is the exit code, and the details are in the log.
/// </summary>
internal static class SilentMode
{
    public static Task<Result> Run(CommandLine commandLine)
    {
        return commandLine.Uninstall ? Uninstall() : Install(new DefaultInstallerPayload(), commandLine.Directory);
    }

    internal static async Task<Result> Install(IInstallerPayload payload, Maybe<string> directory)
    {
        return await payload.GetMetadata()
            .Bind(metadata => InstallationProcess.Run(payload, metadata, directory.GetValueOrDefault(() => InstallDirectory.CurrentOrDefaultFor(metadata))))
            .ConfigureAwait(false);
    }

    private static async Task<Result> Uninstall()
    {
        return await UninstallerPayload.Resolve().GetMetadata()
            .Bind(metadata => InstallationRegistry.Get(metadata.AppId)
                .Bind(installation => Uninstaller.Uninstall(metadata, installation)))
            .Tap(result => SelfDestruct.IfRunningFrom(result.InstallDirectory))
            .TapError(error => Log.Error("Uninstallation failed: {Error}", error))
            .ConfigureAwait(false);
    }
}
