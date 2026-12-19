// SPDX-License-Identifier: MIT

using System.Diagnostics;
using System.Text.Json;

namespace OpenAccountLauncher;

/// <summary>What happened when the player pressed Play.</summary>
public enum PlayOutcome { Started, SessionExpired, ClientMissing, ClientNotTrusted }

/// <summary>The result of a Play press, with the up-to-date character list when the session was checked.</summary>
public sealed record PlayResult(PlayOutcome Outcome, IReadOnlyList<GameCharacter>? Characters = null);

/// <summary>
/// Starts the player's own installed game client for one character. The session is handed over in
/// environment variables only, the way the official launcher does it; nothing goes on the command line.
/// </summary>
public static class GameLauncher
{
    /// <summary>The session variables a game client reads. All are cleared before the three in use are set.</summary>
    public static readonly string[] SessionVariables =
        ["JX_SESSION_ID", "JX_CHARACTER_ID", "JX_DISPLAY_NAME", "JX_ACCESS_TOKEN", "JX_REFRESH_TOKEN"];

    /// <summary>Where a standard RuneLite install puts its program file for the current Windows user.</summary>
    public static string DefaultClientPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RuneLite", "RuneLite.exe");

    public static ProcessStartInfo BuildStartInfo(string clientPath, string sessionId, GameCharacter character, string arguments = "")
    {
        var info = new ProcessStartInfo
        {
            FileName = clientPath,
            Arguments = arguments,
            WorkingDirectory = Path.GetDirectoryName(clientPath) ?? "",
            UseShellExecute = false
        };
        foreach (var name in SessionVariables) info.Environment.Remove(name);
        info.Environment["JX_SESSION_ID"] = sessionId;
        info.Environment["JX_CHARACTER_ID"] = character.Id;
        info.Environment["JX_DISPLAY_NAME"] = character.Name;
        return info;
    }

    /// <summary>
    /// Checks the saved session with the official endpoint, then starts the client for the chosen character.
    /// An expired session or a missing client starts nothing.
    /// </summary>
    public static async Task<PlayResult> PlayAsync(SessionClient sessions, Account account, GameCharacter character, ClientEntry? client,
        Action<ProcessStartInfo> start, CancellationToken cancellation)
    {
        if (client is null || string.IsNullOrWhiteSpace(client.Path) || !File.Exists(client.Path)
            || !Path.GetExtension(client.Path).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return new(PlayOutcome.ClientMissing);
        if (!ClientStore.IsTrusted(client)) return new(PlayOutcome.ClientNotTrusted);
        IReadOnlyList<GameCharacter> characters;
        try
        {
            characters = await sessions.GetCharactersAsync(account.SessionId, cancellation);
        }
        catch (SessionExpiredException)
        {
            return new(PlayOutcome.SessionExpired);
        }
        var current = characters.FirstOrDefault(c => c.Id == character.Id) ?? throw new SignInException(Strings.CharacterGone);
        start(BuildStartInfo(client.Path, account.SessionId, current, client.Arguments));
        return new(PlayOutcome.Started, characters);
    }

    /// <summary>Starts the described process and lets it run on its own.</summary>
    public static void Start(ProcessStartInfo info)
    {
        using var process = Process.Start(info);
    }
}

/// <summary>Remembers where the player's game client is. A plain file: the location is not a secret.</summary>
public sealed class ClientLocation(string folder)
{
    private string FilePath => Path.Combine(folder, "settings.json");

    public string? Find()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(FilePath));
            return saved is not null && saved.TryGetValue("clientPath", out var path) && File.Exists(path) ? path : null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return File.Exists(GameLauncher.DefaultClientPath) ? GameLauncher.DefaultClientPath : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Saves the location the player picked.</summary>
    public void Save(string clientPath)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new Dictionary<string, string> { ["clientPath"] = clientPath }));
    }
}
