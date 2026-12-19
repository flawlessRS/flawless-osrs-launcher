// SPDX-License-Identifier: MIT

using System.Security.Cryptography;
using System.Text.Json;

namespace OpenAccountLauncher;

/// <summary>
/// Keeps the signed-in accounts in one file sealed with Windows DPAPI for the current Windows user.
/// The readable form exists only in memory; the file on disk is always the sealed bytes.
/// </summary>
public sealed class AccountStore(string folder)
{
    private static readonly byte[] Purpose = "OpenAccountLauncher.accounts.v1"u8.ToArray();

    /// <summary>Full path of the sealed file.</summary>
    public string FilePath => Path.Combine(folder, "accounts.bin");

    /// <summary>True when the last <see cref="Load"/> found a file it could not open.</summary>
    public bool LastLoadFailed { get; private set; }

    /// <summary>Reads the saved accounts. A missing or unreadable file gives an empty list.</summary>
    public IReadOnlyList<Account> Load()
    {
        LastLoadFailed = false;
        byte[]? plain = null;
        try
        {
            plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Purpose, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<List<Account>>(plain) ?? throw new JsonException();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
        {
            LastLoadFailed = true;
            return [];
        }
        finally
        {
            if (plain is not null) CryptographicOperations.ZeroMemory(plain);
        }
    }

    private IReadOnlyList<Account> ReadForChange()
    {
        var saved = Load();
        return LastLoadFailed ? throw new IOException(Strings.StoreUnreadable) : saved;
    }

    /// <summary>Seals and writes the given accounts. An empty list deletes the file.</summary>
    public void Save(IReadOnlyList<Account> accounts)
    {
        if (accounts.Count == 0)
        {
            WipeAll();
            return;
        }
        Directory.CreateDirectory(folder);
        var plain = JsonSerializer.SerializeToUtf8Bytes(accounts);
        try
        {
            var staged = FilePath + ".new";
            File.WriteAllBytes(staged, ProtectedData.Protect(plain, Purpose, DataProtectionScope.CurrentUser));
            File.Move(staged, FilePath, overwrite: true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    /// <summary>
    /// Adds a freshly signed-in account. If it shares a character with a saved account it replaces
    /// that one (a repeat sign-in), keeping its place in the list.
    /// </summary>
    public IReadOnlyList<Account> Upsert(Account signedIn)
    {
        var accounts = ReadForChange().ToList();
        var ids = signedIn.Characters.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        var index = accounts.FindIndex(a => a.Characters.Any(c => ids.Contains(c.Id)));
        if (index >= 0) accounts[index] = signedIn with { Key = accounts[index].Key };
        else accounts.Add(signedIn);
        Save(accounts);
        return accounts;
    }

    /// <summary>Deletes one account's saved values from this PC.</summary>
    public IReadOnlyList<Account> Remove(string key)
    {
        var accounts = ReadForChange().Where(a => a.Key != key).ToList();
        Save(accounts);
        return accounts;
    }

    public IReadOnlyList<Account> Remove(IReadOnlyCollection<string> keys)
    {
        var accounts = ReadForChange().Where(a => !keys.Contains(a.Key)).ToList();
        Save(accounts);
        return accounts;
    }

    /// <summary>Deletes every saved account from this PC.</summary>
    public void WipeAll()
    {
        if (!Directory.Exists(folder)) return;
        File.Delete(FilePath);
        File.Delete(FilePath + ".new");
    }
}
