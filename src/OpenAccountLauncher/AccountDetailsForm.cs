// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

internal sealed class AccountDetailsForm : Form
{
    internal const int NameLimit = 40;
    internal const int NotesLimit = 500;

    private readonly TextBox _name = Brand.Field();
    private readonly TextBox _notes = Brand.Field();

    public AccountDetailsForm(string name, string notes)
    {
        Text = Strings.DetailsTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(480, 330);
        Brand.DarkTitleBar(this);

        _name.MaxLength = NameLimit;
        _name.Text = name;
        _notes.MaxLength = NotesLimit;
        _notes.Multiline = true;
        _notes.AcceptsReturn = true;
        _notes.ScrollBars = ScrollBars.Vertical;
        _notes.Text = notes.ReplaceLineEndings("\r\n");

        var save = Brand.Button(new Brand.BrandButton { Text = Strings.Save, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4), DialogResult = DialogResult.OK });
        Brand.Accent(save);
        var cancel = Brand.Button(new Brand.BrandButton { Text = Strings.Cancel, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4), DialogResult = DialogResult.Cancel });
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10, 8, 10, 8) };
        buttons.Controls.AddRange([cancel, save]);
        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(14, 10, 14, 0) };
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        table.Controls.Add(Caption(Strings.FieldAccountName), 0, 0);
        table.Controls.Add(_name, 0, 1);
        table.Controls.Add(Caption(Strings.FieldNotes), 0, 2);
        _notes.Dock = DockStyle.Fill;
        table.Controls.Add(_notes, 0, 3);
        Controls.Add(table);
        Controls.Add(buttons);
    }

    internal string AccountName => _name.Text.Trim();

    internal string Notes => _notes.Text.Replace("\r\n", "\n").Trim();

    internal int NameMax => _name.MaxLength;

    internal int NotesMax => _notes.MaxLength;

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, ForeColor = Brand.InkDim, Margin = new Padding(4, 8, 4, 2) };
}
