using CSharpFunctionalExtensions;

namespace DotnetPackaging.Exe.Installer.Core;

/// <summary>
/// What the installer was asked to do from the command line.
/// </summary>
internal sealed record CommandLine(bool Uninstall, bool Silent, Maybe<string> Directory)
{
    private static readonly string[] SilentSwitches = ["--silent", "/S"];
    private const string UninstallSwitch = "--uninstall";
    private const string DirectoryOption = "--dir";

    public static Result<CommandLine> Parse(IReadOnlyList<string> args)
    {
        var uninstall = args.Contains(UninstallSwitch, StringComparer.OrdinalIgnoreCase);
        var silent = args.Any(arg => SilentSwitches.Contains(arg, StringComparer.OrdinalIgnoreCase));

        return ParseDirectory(args).Map((Maybe<string> directory) => new CommandLine(uninstall, silent, directory));
    }

    private static Result<Maybe<string>> ParseDirectory(IReadOnlyList<string> args)
    {
        var option = args.TakeWhile(arg => !string.Equals(arg, DirectoryOption, StringComparison.OrdinalIgnoreCase)).Count();
        if (option == args.Count)
        {
            return Maybe<string>.None;
        }

        return args.Skip(option + 1)
            .TryFirst()
            .ToResult($"{DirectoryOption} needs a folder.")
            .Ensure(Path.IsPathFullyQualified, $"{DirectoryOption} needs the full path of a folder.")
            .Map(Maybe.From);
    }
}
