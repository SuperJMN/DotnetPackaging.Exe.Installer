# DotnetPackaging.Exe.Installer

Windows self-extracting installer and uninstaller bootstrap stub used by [DotnetPackaging](https://github.com/SuperJMN/DotnetPackaging) (`dotnetpackager exe`).

## Releases

Prebuilt single-file stubs for `win-x64` and `win-arm64` are published automatically to GitHub Releases by DotnetDeployer.Fleet via `deployer.yaml`. `DotnetPackaging.Exe` downloads and verifies them automatically when creating Windows `.exe` installers.

## Building locally

```bash
dotnet build DotnetPackaging.Exe.Installer.sln -c Release --nologo
dotnet test DotnetPackaging.Exe.Installer.sln -c Release --nologo --no-build
```

## License

MIT. See [LICENSE](LICENSE).
