// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32;

namespace OpenAccountLauncher;

internal static class Installer
{
    internal const string ProductName = "Flawless OSRS Launcher";
    internal const string ExeName = "FlawlessOSRSLauncher.exe";

    internal static string InstallFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlawlessOSRSLauncher");

    internal static string InstalledExe => Path.Combine(InstallFolder, ExeName);

    internal static bool RunningInstalled(string runningExe) =>
        string.Equals(Path.GetFullPath(runningExe), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);

    internal const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FlawlessOSRSLauncher";

    internal static bool IsSingleFile(string exe)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(exe));
        return folder is not null && Directory.GetFiles(folder, "*.dll").Length == 0;
    }

    internal static bool ShouldSelfInstall(string runningExe, Version running, Version? installed) =>
        !RunningInstalled(runningExe) && IsSingleFile(runningExe) && (installed is null || running >= installed);

    internal static Version? InstalledVersion()
    {
        try
        {
            return File.Exists(InstalledExe) && Version.TryParse(FileVersionInfo.GetVersionInfo(InstalledExe).FileVersion, out var version) ? version : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static Version RunningVersion() => typeof(Installer).Assembly.GetName().Version ?? new Version(1, 0, 0);

    internal static bool IsUninstallRequest(IEnumerable<string> args) =>
        args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));

    internal static void RegisterUninstall(string exe, Version version, string key = UninstallKey)
    {
        try
        {
            using var entry = Registry.CurrentUser.CreateSubKey(key);
            entry.SetValue("DisplayName", ProductName);
            entry.SetValue("DisplayIcon", exe);
            entry.SetValue("DisplayVersion", version.ToString(3));
            entry.SetValue("Publisher", "Flawless");
            entry.SetValue("UninstallString", "\"" + exe + "\" --uninstall");
            entry.SetValue("NoModify", 1, RegistryValueKind.DWord);
            entry.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
    }

    internal static bool Uninstall(string? installFolder = null, IEnumerable<string>? shortcutFolders = null, Action<string>? scheduleDelete = null, string key = UninstallKey)
    {
        var folder = Path.GetFullPath(installFolder ?? InstallFolder).TrimEnd('\\');
        if (!Path.GetFileName(folder).Equals("FlawlessOSRSLauncher", StringComparison.OrdinalIgnoreCase)) return false;
        shortcutFolders ??= [Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.Programs)];
        foreach (var shortcutFolder in shortcutFolders)
        {
            if (string.IsNullOrEmpty(shortcutFolder)) continue;
            try { File.Delete(Path.Combine(shortcutFolder, ProductName + ".lnk")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        try { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException) { }
        (scheduleDelete ?? ScheduleDelete)(folder);
        return true;
    }

    private static void ScheduleDelete(string folder)
    {
        var info = new ProcessStartInfo("cmd.exe")
        {
            Arguments = "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + folder + "\"",
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden
        };
        using var process = Process.Start(info);
    }

    internal static bool InstallAndRelaunch(string runningExe)
    {
        if (RunningInstalled(runningExe))
        {
            EnsureShortcuts();
            RegisterUninstall(InstalledExe, RunningVersion());
            return false;
        }
        if (!ShouldSelfInstall(runningExe, RunningVersion(), InstalledVersion())) return false;
        try
        {
            Directory.CreateDirectory(InstallFolder);
            File.Copy(runningExe, InstalledExe, overwrite: true);
            EnsureShortcuts();
            RegisterUninstall(InstalledExe, RunningVersion());
            Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallFolder });
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or COMException)
        {
            return false;
        }
    }

    internal static void EnsureShortcuts()
    {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        foreach (var folder in new[] { desktop, startMenu })
        {
            if (folder.Length == 0 || !Directory.Exists(folder)) continue;
            var shortcut = Path.Combine(folder, ProductName + ".lnk");
            try { WriteShortcut(shortcut, InstalledExe, InstallFolder); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException) { }
        }
    }

    internal static void WriteShortcut(string shortcut, string target, string workingDirectory)
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            link.SetPath(target);
            link.SetWorkingDirectory(workingDirectory);
            link.SetIconLocation(target, 0);
            link.SetDescription(ProductName);
            ((IPersistFile)link).Save(shortcut, true);
        }
        finally { Marshal.ReleaseComObject(link); }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink { }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr findData, uint flags);
        void GetIDList(out IntPtr idList);
        void SetIDList(IntPtr idList);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder dir, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out short hotkey);
        void SetHotkey(short hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int size, out int icon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int icon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);
        void Resolve(IntPtr window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
