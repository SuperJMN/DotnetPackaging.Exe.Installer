using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using CSharpFunctionalExtensions;
using DotnetPackaging.Exe.Installer.Core;
using FluentAssertions;
using Zafiro.DivineBytes;
using IOPath = System.IO.Path;

namespace DotnetPackaging.Exe.Installer.Tests;

public class PayloadExtractorTests
{
    private static readonly byte[] MagicBytes = Encoding.ASCII.GetBytes("DPACKEXE1");

    [Fact]
    public void TryLocateAppendedPayload_finds_payload_on_unsigned_pe()
    {
        var pe = CreateMinimalPe();
        var payload = CreateTestPayloadZip();
        var combined = AppendPayload(pe, payload);

        using var stream = new MemoryStream(combined);
        var located = PayloadExtractor.TryLocateAppendedPayload(stream);

        located.HasValue.Should().BeTrue();
        located.Value.PayloadStart.Should().Be(pe.Length);
        located.Value.PayloadLength.Should().Be(payload.Length);
    }

    [Fact]
    public void TryLocateAppendedPayload_finds_payload_when_pe_signature_exceeds_4kb()
    {
        var pe = CreateMinimalPe();
        var payload = CreateTestPayloadZip();
        var unsignedInstaller = AppendPayload(pe, payload);
        var signedInstaller = EmbedFakeSignature(unsignedInstaller, 12 * 1024);

        using var stream = new MemoryStream(signedInstaller);
        var located = PayloadExtractor.TryLocateAppendedPayload(stream);

        located.HasValue.Should().BeTrue();
        located.Value.PayloadStart.Should().Be(pe.Length);
        located.Value.PayloadLength.Should().Be(payload.Length);

        var extractedZip = new byte[located.Value.PayloadLength];
        stream.Position = located.Value.PayloadStart;
        stream.ReadExactly(extractedZip);

        using var archive = new ZipArchive(new MemoryStream(extractedZip), ZipArchiveMode.Read);
        archive.GetEntry("metadata.json").Should().NotBeNull();
        archive.GetEntry("Content/App.exe").Should().NotBeNull();
    }

    [Fact]
    public void UninstallerBuilder_strips_appended_payload_from_installer()
    {
        var tempDir = Directory.CreateTempSubdirectory("dp-slim-test-");
        try
        {
            var pe = CreateMinimalPe();
            var payload = CreateTestPayloadZip();
            var installerPath = IOPath.Combine(tempDir.FullName, "Setup.exe");
            var uninstallerPath = IOPath.Combine(tempDir.FullName, "Uninstall", "Uninstaller.exe");
            File.WriteAllBytes(installerPath, AppendPayload(pe, payload));

            var result = UninstallerBuilder.CreateSlimCopy(installerPath, uninstallerPath);

            result.IsSuccess.Should().BeTrue(result.IsFailure ? result.Error : string.Empty);
            File.ReadAllBytes(uninstallerPath).Should().Equal(pe);
        }
        finally
        {
            Directory.Delete(tempDir.FullName, true);
        }
    }

    [Fact]
    public async Task MetadataFilePayload_exposes_metadata_and_logo_from_disk()
    {
        var tempDir = Directory.CreateTempSubdirectory("dp-meta-logo-");
        try
        {
            var metadata = new InstallerMetadata("com.test.logo", "Test Logo", "1.0.0", "Test Vendor", HasLogo: true);
            await File.WriteAllTextAsync(IOPath.Combine(tempDir.FullName, "metadata.json"), JsonSerializer.Serialize(metadata));

            var logoBytes = new byte[] { 1, 2, 3, 4, 5 };
            await File.WriteAllBytesAsync(IOPath.Combine(tempDir.FullName, "logo.png"), logoBytes);

            var payloadResult = MetadataFilePayload.FromDirectory(tempDir.FullName);
            payloadResult.IsSuccess.Should().BeTrue(payloadResult.IsFailure ? payloadResult.Error : string.Empty);

            var logoResult = await payloadResult.Value.GetLogo();
            logoResult.IsSuccess.Should().BeTrue();
            logoResult.Value.HasValue.Should().BeTrue();

            var logoContent = await logoResult.Value.Value.ReadAll();
            logoContent.IsSuccess.Should().BeTrue(logoContent.IsFailure ? logoContent.Error : string.Empty);
            logoContent.Value.Should().Equal(logoBytes);
        }
        finally
        {
            Directory.Delete(tempDir.FullName, true);
        }
    }

    [Fact]
    public void Payload_content_and_uninstaller_are_extracted_from_the_same_archive()
    {
        var tempDir = Directory.CreateTempSubdirectory("dp-extract-");
        try
        {
            var metadata = new InstallerMetadata("com.test.extract", "Test Extract", "1.0.0", "Test Vendor");
            var archive = CreateZip(
                ("metadata.json", "{}"),
                ("Content/App.exe", "app"),
                ("Content/Data/readme.txt", "readme"),
                ("Support/Uninstaller.exe", "uninstaller"));
            var payload = new InstallerPayload(metadata, archive, tempDir.FullName, 9, Maybe<IByteSource>.None);
            var installDir = IOPath.Combine(tempDir.FullName, "App");

            var copied = PayloadExtractor.CopyContentTo(payload, installDir, null);
            var uninstaller = PayloadExtractor.CopyUninstallerTo(payload, IOPath.Combine(installDir, "Uninstall"));

            copied.IsSuccess.Should().BeTrue(copied.IsFailure ? copied.Error : string.Empty);
            File.ReadAllText(IOPath.Combine(installDir, "App.exe")).Should().Be("app");
            File.ReadAllText(IOPath.Combine(installDir, "Data", "readme.txt")).Should().Be("readme");
            uninstaller.IsSuccess.Should().BeTrue(uninstaller.IsFailure ? uninstaller.Error : string.Empty);
            uninstaller.Value.Should().Be(Maybe.From(IOPath.Combine(installDir, "Uninstall", "Uninstaller.exe")));
            File.ReadAllText(uninstaller.Value.Value).Should().Be("uninstaller");
        }
        finally
        {
            Directory.Delete(tempDir.FullName, true);
        }
    }

    private static byte[] CreateZip(params (string Name, string Text)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, text) in entries)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }

        return ms.ToArray();
    }

    private static byte[] CreateMinimalPe(int totalSize = 512)
    {
        var pe = new byte[totalSize];
        pe[0] = 0x4D;
        pe[1] = 0x5A;
        BinaryPrimitives.WriteInt32LittleEndian(pe.AsSpan(0x3C), 64);

        pe[64] = 0x50;
        pe[65] = 0x45;
        BinaryPrimitives.WriteUInt16LittleEndian(pe.AsSpan(68), 0x8664);
        BinaryPrimitives.WriteUInt16LittleEndian(pe.AsSpan(70), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(pe.AsSpan(84), 240);

        BinaryPrimitives.WriteUInt16LittleEndian(pe.AsSpan(88), 0x20B);
        BinaryPrimitives.WriteInt32LittleEndian(pe.AsSpan(88 + 60), 368);
        BinaryPrimitives.WriteInt32LittleEndian(pe.AsSpan(196), 16);
        return pe;
    }

    private static byte[] CreateTestPayloadZip()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var meta = zip.CreateEntry("metadata.json").Open())
            {
                var bytes = Encoding.UTF8.GetBytes("{\"applicationName\":\"Test\"}");
                meta.Write(bytes);
            }

            using (var app = zip.CreateEntry("Content/App.exe").Open())
            {
                var bytes = Encoding.UTF8.GetBytes("app");
                app.Write(bytes);
            }
        }

        return ms.ToArray();
    }

    private static byte[] AppendPayload(byte[] stub, byte[] payload)
    {
        var result = new byte[stub.Length + payload.Length + 8 + MagicBytes.Length];
        stub.CopyTo(result, 0);
        payload.CopyTo(result, stub.Length);
        BinaryPrimitives.WriteInt64LittleEndian(result.AsSpan(stub.Length + payload.Length), payload.Length);
        MagicBytes.CopyTo(result, stub.Length + payload.Length + 8);
        return result;
    }

    private static byte[] EmbedFakeSignature(byte[] peData, int signatureLength)
    {
        int certOffset = (peData.Length + 7) & ~7;
        int winCertLength = 8 + signatureLength;
        int paddedWinCert = (winCertLength + 7) & ~7;
        var result = new byte[certOffset + paddedWinCert];
        Array.Copy(peData, result, peData.Length);

        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(certOffset), winCertLength);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(certOffset + 4), 0x0200);
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(certOffset + 6), 0x0002);

        int certDirEntryOffset = 88 + 112 + 4 * 8;
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(certDirEntryOffset), certOffset);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(certDirEntryOffset + 4), paddedWinCert);
        return result;
    }
}
