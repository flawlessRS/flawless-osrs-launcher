// SPDX-License-Identifier: MIT

using System.Text.Json;

namespace OpenAccountLauncher;

internal sealed record ColumnState(int Display, int Width);

internal sealed class ColumnLayoutStore(string folder)
{
    private string FilePath => Path.Combine(folder, "columns.json");

    internal IReadOnlyList<ColumnState>? Load(int count)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<List<ColumnState>>(File.ReadAllText(FilePath));
            if (saved is null || saved.Count != count) return null;
            if (!saved.Select(c => c.Display).Order().SequenceEqual(Enumerable.Range(0, count))) return null;
            return saved.All(c => c.Width is >= 20 and <= 4000) ? saved : null;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }

    internal void Save(IReadOnlyList<ColumnState> columns)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(columns));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
