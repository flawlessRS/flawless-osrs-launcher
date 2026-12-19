// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

internal sealed class ConfirmForm : Form
{
    internal Button Yes { get; } = Brand.Button(new Brand.BrandButton { Text = Strings.Yes, AutoSize = true, Padding = new Padding(16, 5, 16, 5), Margin = new Padding(4), DialogResult = DialogResult.Yes });
    internal Button No { get; } = Brand.Button(new Brand.BrandButton { Text = Strings.No, AutoSize = true, Padding = new Padding(16, 5, 16, 5), Margin = new Padding(4), DialogResult = DialogResult.No });

    private ConfirmForm(string text, bool question)
    {
        Text = Strings.AppTitle;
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

        var message = new Label { Text = text, AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = Brand.Ink, Margin = new Padding(0, 0, 0, 14) };
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0) };
        if (question)
        {
            Brand.Accent(Yes);
            buttons.Controls.AddRange([No, Yes]);
        }
        else
        {
            No.Text = Strings.Ok;
            buttons.Controls.Add(No);
        }
        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(20, 18, 20, 12) };
        layout.Controls.Add(message);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        AcceptButton = No;
        CancelButton = No;
        ActiveControl = No;
    }

    internal static bool Ask(IWin32Window? owner, string text)
    {
        using var dialog = new ConfirmForm(text, true);
        return dialog.ShowDialog(owner) == DialogResult.Yes;
    }

    internal static void Tell(IWin32Window? owner, string text)
    {
        using var dialog = new ConfirmForm(text, false);
        dialog.ShowDialog(owner);
    }

    internal static ConfirmForm ForTest(string text, bool question) => new(text, question);
}
