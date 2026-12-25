using DotnetPackaging.Exe.Installer.Core;
using DotnetPackaging.Exe.Installer.Flows.Installation.Wizard.Finish;
using DotnetPackaging.Exe.Installer.Flows.Installation.Wizard.Install;
using DotnetPackaging.Exe.Installer.Flows.Installation.Wizard.Location;
using Zafiro.UI.Commands;
using Zafiro.UI.Wizards.Slim;
using Zafiro.UI.Wizards.Slim.Builder;

namespace DotnetPackaging.Exe.Installer.Flows.Installation.Wizard;

public class InstallWizard
{
    private readonly IFolderPickerService folderPicker;
    private readonly IInstallerPayload payload;

    public InstallWizard(IFolderPickerService folderPicker, IInstallerPayload payload)
    {
        this.folderPicker = folderPicker;
        this.payload = payload;
    }
    
    public SlimWizard<InstallationResult> CreateWizard()
    {
        var welcome = new WelcomeViewModel(payload, name => $"Welcome to {name}", "install", "on");

        return WizardBuilder
            .StartWith(() => welcome, "").Next(w => w.Metadata.Value).WhenValid()
            .Then(md => new LocationViewModel(folderPicker, md), "Location").Next((vm, m) => new { vm.InstallDirectory, m }).WhenValid()
            .Then(s => new InstallViewModel(payload, s.m, s.InstallDirectory!), "Ready to install").NextCommand(model => model.Install.Enhance("Install"))
            .Then(m => new FinishViewModel(m), "Installation finished").NextCommand(vm => vm.Close.Enhance("Close"))
            .WithCompletionFinalStep();
    }
}
