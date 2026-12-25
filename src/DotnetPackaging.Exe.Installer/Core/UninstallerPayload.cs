using CSharpFunctionalExtensions;
using Serilog;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// Finds the metadata of the application to uninstall: beside the uninstaller or, when it is not there, embedded in it.
/// </summary>
internal static class UninstallerPayload
{
    public static IInstallerPayload Resolve()
    {
        return MetadataFilePayload.FromProcessDirectory()
            .TapError(error => Log.Warning("metadata.json not found: {Error}. Using the embedded payload", error))
            .Match(IInstallerPayload (payload) => payload, _ => new DefaultInstallerPayload());
    }
}
