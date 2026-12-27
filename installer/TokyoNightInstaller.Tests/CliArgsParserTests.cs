using TokyoNightInstaller.Services;
using Xunit;

namespace TokyoNightInstaller.Tests;

public sealed class CliArgsParserTests
{
    [Theory]
    [InlineData(new string[0], false, AppLaunchMode.Installer)]
    [InlineData(new string[0], true, AppLaunchMode.Manager)]
    [InlineData(new[] { "--install" }, false, AppLaunchMode.AutoInstall)]
    [InlineData(new[] { "--auto" }, true, AppLaunchMode.AutoInstall)]
    [InlineData(new[] { "--silent" }, false, AppLaunchMode.SilentInstall)]
    [InlineData(new[] { "--install", "--silent" }, true, AppLaunchMode.SilentInstall)]
    [InlineData(new[] { "--uninstall" }, true, AppLaunchMode.UninstallConfirm)]
    [InlineData(new[] { "--uninstall", "--silent" }, true, AppLaunchMode.SilentUninstall)]
    [InlineData(new[] { "--update" }, true, AppLaunchMode.SilentUpdate)]
    public void Parse_ReturnsExpectedLaunchMode(string[] args, bool isInstalled, AppLaunchMode expected)
    {
        var actual = CliArgsParser.Parse(args, isInstalled);
        Assert.Equal(expected, actual);
    }
}
