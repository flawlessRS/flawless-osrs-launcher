// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace OpenAccountLauncher;

public sealed record ClientEntry(string Name, string Path, string Arguments = "", string Trusted = "");

public sealed record ClientSet(IReadOnlyList<ClientEntry> Clients, string? Selected)
{
    public ClientEntry? Current =>
        Clients.FirstOrDefault(c => ClientStore.SameName(c.Name, Selected)) ?? Clients.FirstOrDefault();

    public ClientSet Select(string name) => this with { Selected = name };

    public ClientSet Add(ClientEntry entry) => this with { Clients = [.. Clients, entry] };

    public ClientSet Replace(string oldName, ClientEntry entry) => this with
    {
        Clients = Clients.Select(c => ClientStore.SameName(c.Name, oldName) ? entry : c).ToList(),
        Selected = ClientStore.SameName(Current?.Name, oldName) ? entry.Name : Selected
    };

    public ClientSet Remove(string name) => this with { Clients = Clients.Where(c => !ClientStore.SameName(c.Name, name)).ToList() };
}

public sealed class ClientStore(string folder)
{
    internal const string SeedName = "RuneLite";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private sealed record ClientsFile(string? Selected, List<ClientEntry>? Clients);

    public string FilePath => System.IO.Path.Combine(folder, "clients.json");

    public ClientSet Load()
    {
        try
        {
            var file = JsonSerializer.Deserialize<ClientsFile>(File.ReadAllText(FilePath), Options);
            if (file?.Clients is { } clients)
                return new(clients.Where(c => c is not null && !string.IsNullOrWhiteSpace(c.Name))
                    .Select(c => c with { Path = c.Path ?? "", Arguments = c.Arguments ?? "", Trusted = c.Trusted ?? "" }).ToList(), file.Selected);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        return Seed();
    }

    public void Save(ClientSet set)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new ClientsFile(set.Current?.Name, set.Clients.ToList()), Options));
    }

    public static string? Check(ClientEntry entry, IEnumerable<ClientEntry> others)
    {
        if (string.IsNullOrWhiteSpace(entry.Name)) return Strings.ClientNameEmpty;
        if (others.Any(o => SameName(o.Name, entry.Name))) return Strings.ClientNameTaken;
        if (string.IsNullOrWhiteSpace(entry.Path) || !File.Exists(entry.Path)) return Strings.ClientPathMissing;
        if (!System.IO.Path.GetExtension(entry.Path).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return Strings.ClientNotExe;
        return null;
    }

    public static bool IsDefaultRuneLite(string path)
    {
        try
        {
            return string.Equals(System.IO.Path.GetFullPath(path), System.IO.Path.GetFullPath(GameLauncher.DefaultClientPath), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    public static string TrustKey(string path, string arguments)
    {
        string full;
        try { full = System.IO.Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { full = path; }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full.ToLowerInvariant() + "\0" + arguments.Trim())));
    }

    public static bool IsTrusted(ClientEntry client) =>
        IsDefaultRuneLite(client.Path) || (client.Trusted.Length > 0 && string.Equals(client.Trusted, TrustKey(client.Path, client.Arguments), StringComparison.Ordinal));

    public static ClientEntry WithTrust(ClientEntry client) => client with { Trusted = TrustKey(client.Path, client.Arguments) };

    internal static bool SameName(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private ClientSet Seed()
    {
        var found = new ClientLocation(folder).Find();
        var name = found is not null && !IsDefaultRuneLite(found) && !System.IO.Path.GetFileName(found).Equals("RuneLite.exe", StringComparison.OrdinalIgnoreCase)
            ? System.IO.Path.GetFileNameWithoutExtension(found) : SeedName;
        return new([new(name, found ?? GameLauncher.DefaultClientPath)], name);
    }
}
