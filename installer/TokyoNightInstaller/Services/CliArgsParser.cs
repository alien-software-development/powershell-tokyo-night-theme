namespace TokyoNightInstaller.Services;

public enum AppLaunchMode
{
    Installer,
    AutoInstall,
    SilentInstall,
    Manager,
    UninstallConfirm,
    SilentUninstall,
    SilentUpdate
}

public static class CliArgsParser
{
    public static AppLaunchMode Parse(string[] args, bool isInstalled)
    {
        var hasInstall = false;
        var hasUninstall = false;
        var hasSilent = false;
        var hasUpdate = false;

        foreach (var raw in args)
        {
            var arg = raw.Trim();
            if (string.Equals(arg, "--install", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "/install", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(arg, "--auto", StringComparison.OrdinalIgnoreCase))
            {
                hasInstall = true;
            }
            else if (string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(arg, "/uninstall", StringComparison.OrdinalIgnoreCase))
            {
                hasUninstall = true;
            }
            else if (string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(arg, "/silent", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(arg, "-Quiet", StringComparison.OrdinalIgnoreCase))
            {
                hasSilent = true;
            }
            else if (string.Equals(arg, "--update", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(arg, "/update", StringComparison.OrdinalIgnoreCase))
            {
                hasUpdate = true;
            }
        }

        if (hasUninstall)
        {
            return hasSilent ? AppLaunchMode.SilentUninstall : AppLaunchMode.UninstallConfirm;
        }

        if (hasUpdate)
        {
            return AppLaunchMode.SilentUpdate;
        }

        if (hasSilent)
        {
            return AppLaunchMode.SilentInstall;
        }

        if (hasInstall)
        {
            return AppLaunchMode.AutoInstall;
        }

        return isInstalled ? AppLaunchMode.Manager : AppLaunchMode.Installer;
    }
}
