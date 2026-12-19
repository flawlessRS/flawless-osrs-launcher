// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

internal sealed class ClientEditForm : Form
{
    private readonly ClientEntry? _existing;
    private readonly IReadOnlyList<ClientEntry> _others;
    private readonly TextBox _name = Brand.Field();
    private readonly TextBox _path = Brand.Field();
    private readonly TextBox _arguments = Brand.Field();
    private readonly Label _error = new() { AutoSize = true, ForeColor = Brand.Cyan, Margin = new Padding(4, 6, 4, 6) };

    public ClientEditForm(ClientEntry? existing, IEnumerable<ClientEntry> others)
    {
        _existing = existing;
        _others = others.ToList();

        Text = Strings.ClientEditTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(580, 210);
        Brand.DarkTitleBar(this);

        var browse = Brand.Button(new Brand.BrandButton { Text = Strings.Browse, AutoSize = true, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(4) });
        var save = Brand.Button(new Brand.BrandButton { Text = Strings.Save, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) });
        var cancel = Brand.Button(new Brand.BrandButton { Text = Strings.Cancel, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4), DialogResult = DialogResult.Cancel });
        Brand.Accent(save);
        browse.Click += (_, _) => Browse();
        save.Click += (_, _) => { if (TryAccept()) DialogResult = DialogResult.OK; };
        AcceptButton = save;
        CancelButton = cancel;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(12) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.Controls.Add(Caption(Strings.FieldName), 0, 0);
        table.Controls.Add(_name, 1, 0);
        table.SetColumnSpan(_name, 2);
        table.Controls.Add(Caption(Strings.FieldPath), 0, 1);
        table.Controls.Add(_path, 1, 1);
        table.Controls.Add(browse, 2, 1);
        table.Controls.Add(Caption(Strings.FieldArguments), 0, 2);
        table.Controls.Add(_arguments, 1, 2);
        table.SetColumnSpan(_arguments, 2);
        table.Controls.Add(_error, 1, 3);
        table.SetColumnSpan(_error, 2);
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([cancel, save]);
        table.Controls.Add(buttons, 0, 4);
        table.SetColumnSpan(buttons, 3);
        Controls.Add(table);

        if (existing is not null) Fill(existing.Name, existing.Path, existing.Arguments);
    }

    internal ClientEntry? Result { get; private set; }

    internal string ErrorText => _error.Text;

    internal void Fill(string name, string path, string arguments)
    {
        _name.Text = name;
        _path.Text = path;
        _arguments.Text = arguments;
    }

    internal bool TryAccept()
    {
        var entry = new ClientEntry(_name.Text.Trim(), _path.Text.Trim().Trim('"'), _arguments.Text.Trim());
        var problem = ClientStore.Check(entry, _others);
        _error.Text = problem ?? "";
        if (problem is not null) return false;
        Result = entry with { Trusted = _existing?.Trusted ?? "" };
        return true;
    }

    private void Browse()
    {
        var typed = Path.GetDirectoryName(_path.Text.Trim().Trim('"'));
        var runeLite = Path.GetDirectoryName(GameLauncher.DefaultClientPath);
        using var dialog = new OpenFileDialog { Title = Strings.ClientPickerTitle, Filter = Strings.ClientPickerFilter, CheckFileExists = true };
        if (!string.IsNullOrEmpty(typed) && Directory.Exists(typed)) dialog.InitialDirectory = typed;
        else if (!string.IsNullOrEmpty(runeLite) && Directory.Exists(runeLite)) dialog.InitialDirectory = runeLite;
        if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.FileName;
    }

    private static Label Caption(string text) => new() { Text = text, AutoSize = true, ForeColor = Brand.InkDim, Anchor = AnchorStyles.Left, Margin = new Padding(4, 8, 8, 8) };
}

internal sealed class ClientsForm : Form
{
    private readonly Func<ClientSet, bool> _persist;
    private readonly Func<string, bool>? _confirm;
    private ClientSet _set;
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
        HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None
    };
    private readonly Button _add = NewButton(Strings.Add);
    private readonly Button _edit = NewButton(Strings.Edit);
    private readonly Button _remove = NewButton(Strings.Remove);

    public ClientsForm(ClientSet set, Func<ClientSet, bool> persist, Func<string, bool>? confirm = null)
    {
        _set = set;
        _persist = persist;
        _confirm = confirm;

        Text = Strings.ClientsTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(680, 520);
        Brand.DarkTitleBar(this);

        _list.BackColor = Brand.Panel;
        _list.ForeColor = Brand.Ink;
        _list.OwnerDraw = true;
        _list.DrawColumnHeader += Brand.DrawHeader;
        _list.DrawItem += (_, e) => e.DrawDefault = true;
        _list.DrawSubItem += (_, e) => e.DrawDefault = true;
        _list.Columns.Add(Strings.ColumnClientName, 140);
        _list.Columns.Add(Strings.ColumnClientPath, 300);
        _list.Columns.Add(Strings.ColumnClientArguments, 200);
        _list.Resize += (_, _) => Brand.FillLastColumn(_list);
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.ItemActivate += (_, _) => EditClient();

        var close = NewButton(Strings.Close);
        close.DialogResult = DialogResult.OK;
        CancelButton = close;
        _add.Click += (_, _) => AddClient();
        _edit.Click += (_, _) => EditClient();
        _remove.Click += (_, _) => RemoveSelected();
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, Padding = new Padding(10, 8, 10, 8), BackColor = Brand.Ground };
        buttons.Controls.AddRange([_add, _edit, _remove, close]);

        var help = new Label
        {
            Dock = DockStyle.Top, Height = 262, BackColor = Brand.Panel, ForeColor = Brand.InkDim, Font = Brand.Body(9.5f),
            Padding = new Padding(14, 10, 14, 10), Text = string.Format(Strings.ClientsHelp, Brand.ShortPath(GameLauncher.DefaultClientPath))
        };

        Controls.Add(_list);
        Controls.Add(buttons);
        Controls.Add(help);
        Fill();
    }

    internal ClientSet Set => _set;

    internal IReadOnlyList<string> Rows => _list.Items.Cast<ListViewItem>().Select(item => item.Text).ToList();

    internal string HelpText => Controls.OfType<Label>().Single().Text;

    internal void SelectRow(int index) => _list.Items[index].Selected = true;

    internal void RemoveSelected()
    {
        if (Selected() is not { } client) return;
        var question = string.Format(Strings.ClientRemoveQuestion, client.Name);
        if (!(_confirm ?? Confirm)(question)) return;
        Apply(_set.Remove(client.Name));
    }

    private void AddClient()
    {
        using var edit = new ClientEditForm(null, _set.Clients);
        if (edit.ShowDialog(this) == DialogResult.OK && edit.Result is { } entry) Apply(_set.Add(entry));
    }

    private void EditClient()
    {
        if (Selected() is not { } old) return;
        using var edit = new ClientEditForm(old, _set.Clients.Where(c => !ReferenceEquals(c, old)));
        if (edit.ShowDialog(this) == DialogResult.OK && edit.Result is { } entry) Apply(_set.Replace(old.Name, entry));
    }

    private void Apply(ClientSet next)
    {
        if (!_persist(next)) return;
        _set = next;
        Fill();
    }

    private void Fill()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var client in _set.Clients)
        {
            var item = new ListViewItem(client.Name) { Tag = client };
            item.SubItems.Add(Brand.ShortPath(client.Path));
            item.SubItems.Add(client.Arguments);
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        UpdateButtons();
    }

    private ClientEntry? Selected() => _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as ClientEntry : null;

    private void UpdateButtons()
    {
        var selected = _list.SelectedItems.Count == 1;
        _edit.Enabled = selected;
        _remove.Enabled = selected;
    }

    private bool Confirm(string question) =>
        ConfirmForm.Ask(this, question);

    private static Button NewButton(string text) => Brand.Button(new Brand.BrandButton { Text = text, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) });
}
