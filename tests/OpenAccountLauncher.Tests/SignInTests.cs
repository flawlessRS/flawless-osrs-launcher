// SPDX-License-Identifier: MIT

using System.Net;

namespace OpenAccountLauncher.Tests;

public class SignInFlowTests
{
    private static readonly SignInAttempt Attempt = SignInAttempt.Create();

    [Fact]
    public void Sign_in_page_is_the_official_address_and_never_carries_the_verifier()
    {
        var page = SignInFlow.SignInPage(Attempt);
        var values = SignInFlow.Parameters(page.Query);

        Assert.Equal("https://account.jagex.com/oauth2/auth", page.GetLeftPart(UriPartial.Path));
        Assert.Equal(SignInFlow.LauncherClientId, values["client_id"]);
        Assert.Equal(Attempt.Challenge, values["code_challenge"]);
        Assert.Equal(Attempt.LauncherState, values["state"]);
        Assert.Equal(SignInFlow.LauncherRedirect, values["redirect_uri"]);
        Assert.Equal("login", values["prompt"]);
        Assert.DoesNotContain(Attempt.Verifier, page.AbsoluteUri);
    }

    [Fact]
    public void Each_attempt_gets_its_own_random_values()
    {
        var other = SignInAttempt.Create();

        Assert.NotEqual(Attempt.Verifier, other.Verifier);
        Assert.NotEqual(Attempt.LauncherState, other.LauncherState);
        Assert.NotEqual(Attempt.ConsentState, other.ConsentState);
        Assert.NotEqual(Attempt.Nonce, other.Nonce);
    }

    [Theory]
    [InlineData(SignInFlow.AuthorizationEndpoint)]
    [InlineData(SignInFlow.TokenEndpoint)]
    [InlineData(SignInFlow.SessionsEndpoint)]
    [InlineData(SignInFlow.CharactersEndpoint)]
    [InlineData(SignInFlow.LauncherRedirect)]
    public void Every_address_the_app_uses_is_on_an_official_domain(string address)
    {
        Assert.True(SignInFlow.IsOfficialPage(address));
    }

    [Theory]
    [InlineData("http://account.jagex.com/login")]
    [InlineData("https://jagex.com.example.org/login")]
    [InlineData("https://notjagex.com/")]
    [InlineData("https://example.org/?next=account.jagex.com")]
    [InlineData("https://runescape.com.example.org/")]
    [InlineData("file:///C:/page.html")]
    [InlineData("not an address")]
    public void Pages_off_the_official_domains_are_not_shown(string address)
    {
        Assert.False(SignInFlow.IsOfficialPage(address));
    }

    [Fact]
    public void Launcher_redirect_is_recognised_in_both_forms_and_gives_the_code()
    {
        var web = $"https://secure.runescape.com/m=weblogin/launcher-redirect?code=abc123&state={Attempt.LauncherState}";
        var custom = $"jagex:code=abc123,state={Attempt.LauncherState},intent=social_auth";

        Assert.True(SignInFlow.IsLauncherRedirect(web));
        Assert.True(SignInFlow.IsLauncherRedirect(custom));
        Assert.False(SignInFlow.IsLauncherRedirect("https://secure.runescape.com/m=weblogin/other?code=abc123"));
        Assert.False(SignInFlow.IsLauncherRedirect("https://account.jagex.com/m=weblogin/launcher-redirect?code=abc123"));
        Assert.Equal("abc123", SignInFlow.ReadLauncherCode(web, Attempt));
        Assert.Equal("abc123", SignInFlow.ReadLauncherCode(custom, Attempt));
    }

    [Theory]
    [InlineData("https://secure.runescape.com/m=weblogin/launcher-redirect?code=abc123&state=someone-else")]
    [InlineData("https://secure.runescape.com/m=weblogin/launcher-redirect?code=abc123")]
    [InlineData("jagex:code=abc123,state=someone-else")]
    public void Launcher_redirect_for_another_attempt_is_refused(string address)
    {
        Assert.Throws<SignInException>(() => SignInFlow.ReadLauncherCode(address, Attempt));
    }

    [Fact]
    public void Launcher_redirect_with_an_error_or_no_code_is_refused()
    {
        var error = $"https://secure.runescape.com/m=weblogin/launcher-redirect?error=access_denied&state={Attempt.LauncherState}";
        var empty = $"https://secure.runescape.com/m=weblogin/launcher-redirect?state={Attempt.LauncherState}";

        Assert.Throws<SignInException>(() => SignInFlow.ReadLauncherCode(error, Attempt));
        Assert.Throws<SignInException>(() => SignInFlow.ReadLauncherCode(empty, Attempt));
    }

    [Fact]
    public void Consent_redirect_is_recognised_only_on_plain_localhost()
    {
        Assert.True(SignInFlow.IsConsentRedirect("http://localhost/#id_token=a&code=b&state=c"));
        Assert.True(SignInFlow.IsConsentRedirect("http://localhost#id_token=a"));
        Assert.False(SignInFlow.IsConsentRedirect("http://localhost:8080/#id_token=a"));
        Assert.False(SignInFlow.IsConsentRedirect("https://localhost/#id_token=a"));
        Assert.False(SignInFlow.IsConsentRedirect("http://localhost.example.org/#id_token=a"));
        Assert.False(SignInFlow.IsOfficialPage("http://localhost/"));
    }

    [Fact]
    public void Consent_redirect_gives_the_identity_token_when_it_answers_this_attempt_and_account()
    {
        var token = Fixtures.IdentityToken(new { sub = "subject-1", nonce = Attempt.Nonce });

        var read = SignInFlow.ReadConsentIdentityToken($"http://localhost/#id_token={token}&code=c&state={Attempt.ConsentState}", Attempt, "subject-1");

        Assert.Equal(token, read);
    }

    [Fact]
    public void Consent_redirect_for_another_attempt_or_account_is_refused()
    {
        var good = Fixtures.IdentityToken(new { sub = "subject-1", nonce = Attempt.Nonce });
        var otherNonce = Fixtures.IdentityToken(new { sub = "subject-1", nonce = "someone-else" });
        string Address(string token, string state) => $"http://localhost/#id_token={token}&code=c&state={state}";

        Assert.Throws<SignInException>(() => SignInFlow.ReadConsentIdentityToken(Address(good, "someone-else"), Attempt, "subject-1"));
        Assert.Throws<SignInException>(() => SignInFlow.ReadConsentIdentityToken(Address(otherNonce, Attempt.ConsentState), Attempt, "subject-1"));
        Assert.Throws<SignInException>(() => SignInFlow.ReadConsentIdentityToken(Address(good, Attempt.ConsentState), Attempt, "subject-2"));
        Assert.Throws<SignInException>(() => SignInFlow.ReadConsentIdentityToken(Address("not-a-token", Attempt.ConsentState), Attempt, "subject-1"));
        Assert.Throws<SignInException>(() => SignInFlow.ReadConsentIdentityToken($"http://localhost/#error=denied&state={Attempt.ConsentState}", Attempt, "subject-1"));
    }
}

public class SessionClientTests
{
    [Fact]
    public void Shared_http_client_never_replays_cookies_or_follows_redirects()
    {
        using var handler = SessionClient.CreateHandler();
        Assert.False(handler.UseCookies);
        Assert.False(handler.AllowAutoRedirect);
    }

    private static readonly SignInAttempt Attempt = SignInAttempt.Create();

    [Fact]
    public async Task Code_exchange_posts_to_the_official_token_address_and_returns_who_signed_in()
    {
        var token = Fixtures.IdentityToken(new { sub = "subject-1", login_provider = "jagex" });
        var server = new StubServer().Answer(HttpStatusCode.OK, $$"""{"access_token":"a","refresh_token":"r","id_token":"{{token}}","expires_in":900}""");

        var tokens = await server.Client().ExchangeCodeAsync(Attempt, "abc123", CancellationToken.None);

        var seen = Assert.Single(server.Seen);
        Assert.Equal(HttpMethod.Post, seen.Method);
        Assert.Equal(SignInFlow.TokenEndpoint, seen.Address);
        Assert.Contains("code=abc123", seen.Body);
        Assert.Contains("code_verifier=" + Attempt.Verifier, seen.Body);
        Assert.Contains("grant_type=authorization_code", seen.Body);
        Assert.Equal(token, tokens.IdentityToken);
        Assert.Equal("subject-1", tokens.Subject);
        Assert.Equal("jagex", tokens.LoginProvider);
        Assert.DoesNotContain(token, tokens.ToString());
    }

    [Fact]
    public async Task Session_is_created_at_the_official_address_from_the_identity_token()
    {
        var server = new StubServer().Answer(HttpStatusCode.OK, $$"""{"sessionId":"{{Fixtures.SessionValue}}"}""");

        var session = await server.Client().CreateSessionAsync("identity-token", CancellationToken.None);

        var seen = Assert.Single(server.Seen);
        Assert.Equal(HttpMethod.Post, seen.Method);
        Assert.Equal(SignInFlow.SessionsEndpoint, seen.Address);
        Assert.Equal("""{"idToken":"identity-token"}""", seen.Body);
        Assert.Equal(Fixtures.SessionValue, session);
    }

    [Fact]
    public async Task Characters_are_listed_with_the_session_and_a_missing_name_is_blank()
    {
        var server = new StubServer().Answer(HttpStatusCode.OK, """[{"accountId":"1","displayName":"First"},{"accountId":"2"},{"accountId":"3","displayName":null}]""");

        var characters = await server.Client().GetCharactersAsync(Fixtures.SessionValue, CancellationToken.None);

        var seen = Assert.Single(server.Seen);
        Assert.Equal(HttpMethod.Get, seen.Method);
        Assert.Equal(SignInFlow.CharactersEndpoint, seen.Address);
        Assert.Equal("Bearer " + Fixtures.SessionValue, seen.Authorization);
        Assert.Equal([new GameCharacter("1", "First"), new GameCharacter("2", ""), new GameCharacter("3", "")], characters);
    }

    [Fact]
    public async Task An_account_with_no_characters_gives_an_empty_list()
    {
        var server = new StubServer().Answer(HttpStatusCode.OK, "[]");

        Assert.Empty(await server.Client().GetCharactersAsync(Fixtures.SessionValue, CancellationToken.None));
    }

    [Fact]
    public async Task A_session_that_is_no_longer_accepted_is_reported_as_expired()
    {
        var server = new StubServer().Answer(HttpStatusCode.Unauthorized, "");

        var expired = await Assert.ThrowsAsync<SessionExpiredException>(() => server.Client().GetCharactersAsync(Fixtures.SessionValue, CancellationToken.None));

        Assert.DoesNotContain(Fixtures.SessionValue, expired.ToString());
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, """{"error":"invalid_grant","detail":"SENTINEL-session-value-7f3a91c2"}""")]
    [InlineData(HttpStatusCode.OK, "<html>SENTINEL-session-value-7f3a91c2</html>")]
    [InlineData(HttpStatusCode.OK, """{"unexpected":"SENTINEL-session-value-7f3a91c2"}""")]
    public async Task A_failed_or_odd_answer_never_puts_answer_text_in_the_message(HttpStatusCode status, string body)
    {
        var server = new StubServer().Answer(status, body);

        var failure = await Assert.ThrowsAsync<SignInException>(() => server.Client().ExchangeCodeAsync(Attempt, "abc123", CancellationToken.None));

        Assert.DoesNotContain(Fixtures.SessionValue, failure.ToString());
    }
}
