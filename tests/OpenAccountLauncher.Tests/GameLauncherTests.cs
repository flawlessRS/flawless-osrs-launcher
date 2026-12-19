// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Net;

namespace OpenAccountLauncher.Tests;

public class GameLauncherTests
{
    private const string Characters = """[{"accountId":"1","displayName":"First"},{"accountId":"2"}]""";

    [Fact]
    public void Start_info_hands_the_session_over_in_the_environment_and_has_no_arguments()
    {
        var info = GameLauncher.BuildStartInfo(@"C:\Games\Client\Client.exe", Fixtures.SessionValue, new GameCharacter("character-1", "First"));

        Assert.Equal(Fixtures.SessionValue, info.Environment["JX_SESSION_ID"]);
        Assert.Equal("character-1", info.Environment["JX_CHARACTER_ID"]);
        Assert.Equal("First", info.Environment["JX_DISPLAY_NAME"]);
        Assert.Equal("", info.Arguments);
        Assert.Empty(info.ArgumentList);
        Assert.False(info.UseShellExecute);
        Assert.Equal(@"C:\Games\Client\Client.exe", info.FileName);
        Assert.Equal(@"C:\Games\Client", info.WorkingDirectory);
        foreach (var text in new[] { info.FileName, info.Arguments, info.WorkingDirectory, info.Verb, info.UserName })
        {
            Assert.DoesNotContain(Fixtures.SessionValue, text);
            Assert.DoesNotContain("character-1", text);
        }
    }

    [Fact]
    public void Start_info_drops_session_values_left_in_the_surrounding_environment()
    {
        Environment.SetEnvironmentVariable("JX_ACCESS_TOKEN", "left-over");
        Environment.SetEnvironmentVariable("JX_REFRESH_TOKEN", "left-over");
        try
        {
            var info = GameLauncher.BuildStartInfo(@"C:\Games\Client\Client.exe", Fixtures.SessionValue, new GameCharacter("1", "First"));

            Assert.False(info.Environment.ContainsKey("JX_ACCESS_TOKEN"));
            Assert.False(info.Environment.ContainsKey("JX_REFRESH_TOKEN"));
            Assert.Equal(3, info.Environment.Keys.Count(key => key.StartsWith("JX_", StringComparison.OrdinalIgnoreCase)));
        }
        finally
        {
            Environment.SetEnvironmentVariable("JX_ACCESS_TOKEN", null);
            Environment.SetEnvironmentVariable("JX_REFRESH_TOKEN", null);
        }
    }

    [Fact]
    public async Task Play_checks_the_session_then_starts_the_client_for_the_chosen_character()
    {
        using var folder = new TempFolder();
        var client = FakeClient(folder);
        var server = new StubServer().Answer(HttpStatusCode.OK, Characters);
        var account = Fixtures.Account("a", ("1", "Old Name"));
        var started = new List<ProcessStartInfo>();

        var result = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], ClientStore.WithTrust(new ClientEntry("Test", client)), started.Add, CancellationToken.None);

        Assert.Equal(PlayOutcome.Started, result.Outcome);
        Assert.Equal(2, result.Characters!.Count);
        var seen = Assert.Single(server.Seen);
        Assert.Equal(SignInFlow.CharactersEndpoint, seen.Address);
        Assert.Equal("Bearer " + Fixtures.SessionValue, seen.Authorization);
        var info = Assert.Single(started);
        Assert.Equal(client, info.FileName);
        Assert.Equal(Fixtures.SessionValue, info.Environment["JX_SESSION_ID"]);
        Assert.Equal("1", info.Environment["JX_CHARACTER_ID"]);
        Assert.Equal("First", info.Environment["JX_DISPLAY_NAME"]);
        Assert.Empty(info.ArgumentList);
        Assert.Equal("", info.Arguments);
    }

    [Fact]
    public async Task Play_with_an_expired_session_says_so_and_starts_nothing()
    {
        using var folder = new TempFolder();
        var server = new StubServer().Answer(HttpStatusCode.Unauthorized, "");
        var account = Fixtures.Account("a", ("1", "First"));
        var started = new List<ProcessStartInfo>();

        var result = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], ClientStore.WithTrust(new ClientEntry("Test", FakeClient(folder))), started.Add, CancellationToken.None);

        Assert.Equal(PlayOutcome.SessionExpired, result.Outcome);
        Assert.Empty(started);
    }

    [Fact]
    public async Task Play_without_a_game_client_starts_nothing_and_makes_no_network_call()
    {
        using var folder = new TempFolder();
        var server = new StubServer();
        var account = Fixtures.Account("a", ("1", "First"));
        var started = new List<ProcessStartInfo>();

        var missing = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], new ClientEntry("Test", Path.Combine(folder.Path, "nothing.exe")), started.Add, CancellationToken.None);
        var unset = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], null, started.Add, CancellationToken.None);

        Assert.Equal(PlayOutcome.ClientMissing, missing.Outcome);
        Assert.Equal(PlayOutcome.ClientMissing, unset.Outcome);
        Assert.Empty(started);
        Assert.Empty(server.Seen);
    }

    [Fact]
    public async Task Play_with_an_unconfirmed_program_starts_nothing_and_makes_no_network_call()
    {
        using var folder = new TempFolder();
        var server = new StubServer();
        var account = Fixtures.Account("a", ("1", "First"));
        var started = new List<ProcessStartInfo>();
        var client = new ClientEntry("Test", FakeClient(folder), "--x");

        var untrusted = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], client, started.Add, CancellationToken.None);
        var changed = await GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], ClientStore.WithTrust(client) with { Arguments = "--y" }, started.Add, CancellationToken.None);

        Assert.Equal(PlayOutcome.ClientNotTrusted, untrusted.Outcome);
        Assert.Equal(PlayOutcome.ClientNotTrusted, changed.Outcome);
        Assert.Empty(started);
        Assert.Empty(server.Seen);
    }

    [Fact]
    public async Task Play_refuses_a_script_or_shortcut_even_if_it_exists()
    {
        using var folder = new TempFolder();
        var script = Path.Combine(folder.Path, "run.bat");
        File.WriteAllBytes(script, []);
        var account = Fixtures.Account("a", ("1", "First"));
        var started = new List<ProcessStartInfo>();

        var result = await GameLauncher.PlayAsync(new StubServer().Client(), account, account.Characters[0], ClientStore.WithTrust(new ClientEntry("Test", script)), started.Add, CancellationToken.None);

        Assert.Equal(PlayOutcome.ClientMissing, result.Outcome);
        Assert.Empty(started);
    }

    [Fact]
    public async Task Play_for_a_character_no_longer_on_the_account_starts_nothing()
    {
        using var folder = new TempFolder();
        var server = new StubServer().Answer(HttpStatusCode.OK, Characters);
        var account = Fixtures.Account("a", ("gone", "Gone"));
        var started = new List<ProcessStartInfo>();

        var failure = await Assert.ThrowsAsync<SignInException>(() =>
            GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], ClientStore.WithTrust(new ClientEntry("Test", FakeClient(folder))), started.Add, CancellationToken.None));

        Assert.Equal(Strings.CharacterGone, failure.Message);
        Assert.Empty(started);
    }

    [Fact]
    public async Task Play_when_the_service_fails_starts_nothing_and_the_message_carries_no_answer_text()
    {
        using var folder = new TempFolder();
        var server = new StubServer().Answer(HttpStatusCode.InternalServerError, "body with " + Fixtures.SessionValue);
        var account = Fixtures.Account("a", ("1", "First"));
        var started = new List<ProcessStartInfo>();

        var failure = await Assert.ThrowsAsync<SignInException>(() =>
            GameLauncher.PlayAsync(server.Client(), account, account.Characters[0], ClientStore.WithTrust(new ClientEntry("Test", FakeClient(folder))), started.Add, CancellationToken.None));

        Assert.DoesNotContain(Fixtures.SessionValue, failure.ToString());
        Assert.Contains("500", failure.Message);
        Assert.Empty(started);
    }

    [Fact]
    public void Client_location_prefers_the_saved_path_while_it_exists()
    {
        using var folder = new TempFolder();
        var client = FakeClient(folder);
        var location = new ClientLocation(folder.Path);

        location.Save(client);
        Assert.Equal(client, location.Find());

        File.Delete(client);
        Assert.Null(location.Find());
    }

    private static string FakeClient(TempFolder folder)
    {
        var path = Path.Combine(folder.Path, "Client.exe");
        File.WriteAllBytes(path, []);
        return path;
    }
}
