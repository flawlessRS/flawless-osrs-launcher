// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenAccountLauncher;

/// <summary>The one-time random values that tie the answers of a sign-in to the window that asked.</summary>
public sealed record SignInAttempt(string Verifier, string Challenge, string LauncherState, string ConsentState, string Nonce)
{
    /// <summary>Creates fresh random values for one sign-in.</summary>
    public static SignInAttempt Create()
    {
        var verifier = SignInFlow.Base64Url(RandomNumberGenerator.GetBytes(48));
        return new(verifier, SignInFlow.Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            SignInFlow.Base64Url(RandomNumberGenerator.GetBytes(24)), SignInFlow.Base64Url(RandomNumberGenerator.GetBytes(24)),
            SignInFlow.Base64Url(RandomNumberGenerator.GetBytes(24)));
    }
}

/// <summary>A sign-in step that could not finish. The message is plain text that is safe to show.</summary>
public sealed class SignInException(string message) : Exception(message);

/// <summary>
/// The addresses and rules of the official launcher sign-in: which pages to open, which redirects
/// carry the answers, and how to read them. No network access happens here.
/// </summary>
public static class SignInFlow
{
    public const string AuthorizationEndpoint = "https://account.jagex.com/oauth2/auth";
    public const string TokenEndpoint = "https://account.jagex.com/oauth2/token";
    public const string SessionsEndpoint = "https://auth.jagex.com/game-session/v1/sessions";
    public const string CharactersEndpoint = "https://auth.jagex.com/game-session/v1/accounts";
    public const string LauncherRedirect = "https://secure.runescape.com/m=weblogin/launcher-redirect";
    public const string ConsentRedirect = "http://localhost";
    public const string LauncherClientId = "com_jagex_auth_desktop_launcher";
    public const string ConsentClientId = "1fddee4e-b100-4f4e-b2b0-097f9088f9d2";
    public const string LauncherScope = "openid offline gamesso.token.create user.profile.read user.entitlement.read user.game.read user.sku.read user.voucher.redeem";

    private const string CustomScheme = "jagex:";
    private static readonly string[] OfficialDomains = ["jagex.com", "runescape.com"];

    /// <summary>The official sign-in page for this attempt.</summary>
    public static Uri SignInPage(SignInAttempt attempt) => Build(AuthorizationEndpoint, new()
    {
        ["auth_method"] = "", ["login_type"] = "", ["flow"] = "launcher", ["launcher_handover_token_return"] = "true",
        ["response_type"] = "code", ["client_id"] = LauncherClientId, ["code_challenge_method"] = "S256",
        ["code_challenge"] = attempt.Challenge, ["prompt"] = "login", ["scope"] = LauncherScope,
        ["redirect_uri"] = LauncherRedirect, ["state"] = attempt.LauncherState
    });

    /// <summary>The official page where the player allows the game session for the signed-in account.</summary>
    public static Uri ConsentPage(SignInAttempt attempt, string identityToken) => Build(AuthorizationEndpoint, new()
    {
        ["prompt"] = "consent", ["redirect_uri"] = ConsentRedirect, ["response_type"] = "id_token code",
        ["client_id"] = ConsentClientId, ["scope"] = "openid offline", ["id_token_hint"] = identityToken,
        ["state"] = attempt.ConsentState, ["nonce"] = attempt.Nonce
    });

    /// <summary>True when the address is the redirect that ends the sign-in page step.</summary>
    public static bool IsLauncherRedirect(string address)
    {
        if (address.StartsWith(CustomScheme, StringComparison.OrdinalIgnoreCase)) return true;
        return Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
            && uri.Host.Equals("secure.runescape.com", StringComparison.OrdinalIgnoreCase)
            && uri.AbsolutePath.Equals("/m=weblogin/launcher-redirect", StringComparison.Ordinal);
    }

    /// <summary>True when the address is the redirect that ends the consent step.</summary>
    public static bool IsConsentRedirect(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp
        && uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && uri.Port == 80 && uri.AbsolutePath == "/";

    /// <summary>True when the address is a secure page on an official domain, the only pages the sign-in window shows.</summary>
    public static bool IsOfficialPage(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
        && OfficialDomains.Any(domain => uri.Host.Equals(domain, StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads the one-time code from the launcher redirect after checking it answers this attempt.</summary>
    public static string ReadLauncherCode(string address, SignInAttempt attempt)
    {
        var values = address.StartsWith(CustomScheme, StringComparison.OrdinalIgnoreCase)
            ? Parameters(address[CustomScheme.Length..].Replace(',', '&'))
            : Parameters(new Uri(address).Query);
        if (values.ContainsKey("error")) throw new SignInException(Strings.SignInRefused);
        if (!values.TryGetValue("state", out var state) || state != attempt.LauncherState) throw new SignInException(Strings.SignInMismatch);
        if (!values.TryGetValue("code", out var code) || string.IsNullOrWhiteSpace(code)) throw new SignInException(Strings.SignInIncomplete);
        return code;
    }

    /// <summary>
    /// Reads the identity token from the consent redirect after checking it answers this attempt
    /// and belongs to the account that just signed in.
    /// </summary>
    public static string ReadConsentIdentityToken(string address, SignInAttempt attempt, string signedInSubject)
    {
        var uri = new Uri(address);
        var values = Parameters(string.IsNullOrEmpty(uri.Fragment) ? uri.Query : uri.Fragment);
        if (values.ContainsKey("error")) throw new SignInException(Strings.SignInRefused);
        if (!values.TryGetValue("state", out var state) || state != attempt.ConsentState) throw new SignInException(Strings.SignInMismatch);
        if (!values.TryGetValue("id_token", out var identityToken) || string.IsNullOrWhiteSpace(identityToken)) throw new SignInException(Strings.SignInIncomplete);
        var claims = TokenClaims(identityToken);
        if (!claims.TryGetValue("nonce", out var nonce) || nonce != attempt.Nonce) throw new SignInException(Strings.SignInMismatch);
        if (!claims.TryGetValue("sub", out var subject) || subject != signedInSubject) throw new SignInException(Strings.SignInMismatch);
        return identityToken;
    }

    /// <summary>
    /// Reads the text claims inside an identity token. The signature is not checked here: the app
    /// makes no trust decision from these values, and the official session endpoint checks the token itself.
    /// </summary>
    public static IReadOnlyDictionary<string, string> TokenClaims(string identityToken)
    {
        try
        {
            var parts = identityToken.Split('.');
            if (parts.Length != 3) throw new FormatException();
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var json = JsonDocument.Parse(Convert.FromBase64String(payload));
            return json.RootElement.EnumerateObject()
                .Where(p => p.Value.ValueKind == JsonValueKind.String)
                .ToDictionary(p => p.Name, p => p.Value.GetString() ?? "", StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException)
        {
            throw new SignInException(Strings.SignInIncomplete);
        }
    }

    internal static string Base64Url(byte[] value) => Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static Dictionary<string, string> Parameters(string value)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in value.TrimStart('?', '#').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            var item = parts.Length == 2 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : "";
            if (!result.TryAdd(key, item)) throw new SignInException(Strings.SignInMismatch);
        }
        return result;
    }

    private static Uri Build(string endpoint, Dictionary<string, string> values) =>
        new(endpoint + "?" + string.Join('&', values.Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}")));
}
