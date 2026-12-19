// SPDX-License-Identifier: MIT

using System.ComponentModel;
using System.Diagnostics;

namespace OpenAccountLauncher;

internal sealed record SignInResult(Account? Account, string Message);

internal enum StatusTone { Ok, Busy, Error }

internal sealed class MainForm : Form
{
    private readonly AccountStore _store;
    private readonly ClientStore _clients;
    private ClientSet _set;
    private readonly SessionClient _sessions;
    private readonly Func<IWin32Window, SignInResult> _signIn;
    private readonly Action<ProcessStartInfo> _start;
    private readonly Func<string, bool> _confirm;

    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true,
        HideSelection = false, HeaderStyle = ColumnHeaderStyle.Clickable, AllowColumnReorder = true, BorderStyle = BorderStyle.None
    };
    private readonly Button _add = NewButton(Strings.AddAccount);
    private readonly Button _play = NewButton(Strings.Play);
    private readonly Button _remove = NewButton(Strings.RemoveAccount);
    private readonly Button _manage = NewButton(Strings.ChooseClient);
    private readonly Label _clientLabel = new() { Text = Strings.ClientBoxLabel, AutoSize = true, ForeColor = Brand.InkDim, Margin = new Padding(14, 13, 2, 4) };
    private readonly ComboBox _clientBox = new Brand.DarkComboBox { Width = 160, Margin = new Padding(4) };
    private readonly Label _clientLine = new() { Dock = DockStyle.Bottom, Height = 28, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 8, 0), AutoEllipsis = true };
    private readonly ToolStripStatusLabel _dot = new() { Text = "\u25CF", Margin = new Padding(8, 3, 0, 2) };
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _howTo = new() { Dock = DockStyle.Fill, Text = Strings.HowTo, TextAlign = ContentAlignment.MiddleCenter, BackColor = Brand.Panel, ForeColor = Brand.InkDim, Font = Brand.Body(11f) };
    private readonly Func<string, bool>? _injectedConfirm;
    private readonly Func<IWin32Window, IReadOnlyList<GameCharacter>, IReadOnlyList<string>?> _pick;
    private readonly ColumnLayoutStore _columns;
    private readonly Func<IWin32Window, string, string, (string Name, string Notes)?> _details;
    private readonly System.Windows.Forms.Timer _columnTimer = new() { Interval = 600 };
    private readonly Queue<string> _history = new();
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly FlowLayoutPanel _buttonRow;
    private bool _busy;

    public MainForm(AccountStore store, ClientStore clients, SessionClient sessions,
        Func<IWin32Window, SignInResult> signIn, Action<ProcessStartInfo> start, Func<string, bool>? confirm = null,
        Func<IWin32Window, IReadOnlyList<GameCharacter>, IReadOnlyList<string>?>? pick = null,
        Func<IWin32Window, string, string, (string Name, string Notes)?>? details = null)
    {
        _details = details ?? ShowDetails;
        _store = store;
        _clients = clients;
        _set = clients.Load();
        _injectedConfirm = confirm;
        _pick = pick ?? ShowPicker;
        _columns = new ColumnLayoutStore(Path.GetDirectoryName(clients.FilePath) ?? "");
        _sessions = sessions;
        _signIn = signIn;
        _start = start;
        _confirm = confirm ?? Confirm;

        Text = Strings.AppTitle;
        Font = Brand.Body(10f);
        Icon = Brand.AppIcon(32);
        BackColor = Brand.Ground;
        ForeColor = Brand.Ink;
        ClientSize = new Size(920, 520);
        StartPosition = FormStartPosition.CenterScreen;
        Brand.DarkTitleBar(this);

        _list.BackColor = Brand.Panel;
        _list.ForeColor = Brand.Ink;
        _list.OwnerDraw = true;
        _list.SmallImageList = new ImageList { ImageSize = new Size(1, 28) };
        _list.DrawColumnHeader += Brand.DrawHeader;
        _list.DrawItem += (_, _) => { };
        _list.DrawSubItem += Brand.DrawRow;
        _list.Columns.Add(Strings.ColumnCharacter, 300);
        _list.Columns.Add(Strings.ColumnAccount, 150).Tag = Brand.PillColumn;
        _list.Columns.Add(Strings.ColumnNotes, 200).Tag = Brand.NotesColumn;
        _list.Columns.Add(Strings.ColumnSignedIn, 170);
        RestoreColumns();
        _list.Resize += (_, _) => Brand.FillLastColumn(_list);
        _columnTimer.Tick += (_, _) => SaveColumns();
        _list.ColumnReordered += (_, _) => { _columnTimer.Stop(); _columnTimer.Start(); };
        _list.ColumnWidthChanged += (_, _) => { _columnTimer.Stop(); _columnTimer.Start(); };
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.ItemActivate += async (_, _) => await PlayAsync();
        var rowMenu = new ContextMenuStrip { BackColor = Brand.Panel, ForeColor = Brand.Ink, ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer(new Brand.MenuColors()) };
        rowMenu.Items.Add(Strings.Play, null, async (_, _) => await PlayAsync());
        rowMenu.Items.Add(Strings.MenuDetails, null, (_, _) => EditDetails());
        rowMenu.Items.Add(Strings.RemoveAccount, null, (_, _) => RemoveAccount());
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.F2) return;
            e.Handled = true;
            EditDetails();
        };
        _list.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || _busy || _list.GetItemAt(e.X, e.Y) is not { } hit) return;
            if (!hit.Selected) SelectRow(hit.Index);
            rowMenu.Items[0].Enabled = _list.SelectedItems.Count == 1;
            rowMenu.Show(_list, e.Location);
        };

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(10, 8, 10, 8), BackColor = Brand.Ground };
        Brand.Accent(_play);
        buttons.Controls.AddRange([_add, _play, _remove, _clientLabel, _clientBox, _manage]);
        _add.Click += (_, _) => AddAccount();
        _play.Click += async (_, _) => await PlayAsync();
        _remove.Click += (_, _) => RemoveAccount();
        _manage.Click += (_, _) => ManageClients();
        _clientBox.SelectionChangeCommitted += (_, _) => { if (_clientBox.SelectedItem is string name) ChooseClient(name); };

        _clientLine.BackColor = Brand.Ground;
        _clientLine.ForeColor = Brand.InkDim;
        _clientLine.Font = Brand.Mono(9f);
        var statusBar = new StatusStrip { SizingGrip = false, BackColor = Brand.Chrome, ForeColor = Brand.InkDim, Renderer = new ToolStripProfessionalRenderer(new Brand.StripColors()) };
        statusBar.Items.AddRange([_dot, _status]);

        Controls.Add(_howTo);
        Controls.Add(_list);
        Controls.Add(_clientLine);
        Controls.Add(buttons);
        Controls.Add(Brand.Header(ReportProblem, CheckUpdates));
        Controls.Add(statusBar);

        buttons.WrapContents = false;
        _buttonRow = buttons;
        FitMinimum();

        ShowAccounts(_store.Load());
        ShowClient();
        SetStatus(_store.LastLoadFailed ? Strings.StoreUnreadable : _list.Items.Count == 0 ? Strings.NoAccounts : Strings.Ready, _store.LastLoadFailed ? StatusTone.Error : StatusTone.Ok);
    }

    internal string StatusText => _status.Text ?? "";
    internal IReadOnlyList<string> Rows => _list.Items.Cast<ListViewItem>().Select(item => item.Text).ToList();

    internal void SelectRow(int index)
    {
        _list.SelectedItems.Clear();
        _list.Items[index].Selected = true;
    }

    internal void SelectRows(params int[] indexes)
    {
        _list.SelectedItems.Clear();
        foreach (var index in indexes) _list.Items[index].Selected = true;
    }

    internal void AddAccount(string? renewingCharacter = null)
    {
        var result = _signIn(this);
        if (result.Account is null)
        {
            SetStatus(result.Message, StatusTone.Error);
            return;
        }
        if (result.Account.Characters.Count == 0)
        {
            SetStatus(Strings.NoCharactersYet, StatusTone.Error);
            return;
        }
        if (renewingCharacter is not null && !result.Account.Characters.Any(c => c.Id == renewingCharacter))
        {
            SetStatus(Strings.DifferentAccount, StatusTone.Error);
            return;
        }
        var account = result.Account;
        foreach (var character in account.Characters) if (character.Name.Length > 0) _names.Add(character.Name);
        var ids = account.Characters.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var existing = _store.Load().FirstOrDefault(a => a.Characters.Any(c => ids.Contains(c.Id)));
        account = account with { Name = existing?.Name ?? "", Notes = existing?.Notes ?? "" };
        if (renewingCharacter is not null) account = account with { ChosenIds = existing?.ChosenIds };
        else if (account.Characters.Count >= 2)
        {
            var chosen = _pick(this, account.Characters);
            if (chosen is null || chosen.Count == 0)
            {
                SetStatus(Strings.PickCancelled);
                return;
            }
            account = account with { ChosenIds = chosen.Count == account.Characters.Count ? null : chosen };
        }
        if (!TrySave(() => ShowAccounts(_store.Upsert(account)), Strings.SaveFailed)) return;
        SetStatus(string.Format(Strings.AccountSaved, account.Visible.Count));
    }

    internal void EditDetails()
    {
        var accounts = _list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<Row>().Select(r => r.Account).DistinctBy(a => a.Key).ToList();
        if (accounts.Count != 1)
        {
            SetStatus(accounts.Count == 0 ? Strings.SelectCharacter : Strings.PickOneAccount);
            return;
        }
        var account = accounts[0];
        if (_details(this, account.Name, account.Notes) is not { } chosen) return;
        var updated = account with { Name = chosen.Name, Notes = chosen.Notes };
        if (!TrySave(() => ShowAccounts(_store.Upsert(updated)), Strings.SaveFailed)) return;
        SetStatus(Strings.DetailsSaved);
    }

    private (string Name, string Notes)? ShowDetails(IWin32Window owner, string name, string notes)
    {
        using var dialog = new AccountDetailsForm(name, notes);
        return dialog.ShowDialog(owner) == DialogResult.OK ? (dialog.AccountName, dialog.Notes) : null;
    }

    internal void SaveColumns()
    {
        _columnTimer.Stop();
        _columns.Save(_list.Columns.Cast<ColumnHeader>().Select(c => new ColumnState(c.DisplayIndex, c.Width)).ToList());
    }

    private void RestoreColumns()
    {
        if (_columns.Load(_list.Columns.Count) is not { } saved) return;
        for (var i = 0; i < saved.Count; i++) _list.Columns[i].Width = saved[i].Width;
        foreach (var index in Enumerable.Range(0, saved.Count).OrderBy(i => saved[i].Display)) _list.Columns[index].DisplayIndex = saved[index].Display;
    }

    private IReadOnlyList<string>? ShowPicker(IWin32Window owner, IReadOnlyList<GameCharacter> characters)
    {
        using var dialog = new CharacterPickerForm(characters);
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Chosen : null;
    }

    private void FitMinimum() =>
        MinimumSize = SizeFromClientSize(new Size(_buttonRow.GetPreferredSize(Size.Empty).Width, 360));

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        FitMinimum();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        FitMinimum();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!Uninstalled) SaveColumns();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _columnTimer.Dispose();
        base.Dispose(disposing);
    }

    internal async Task PlayAsync()
    {
        if (_busy) return;
        if (Selected() is not { } row)
        {
            SetStatus(Strings.SelectCharacter);
            return;
        }
        var name = row.Item.Text;
        SetBusy(true);
        try
        {
            var client = _set.Current;
            if (client is not null && File.Exists(client.Path) && !ClientStore.IsTrusted(client))
            {
                if (!_confirm(string.Format(Strings.OtherClient, Brand.ShortPath(client.Path) + (client.Arguments.Length > 0 ? " " + client.Arguments : ""))))
                {
                    SetStatus(Strings.NothingStarted);
                    return;
                }
                client = ClientStore.WithTrust(client);
                ApplyClients(_set.Replace(client.Name, client));
            }
            SetStatus(string.Format(Strings.CheckingSession, name), StatusTone.Busy);
            var result = await GameLauncher.PlayAsync(_sessions, row.Account, row.Character, client, _start, CancellationToken.None);
            switch (result.Outcome)
            {
                case PlayOutcome.Started:
                    if (result.Characters is { } current && !current.SequenceEqual(row.Account.Characters))
                    {
                        if (!TrySave(() => ShowAccounts(_store.Upsert(row.Account with { Characters = current })), Strings.RefreshFailed)) return;
                        var updated = current.First(c => c.Id == row.Character.Id);
                        if (updated.Name.Length > 0) name = updated.Name;
                    }
                    SetStatus(string.Format(Strings.Started, name));
                    break;
                case PlayOutcome.ClientNotTrusted:
                    SetStatus(Strings.NothingStarted);
                    break;
                case PlayOutcome.ClientMissing:
                    SetStatus(Strings.ClientMissing, StatusTone.Error);
                    break;
                case PlayOutcome.SessionExpired:
                    SetStatus(Strings.SessionExpired, StatusTone.Error);
                    if (_confirm(string.Format(Strings.ExpiredQuestion, name))) AddAccount(row.Character.Id);
                    break;
            }
        }
        catch (SignInException ex)
        {
            SetStatus(ex.Message, StatusTone.Error);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            SetStatus(Strings.CouldNotStart, StatusTone.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    internal void RemoveAccount()
    {
        var accounts = _list.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).OfType<Row>().Select(r => r.Account)
            .DistinctBy(a => a.Key).ToList();
        if (accounts.Count == 0)
        {
            SetStatus(Strings.SelectCharacter);
            return;
        }
        var names = string.Join(", ", accounts.SelectMany(a => a.Visible.Select((c, i) => CharacterName(c, i))));
        if (!_confirm(string.Format(Strings.RemoveQuestion, names))) return;
        var keys = accounts.Select(a => a.Key).ToList();
        if (!TrySave(() => ShowAccounts(_store.Remove(keys)), Strings.SaveFailed)) return;
        SetStatus(Strings.Removed);
    }

    internal void ManageClients()
    {
        using var dialog = new ClientsForm(_set, ApplyClients, _injectedConfirm);
        dialog.ShowDialog(this);
    }

    internal bool ChooseClient(string name) => ApplyClients(_set.Select(name));

    internal bool ApplyClients(ClientSet next)
    {
        next = next with { Selected = next.Current?.Name };
        if (!TrySave(() => _clients.Save(next), Strings.SaveFailed)) return false;
        _set = next;
        ShowClient();
        return true;
    }

    internal ClientSet Clients => _set;

    private bool TrySave(Action save, string failure)
    {
        try { save(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            SetStatus(failure, StatusTone.Error);
            return false;
        }
    }

    private void ShowAccounts(IReadOnlyList<Account> accounts)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        for (var number = 0; number < accounts.Count; number++)
        {
            var account = accounts[number];
            foreach (var character in account.Characters) if (character.Name.Length > 0) _names.Add(character.Name);
            var visible = account.Visible;
            for (var i = 0; i < account.Characters.Count; i++)
            {
                if (!visible.Contains(account.Characters[i])) continue;
                var item = new ListViewItem(CharacterName(account.Characters[i], i)) { Tag = new Row(account, account.Characters[i]) };
                item.SubItems.Add(account.ShownName.Length > 0 ? account.ShownName : string.Format(Strings.AccountNumber, number + 1));
                item.SubItems.Add(account.Notes.ReplaceLineEndings(" "));
                item.SubItems.Add(account.SignedInAt.ToLocalTime().ToString("d"));
                _list.Items.Add(item);
            }
        }
        _list.EndUpdate();
        _howTo.Visible = _list.Items.Count == 0;
        _howTo.BringToFront();
        UpdateButtons();
    }

    private void ShowClient()
    {
        _clientBox.Items.Clear();
        _clientBox.Items.AddRange(_set.Clients.Select(c => (object)c.Name).ToArray());
        _clientBox.SelectedItem = _set.Current?.Name;
        var path = _set.Current?.Path;
        _clientLine.Text = string.Format(Strings.ClientLine, path is not null && File.Exists(path) ? Brand.ShortPath(path) : Strings.ClientNotFound);
    }

    private (ListViewItem Item, Account Account, GameCharacter Character)? Selected() =>
        _list.SelectedItems.Count == 1 && _list.SelectedItems[0].Tag is Row row ? (_list.SelectedItems[0], row.Account, row.Character) : null;

    internal static string CharacterName(GameCharacter character, int index) =>
        character.Name.Length > 0 ? character.Name : string.Format(Strings.UnnamedCharacter, index + 1);

    private bool Confirm(string question) =>
        ConfirmForm.Ask(this, question);

    internal StatusTone Tone { get; private set; }

    private void SetStatus(string text, StatusTone tone = StatusTone.Ok)
    {
        Tone = tone;
        _dot.ForeColor = tone switch { StatusTone.Busy => Brand.Cyan, StatusTone.Error => Color.FromArgb(255, 90, 95), _ => Color.FromArgb(70, 220, 130) };
        _status.Text = text;
        _history.Enqueue(text);
        while (_history.Count > 10) _history.Dequeue();
    }

    private static string Version() => typeof(MainForm).Assembly.GetName().Version?.ToString(3) ?? "";

    internal string BuildReport() =>
        CleanReport(ReportBuilder.Template(Version(), Environment.OSVersion.VersionString, _set.Current?.Name, _history));

    internal string CleanReport(string text)
    {
        var secrets = _store.Load().SelectMany(a => a.Characters.SelectMany(c => new[] { c.Id, c.Name }).Append(a.SessionId).Append(a.Key).Append(a.Name).Append(a.Notes));
        return ReportBuilder.Clean(text, secrets, _names);
    }

    internal bool Uninstalled { get; private set; }

    internal void Uninstall()
    {
        if (!_confirm(Strings.UninstallQuestion)) return;
        if (!Installer.Uninstall()) return;
        Uninstalled = true;
        Close();
    }

    internal void CheckUpdates()
    {
        using var dialog = new UpdatesForm(Version(), null, Uninstall);
        dialog.ShowDialog(this);
    }

    internal void ReportProblem()
    {
        using var dialog = new ReportForm(BuildReport(), CleanReport);
        dialog.ShowDialog(this);
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var selected = _list.SelectedItems.Count == 1;
        _add.Enabled = !_busy;
        _manage.Enabled = !_busy;
        _clientBox.Enabled = !_busy;
        _play.Enabled = !_busy && selected;
        _remove.Enabled = !_busy && _list.SelectedItems.Count > 0;
    }

    private static Button NewButton(string text) => Brand.Button(new Brand.BrandButton { Text = text, AutoSize = true, Padding = new Padding(12, 5, 12, 5), Margin = new Padding(4) });

    private sealed record Row(Account Account, GameCharacter Character);
}
