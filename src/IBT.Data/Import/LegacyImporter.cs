using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IBT.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace IBT.Data.Import;

// Loads the JSON files exported from the old project. Safe to run twice: existing rows are skipped.
public static class LegacyImporter
{
    public static async Task RunAsync(AppDbContext db, string folder)
    {
        await Import(db, folder, "movies", db.Movies, row => new Movie
        {
            MovieLensId = int.Parse(Text(row, "id")),
            Title = Text(row, "title"),
            OriginalTitle = Text(row, "originalTitle"),
            SearchText = Text(row, "searchText"),
            Year = Text(row, "year"),
            Genres = row.GetProperty("genres").EnumerateArray().Select(g => g.GetString()!).ToList(),
            Popularity = row.GetProperty("popularity").GetInt32(),
            AgeLabel = Text(row, "ageLabel"),
            MinimumAge = row.GetProperty("minimumAge").GetInt32(),
            TmdbId = row.GetProperty("tmdbId") is { ValueKind: JsonValueKind.Number } tmdb ? tmdb.GetInt32() : null,
            ImdbId = row.GetProperty("imdbId").GetString()
        });

        // The number of films each age group may see, to compare with the old app.
        foreach (var (group, age) in new[] { ("under 7", 6), ("7-12", 12), ("13-17", 17), ("18+", 18) })
            Console.WriteLine($"  allowed {group}: {await db.Movies.CountAsync(m => m.MinimumAge <= age)}");
    }

    // The same old id always becomes the same Guid, so links between tables survive.
    public static Guid NewId(string table, string oldId)
        => new(MD5.HashData(Encoding.UTF8.GetBytes($"{table}:{oldId}")));

    private static string Text(JsonElement row, string name) => row.GetProperty(name).ToString();

    private static async Task Import<T>(
        AppDbContext db, string folder, string table, DbSet<T> set, Func<JsonElement, T> map) where T : BaseEntity
    {
        var path = Path.GetFullPath(Path.Combine(folder, table + ".json"));
        if (!File.Exists(path)) throw new FileNotFoundException($"Import file not found: {path}");

        using var json = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        var existing = (await set.IgnoreQueryFilters().Select(x => x.Id).ToListAsync()).ToHashSet();
        int added = 0, total = 0;

        foreach (var row in json.RootElement.EnumerateArray())
        {
            total++;
            var id = NewId(table, Text(row, "id"));
            if (!existing.Add(id)) continue;
            var entity = map(row);
            entity.Id = id;
            set.Add(entity);
            added++;
        }

        await db.SaveChangesAsync();
        Console.WriteLine($"{table}: {total} in file, {added} added, {await set.CountAsync()} in database");
    }
}
