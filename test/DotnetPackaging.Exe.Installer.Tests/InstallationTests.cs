using System.IO.Compression;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using FluentAssertions;
using Zafiro.DivineBytes;
using IOPath = System.IO.Path;

namespace DotnetPackaging.Exe.Installer.Tests;

public sealed class InstallationTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("dp-install-").FullName;
    private readonly InstallerMetadata app = new($"com.test.{Guid.NewGuid():N}", "Test App", "1.0.0", "Test Vendor", ExecutableName: "App.exe");

    public void Dispose()
    {
        InstallationRegistry.Remove(app.AppId);
        Directory.Delete(root, true);
    }

    [Fact]
    public async Task Installing_and_uninstalling_keep_the_files_that_were_in_the_folder()
    {
        Write("thesis.docx", "years of work");
        Write("Photos/cat.jpg", "cat");

        await Install(app, ("App.exe", "app"), ("Data/readme.txt", "readme"));
        Files().Should().Contain(["App.exe", "Data/readme.txt", "thesis.docx", "Photos/cat.jpg"]);

        Uninstall();
        Files().Should().BeEquivalentTo("thesis.docx", "Photos/cat.jpg");
        Directory.Exists(IOPath.Combine(root, "Data")).Should().BeFalse();
        Read("thesis.docx").Should().Be("years of work");
    }

    [Fact]
    public async Task Upgrading_replaces_the_files_of_the_previous_version_only()
    {
        await Install(app, ("App.exe", "v1"), ("Old/plugin.dll", "old"));
        Write("settings.json", "mine");

        await Install(app, ("App.exe", "v2"), ("New/plugin.dll", "new"));

        Read("App.exe").Should().Be("v2");
        Files().Should().Contain(["New/plugin.dll", "settings.json"]).And.NotContain("Old/plugin.dll");
    }

    [Fact]
    public async Task A_file_of_the_user_is_never_overwritten()
    {
        Write("App.exe", "something else");

        var result = await SilentMode.Install(new FakePayload(app, ("App.exe", "app"), ("Other.dll", "other")), root);

        result.IsFailure.Should().BeTrue();
        Files().Should().BeEquivalentTo("App.exe");
        Read("App.exe").Should().Be("something else");
    }

    [Fact]
    public async Task An_application_does_not_take_the_folder_of_another_one()
    {
        await Install(app, ("App.exe", "app"));
        var other = app with { AppId = "com.test.other", ApplicationName = "Other" };

        var result = await SilentMode.Install(new FakePayload(other, ("Other.exe", "other")), root);

        result.IsFailure.Should().BeTrue();
        Files().Should().NotContain("Other.exe");
    }

    [Fact]
    public async Task Installations_of_older_installers_can_be_upgraded_in_place()
    {
        Write("App.exe", "v1");
        Write("settings.json", "mine");
        Write("Uninstall/metadata.json", $$"""{"AppId":"{{app.AppId}}","ApplicationName":"Test App","Version":"0.9","Vendor":"Test Vendor"}""");

        await Install(app, ("App.exe", "v2"));

        Read("App.exe").Should().Be("v2");
        Read("settings.json").Should().Be("mine");
    }

    [Fact]
    public async Task Silent_upgrades_go_to_the_folder_where_the_application_is()
    {
        await Install(app, ("App.exe", "v1"));

        var result = await SilentMode.Install(new FakePayload(app, ("App.exe", "v2")), Maybe<string>.None);

        result.IsSuccess.Should().BeTrue();
        Read("App.exe").Should().Be("v2");
    }

    [Fact]
    public void A_picked_folder_with_content_gets_a_folder_for_the_application()
    {
        InstallDirectory.ForPickedFolder(root, app).Should().Be(root);

        Write("thesis.docx", "years of work");

        InstallDirectory.ForPickedFolder(root, app).Should().Be(IOPath.Combine(root, "Test App"));
    }

    [Fact]
    public void The_command_line_selects_the_silent_mode()
    {
        CommandLine.Parse([]).Value.Should().Be(new CommandLine(false, false, Maybe<string>.None));
        CommandLine.Parse(["/S", "--dir", root]).Value.Should().Be(new CommandLine(false, true, root));
        CommandLine.Parse(["--uninstall", "--silent"]).Value.Should().Be(new CommandLine(true, true, Maybe<string>.None));
        CommandLine.Parse(["--silent", "--dir"]).IsFailure.Should().BeTrue();
        CommandLine.Parse(["--silent", "--dir", "relative"]).IsFailure.Should().BeTrue();
    }

    private async Task Install(InstallerMetadata metadata, params (string Path, string Text)[] files)
    {
        var result = await SilentMode.Install(new FakePayload(metadata, files), root);
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : string.Empty);
    }

    private void Uninstall()
    {
        var result = InstallationRegistry.Get(app.AppId).Bind(installation => Uninstaller.Uninstall(app, installation));
        result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : string.Empty);
    }

    private IEnumerable<string> Files() => Directory
        .EnumerateFiles(root, "*", SearchOption.AllDirectories)
        .Select(file => IOPath.GetRelativePath(root, file).Replace('\\', '/'));

    private string Read(string path) => File.ReadAllText(IOPath.Combine(root, path));

    private void Write(string path, string text)
    {
        var file = IOPath.Combine(root, path);
        Directory.CreateDirectory(IOPath.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private sealed class FakePayload(InstallerMetadata metadata, params (string Path, string Text)[] files) : IInstallerPayload
    {
        private readonly InstallerPayload payload = new(metadata, Zip(files), string.Empty, 0, Maybe<IByteSource>.None);

        public Task<Result<InstallerMetadata>> GetMetadata(CancellationToken ct = default) => Task.FromResult(Result.Success(metadata));

        public Task<Result<long>> GetContentSize(CancellationToken ct = default) => Task.FromResult(Result.Success(0L));

        public Task<Result<Maybe<IByteSource>>> GetLogo(CancellationToken ct = default) => Task.FromResult(Result.Success(Maybe<IByteSource>.None));

        public Task<Result> CopyContents(string targetDirectory, IObserver<Zafiro.ProgressReporting.Progress>? progressObserver = null, CancellationToken ct = default) =>
            Task.FromResult(PayloadExtractor.CopyContentTo(payload, targetDirectory, progressObserver));

        public Task<Result<Maybe<string>>> MaterializeUninstaller(string targetDirectory, CancellationToken ct = default) =>
            Task.FromResult(PayloadExtractor.CopyUninstallerTo(payload, targetDirectory));

        private static byte[] Zip(IEnumerable<(string Path, string Text)> files)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var (path, text) in files)
                {
                    using var writer = new StreamWriter(zip.CreateEntry($"Content/{path}").Open());
                    writer.Write(text);
                }
            }

            return stream.ToArray();
        }
    }
}
