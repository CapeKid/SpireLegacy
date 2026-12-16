using System.Reflection;
using System.Text.Json;

namespace SpireLegacy;

/// <summary>The original authoring sheets are the shared source of truth for the port.</summary>
public static class Design
{
    private static readonly Dictionary<string, Row[]> Tables = new();
    public static IReadOnlyList<Row> Rows(string table)
    {
        if (Tables.TryGetValue(table, out var rows)) return rows;
        var assembly = typeof(Design).Assembly;
        var name = assembly.GetManifestResourceNames().Single(n => n.EndsWith($".{table}.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        using var doc = JsonDocument.Parse(stream);
        return Tables[table] = doc.RootElement.EnumerateArray().Select(e => new Row(e.Clone())).ToArray();
    }
    private sealed record IdIndex(Dictionary<string, Row> Unique, HashSet<string> Duplicates);
    private static readonly Dictionary<string, IdIndex?> Indexes = new();
    public static Row Get(string table, string id)
    {
        // An id index keeps lookups O(1); startup alone does thousands of them. Tables whose rows lack ids keep the plain scan.
        if (!Indexes.TryGetValue(table, out var index)) Indexes[table] = index = BuildIndex(Rows(table));
        if (index == null) return Rows(table).Single(r => r.Text("id") == id);
        if (index.Duplicates.Contains(id)) throw new InvalidOperationException($"Design table {table} has more than one row with id {id}.");
        return index.Unique.TryGetValue(id, out var row) ? row : throw new InvalidOperationException($"Design table {table} has no row with id {id}.");
    }
    private static IdIndex? BuildIndex(IReadOnlyList<Row> rows)
    {
        var index = new IdIndex(new(StringComparer.Ordinal), new(StringComparer.Ordinal));
        foreach (var row in rows)
        {
            if (!row.Json.TryGetProperty("id", out var value) || value.ValueKind != JsonValueKind.String) return null;
            var id = value.GetString()!;
            if (index.Duplicates.Contains(id)) continue;
            if (!index.Unique.TryAdd(id, row)) { index.Unique.Remove(id); index.Duplicates.Add(id); }
        }
        return index;
    }
    public static IEnumerable<Row> Pool(string classId, bool expanded = false) => Rows("card_pools").Concat(expanded ? Rows("branch_cards") : []).Where(r => r.Text("classId") == classId).Select(r => Get("cards", r.Text("cardId")));
    public sealed record Row(JsonElement Json)
    {
        public string Text(string key) => Json.GetProperty(key).GetString()!;
        public int Number(string key) => Json.GetProperty(key).GetInt32();
        public bool Flag(string key) => Json.GetProperty(key).GetBoolean();
        public string[] List(string key) => Json.GetProperty(key).EnumerateArray().Select(e => e.GetString()!).ToArray();
    }
}
