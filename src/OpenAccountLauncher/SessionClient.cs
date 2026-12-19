// SPDX-License-Identifier: MIT

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace OpenAccountLauncher;

/// <summary>What the token endpoint returned that the sign-in still needs. Held in memory only, never saved.</summary>
public sealed record SignInTokens(string IdentityToken, string Subject, string LoginProvider)
{
    /// <summary>Text form that leaves the token out.</summary>
    public override string ToString() => "SignInTokens";
}

/// <summary>The saved game session is no longer accepted; the player has to sign in again.</summary>
public sealed class SessionExpiredException() : Exception(Strings.SessionExpired);

/// <summary>
/// The app's only own network calls: three requests to the official sign-in and game-session
/// endpoints named in <see cref="SignInFlow"/>. Failure messages carry a status number, never a response body.
/// </summary>
public sealed class SessionClient(HttpClient http)
{
    /// <summary>Creates the client used by the app: no redirects followed, short timeouts.</summary>
    public static SessionClient CreateDefault() => new(new HttpClient(CreateHandler())
    { Timeout = TimeSpan.FromSeconds(30) });

    internal static SocketsHttpHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ConnectTimeout = TimeSpan.FromSeconds(15)
    };

    /// <summary>Swaps the one-time code from the sign-in page for the identity token of the signed-in account.</summary>
    public async Task<SignInTokens> ExchangeCodeAsync(SignInAttempt attempt, string code, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignInFlow.TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code", ["client_id"] = SignInFlow.LauncherClientId, ["code"] = code,
                ["code_verifier"] = attempt.Verifier, ["redirect_uri"] = SignInFlow.LauncherRedirect
            })
        };
        using var json = await SendAsync(request, cancellation);
        var identityToken = Required(json.RootElement, "id_token");
        var claims = SignInFlow.TokenClaims(identityToken);
        if (!claims.TryGetValue("sub", out var subject) || string.IsNullOrWhiteSpace(subject)) throw new SignInException(Strings.SignInIncomplete);
        return new(identityToken, subject, claims.GetValueOrDefault("login_provider", ""));
    }

    /// <summary>Asks the official game-session endpoint for a session value for the account behind the identity token.</summary>
    public async Task<string> CreateSessionAsync(string consentIdentityToken, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignInFlow.SessionsEndpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(new { idToken = consentIdentityToken }), Encoding.UTF8, "application/json")
        };
        using var json = await SendAsync(request, cancellation);
        return Required(json.RootElement, "sessionId");
    }

    /// <summary>
    /// Lists the characters of a game session. Throws <see cref="SessionExpiredException"/> when the
    /// session is no longer accepted.
    /// </summary>
    public async Task<IReadOnlyList<GameCharacter>> GetCharactersAsync(string sessionId, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, SignInFlow.CharactersEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessionId);
        using var json = await SendAsync(request, cancellation);
        return ParseCharacters(json.RootElement);
    }

    internal static IReadOnlyList<GameCharacter> ParseCharacters(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array) throw new SignInException(Strings.UnexpectedAnswer);
        var characters = new List<GameCharacter>();
        foreach (var row in root.EnumerateArray())
        {
            var id = row.ValueKind == JsonValueKind.Object && row.TryGetProperty("accountId", out var idValue) && idValue.ValueKind == JsonValueKind.String
                ? idValue.GetString() : null;
            if (string.IsNullOrWhiteSpace(id)) throw new SignInException(Strings.UnexpectedAnswer);
            var name = row.TryGetProperty("displayName", out var nameValue) && nameValue.ValueKind == JsonValueKind.String
                ? nameValue.GetString() ?? "" : "";
            characters.Add(new(id, name.Trim()));
        }
        return characters;
    }

    private async Task<JsonDocument> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
    {
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellation);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            throw new SignInException(Strings.NoConnection);
        }
        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized && request.RequestUri?.AbsoluteUri == SignInFlow.CharactersEndpoint)
                throw new SessionExpiredException();
            if (!response.IsSuccessStatusCode)
                throw new SignInException(string.Format(Strings.ServerRefused, (int)response.StatusCode));
            try
            {
                return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellation));
            }
            catch (JsonException)
            {
                throw new SignInException(Strings.UnexpectedAnswer);
            }
        }
    }

    private static string Required(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var property)
        && property.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.GetString())
            ? property.GetString()! : throw new SignInException(Strings.UnexpectedAnswer);
}
