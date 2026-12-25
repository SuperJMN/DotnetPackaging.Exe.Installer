using DotnetPackaging.Exe.Installer.Core;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using ReactiveUI.Validation.Extensions;
using ReactiveUI.Validation.Helpers;
using Zafiro.UI;
using Zafiro.UI.Commands;

namespace DotnetPackaging.Exe.Installer.Flows.Installation.Wizard.Location;

public partial class LocationViewModel : ReactiveValidationObject, IValidatable, ILocationViewModel
{
    [Reactive]
    private string? installDirectory;

    public LocationViewModel(IFolderPickerService folderPicker, InstallerMetadata metadata)
    {
        // Allow rooted paths even if they don't exist yet; the installer will create them
        this.ValidationRule<LocationViewModel, string>(model => model.InstallDirectory, IsValidPath, "Path is not valid. Please choose a valid path.");

        InstallDirectory = Core.InstallDirectory.CurrentOrDefaultFor(metadata);

        Browse = ReactiveCommand.CreateFromTask(async () =>
        {
            var path = await folderPicker.PickFolder();
            if (!string.IsNullOrWhiteSpace(path))
            {
                InstallDirectory = Core.InstallDirectory.ForPickedFolder(path, metadata);
            }
        }).Enhance();
    }

    public IEnhancedCommand Browse { get; }

    private static bool IsValidPath(string? s)
    {
        return !string.IsNullOrWhiteSpace(s) && Path.IsPathFullyQualified(s);
    }

    public IObservable<bool> IsValid => this.IsValid();
}
