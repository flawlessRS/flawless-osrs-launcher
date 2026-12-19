// SPDX-License-Identifier: MIT

using Microsoft.Win32;

namespace OpenAccountLauncher.Tests;

public class InstallerTests
{
    private static string Exe(TempFolder folder, string sub, params string[] siblings)
    {
        var dir = Directory.CreateDirectory(Path.Combine(folder.Path, sub)).FullName;
        var exe = Path.Combine(dir, "FlawlessOSRSLauncher.exe");
        File.WriteAllBytes(exe, []);
        foreach (var name in siblings) File.WriteAllBytes(Path.Combine(dir, name), []);
        return exe;
    }

    [Fact]
    public void Only_a_single_file_copy_installs_itself()
    {
        using var folder = new TempFolder();
        var single = Exe(folder, "one");
        var loose = Exe(folder, "two", "System.Private.CoreLib.dll");

        Assert.True(Installer.IsSingleFile(single));
        Assert.False(Installer.IsSingleFile(loose));
        Assert.True(Installer.ShouldSelfInstall(single, new Version(1, 0, 0), null));
        Assert.False(Installer.ShouldSelfInstall(loose, new Version(1, 0, 0), null));
    }

    [Fact]
    public void A_copy_installs_only_when_it_is_not_older_than_the_installed_one_and_not_the_installed_one_itself()
    {
        using var folder = new TempFolder();
        var exe = Exe(folder, "download");

        Assert.True(Installer.ShouldSelfInstall(exe, new Version(1, 2, 0), new Version(1, 1, 0)));
        Assert.True(Installer.ShouldSelfInstall(exe, new Version(1, 1, 0), new Version(1, 1, 0)));
        Assert.False(Installer.ShouldSelfInstall(exe, new Version(1, 0, 0), new Version(1, 1, 0)));
        Assert.False(Installer.ShouldSelfInstall(Installer.InstalledExe, new Version(9, 0, 0), null));
    }

    [Fact]
    public void The_apps_and_features_entry_is_written_under_the_current_user_only_and_the_uninstall_removes_everything()
    {
        using var folder = new TempFolder();
        var install = Directory.CreateDirectory(Path.Combine(folder.Path, "FlawlessOSRSLauncher")).FullName;
        var exe = Path.Combine(install, "FlawlessOSRSLauncher.exe");
        File.WriteAllBytes(exe, []);
        var desktop = Directory.CreateDirectory(Path.Combine(folder.Path, "desktop")).FullName;
        var menu = Directory.CreateDirectory(Path.Combine(folder.Path, "menu")).FullName;
        var other = Path.Combine(desktop, "Something else.lnk");
        File.WriteAllBytes(other, []);
        foreach (var d in new[] { desktop, menu }) File.WriteAllBytes(Path.Combine(d, Installer.ProductName + ".lnk"), []);
        var key = @"Software\FlawlessOSRSLauncherTests\" + Guid.NewGuid().ToString("N");
        try
        {
            Installer.RegisterUninstall(exe, new Version(1, 2, 3, 0), key);
            using (var entry = Registry.CurrentUser.OpenSubKey(key))
            {
                Assert.NotNull(entry);
                Assert.Equal("Flawless OSRS Launcher", entry.GetValue("DisplayName"));
                Assert.Equal("Flawless", entry.GetValue("Publisher"));
                Assert.Equal("1.2.3", entry.GetValue("DisplayVersion"));
                Assert.Equal(exe, entry.GetValue("DisplayIcon"));
                Assert.Equal("\"" + exe + "\" --uninstall", entry.GetValue("UninstallString"));
                Assert.Equal(1, entry.GetValue("NoModify"));
                Assert.Equal(1, entry.GetValue("NoRepair"));
            }
            string? scheduled = null;

            Assert.True(Installer.Uninstall(install, [desktop, menu], f => scheduled = f, key));

            Assert.Equal(install, scheduled);
            Assert.False(File.Exists(Path.Combine(desktop, Installer.ProductName + ".lnk")));
            Assert.False(File.Exists(Path.Combine(menu, Installer.ProductName + ".lnk")));
            Assert.True(File.Exists(other));
            Assert.Null(Registry.CurrentUser.OpenSubKey(key));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(@"Software\FlawlessOSRSLauncherTests", false); }
    }

    [Fact]
    public void Uninstall_refuses_to_delete_any_folder_that_is_not_the_install_folder()
    {
        using var folder = new TempFolder();
        string? scheduled = null;

        Assert.False(Installer.Uninstall(folder.Path, [], f => scheduled = f, @"Software\FlawlessOSRSLauncherTests\never"));
        Assert.False(Installer.Uninstall(Path.GetPathRoot(folder.Path), [], f => scheduled = f, @"Software\FlawlessOSRSLauncherTests\never"));

        Assert.Null(scheduled);
        Assert.True(Installer.IsUninstallRequest(["--Uninstall"]));
        Assert.False(Installer.IsUninstallRequest([]));
    }

    [Fact]
    public void The_updates_dialog_offers_uninstall_and_declining_the_question_changes_nothing()
    {
        var thread = new Thread(() =>
        {
            var called = 0;
            using var dialog = new UpdatesForm("1.0.0", null, () => called++);
            Assert.True(dialog.HasUninstallButton);
            dialog.Uninstall();
            Assert.Equal(1, called);
            using var without = new UpdatesForm("1.0.0");
            Assert.False(without.HasUninstallButton);
            using var folder = new TempFolder();
            using var form = new MainForm(new AccountStore(folder.Path), new ClientStore(folder.Path), new StubServer().Client(), _ => new(null, ""), _ => { }, q => false);
            form.Uninstall();
            Assert.False(form.Uninstalled);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }
}
