// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

internal sealed class CharacterPickerForm : Form
{
    private readonly List<(CheckBox Box, GameCharacter Character)> _boxes = [];
    private readonly CheckBox _all = Box(Strings.SelectAll);
    private readonly Button _add = new Brand.BrandButton { Text = Strings.Add, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) };
    private bool _syncing;

    public CharacterPickerForm(IReadOnlyList<GameCharacter> characters)
    {
        Text = Strings.PickTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(400, Math.Min(150 + 30 * characters.Count, 520));
        Brand.DarkTitleBar(this);

        var cancel = Brand.Button(new Brand.BrandButton { Text = Strings.Cancel, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4), DialogResult = DialogResult.Cancel });
        Brand.Button(_add);
        Brand.Accent(_add);
        _add.Click += (_, _) => DialogResult = DialogResult.OK;
        AcceptButton = _add;
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(10, 8, 10, 8) };
        buttons.Controls.AddRange([cancel, _add]);
        var help = new Label { Dock = DockStyle.Top, Height = 40, Text = Strings.PickHelp, ForeColor = Brand.InkDim, Padding = new Padding(14, 12, 14, 0) };
        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Brand.Panel, Padding = new Padding(14, 8, 14, 8)
        };
        list.Controls.Add(_all);
        for (var i = 0; i < characters.Count; i++)
        {
            var box = Box(MainForm.CharacterName(characters[i], i));
            box.Checked = true;
            box.CheckedChanged += (_, _) => Synchronise(box);
            _boxes.Add((box, characters[i]));
            list.Controls.Add(box);
        }
        _all.Checked = true;
        _all.CheckedChanged += (_, _) => Synchronise(_all);

        Controls.Add(list);
        Controls.Add(buttons);
        Controls.Add(help);
        Synchronise(null);
    }

    internal IReadOnlyList<string> Chosen => _boxes.Where(b => b.Box.Checked).Select(b => b.Character.Id).ToList();

    internal bool AddEnabled => _add.Enabled;

    internal void Tick(int index, bool on) => _boxes[index].Box.Checked = on;

    internal void TickAll(bool on) => _all.Checked = on;

    private void Synchronise(CheckBox? changed)
    {
        if (_syncing) return;
        _syncing = true;
        if (changed == _all) foreach (var (box, _) in _boxes) box.Checked = _all.Checked;
        else _all.Checked = _boxes.All(b => b.Box.Checked);
        _syncing = false;
        _add.Enabled = _boxes.Any(b => b.Box.Checked);
    }

    private static CheckBox Box(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = Brand.Ink, BackColor = Color.Transparent, Margin = new Padding(2, 4, 2, 4) };
}
