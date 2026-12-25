using System.Reactive.Linq;
using System.Reactive.Subjects;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using ReactiveUI;
using Zafiro.CSharpFunctionalExtensions;
using Zafiro.ProgressReporting;
using Zafiro.UI.Commands;

namespace DotnetPackaging.Exe.Installer.Flows.Installation.Wizard.Install;

public class InstallViewModel 
{
    private readonly ISubject<Progress> progress = new ReplaySubject<Progress>(1);
    private readonly IInstallerPayload payload;

    public InstallViewModel(IInstallerPayload payload, InstallerMetadata installerMetadata, string installDirectory)
    {
        this.payload = payload;
        // Emit initial unknown progress for the UI
        progress.OnNext(Unknown.Instance);

        Install = ReactiveCommand.CreateFromTask(() => DoInstall(installerMetadata, installDirectory)).Enhance();
        Error = Install.Failures()
            .Merge(Install.IsExecuting.Where(executing => executing).Select(_ => string.Empty))
            .StartWith(string.Empty)
            .ObserveOn(RxSchedulers.MainThreadScheduler);
    }

    private Task<Result<InstallationResult>> DoInstall(InstallerMetadata installerMetadata, string installDirectory)
    {
        return Task.Run(() => InstallationProcess.Run(payload, installerMetadata, installDirectory, progress));
    }

    /// <summary>
    /// Why the last attempt failed. Empty when it did not, or while another one runs.
    /// </summary>
    public IObservable<string> Error { get; }

    public IObservable<Progress> Progress => progress.AsObservable();

    public IEnhancedCommand<Result<InstallationResult>> Install { get; }
}
