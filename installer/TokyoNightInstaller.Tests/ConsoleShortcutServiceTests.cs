using System.IO;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class ConsoleShortcutServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public ConsoleShortcutServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightShortcutTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void Apply_ThenRestore_PatchesNtConsolePropsColorTable_AndRestoresOriginalBytes()
    {
        var lnkPath = Path.Combine(_tempRoot, "Windows PowerShell.lnk");
        var originalBytes = CreateFakeLnkWithConsoleProps(fillAttr: 0x0056, color0: 0x00342C28u);
        File.WriteAllBytes(lnkPath, originalBytes);

        var service = new ConsoleShortcutService();
        var state = new InstallState();

        var patchedCount = service.Apply([lnkPath], state);
        Assert.Equal(1, patchedCount);

        var patchedBytes = File.ReadAllBytes(lnkPath);
        const int blockStart = 64;
        Assert.Equal((ushort)0x0007, BitConverter.ToUInt16(patchedBytes, blockStart + 8));
        Assert.Equal((ushort)0x0007, BitConverter.ToUInt16(patchedBytes, blockStart + 10));
        Assert.Equal((uint)ThemeDefinitions.ConsoleColorTableValues["ColorTable00"], BitConverter.ToUInt32(patchedBytes, blockStart + 140));
        Assert.Equal((uint)ThemeDefinitions.ConsoleColorTableValues["ColorTable09"], BitConverter.ToUInt32(patchedBytes, blockStart + 140 + 9 * 4));

        // Second apply must preserve original snapshot
        service.Apply([lnkPath], state);

        // Restore must match original bytes byte-for-byte
        service.Restore([lnkPath], state);
        var restoredBytes = File.ReadAllBytes(lnkPath);
        Assert.Equal(originalBytes, restoredBytes);
    }

    private static byte[] CreateFakeLnkWithConsoleProps(ushort fillAttr, uint color0)
    {
        var bytes = new byte[64 + 204];
        const int blockStart = 64;
        BitConverter.GetBytes(204u).CopyTo(bytes, blockStart);
        BitConverter.GetBytes(0xA0000002u).CopyTo(bytes, blockStart + 4);
        BitConverter.GetBytes(fillAttr).CopyTo(bytes, blockStart + 8);
        BitConverter.GetBytes(fillAttr).CopyTo(bytes, blockStart + 10);
        for (var i = 0; i < 16; i++)
        {
            BitConverter.GetBytes(i == 0 ? color0 : (uint)(0x00101010 + i)).CopyTo(bytes, blockStart + 140 + i * 4);
        }

        return bytes;
    }
}
