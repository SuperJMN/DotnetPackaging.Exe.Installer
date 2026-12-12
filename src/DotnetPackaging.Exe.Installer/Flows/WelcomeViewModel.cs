using System.Reactive;
using System.Reactive.Linq;
using Avalonia.Media;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using Reactive.Bindings;
using ReactiveUI.Validation.Extensions;
using ReactiveUI.Validation.Helpers;
using Zafiro.CSharpFunctionalExtensions;
using Zafiro.DivineBytes;
using Zafiro.UI;

namespace DotnetPackaging.Exe.Installer.Flows;

public sealed class WelcomeViewModel : ReactiveValidationObject, IWelcomeViewModel, IValidatable
{
    private readonly IInstallerPayload payload;

    public WelcomeViewModel(IInstallerPayload payload, Func<string, string> titleFactory, string operationName, string preposition)
    {
        this.payload = payload;
        OperationName = operationName;
        Preposition = preposition;
        LoadMetadata = ReactiveUI.ReactiveCommand.CreateFromTask(() => this.payload.GetMetadata());
        Metadata = new Reactive.Bindings.ReactiveProperty<InstallerMetadata?>(LoadMetadata.Successes());
        Title = Metadata.Select(x => x is null ? "" : titleFactory(x.ApplicationName)).ToReadOnlyReactivePropertySlim("");
        this.ValidationRule(model => model.Metadata.Value, m => m is not null, "Metadata is required");

        LoadLogo = ReactiveUI.ReactiveCommand.CreateFromTask(() => payload.GetLogo());

        Logo = LoadLogo
            .Successes()
            .SelectMany(logoBytes => logoBytes.Match(BrandingLogoFactory.FromBytes, () => Task.FromResult<IImage?>(null)))
            .ObserveOn(ReactiveUI.RxSchedulers.MainThreadScheduler)
            .ToReadOnlyReactivePropertySlim();
    }

    public Reactive.Bindings.ReactiveProperty<InstallerMetadata?> Metadata { get; }

    public ReactiveUI.ReactiveCommand<Unit, Result<InstallerMetadata>> LoadMetadata { get; }

    public ReactiveUI.ReactiveCommand<Unit, Result<Maybe<IByteSource>>> LoadLogo { get; }

    public ReadOnlyReactivePropertySlim<IImage?> Logo { get; }
    public ReadOnlyReactivePropertySlim<string> Title { get; }
    public string OperationName { get; }
    public string Preposition { get; }

    public IObservable<bool> IsValid => this.IsValid();
}
