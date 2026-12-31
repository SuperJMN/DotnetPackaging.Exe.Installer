# DotnetPackaging.Exe.Installer

Windows self-extracting installer and uninstaller bootstrap stub used by [DotnetPackaging](https://github.com/SuperJMN/DotnetPackaging) (`dotnetpackager exe`).

## Releases

Prebuilt single-file stubs for `win-x64` and `win-arm64` are published automatically to GitHub Releases by DotnetDeployer.Fleet via `deployer.yaml`. `DotnetPackaging.Exe` downloads and verifies them automatically when creating Windows `.exe` installers.

## Installing without a window

```
Setup.exe --silent [--dir <full path>]
Uninstaller.exe --uninstall --silent
```

`/S` is the same as `--silent`. The exit code is 0 on success and 1 on failure, and the log is in `%TEMP%\DotnetPackaging.Installer`. Without `--dir`, the application goes to the folder where it is already installed or, when it is not, to the default one. The application is not launched afterwards.

The silent uninstall command is also registered in Windows as `QuietUninstallString`.

## What happens to the files in the folder

The installer lists the files that it puts in the folder in `Uninstall\installed-files.json`. Upgrading and uninstalling only delete those, so other files in the folder are kept. When a file that is not part of a previous installation is in the way, the installation fails without changing anything.

## Building locally

```bash
dotnet build DotnetPackaging.Exe.Installer.sln -c Release --nologo
dotnet test DotnetPackaging.Exe.Installer.sln -c Release --nologo --no-build
```

## License

MIT. See [LICENSE](LICENSE).
