using Microsoft.Win32;
using TokyoNightInstaller.Models;
using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class ConsoleRegistryServiceTests : IDisposable
{
    private readonly string _scratchRootPath = $@"Software\TokyoNightInstallerTests\{Guid.NewGuid():N}";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_scratchRootPath, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Apply_WritesAll19Dwords_AndLiteralSystemRootSubkeys()
    {
        var service = new ConsoleRegistryService();
        var state = new InstallState();

        service.Apply(Registry.CurrentUser, _scratchRootPath, state);

        Assert.True(service.IsApplied(Registry.CurrentUser, _scratchRootPath));

        foreach (var relative in ThemeDefinitions.ConsoleSubkeys)
        {
            var fullPath = string.IsNullOrEmpty(relative) ? _scratchRootPath : $@"{_scratchRootPath}\{relative}";
            using var key = Registry.CurrentUser.OpenSubKey(fullPath);
            Assert.NotNull(key);

            foreach (var (name, expected) in ThemeDefinitions.ConsoleColorTableValues)
            {
                var actual = key!.GetValue(name);
                Assert.NotNull(actual);
                Assert.Equal(expected, Convert.ToInt32(actual));
            }
        }

        // Literal %SystemRoot% check: must not expand to C:\Windows
        var literalPath = $@"{_scratchRootPath}\%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe";
        using var literalKey = Registry.CurrentUser.OpenSubKey(literalPath);
        Assert.NotNull(literalKey);
    }

    [Fact]
    public void Apply_ThenRestore_RestoresPreExistingValues_AndDeletesNewlyCreatedKeys()
    {
        // Pre-populate base console key with existing custom ColorTable00
        using (var baseKey = Registry.CurrentUser.CreateSubKey(_scratchRootPath))
        {
            baseKey.SetValue("ColorTable00", 123, RegistryValueKind.DWord);
        }

        var service = new ConsoleRegistryService();
        var state = new InstallState();

        // First apply captures snapshot (123) and writes Tokyo Night (1971734)
        service.Apply(Registry.CurrentUser, _scratchRootPath, state);
        using (var baseKeyAfterFirst = Registry.CurrentUser.OpenSubKey(_scratchRootPath))
        {
            Assert.Equal(1971734, Convert.ToInt32(baseKeyAfterFirst!.GetValue("ColorTable00")));
        }

        // Second apply must NOT overwrite pre-install snapshot with 1971734
        service.Apply(Registry.CurrentUser, _scratchRootPath, state);
        Assert.Equal(123, state.ConsoleSnapshots[string.Empty].OriginalValues["ColorTable00"]);

        // Restore puts 123 back, removes newly added CursorColor on base key, and deletes newly created subkeys
        service.Restore(Registry.CurrentUser, _scratchRootPath, state);

        using var baseKeyRestored = Registry.CurrentUser.OpenSubKey(_scratchRootPath);
        Assert.NotNull(baseKeyRestored);
        Assert.Equal(123, Convert.ToInt32(baseKeyRestored!.GetValue("ColorTable00")));
        Assert.Null(baseKeyRestored.GetValue("CursorColor"));

        foreach (var relative in ThemeDefinitions.ConsoleSubkeys.Where(s => !string.IsNullOrEmpty(s)))
        {
            using var sub = Registry.CurrentUser.OpenSubKey($@"{_scratchRootPath}\{relative}");
            Assert.Null(sub);
        }
    }

    [Fact]
    public void Apply_ThenRestore_WhenRootKeyDidNotExistBefore_CleansRootKeyValuesAndKey()
    {
        var service = new ConsoleRegistryService();
        var state = new InstallState();

        service.Apply(Registry.CurrentUser, _scratchRootPath, state);
        service.Restore(Registry.CurrentUser, _scratchRootPath, state);

        using var rootAfter = Registry.CurrentUser.OpenSubKey(_scratchRootPath);
        Assert.Null(rootAfter);
    }
}
