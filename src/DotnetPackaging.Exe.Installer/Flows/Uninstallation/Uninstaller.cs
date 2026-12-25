using Avalonia.Controls.ApplicationLifetimes;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using DotnetPackaging.Exe.Installer.Flows.Uninstallation.Wizard;
using Serilog;
using Zafiro.Avalonia.Dialogs.Implementations;
using Zafiro.Avalonia.Dialogs.Wizards.Slim;

namespace DotnetPackaging.Exe.Installer.Flows.Uninstallation;

internal static class Uninstaller
{
    public static async Task Launch()
    {
        var currentApp = App.Current;
        if (currentApp?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktopLifetime)
        {
            return;
        }

        if (desktopLifetime.MainWindow is null)
        {
            Log.Error("MainWindow not set");
            return;
        }

        try
        {
            Log.Information("Uninstallation launched");

            var dialog = new DesktopDialog();
            var payload = UninstallerPayload.Resolve();
            var wizard = new UninstallWizard(payload).CreateWizard();

            Log.Information("Wizard created, resolving title");
            var title = await ResolveWindowTitle(payload);
            Log.Information("Title resolved: {Title}", title);

            var installation = await payload.GetMetadata().Bind(metadata => InstallationRegistry.Get(metadata.AppId));

            await wizard.ShowInDialog(dialog, title);
            Log.Information("Wizard dialog finished");

            // The wizard can also be cancelled: the application is gone only when its record is
            installation
                .Ensure(record => InstallationRegistry.Get(record.AppId).IsFailure, "The application was not uninstalled")
                .Tap(record => SelfDestruct.IfRunningFrom(record.InstallDirectory));
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Uninstallation failed");
            TryWriteCrashLog(ex);
            throw;
        }
    }

    private static async Task<string> ResolveWindowTitle(IInstallerPayload payload)
    {
        var metaResult = await payload.GetMetadata();
        if (metaResult.IsFailure)
        {
            Log.Warning("Metadata load failed: {Error}", metaResult.Error);
        }

        var title = metaResult.IsSuccess && !string.IsNullOrWhiteSpace(metaResult.Value.ApplicationName)
            ? $"{metaResult.Value.ApplicationName} Uninstaller"
            : "Uninstaller";

        return title;
    }

    private static void TryWriteCrashLog(Exception ex)
    {
        try
        {
            var log = Path.Combine(Path.GetTempPath(), "dp-installer-stub-error.txt");
            File.WriteAllText(log, ex.ToString());
        }
        catch
        {
            // ignored
        }
    }
}