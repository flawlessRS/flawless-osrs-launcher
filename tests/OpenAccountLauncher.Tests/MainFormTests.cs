// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Net;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace OpenAccountLauncher.Tests;

public class MainFormTests
{
    [Fact]
    public void Sign_in_fits_a_short_monitor_to_the_left_of_the_primary_screen()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = new SignInForm(new StubServer().Client(), folder.Path);
            var area = new System.Drawing.Rectangle(-1024, 40, 1024, 520);
            form.FitToScreen(area);
            Assert.True(area.Contains(form.Bounds));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Browser_setup_failure_gives_readable_runtime_guidance(bool outdated)
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = new SignInForm(new StubServer().Client(), folder.Path);
            Wait(form.OpenPageAsync(_ => throw (outdated ? new NotImplementedException() : new WebView2RuntimeNotFoundException())));
            Assert.Null(form.Account);
            Assert.Contains("WebView2", form.Message);
            Assert.True(TextRenderer.MeasureText(form.Message, SystemFonts.MessageBoxFont).Width < 480);
        });
    }

    [Fact]
    public void Offline_page_shows_help_while_cancelled_redirects_do_not()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = new SignInForm(new StubServer().Client(), folder.Path);
            var status = form.Controls.OfType<Label>().Single(l => l.Dock == DockStyle.Bottom);
            form.NavigationCompleted(false, CoreWebView2WebErrorStatus.OperationCanceled);
            form.NavigationCompleted(false, CoreWebView2WebErrorStatus.ConnectionAborted);
            form.NavigationCompleted(true, CoreWebView2WebErrorStatus.Unknown);
            Assert.Equal(Strings.SignInOpening, status.Text);
            form.NavigationCompleted(false, CoreWebView2WebErrorStatus.HostNameNotResolved);
            Assert.Equal(Strings.NoConnection, status.Text);
        });
    }

    [Theory]
    [InlineData(false, "2")]
    [InlineData(true, "1")]
    [InlineData(true, "2")]
    public void Expiry_only_renews_the_selected_account(bool accept, string returnedId)
    {
        OnWindowThread(() =>
        {
            Thread.CurrentThread.CurrentCulture = new("tr-TR");
            using var folder = new TempFolder();
            var path = Path.Combine(Directory.CreateDirectory(Path.Combine(folder.Path, "Oyunlar Ç 東京")).FullName, "RuneLite.exe");
            File.WriteAllBytes(path, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", path))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First")), Fixtures.Account("b", ("2", "Second")) with { SessionId = "old" }]);
            var server = new StubServer().Answer(HttpStatusCode.Unauthorized, "")
                .Answer(HttpStatusCode.OK, """[{"accountId":"2","displayName":"Second"}]""");
            var started = new List<ProcessStartInfo>();
            var signIns = 0;
            using var form = new MainForm(store, new ClientStore(folder.Path), server.Client(), _ =>
            {
                signIns++;
                return new(Fixtures.Account("new", (returnedId, "Second")) with { SessionId = "fresh" }, "");
            }, started.Add, _ => accept);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            form.SelectRow(1);
            Wait(form.PlayAsync());
            Assert.Empty(started);
            Assert.Equal(accept ? 1 : 0, signIns);
            var saved = store.Load();
            Assert.Equal(2, saved.Count);
            Assert.Equal(Fixtures.SessionValue, saved[0].SessionId);
            Assert.Equal(["First", "Second"], form.Rows);
            if (!accept || returnedId != "2")
            {
                Assert.Equal("old", saved[1].SessionId);
                if (accept) Assert.Contains("different", form.StatusText);
                return;
            }
            Assert.Equal("fresh", saved[1].SessionId);
            form.SelectRow(1);
            Wait(form.PlayAsync());
            var info = Assert.Single(started);
            Assert.Equal(path, info.FileName);
            Assert.Equal(Path.GetDirectoryName(path), info.WorkingDirectory);
            Assert.Equal("fresh", info.Environment["JX_SESSION_ID"]);
            Assert.Equal("2", info.Environment["JX_CHARACTER_ID"]);
        });
    }

    [Fact]
    public void A_program_other_than_the_default_RuneLite_is_asked_about_at_play_once_per_path_and_arguments()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var path = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(path, []);
            Assert.False(ClientStore.IsDefaultRuneLite(path));
            Assert.True(ClientStore.IsDefaultRuneLite(GameLauncher.DefaultClientPath));
            Assert.True(ClientStore.IsTrusted(new ClientEntry("x", GameLauncher.DefaultClientPath, "--anything")));
            Assert.False(ClientStore.IsTrusted(new ClientEntry("x", path)));

            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"))]);
            new ClientStore(folder.Path).Save(new ClientSet([new("Mine", path, "--one")], "Mine"));
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1"}]""").Answer(HttpStatusCode.OK, """[{"accountId":"1"}]""").Answer(HttpStatusCode.OK, """[{"accountId":"1"}]""");
            var started = new List<ProcessStartInfo>();
            var asked = new List<string>();
            var answer = false;
            using var form = new MainForm(store, new ClientStore(folder.Path), server.Client(), _ => new(null, ""), started.Add, q => { asked.Add(q); return answer; });
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;

            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Single(asked);
            Assert.Contains("--one", asked[0]);
            Assert.Empty(started);
            Assert.Empty(server.Seen);
            Assert.Equal(Strings.NothingStarted, form.StatusText);

            answer = true;
            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Equal(2, asked.Count);
            Assert.Equal(path, Assert.Single(started).FileName);
            Assert.Equal("--one", started[0].Arguments);
            Assert.Equal(ClientStore.TrustKey(path, "--one"), new ClientStore(folder.Path).Load().Current!.Trusted);

            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Equal(2, asked.Count);
            Assert.Equal(2, started.Count);

            Assert.True(form.ApplyClients(form.Clients.Replace("Mine", new ClientEntry("Mine", path, "--two", form.Clients.Current!.Trusted))));
            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Equal(3, asked.Count);
            Assert.Equal("--two", started[2].Arguments);
        });
    }

    [Fact]
    public void Two_accounts_can_be_launched_one_after_the_other_each_with_its_own_session()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First")) with { SessionId = "session-a" }, Fixtures.Account("b", ("2", "Second")) with { SessionId = "session-b" }]);
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"First"}]""").Answer(HttpStatusCode.OK, """[{"accountId":"2","displayName":"Second"}]""");
            var started = new List<ProcessStartInfo>();
            using var form = NewForm(folder, server, _ => new(null, ""), started);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;

            form.SelectRow(0);
            Wait(form.PlayAsync());
            form.SelectRow(1);
            Wait(form.PlayAsync());

            Assert.Equal(2, started.Count);
            Assert.Equal(["session-a", "session-b"], started.Select(i => i.Environment["JX_SESSION_ID"]));
            Assert.Equal(["1", "2"], started.Select(i => i.Environment["JX_CHARACTER_ID"]));
        });
    }

    [Fact]
    public void Only_exe_files_are_accepted_as_a_client()
    {
        using var folder = new TempFolder();
        foreach (var name in new[] { "run.bat", "run.cmd", "run.ps1", "run.vbs", "run.lnk", "run" })
        {
            var path = Path.Combine(folder.Path, name);
            File.WriteAllBytes(path, []);
            Assert.Equal(Strings.ClientNotExe, ClientStore.Check(new ClientEntry("X", path), []));
        }
        var exe = Path.Combine(folder.Path, "Client.EXE");
        File.WriteAllBytes(exe, []);
        Assert.Null(ClientStore.Check(new ClientEntry("X", exe), []));
    }

    [Fact]
    public void Edit_form_refuses_an_empty_or_taken_name_and_a_missing_program()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var path = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(path, []);
            using var edit = new ClientEditForm(null, [new ClientEntry("Main", path)]);

            edit.Fill("  ", path, "");
            Assert.False(edit.TryAccept());
            Assert.Equal(Strings.ClientNameEmpty, edit.ErrorText);
            edit.Fill("main", path, "");
            Assert.False(edit.TryAccept());
            Assert.Equal(Strings.ClientNameTaken, edit.ErrorText);
            edit.Fill("Second", Path.Combine(folder.Path, "nothing.exe"), "");
            Assert.False(edit.TryAccept());
            Assert.Equal(Strings.ClientPathMissing, edit.ErrorText);
            edit.Fill(" Second ", "\"" + path + "\"", " -x ");
            Assert.True(edit.TryAccept());
            Assert.Equal(new ClientEntry("Second", path, "-x"), edit.Result);
            Assert.Equal("", edit.ErrorText);
        });
    }

    [Fact]
    public void Play_uses_the_chosen_client_path_and_arguments_and_the_choice_is_remembered()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var main = Path.Combine(folder.Path, "RuneLite.exe");
            var other = Path.Combine(folder.Path, "Other.exe");
            File.WriteAllBytes(main, []);
            File.WriteAllBytes(other, []);
            new AccountStore(folder.Path).Save([Fixtures.Account("a", ("1", "First"))]);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", main)), ClientStore.WithTrust(new("Mine", other, "--proxy-server=127.0.0.1:1 --mode \"a b\""))], "RuneLite"));
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1"}]""");
            var started = new List<ProcessStartInfo>();
            using (var form = NewForm(folder, server, _ => new(null, ""), started))
            {
                _ = form.Handle;
                _ = form.Controls.OfType<ListView>().Single().Handle;
                Assert.Equal(["RuneLite", "Mine"], form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<ComboBox>().Single().Items.Cast<string>());
                Assert.True(form.ChooseClient("Mine"));
                form.SelectRow(0);
                Wait(form.PlayAsync());
            }
            var info = Assert.Single(started);
            Assert.Equal(other, info.FileName);
            Assert.Equal("--proxy-server=127.0.0.1:1 --mode \"a b\"", info.Arguments);
            Assert.Equal(Fixtures.SessionValue, info.Environment["JX_SESSION_ID"]);
            Assert.DoesNotContain(Fixtures.SessionValue, info.Arguments);
            Assert.DoesNotContain("JX_", info.Arguments);
            Assert.Equal("Mine", new ClientStore(folder.Path).Load().Current!.Name);
            using var reopened = NewForm(folder, new StubServer(), _ => new(null, ""), []);
            Assert.Equal("Mine", reopened.Clients.Current!.Name);
        });
    }

    [Fact]
    public void Clients_dialog_lists_clients_explains_itself_and_removes_one_after_asking()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var main = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(main, []);
            var set = new ClientSet([new("RuneLite", main), new("Mine", main, "-a")], "RuneLite");
            var saved = new List<ClientSet>();
            var declined = true;
            using var dialog = new ClientsForm(set, next => { saved.Add(next); return true; }, _ => !declined);
            _ = dialog.Handle;
            _ = dialog.Controls.OfType<ListView>().Single().Handle;

            Assert.Equal(["RuneLite", "Mine"], dialog.Rows);
            Assert.Contains(Brand.ShortPath(GameLauncher.DefaultClientPath), dialog.HelpText);
            Assert.DoesNotContain(Environment.UserName + "\\", dialog.HelpText);
            Assert.Contains("never in the arguments", dialog.HelpText);
            dialog.SelectRow(1);
            dialog.RemoveSelected();
            Assert.Empty(saved);
            declined = false;
            dialog.RemoveSelected();
            Assert.Equal(["RuneLite"], dialog.Rows);
            Assert.Equal("RuneLite", Assert.Single(saved).Current!.Name);
        });
    }

    [Fact]
    public void Locked_files_do_not_report_success_for_remove_or_client_selection()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"))]);
            using var form = new MainForm(store, new ClientStore(folder.Path), new StubServer().Client(), _ => new(null, ""), _ => { }, _ => true);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            form.SelectRow(0);
            using (File.OpenRead(store.FilePath)) form.RemoveAccount();
            Assert.Equal(Strings.SaveFailed, form.StatusText);
            Assert.Single(form.Rows);
            Assert.Single(store.Load());
            using (File.Create(Path.Combine(folder.Path, "clients.json")))
                Assert.False(form.ApplyClients(form.Clients.Add(new ClientEntry("Other", Path.Combine(folder.Path, "RuneLite.exe")))));
            Assert.Equal(Strings.SaveFailed, form.StatusText);
            form.RemoveAccount();
            Assert.Empty(form.Rows);
            Assert.False(File.Exists(store.FilePath));
        });
    }

    [Fact]
    public void A_blocked_save_keeps_the_previous_list_and_shows_a_safe_error()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"))]);
            using var form = NewForm(folder, new StubServer(), _ => new(Fixtures.Account("b", ("2", "Other")), ""), []);
            using var locked = File.Create(store.FilePath + ".new");
            form.AddAccount();
            Assert.Equal(["First"], form.Rows);
            Assert.Equal("a", Assert.Single(store.Load()).Key);
            Assert.Contains("save", form.StatusText);
            Assert.DoesNotContain(folder.Path, form.StatusText);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_denied_start_and_a_failed_refresh_have_different_results(bool denied)
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"))]);
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"Renamed"}]""");
            var starts = 0;
            using var form = new MainForm(store, new ClientStore(folder.Path), server.Client(), _ => new(null, ""), _ =>
            {
                if (denied) throw new UnauthorizedAccessException(folder.Path);
                starts++;
            });
            using var locked = File.Create(store.FilePath + ".new");
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Equal(denied ? 0 : 1, starts);
            Assert.Contains(denied ? "could not be started" : "Started", form.StatusText);
            Assert.DoesNotContain(folder.Path, form.StatusText);
            Assert.Equal("First", Assert.Single(store.Load()).Characters[0].Name);
        });
    }

    [Fact]
    public void Window_lists_saved_characters_and_lays_out_without_overlap()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            new AccountStore(folder.Path).Save([Fixtures.Account("a", ("1", "First"), ("2", "")), Fixtures.Account("b", ("3", "Third"))]);
            using var form = NewForm(folder, new StubServer(), _ => new(null, ""), []);

            form.PerformLayout();

            Assert.Equal(["First", string.Format(Strings.UnnamedCharacter, 2), "Third"], form.Rows);
            Assert.Equal(Strings.Ready, form.StatusText);
            var list = form.Controls.OfType<ListView>().Single();
            var buttons = form.Controls.OfType<FlowLayoutPanel>().Single();
            var status = form.Controls.OfType<StatusStrip>().Single();
            Assert.Equal(4, buttons.Controls.OfType<Button>().Count());
            Assert.True(buttons.Bottom <= list.Top, "buttons overlap the list");
            Assert.True(list.Bottom <= status.Top, "list overlaps the status line");
            Assert.True(list.Height > 200, "list is too small to use");
            Assert.True(buttons.Controls.OfType<Button>().All(b => b.Right <= form.ClientSize.Width), "a button is cut off");
            Assert.True(buttons.Height < 80, "the button row wrapped");
        });
    }

    [Fact]
    public void Add_account_saves_the_signed_in_account_sealed_and_shows_it()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = NewForm(folder, new StubServer(), _ => new(Fixtures.Account("a", ("1", "First")), ""), []);
            Assert.Equal(Strings.NoAccounts, form.StatusText);

            form.AddAccount();

            Assert.Equal(["First"], form.Rows);
            Assert.Equal(Fixtures.SessionValue, Assert.Single(new AccountStore(folder.Path).Load()).SessionId);
            Assert.DoesNotContain(Fixtures.SessionValue, form.StatusText);
        });
    }

    [Fact]
    public void A_sign_in_that_did_not_finish_saves_nothing_and_shows_why()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = NewForm(folder, new StubServer(), _ => new(null, Strings.SignInCancelled), []);

            form.AddAccount();

            Assert.Empty(form.Rows);
            Assert.Equal(Strings.SignInCancelled, form.StatusText);
            Assert.False(File.Exists(new AccountStore(folder.Path).FilePath));
        });
    }

    [Fact]
    public void An_account_without_characters_is_not_saved()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = NewForm(folder, new StubServer(), _ => new(Fixtures.Account("a"), ""), []);

            form.AddAccount();

            Assert.Empty(form.Rows);
            Assert.Equal(Strings.NoCharactersYet, form.StatusText);
            Assert.False(File.Exists(new AccountStore(folder.Path).FilePath));
        });
    }

    [Fact]
    public void Play_starts_the_saved_client_for_the_picked_character()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            new AccountStore(folder.Path).Save([Fixtures.Account("a", ("1", "First"), ("2", "Second"))]);
            var started = new List<ProcessStartInfo>();
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"First"},{"accountId":"2","displayName":"Second"}]""");
            using var form = NewForm(folder, server, _ => new(null, ""), started);

            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            form.SelectRow(1);
            Wait(form.PlayAsync());

            var info = Assert.Single(started);
            Assert.Equal(client, info.FileName);
            Assert.Equal("2", info.Environment["JX_CHARACTER_ID"]);
            Assert.Equal("Second", info.Environment["JX_DISPLAY_NAME"]);
            Assert.Equal(Fixtures.SessionValue, info.Environment["JX_SESSION_ID"]);
            Assert.Empty(info.ArgumentList);
            Assert.Equal(string.Format(Strings.Started, "Second"), form.StatusText);
        });
    }

    [Fact]
    public void The_report_keeps_ten_messages_and_never_holds_session_ids_keys_names_or_the_windows_user()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            new AccountStore(folder.Path).Save([Fixtures.Account("acct-key-99", ("character-1", "SneakyName")) with { SessionId = Fixtures.SessionValue }]);
            new ClientStore(folder.Path).Save(new ClientSet([new("My RuneLite", Path.Combine(folder.Path, "RuneLite.exe"))], "My RuneLite"));
            var calls = 0;
            using var form = NewForm(folder, new StubServer(), _ => new(null, "message " + ++calls + " for SneakyName with " + Fixtures.SessionValue), []);
            for (var i = 0; i < 12; i++) form.AddAccount();
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var report = form.CleanReport(form.BuildReport() + "\nit broke for SneakyName, key acct-key-99, id character-1, " + Fixtures.SessionValue + ", file " + Path.Combine(profile, "x.txt"));
            Assert.StartsWith(Strings.ReportHappened, report);
            Assert.Contains(Strings.ReportExpected, report);
            Assert.Contains(Strings.ReportSteps, report);

            foreach (var forbidden in new[] { Fixtures.SessionValue, "acct-key-99", "character-1", "SneakyName", Environment.UserName, profile })
                Assert.DoesNotContain(forbidden, report, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("My RuneLite", report);
            Assert.DoesNotContain(folder.Path, report);
            Assert.Contains("App version:", report);
            Assert.Contains("Windows:", report);
            Assert.Equal(10, report.Split('\n').Count(l => l.StartsWith("- message ")));
            Assert.Contains("message 12", report);
            Assert.DoesNotContain("message 2 ", report);
        });
    }

    [Fact]
    public void The_report_dialog_is_a_template_that_copies_cleaned_text_and_shows_discord_only_when_set()
    {
        OnWindowThread(() =>
        {
            var link = Strings.DiscordLink;
            try
            {
                Strings.DiscordLink = "";
                using var without = new ReportForm("What happened:\n\nApp: 1", t => t.Replace("secret", "[hidden]"));
                Assert.False(without.HasLinkButton);
                Assert.StartsWith("What happened:", without.ReportText);
                Assert.Contains("send it to us", Strings.ReportHowTo);
                Assert.DoesNotContain("Discord", Strings.ReportHowTo);
                without.Type("secret thing");
                Assert.Equal("[hidden] thing", without.CleanedText);
                without.Copy();

                var opened = new List<string>();
                Strings.DiscordLink = "https://example.test/invite";
                using var with = new ReportForm("x", t => t, opened.Add);
                Assert.True(with.HasLinkButton);
                Assert.True(with.OpenDiscord());
                Assert.Equal("https://example.test/invite", Assert.Single(opened));

                Strings.DiscordLink = "http://example.test/plain";
                using var insecure = new ReportForm("x", t => t, opened.Add);
                Assert.False(insecure.OpenDiscord());
                Assert.Single(opened);
            }
            finally { Strings.DiscordLink = link; }
        });
    }

    [Fact]
    public void Several_rows_can_be_selected_and_removed_after_one_question_but_play_needs_exactly_one()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"), ("2", "Second")), Fixtures.Account("b", ("3", "Third")), Fixtures.Account("c", ("4", "Fourth"))]);
            var questions = new List<string>();
            using var form = new MainForm(store, new ClientStore(folder.Path), new StubServer().Client(), _ => new(null, ""), _ => { }, q => { questions.Add(q); return true; });
            _ = form.Handle;
            var list = form.Controls.OfType<ListView>().Single();
            _ = list.Handle;
            var play = form.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().Single(b => b.Text == Strings.Play);
            Assert.True(list.MultiSelect);

            form.SelectRows(0, 1, 2);
            Assert.False(play.Enabled);
            form.SelectRows(2);
            Assert.True(play.Enabled);
            form.SelectRows(0, 2);
            form.RemoveAccount();

            var asked = Assert.Single(questions);
            Assert.Contains("First", asked);
            Assert.Contains("Second", asked);
            Assert.Contains("Third", asked);
            Assert.DoesNotContain("Fourth", asked);
            Assert.Equal(["Fourth"], form.Rows);
            Assert.Equal("c", Assert.Single(store.Load()).Key);
        });
    }

    [Fact]
    public void Questions_use_the_dark_brand_dialog_with_No_as_default_and_Escape()
    {
        OnWindowThread(() =>
        {
            using var ask = ConfirmForm.ForTest("Remove this?", true);
            Assert.Same(ask.No, ask.AcceptButton);
            Assert.Same(ask.No, ask.CancelButton);
            Assert.Equal(DialogResult.No, ask.No.DialogResult);
            Assert.Equal(DialogResult.Yes, ask.Yes.DialogResult);
            Assert.Equal(Brand.Ground, ask.BackColor);
            Assert.IsType<Brand.BrandButton>(ask.Yes);
            Assert.NotNull(ask.Icon);
            using var notice = ConfirmForm.ForTest("Already open.", false);
            Assert.Equal(Strings.Ok, notice.No.Text);
        });
    }

    [Fact]
    public void The_empty_how_to_never_starts_a_sign_in_and_the_window_cannot_shrink_into_a_wrapped_button_row()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var signIns = 0;
            using var form = NewForm(folder, new StubServer(), _ => { signIns++; return new(null, ""); }, []);
            _ = form.Handle;
            var how = form.Controls.OfType<Label>().Single(l => l.Text == Strings.HowTo);
            Assert.NotEqual(Cursors.Hand, how.Cursor);
            how.GetType().GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(how, [EventArgs.Empty]);
            how.GetType().GetMethod("OnDoubleClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(how, [EventArgs.Empty]);
            Assert.Equal(0, signIns);

            Assert.Equal(new Size(920, 520), form.ClientSize);
            form.ClientSize = form.MinimumSize;
            form.PerformLayout();
            var buttons = form.Controls.OfType<FlowLayoutPanel>().Single();
            Assert.True(buttons.Height < 80, "the button row wrapped");
            Assert.True(buttons.Controls.Cast<Control>().All(c => c.Right <= buttons.Width));
        });
    }

    [Fact]
    public void The_header_stacks_a_report_and_an_updates_button_above_the_readable_note()
    {
        OnWindowThread(() =>
        {
            var clicks = new List<string>();
            using var form = new Form { ClientSize = new Size(900, 300) };
            var header = Brand.Header(() => clicks.Add("report"), () => clicks.Add("updates"));
            form.Controls.Add(header);
            _ = form.Handle;
            form.PerformLayout();
            header.PerformLayout();
            var report = header.Controls.OfType<Brand.BrandButton>().Single(b => b.Text == Strings.ReportButton);
            var updates = header.Controls.OfType<Brand.BrandButton>().Single(b => b.Text == Strings.UpdatesButton);
            var note = header.Controls.OfType<Label>().Single(l => l.Text == Strings.NotAffiliated);

            foreach (var button in new[] { report, updates })
                typeof(Control).GetMethod("OnClick", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(button, [EventArgs.Empty]);

            Assert.Equal(["report", "updates"], clicks);
            Assert.True(report.Bottom <= updates.Top && updates.Bottom <= note.Top && note.Bottom <= header.Height, "header items overlap or are cut off");
            Assert.Equal(report.Right, updates.Right);
            Assert.Equal(report.Right, note.Right);
        });
    }

    [Fact]
    public void Check_for_updates_opens_nothing_while_the_page_is_empty_and_only_https_when_set()
    {
        OnWindowThread(() =>
        {
            var page = Strings.UpdatesPage;
            try
            {
                var opened = new List<string>();
                Strings.UpdatesPage = "";
                using var empty = new UpdatesForm("1.2.3", opened.Add);
                Assert.False(empty.HasPageButton);
                Assert.False(empty.OpenPage());
                Assert.Empty(opened);
                Assert.Contains("1.2.3", empty.MessageText);
                Assert.DoesNotContain("Discord", empty.MessageText);
                Assert.Contains("page where you downloaded", empty.MessageText);

                Strings.UpdatesPage = "https://example.test/download";
                using var set = new UpdatesForm("1.2.3", opened.Add);
                Assert.True(set.HasPageButton);
                Assert.True(set.OpenPage());
                Assert.Equal("https://example.test/download", Assert.Single(opened));

                Strings.UpdatesPage = "http://example.test/plain";
                using var plain = new UpdatesForm("1.2.3", opened.Add);
                Assert.False(plain.OpenPage());
                Assert.Single(opened);
            }
            finally { Strings.UpdatesPage = page; }
        });
    }

    [Fact]
    public void A_missing_font_falls_back_without_throwing_and_the_brand_fonts_resolve()
    {
        OnWindowThread(() =>
        {
            var missing = Brand.Pick(["No Such Font 7f3a", "Another Missing One"], 10f, FontStyle.Bold);
            Assert.NotNull(missing);
            Assert.NotEmpty(missing.FontFamily.Name);
            Assert.DoesNotContain("No Such", missing.FontFamily.Name);
            Assert.Same(missing, Brand.Pick(["No Such Font 7f3a", "Another Missing One"], 10f, FontStyle.Bold));
            foreach (var font in new[] { Brand.Display(10f), Brand.Display(22f, true), Brand.Body(10f), Brand.Mono(9f) })
                Assert.True(font.Height > 0);
        });
    }

    [Fact]
    public void The_status_dot_follows_the_kind_of_message()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            using var form = NewForm(folder, new StubServer(), _ => new(null, Strings.SignInCancelled), []);
            Assert.Equal(StatusTone.Ok, form.Tone);
            form.AddAccount();
            Assert.Equal(StatusTone.Error, form.Tone);
        });
    }

    [Fact]
    public void Every_character_name_seen_this_run_is_hidden_even_short_ones_and_removed_ones()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "Zed"), ("2", "Longer Name")), Fixtures.Account("b", ("3", "Bo"))]);
            using var form = new MainForm(store, new ClientStore(folder.Path), new StubServer().Client(), _ => new(null, ""), _ => { }, _ => true);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            form.SelectRow(2);
            form.RemoveAccount();
            Assert.DoesNotContain(store.Load(), a => a.Key == "b");

            var copied = form.CleanReport("Started the game for Zed and Bo, then Longer Name; a bobcat and bozo and Zeds stay.");

            Assert.DoesNotContain("Zed and", copied);
            Assert.DoesNotContain("Longer", copied);
            Assert.StartsWith("Started the game for [hidden] and [hidden], then [hidden];", copied);
            Assert.Contains("bobcat and bozo and Zeds", copied);
        });
    }

    private static MainForm DetailsForm(TempFolder folder, StubServer server, Func<IWin32Window, SignInResult> signIn,
        Func<IWin32Window, string, string, (string Name, string Notes)?> details, Func<string, bool>? confirm = null) =>
        new(new AccountStore(folder.Path), new ClientStore(folder.Path), server.Client(), signIn, _ => { }, confirm, (_, characters) => characters.Select(c => c.Id).ToList(), details);

    [Fact]
    public void Name_and_notes_are_saved_shown_and_old_saves_have_neither()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First")), Fixtures.Account("b", ("2", "Second"))]);
            string? seenName = null, seenNotes = null;
            using var form = DetailsForm(folder, new StubServer(), _ => new(null, ""), (_, name, notes) => { seenName = name; seenNotes = notes; return ("Trevor's account", "T Bebs 50 attack\nG Mauler"); });
            _ = form.Handle;
            var list = form.Controls.OfType<ListView>().Single();
            _ = list.Handle;

            form.SelectRows(0, 1);
            form.EditDetails();
            Assert.Equal(Strings.PickOneAccount, form.StatusText);
            form.SelectRow(0);
            form.EditDetails();

            Assert.Equal("", seenName);
            Assert.Equal("", seenNotes);
            Assert.Equal(Strings.DetailsSaved, form.StatusText);
            var saved = store.Load();
            Assert.Equal("Trevor's account", saved[0].Name);
            Assert.Equal("T Bebs 50 attack\nG Mauler", saved[0].Notes);
            Assert.Equal("Trevor's account", list.Items[0].SubItems[1].Text);
            Assert.Equal("T Bebs 50 attack G Mauler", list.Items[0].SubItems[2].Text);
            Assert.Equal(string.Format(Strings.AccountNumber, 2), list.Items[1].SubItems[1].Text);
            Assert.Equal("", list.Items[1].SubItems[2].Text);
            Assert.Equal(Strings.ColumnNotes, list.Columns[2].Text);

            var old = System.Text.Json.JsonSerializer.Deserialize<Account>("""{"Key":"a","SessionId":"s","Characters":[{"Id":"1","Name":"First"}],"SignedInAt":"2026-12-04T09:00:00+00:00"}""")!;
            Assert.Equal("", old.Name);
            Assert.Equal("", old.Notes);
        });
    }

    [Fact]
    public void Name_and_notes_survive_the_play_refresh_a_renew_and_a_fresh_sign_in()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"), ("2", "Second")) with { Name = "Mine", Notes = "keep me" }]);
            var server = new StubServer()
                .Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"Renamed"},{"accountId":"2","displayName":"Second"},{"accountId":"3"}]""")
                .Answer(HttpStatusCode.Unauthorized, "");
            using var form = DetailsForm(folder, server, _ => new(Fixtures.Account("new", ("1", "Renamed"), ("2", "Second")) with { SessionId = "fresh" }, ""),
                (_, _, _) => null, _ => true);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;

            form.SelectRow(0);
            Wait(form.PlayAsync());
            Assert.Equal(("Mine", "keep me"), (store.Load()[0].Name, store.Load()[0].Notes));

            form.SelectRow(0);
            Wait(form.PlayAsync());
            var renewed = Assert.Single(store.Load());
            Assert.Equal("fresh", renewed.SessionId);
            Assert.Equal(("Mine", "keep me"), (renewed.Name, renewed.Notes));

            form.AddAccount();
            var again = Assert.Single(store.Load());
            Assert.Equal(("Mine", "keep me"), (again.Name, again.Notes));
        });
    }

    [Fact]
    public void The_name_and_notes_dialog_limits_lengths_and_notes_never_reach_the_report()
    {
        OnWindowThread(() =>
        {
            using var dialog = new AccountDetailsForm("n", "line one\nline two");
            Assert.Equal(40, dialog.NameMax);
            Assert.Equal(500, dialog.NotesMax);
            Assert.Equal("line one\nline two", dialog.Notes);

            using var folder = new TempFolder();
            new AccountStore(folder.Path).Save([Fixtures.Account("a", ("1", "First")) with { Name = "Trevor's account", Notes = "T Bebs 50 attack G Mauler" }]);
            using var form = NewForm(folder, new StubServer(), _ => new(null, "something happened"), []);
            form.AddAccount();

            var report = form.BuildReport();
            var copied = form.CleanReport(report + "\npasted: T Bebs 50 attack G Mauler and Trevor's account");

            Assert.DoesNotContain("Bebs", report);
            Assert.DoesNotContain("Trevor", report);
            Assert.DoesNotContain("Bebs", copied);
            Assert.DoesNotContain("Trevor", copied);
        });
    }

    private static MainForm PickForm(TempFolder folder, StubServer server, Func<IWin32Window, SignInResult> signIn,
        Func<IWin32Window, IReadOnlyList<GameCharacter>, IReadOnlyList<string>?> pick, Func<string, bool>? confirm = null) =>
        new(new AccountStore(folder.Path), new ClientStore(folder.Path), server.Client(), signIn, _ => { }, confirm, pick);

    [Fact]
    public void The_picker_choice_is_saved_and_only_those_characters_show()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            IReadOnlyList<GameCharacter>? offered = null;
            using var form = PickForm(folder, new StubServer(), _ => new(Fixtures.Account("a", ("1", "First"), ("2", "Second"), ("3", "Third")), ""),
                (_, characters) => { offered = characters; return ["1", "3"]; });

            form.AddAccount();

            Assert.Equal(3, offered!.Count);
            Assert.Equal(["First", "Third"], form.Rows);
            Assert.Equal(["1", "3"], Assert.Single(new AccountStore(folder.Path).Load()).ChosenIds);
            Assert.Equal(string.Format(Strings.AccountSaved, 2), form.StatusText);
            using var reopened = PickForm(folder, new StubServer(), _ => new(null, ""), (_, _) => null);
            Assert.Equal(["First", "Third"], reopened.Rows);
        });
    }

    [Fact]
    public void Cancelling_the_picker_saves_nothing_and_a_single_character_skips_it()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var picks = 0;
            using var cancelled = PickForm(folder, new StubServer(), _ => new(Fixtures.Account("a", ("1", "First"), ("2", "Second")), ""),
                (_, _) => { picks++; return null; });
            cancelled.AddAccount();
            Assert.Equal(1, picks);
            Assert.Empty(cancelled.Rows);
            Assert.Equal(Strings.PickCancelled, cancelled.StatusText);
            Assert.False(File.Exists(new AccountStore(folder.Path).FilePath));

            using var single = PickForm(folder, new StubServer(), _ => new(Fixtures.Account("b", ("9", "Only")), ""), (_, _) => { picks++; return null; });
            single.AddAccount();
            Assert.Equal(1, picks);
            Assert.Equal(["Only"], single.Rows);
        });
    }

    [Fact]
    public void Ticking_every_character_stores_no_restriction_and_a_new_sign_in_replaces_an_old_choice()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var answers = new Queue<IReadOnlyList<string>>([["1", "2"], ["2"]]);
            using var form = PickForm(folder, new StubServer(), _ => new(Fixtures.Account("a", ("1", "First"), ("2", "Second")), ""),
                (_, _) => answers.Dequeue());

            form.AddAccount();
            Assert.Null(Assert.Single(new AccountStore(folder.Path).Load()).ChosenIds);
            Assert.Equal(["First", "Second"], form.Rows);

            form.AddAccount();
            Assert.Equal(["2"], Assert.Single(new AccountStore(folder.Path).Load()).ChosenIds);
            Assert.Equal(["Second"], form.Rows);
        });
    }

    [Fact]
    public void The_play_refresh_does_not_bring_back_characters_that_were_left_out()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"), ("2", "Second")) with { ChosenIds = ["1"] }]);
            var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"Renamed"},{"accountId":"2","displayName":"Second"},{"accountId":"3","displayName":"Third"}]""");
            var started = new List<ProcessStartInfo>();
            using var form = NewForm(folder, server, _ => new(null, ""), started);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            Assert.Equal(["First"], form.Rows);

            form.SelectRow(0);
            Wait(form.PlayAsync());

            Assert.Single(started);
            var saved = Assert.Single(store.Load());
            Assert.Equal(3, saved.Characters.Count);
            Assert.Equal(["1"], saved.ChosenIds);
            Assert.Equal(["Renamed"], form.Rows);
        });
    }

    [Fact]
    public void Renewing_an_expired_sign_in_keeps_the_choice_and_skips_the_picker()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            var client = Path.Combine(folder.Path, "RuneLite.exe");
            File.WriteAllBytes(client, []);
            new ClientStore(folder.Path).Save(new ClientSet([ClientStore.WithTrust(new("RuneLite", client))], "RuneLite"));
            var store = new AccountStore(folder.Path);
            store.Save([Fixtures.Account("a", ("1", "First"), ("2", "Second")) with { ChosenIds = ["2"] }]);
            var server = new StubServer().Answer(HttpStatusCode.Unauthorized, "");
            using var form = PickForm(folder, server, _ => new(Fixtures.Account("new", ("1", "First"), ("2", "Second")) with { SessionId = "fresh" }, ""),
                (_, _) => throw new InvalidOperationException("picker must not open"), _ => true);
            _ = form.Handle;
            _ = form.Controls.OfType<ListView>().Single().Handle;
            Assert.Equal(["Second"], form.Rows);

            form.SelectRow(0);
            Wait(form.PlayAsync());

            var saved = Assert.Single(store.Load());
            Assert.Equal("fresh", saved.SessionId);
            Assert.Equal(["2"], saved.ChosenIds);
            Assert.Equal(["Second"], form.Rows);
        });
    }

    [Fact]
    public void Old_saves_without_a_choice_show_every_character()
    {
        var old = """{"Key":"a","SessionId":"s","Characters":[{"Id":"1","Name":"First"},{"Id":"2","Name":"Second"}],"SignedInAt":"2026-12-04T09:00:00+00:00"}""";

        var account = System.Text.Json.JsonSerializer.Deserialize<Account>(old)!;

        Assert.Null(account.ChosenIds);
        Assert.Equal(2, account.Visible.Count);
        Assert.Equal(2, (account with { ChosenIds = ["9"] }).Visible.Count);
        Assert.DoesNotContain("Visible", System.Text.Json.JsonSerializer.Serialize(account));
    }

    [Fact]
    public void The_picker_ticks_everything_at_first_and_select_all_and_add_follow_the_boxes()
    {
        OnWindowThread(() =>
        {
            using var picker = new CharacterPickerForm([new("1", "First"), new("2", "Second"), new("3", "")]);
            _ = picker.Handle;
            Assert.Equal(["1", "2", "3"], picker.Chosen);
            picker.Tick(1, false);
            Assert.Equal(["1", "3"], picker.Chosen);
            picker.TickAll(true);
            picker.TickAll(false);
            Assert.Empty(picker.Chosen);
            Assert.False(picker.AddEnabled);
            picker.TickAll(true);
            Assert.Equal(3, picker.Chosen.Count);
            Assert.True(picker.AddEnabled);
        });
    }

    [Fact]
    public void Column_order_and_widths_come_back_next_time_and_a_broken_file_is_ignored()
    {
        OnWindowThread(() =>
        {
            using var folder = new TempFolder();
            new AccountStore(folder.Path).Save([Fixtures.Account("a", ("1", "First"))]);
            using (var form = NewForm(folder, new StubServer(), _ => new(null, ""), []))
            {
                _ = form.Handle;
                var list = form.Controls.OfType<ListView>().Single();
                _ = list.Handle;
                Assert.True(list.AllowColumnReorder);
                list.Columns[3].DisplayIndex = 0;
                list.Columns[0].Width = 222;
                form.SaveColumns();
            }
            using (var again = NewForm(folder, new StubServer(), _ => new(null, ""), []))
            {
                var list = again.Controls.OfType<ListView>().Single();
                _ = again.Handle;
                _ = list.Handle;
                Assert.Equal([1, 2, 3, 0], list.Columns.Cast<ColumnHeader>().Select(c => c.DisplayIndex));
                Assert.Equal(222, list.Columns[0].Width);
            }
            File.WriteAllText(Path.Combine(folder.Path, "columns.json"), "{broken");
            using var broken = NewForm(folder, new StubServer(), _ => new(null, ""), []);
            Assert.Equal([0, 1, 2, 3], broken.Controls.OfType<ListView>().Single().Columns.Cast<ColumnHeader>().Select(c => c.DisplayIndex));
        });
    }

    private static MainForm NewForm(TempFolder folder, StubServer server, Func<IWin32Window, SignInResult> signIn, List<ProcessStartInfo> started) =>
        new(new AccountStore(folder.Path), new ClientStore(folder.Path), server.Client(), signIn, started.Add);

    private static void Wait(Task task)
    {
        while (!task.IsCompleted)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        task.GetAwaiter().GetResult();
    }

    private static void OnWindowThread(Action body)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { body(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
