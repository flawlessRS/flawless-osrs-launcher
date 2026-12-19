// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

internal static class Program
{
    internal static string DataFolder =>
        Installer.InstallFolder;

    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (Installer.IsUninstallRequest(args))
        {
            if (ConfirmForm.Ask(null, Strings.UninstallQuestion)) Installer.Uninstall();
            return;
        }
        if (Installer.InstallAndRelaunch(Environment.ProcessPath ?? Application.ExecutablePath)) return;
        using var single = new Mutex(true, "OpenAccountLauncher.SingleWindow", out var first);
        if (!first)
        {
            ConfirmForm.Tell(null, Strings.AlreadyOpen);
            return;
        }
        SignInForm.RemoveLeftoverBrowserFolders(DataFolder);
        var sessions = SessionClient.CreateDefault();
        Application.Run(new MainForm(new AccountStore(DataFolder), new ClientStore(DataFolder), sessions,
            owner => SignInForm.Run(owner, sessions, DataFolder), GameLauncher.Start));
    }
}
