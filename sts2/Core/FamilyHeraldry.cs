namespace SpireLegacy;

/// <summary>Banner colors and emblems (sheets/heraldry.json). Four of each are free; the rest unlock from Chronicle entries.</summary>
public static class FamilyHeraldry
{
    public static Design.Row[] Rows(string kind) => Design.Rows("heraldry").Where(r => r.Text("kind") == kind).ToArray();
    public static int Count(string kind) => Rows(kind).Length;
    public static Design.Row Color(int index) => Rows("color")[Math.Clamp(index, 0, Count("color") - 1)];
    public static Design.Row Emblem(int index) => Rows("emblem")[Math.Clamp(index, 0, Count("emblem") - 1)];
    public static bool Unlocked(FamilyProfile profile, Design.Row row) =>
        row.Text("unlockedBy") == "none" || profile.chronicle.unlocked.Contains(row.Text("unlockedBy"));
    /// <summary>The next unlocked choice after <paramref name="current"/>, wrapping around.</summary>
    public static int Next(FamilyProfile profile, string kind, int current)
    {
        var rows = Rows(kind);
        for (var step = 1; step <= rows.Length; step++)
        {
            var index = (current + step) % rows.Length;
            if (Unlocked(profile, rows[index])) return index;
        }
        return current;
    }
    public static IEnumerable<Design.Row> UnlockedBy(string chronicleId) => Design.Rows("heraldry").Where(r => r.Text("unlockedBy") == chronicleId);
}
