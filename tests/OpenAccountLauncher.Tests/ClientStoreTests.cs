// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher.Tests;

public class ClientStoreTests
{
    [Fact]
    public void A_first_run_seeds_one_RuneLite_client_without_writing_a_file()
    {
        using var folder = new TempFolder();

        var set = new ClientStore(folder.Path).Load();

        var seed = Assert.Single(set.Clients);
        Assert.Equal("RuneLite", seed.Name);
        Assert.Equal("", seed.Arguments);
        Assert.Equal("RuneLite", set.Current!.Name);
        Assert.False(File.Exists(Path.Combine(folder.Path, "clients.json")));
    }

    [Fact]
    public void The_old_single_location_is_carried_over_once()
    {
        using var folder = new TempFolder();
        var path = Path.Combine(folder.Path, "RuneLite.exe");
        File.WriteAllBytes(path, []);
        new ClientLocation(folder.Path).Save(path);
        var store = new ClientStore(folder.Path);

        Assert.Equal(new ClientEntry("RuneLite", path), store.Load().Current);

        var other = Path.Combine(folder.Path, "Other.exe");
        File.WriteAllBytes(other, []);
        store.Save(new ClientSet([new("Mine", other, "-x")], "Mine"));
        new ClientLocation(folder.Path).Save(path);

        Assert.Equal(new ClientEntry("Mine", other, "-x"), store.Load().Current);
    }

    [Fact]
    public void A_carried_over_program_that_is_not_RuneLite_keeps_its_own_name()
    {
        using var folder = new TempFolder();
        var path = Path.Combine(folder.Path, "BotClient.exe");
        File.WriteAllBytes(path, []);
        new ClientLocation(folder.Path).Save(path);

        Assert.Equal(new ClientEntry("BotClient", path), new ClientStore(folder.Path).Load().Current);
    }

    [Fact]
    public void Clients_selection_and_arguments_survive_a_save_and_load()
    {
        using var folder = new TempFolder();
        var store = new ClientStore(folder.Path);
        var set = new ClientSet([new("A", @"C:\a.exe", "--one \"two\""), new("B", @"C:\b.exe")], "B");

        store.Save(set);
        var loaded = new ClientStore(folder.Path).Load();

        Assert.Equal(set.Clients, loaded.Clients);
        Assert.Equal("B", loaded.Current!.Name);
        Assert.DoesNotContain("JX_", File.ReadAllText(store.FilePath));
    }

    [Fact]
    public void A_damaged_file_falls_back_to_the_seed()
    {
        using var folder = new TempFolder();
        File.WriteAllText(Path.Combine(folder.Path, "clients.json"), "{not json");

        Assert.Equal("RuneLite", Assert.Single(new ClientStore(folder.Path).Load().Clients).Name);
    }

    [Fact]
    public void Removing_the_selected_client_falls_back_and_renaming_it_keeps_it_selected()
    {
        var set = new ClientSet([new("A", "a"), new("B", "b")], "B");

        Assert.Equal("A", set.Remove("b").Current!.Name);
        Assert.Equal("C", set.Replace("B", new ClientEntry("C", "c")).Current!.Name);
        Assert.Equal("C", set.Replace("B", new ClientEntry("C", "c")).Selected);
    }

    [Fact]
    public void A_duplicate_name_is_refused_ignoring_case_and_spaces()
    {
        using var folder = new TempFolder();
        var path = Path.Combine(folder.Path, "RuneLite.exe");
        File.WriteAllBytes(path, []);
        var existing = new ClientEntry("RuneLite", path);

        Assert.Equal(Strings.ClientNameTaken, ClientStore.Check(new ClientEntry(" runelite ", path), [existing]));
        Assert.Null(ClientStore.Check(new ClientEntry("Other", path), [existing]));
        Assert.Equal(Strings.ClientNameEmpty, ClientStore.Check(new ClientEntry("", path), []));
        Assert.Equal(Strings.ClientPathMissing, ClientStore.Check(new ClientEntry("X", Path.Combine(folder.Path, "no.exe")), []));
    }
}
