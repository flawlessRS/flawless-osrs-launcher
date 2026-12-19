// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpenAccountLauncher;

internal static class ReportBuilder
{
    private const string Hidden = "[hidden]";

    internal static string Template(string appVersion, string windows, string? clientName, IEnumerable<string> recent)
    {
        var lines = recent.ToList();
        return string.Join("\n",
            Strings.ReportHappened,
            "",
            Strings.ReportExpected,
            "",
            Strings.ReportSteps,
            "",
            "",
            string.Format(Strings.ReportApp, appVersion),
            string.Format(Strings.ReportWindows, windows),
            string.Format(Strings.ReportClient, clientName ?? Strings.ReportNoClient),
            "",
            Strings.ReportRecent,
            lines.Count == 0 ? Strings.ReportNoMessages : string.Join("\n", lines.Select(l => "- " + l)));
    }

    internal static string Clean(string text, IEnumerable<string> secrets, IEnumerable<string>? names = null)
    {
        var hide = secrets.Append(Environment.UserName).Where(s => s.Length >= 4).OrderByDescending(s => s.Length);
        foreach (var secret in hide) text = text.Replace(secret, Hidden, StringComparison.OrdinalIgnoreCase);
        foreach (var name in (names ?? []).Where(n => n.Length > 0).OrderByDescending(n => n.Length))
        {
            text = name.Length >= 4
                ? text.Replace(name, Hidden, StringComparison.OrdinalIgnoreCase)
                : System.Text.RegularExpressions.Regex.Replace(text, @"(?<![\p{L}\p{N}])" + System.Text.RegularExpressions.Regex.Escape(name) + @"(?![\p{L}\p{N}])", Hidden, System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        }
        return Brand.ShortPath(text.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed class ReportForm : Form
{
    private readonly Func<string, string> _clean;
    private readonly TextBox _text = Brand.Field();
    private readonly Label _done = new() { AutoSize = true, ForeColor = Brand.Cyan, Margin = new Padding(8, 12, 4, 4) };
    private readonly string _link = Strings.DiscordLink;
    private readonly Action<string> _open;

    public ReportForm(string template, Func<string, string> clean, Action<string>? open = null)
    {
        _clean = clean;
        _open = open ?? OpenInBrowser;
        Text = Strings.ReportTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(620, 560);
        Brand.DarkTitleBar(this);

        var help = new Label
        {
            Dock = DockStyle.Top, Height = 78, ForeColor = Brand.InkDim, BackColor = Brand.Panel, Padding = new Padding(14, 10, 14, 6),
            Text = Strings.ReportNothingSent + "\n\n" + Strings.ReportHowTo
        };
        _text.Dock = DockStyle.Fill;
        _text.Multiline = true;
        _text.ScrollBars = ScrollBars.Vertical;
        _text.AcceptsReturn = true;
        _text.Text = template.ReplaceLineEndings("\r\n");
        var holder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 10, 4) };
        holder.Controls.Add(_text);

        var copy = Brand.Button(new Brand.BrandButton { Text = Strings.ReportCopy, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) });
        Brand.Accent(copy);
        var close = Brand.Button(new Brand.BrandButton { Text = Strings.Close, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4), DialogResult = DialogResult.Cancel });
        copy.Click += (_, _) => Copy();
        CancelButton = close;
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10, 8, 10, 8) };
        buttons.Controls.Add(copy);
        if (_link.Length > 0)
        {
            var discord = Brand.Button(new Brand.BrandButton { Text = Strings.OpenDiscord, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) });
            discord.Click += (_, _) => OpenDiscord();
            buttons.Controls.Add(discord);
        }
        buttons.Controls.AddRange([close, _done]);

        Controls.Add(holder);
        Controls.Add(buttons);
        Controls.Add(help);
        _text.Select(Strings.ReportHappened.Length, 0);
    }

    internal string ReportText => _text.Text;

    internal bool HasLinkButton => Find(this).Any(b => b.Text == Strings.OpenDiscord);

    internal string CleanedText => _clean(_text.Text);

    internal void Type(string text) => _text.Text = text;

    internal bool Copy()
    {
        try
        {
            Clipboard.SetText(CleanedText);
            _done.Text = Strings.ReportCopied;
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    internal bool OpenDiscord()
    {
        if (!Uri.TryCreate(_link, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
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

    private static IEnumerable<Button> Find(Control root) =>
        root.Controls.Cast<Control>().SelectMany(c => c is Button b ? [b] : Find(c));
}
