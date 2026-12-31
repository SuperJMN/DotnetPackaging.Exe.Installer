using System.Diagnostics;

namespace DotnetPackaging.Exe.Installer.Core;

internal static class SelfDestruct
{
    /// <summary>
    /// Deletes the uninstaller's own folder once the process ends, and then the installation folder if nothing is left in it.
    /// </summary>
    public static void IfRunningFrom(string installDirectory)
    {
        var uninstallFolder = Path.Combine(Path.GetFullPath(installDirectory), InstallDirectory.UninstallFolderName);
        if (!string.Equals(Path.GetDirectoryName(Environment.ProcessPath), uninstallFolder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Wait 3 seconds for the application to exit completely. Without /s, rmdir only deletes empty folders.
        var info = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/C timeout /t 3 /nobreak > NUL & rmdir /s /q \"{uninstallFolder}\" & rmdir \"{installDirectory}\"",
            WorkingDirectory = Path.GetTempPath(),
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process.Start(info);
    }
}
