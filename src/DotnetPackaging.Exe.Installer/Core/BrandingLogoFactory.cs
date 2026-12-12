using Avalonia.Media;
using Avalonia.Media.Imaging;
using CSharpFunctionalExtensions;
using Zafiro.DivineBytes;

namespace DotnetPackaging.Exe.Installer.Core;

internal static class BrandingLogoFactory
{
    public static async Task<IImage?> FromBytes(IByteSource? bytes)
    {
        if (bytes is null)
        {
            return null;
        }

        var content = await bytes.ReadAll().ConfigureAwait(false);
        return content
            .Bind(data => Result.Try(() =>
            {
                using var stream = new MemoryStream(data, writable: false);
                return (IImage)new Bitmap(stream);
            }))
            .GetValueOrDefault();
    }
}
