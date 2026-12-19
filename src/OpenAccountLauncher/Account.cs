// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

/// <summary>One playable character on a signed-in account.</summary>
public sealed record GameCharacter(string Id, string Name);

/// <summary>
/// One signed-in account as kept on this PC: the game session value, the characters it can play
/// and when the player signed in. Nothing else about the account is known to the app.
/// </summary>
public sealed record Account(string Key, string SessionId, IReadOnlyList<GameCharacter> Characters, DateTimeOffset SignedInAt,
    IReadOnlyList<string>? ChosenIds = null, string Name = "", string Notes = "")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<GameCharacter> Visible =>
        ChosenIds is null || !Characters.Any(c => ChosenIds.Contains(c.Id)) ? Characters : Characters.Where(c => ChosenIds.Contains(c.Id)).ToList();

    [System.Text.Json.Serialization.JsonIgnore]
    public string ShownName => string.IsNullOrWhiteSpace(Name) ? "" : Name.Trim();

    /// <summary>Text form that leaves the session value out, so an account can never be printed with it.</summary>
    public override string ToString() => $"Account {{ Key = {Key}, Characters = {Characters.Count} }}";
}
