using System.IO;
using System.Text;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class ProfileThemeServiceTests : IDisposable
{
    private readonly string _tempRoot;

    public ProfileThemeServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "TokyoNightProfileTests_" + Guid.NewGuid().ToString("N"));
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
    public void Apply_CreatesBothPowerShellProfiles_WithUtf8Bom()
    {
        var service = new ProfileThemeService();

        var updated = service.Apply([_tempRoot], createBackup: true);

        var ps7 = Path.Combine(_tempRoot, "PowerShell", "Microsoft.PowerShell_profile.ps1");
        var ps5 = Path.Combine(_tempRoot, "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1");

        Assert.Equal(2, updated.Count);
        Assert.True(File.Exists(ps7));
        Assert.True(File.Exists(ps5));

        foreach (var path in new[] { ps7, ps5 })
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            var text = File.ReadAllText(path, Encoding.UTF8);
            Assert.Contains(ThemeDefinitions.ProfileMarker, text);
            Assert.Contains("function prompt", text);
        }
    }

    [Fact]
    public void Apply_CreatesBackupForExistingCustomProfile_AndSkipsDuplicateBackupWhenAlreadyTokyoNight()
    {
        var ps7Dir = Path.Combine(_tempRoot, "PowerShell");
        Directory.CreateDirectory(ps7Dir);
        var ps7 = Path.Combine(ps7Dir, "Microsoft.PowerShell_profile.ps1");
        File.WriteAllText(ps7, "# User custom profile", Encoding.UTF8);

        var service = new ProfileThemeService();

        service.Apply([_tempRoot], createBackup: true);
        var firstBackups = Directory.GetFiles(ps7Dir, "Microsoft.PowerShell_profile.ps1.bak_*");
        Assert.Single(firstBackups);
        Assert.Equal("# User custom profile", File.ReadAllText(firstBackups[0], Encoding.UTF8));

        // Second apply when Tokyo Night is already active must not overwrite or duplicate backup
        service.Apply([_tempRoot], createBackup: true);
        var secondBackups = Directory.GetFiles(ps7Dir, "Microsoft.PowerShell_profile.ps1.bak_*");
        Assert.Single(secondBackups);
    }

    [Fact]
    public void Apply_SkipsBackup_WhenCreateBackupIsFalse()
    {
        var ps7Dir = Path.Combine(_tempRoot, "PowerShell");
        Directory.CreateDirectory(ps7Dir);
        var ps7 = Path.Combine(ps7Dir, "Microsoft.PowerShell_profile.ps1");
        File.WriteAllText(ps7, "# Existing profile", Encoding.UTF8);

        var service = new ProfileThemeService();
        service.Apply([_tempRoot], createBackup: false);

        var backups = Directory.GetFiles(ps7Dir, "Microsoft.PowerShell_profile.ps1.bak_*");
        Assert.Empty(backups);
        Assert.Contains(ThemeDefinitions.ProfileMarker, File.ReadAllText(ps7, Encoding.UTF8));
    }

    [Fact]
    public void Restore_RestoresNewestBackup_OrDeletesProfileIfNoBackup()
    {
        var ps7Dir = Path.Combine(_tempRoot, "PowerShell");
        var ps5Dir = Path.Combine(_tempRoot, "WindowsPowerShell");
        Directory.CreateDirectory(ps7Dir);
        Directory.CreateDirectory(ps5Dir);

        var ps7 = Path.Combine(ps7Dir, "Microsoft.PowerShell_profile.ps1");
        var ps5 = Path.Combine(ps5Dir, "Microsoft.PowerShell_profile.ps1");

        var oldBackup = Path.Combine(ps7Dir, "Microsoft.PowerShell_profile.ps1.bak_20260101_000001");
        var newBackup = Path.Combine(ps7Dir, "Microsoft.PowerShell_profile.ps1.bak_20260102_000001");
        File.WriteAllText(oldBackup, "# Old backup", Encoding.UTF8);
        File.SetLastWriteTimeUtc(oldBackup, DateTime.UtcNow.AddMinutes(-10));
        File.WriteAllText(newBackup, "# Newest backup", Encoding.UTF8);
        File.SetLastWriteTimeUtc(newBackup, DateTime.UtcNow.AddMinutes(-1));

        var service = new ProfileThemeService();
        service.Apply([_tempRoot], createBackup: false);

        service.Restore([_tempRoot]);

        Assert.True(File.Exists(ps7));
        Assert.Equal("# Newest backup", File.ReadAllText(ps7, Encoding.UTF8));
        Assert.False(File.Exists(ps5));
    }

    [Fact]
    public void ProfileTemplate_SupportsPs51ReadLineAndAvoidsStartupErrors()
    {
        Assert.Contains("DefaultTokenColor", ThemeDefinitions.ProfileScriptContent);
        Assert.Contains("$supportedProps -contains 'PredictionSource'", ThemeDefinitions.ProfileScriptContent);
        Assert.Contains("Get-Variable -Name PSStyle -ErrorAction Ignore", ThemeDefinitions.ProfileScriptContent);
        Assert.Equal(1, ThemeDefinitions.ConsoleColorTableValues["VirtualTerminalLevel"]);
    }
}
