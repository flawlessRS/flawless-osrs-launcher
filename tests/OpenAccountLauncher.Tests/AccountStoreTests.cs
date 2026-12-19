// SPDX-License-Identifier: MIT

using System.Text;

namespace OpenAccountLauncher.Tests;

public class AccountStoreTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_read_never_replaces_or_removes_the_file(bool add)
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);
        store.Save([Fixtures.Account("a", ("1", "First"))]);
        var bytes = File.ReadAllBytes(store.FilePath)[..32];
        File.WriteAllBytes(store.FilePath, bytes);

        if (add) Assert.Throws<IOException>(() => store.Upsert(Fixtures.Account("b", ("2", "Other"))));
        else Assert.Throws<IOException>(() => store.Remove("a"));
        Assert.True(bytes.SequenceEqual(File.ReadAllBytes(store.FilePath)));
    }

    [Fact]
    public void Saved_file_holds_no_readable_session_or_character_values()
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);

        store.Save([Fixtures.Account("a", ("character-id-111", "Sentinel Name"))]);

        var files = Directory.GetFiles(folder.Path, "*", SearchOption.AllDirectories);
        Assert.Equal([store.FilePath], files);
        var bytes = File.ReadAllBytes(store.FilePath);
        foreach (var secret in new[] { Fixtures.SessionValue, "character-id-111", "Sentinel Name", "SessionId" })
        {
            Assert.False(Contains(bytes, Encoding.UTF8.GetBytes(secret)), $"UTF-8 text '{secret}' is readable in the file");
            Assert.False(Contains(bytes, Encoding.Unicode.GetBytes(secret)), $"UTF-16 text '{secret}' is readable in the file");
        }
    }

    [Fact]
    public void Saved_accounts_load_back_the_same()
    {
        using var folder = new TempFolder();
        var saved = Fixtures.Account("a", ("1", "First"), ("2", ""));

        new AccountStore(folder.Path).Save([saved]);
        var loaded = Assert.Single(new AccountStore(folder.Path).Load());

        Assert.Equal(saved.Key, loaded.Key);
        Assert.Equal(saved.SessionId, loaded.SessionId);
        Assert.Equal(saved.Characters, loaded.Characters);
        Assert.Equal(saved.SignedInAt, loaded.SignedInAt);
    }

    [Fact]
    public void Signing_in_again_replaces_the_saved_account_instead_of_adding_a_copy()
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);
        store.Upsert(Fixtures.Account("first", ("1", "First")));
        store.Upsert(Fixtures.Account("other", ("9", "Other")));

        var accounts = store.Upsert(Fixtures.Account("again", ("1", "First"), ("2", "New")) with { SessionId = "renewed" });

        Assert.Equal(2, accounts.Count);
        Assert.Equal("first", accounts[0].Key);
        Assert.Equal("renewed", accounts[0].SessionId);
        Assert.Equal(2, accounts[0].Characters.Count);
        Assert.Equal("other", accounts[1].Key);
    }

    [Fact]
    public void Removing_an_account_deletes_it_and_removing_the_last_deletes_the_file()
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);
        store.Upsert(Fixtures.Account("a", ("1", "First")));
        store.Upsert(Fixtures.Account("b", ("2", "Second")));

        var left = store.Remove("a");
        Assert.Equal("b", Assert.Single(left).Key);
        Assert.Equal("b", Assert.Single(store.Load()).Key);

        Assert.Empty(store.Remove("b"));
        Assert.False(File.Exists(store.FilePath));
        Assert.Empty(Directory.GetFiles(folder.Path));
    }

    [Fact]
    public void Wipe_all_deletes_the_file()
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);
        store.Save([Fixtures.Account("a", ("1", "First"))]);

        store.WipeAll();

        Assert.Empty(Directory.GetFiles(folder.Path));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void A_file_that_cannot_be_opened_gives_no_accounts_and_says_so()
    {
        using var folder = new TempFolder();
        var store = new AccountStore(folder.Path);
        File.WriteAllBytes(store.FilePath, [1, 2, 3, 4, 5, 6, 7, 8]);

        Assert.Empty(store.Load());
        Assert.True(store.LastLoadFailed);
    }

    [Fact]
    public void Account_text_form_leaves_the_session_out()
    {
        var text = Fixtures.Account("a", ("1", "First")).ToString();

        Assert.DoesNotContain(Fixtures.SessionValue, text);
    }

    private static bool Contains(byte[] haystack, byte[] needle) => haystack.AsSpan().IndexOf(needle) >= 0;
}
