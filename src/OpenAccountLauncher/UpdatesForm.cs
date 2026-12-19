// SPDX-License-Identifier: MIT

using System.Diagnostics;

namespace OpenAccountLauncher;

internal sealed class UpdatesForm : Form
{
    private readonly string _page = Strings.UpdatesPage;
    private readonly Action<string> _open;
    private readonly Button? _download;
    private readonly Action? _uninstall;

    public UpdatesForm(string version, Action<string>? open = null, Action? uninstall = null)
    {
        _uninstall = uninstall;
        _open = open ?? OpenInBrowser;
        Text = Strings.UpdatesTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Brand.DarkTitleBar(this);

        var line = string.Format(Strings.UpdatesVersion, version) + (_page.Length > 0 ? "" : "\n\n" + Strings.UpdatesWhere);
        var message = new Label { Text = line, AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = Brand.Ink, Margin = new Padding(0, 0, 0, 14) };
        var close = Brand.Button(new Brand.BrandButton { Text = Strings.Close, AutoSize = true, Padding = new Padding(16, 5, 16, 5), Margin = new Padding(4), DialogResult = DialogResult.Cancel });
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0) };
        buttons.Controls.Add(close);
        if (_page.Length > 0)
        {
            _download = Brand.Button(new Brand.BrandButton { Text = Strings.OpenDownload, AutoSize = true, Padding = new Padding(16, 5, 16, 5), Margin = new Padding(4) });
            Brand.Accent(_download);
            _download.Click += (_, _) => OpenPage();
            buttons.Controls.Add(_download);
        }
        if (uninstall is not null)
        {
            var remove = Brand.Button(new Brand.BrandButton { Text = Strings.UninstallButton, AutoSize = true, Padding = new Padding(16, 5, 16, 5), Margin = new Padding(4) });
            remove.Click += (_, _) => Uninstall();
            buttons.Controls.Add(remove);
        }
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 12) };
        layout.Controls.Add(message);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        CancelButton = close;
    }

    internal bool HasPageButton => _download is not null;

    internal bool HasUninstallButton => _uninstall is not null;

    internal void Uninstall()
    {
        DialogResult = DialogResult.Cancel;
        _uninstall?.Invoke();
    }

    internal string MessageText => Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Label>().Single().Text;

    internal bool OpenPage()
    {
        if (!Uri.TryCreate(_page, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
        try
        {
            _open(uri.AbsoluteUri);
            return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }

    private static void OpenInBrowser(string link) =>
        Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })?.Dispose();
}
