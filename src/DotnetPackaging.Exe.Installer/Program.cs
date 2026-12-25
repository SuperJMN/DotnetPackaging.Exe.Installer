using Avalonia;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using ReactiveUI.Avalonia;
using Serilog;
#if DEBUG
using Zafiro.Avalonia.Mcp.AppHost;
#endif

namespace DotnetPackaging.Exe.Installer;

internal static class Program
{
    public static int Main(string[] args)
    {
#if DEBUG
        // Emergency early log before anything else
        try
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "dp-emergency.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} Program.Main started with args: [{string.Join(", ", args)}]\n");
        }
        catch { /* absolute best effort */ }
#endif

        var commandLine = CommandLine.Parse(args);
        LoggerSetup.ConfigureLogger(commandLine.Map(line => line.Uninstall).GetValueOrDefault(false));

        try
        {
            Log.Information("Starting with args: {Args}", args);

            if (commandLine.IsFailure)
            {
                Log.Error("Invalid command line: {Error}", commandLine.Error);
                return 1;
            }

            if (commandLine.Value.Silent)
            {
                return SilentMode.Run(commandLine.Value).GetAwaiter().GetResult().IsSuccess ? 0 : 1;
            }

            return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, shutdownMode: Avalonia.Controls.ShutdownMode.OnMainWindowClose);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application crashed");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UseWin32()
            .UseSkia()
            .UseHarfBuzz()
#if DEBUG
            .UseMcpDiagnostics()
#endif
            .UseReactiveUI(_ => { });
}
