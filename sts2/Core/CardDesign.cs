namespace SpireLegacy;

public sealed class CardDesign(string id, bool upgraded = false, IEnumerable<string>? inherited = null)
{
    public Design.Row Row { get; } = Design.Get("cards", id);
    public string Id => id;
    public bool Upgraded => upgraded;
    public int Damage => Mercy ? 0 : Math.Max(0, Gene("damage") + Row.Number("damage") + (upgraded ? Row.Number("upgradeDamage") : 0));
    public int Block => Mercy ? Gene("block") : Math.Max(0, Gene("block") + Row.Number("block") + (upgraded ? Row.Number("upgradeBlock") : 0));
    public int MercyPoison => Mercy ? Gene("poison") + (upgraded ? 1 : 0) : 0;
    public int Cost => Row.Number("cost") - (upgraded && Row.Flag("upgradeCost") ? 1 : 0);
    public bool Retain => Row.Flag("retain") || (upgraded && Row.Json.TryGetProperty("upgradeRetain", out var retain) && retain.GetBoolean());
    public bool Innate => Row.Flag("innate") || (upgraded && Row.Json.TryGetProperty("upgradeInnate", out var innate) && innate.GetBoolean());
    // Shared family cards may carry one extra line per class; only the owner's line applies in combat.
    public Design.Row? Reaction => Design.Rows("class_reactions").FirstOrDefault(r => r.Text("id") == id);
    public int ReactionAmount(string classId) => Reaction is {} reaction ? reaction.Number(classId + "Amount") + (upgraded ? reaction.Number(classId + "Upgrade") : 0) : 0;
    public int SpecialAmount => Row.Number("specialAmount") + (upgraded ? Row.Number("upgradeSpecial") : 0);
    // Recovery cards cannot retrieve one another after being discounted to zero.
    public bool RecoverableFromExhaust => Row.Text("special") is not ("exhume" or "exhume_attack" or "exhume_next_turn");
    public bool RecoverableFromDiscard => RecoverableFromExhaust && Row.Text("special") != "retrieve";
    private IEnumerable<Design.Row> Genes => Row.Text("rarity") == "BASIC" ? Design.Rows("starter_genes").Where(r => inherited?.Contains(r.Text("id")) == true) : [];
    public bool Mercy => Row.Text("type") == "ATTACK" && Genes.Any(r => r.Flag("mercy"));
    public int Gene(string key) => Genes.Where(r => Row.Text("type") == "ATTACK" ? key is "damage" or "heal" or "poison" || key == "block" && r.Flag("mercy") : key is "block" or "draw").Sum(r => r.Number(key));
    public int Amount(string key)
    {
        if (key == "discard") return Row.Number(key) + (upgraded ? Row.Number("upgradeDiscard") : 0);
        var increment=Row.Number("upgradeMagic");
        var overrideKey = key switch { "draw" => "upgradeDraw", "strength" => "upgradeStrength", _ => null };
        // Missing overrides and the historical -1 draw sentinel use the shared increment.
        if (overrideKey != null && Row.Json.TryGetProperty(overrideKey, out var statUpgrade) && statUpgrade.GetInt32() >= 0)
            increment = statUpgrade.GetInt32();
        return Row.Number(key) + (key == "draw" ? Gene(key) : 0) + (upgraded && key != "hpLoss" && Row.Number(key) > 0 ? increment : 0);
    }
    public int Magic => Row.Number("magic") + (upgraded ? Row.Number("upgradeMagic") : 0);
    public string Rules(string? nextBlock = null, string? specialBlock = null, Func<string, string>? translate = null, string? classId = null)
    {
        string Text(string english) => translate?.Invoke(english) ?? english;
        string Format(FormattableString text) => string.Format(Text(text.Format), text.GetArguments());
        var lines = new List<string>();
        var all = Row.Flag("aoe");
        var hits = Row.Number("hits");
        if (!Mercy && (Damage > 0 || Row.Text("type") == "ATTACK" && Row.Text("special") is "none" or "")) lines.Add((all, hits > 1) switch
        {
            (true, true) => Format($"Deal {{Damage}} damage to ALL enemies {hits} times."),
            (true, false) => Text("Deal {Damage} damage to ALL enemies."),
            (false, true) => Format($"Deal {{Damage}} damage {hits} times."),
            _ => Text("Deal {Damage} damage.")
        });
        if (Block > 0) lines.Add(Text("Gain {Block} Block."));
        foreach (var key in new[] { "hpLoss", "heal", "poison", "vigor", "thorns", "plated", "nextEnergy", "nextDraw", "nextBlock", "draw", "energy", "strength", "dexterity", "weak", "vulnerable", "discard" })
        {
            if (key == "draw" && Row.Text("special") == "scry") lines.Add(Text(Design.Get("special_effects", "scry").Text("summary")).Replace("{n}", SpecialAmount.ToString()));
            var amount = Amount(key); if (amount <= 0) continue;
            lines.Add(key switch {
                "hpLoss" => Format($"Lose {amount} HP."), "heal" => Format($"Heal {amount} HP."),
                "draw" => Format($"Draw {amount} card(s)."), "discard" => Format($"Discard {amount} card(s)."),
                "nextEnergy" => Format($"Next turn, gain {amount} Energy."), "nextDraw" => Format($"Next turn, draw {amount} card(s)."), "nextBlock" => Format($"Next turn, gain {nextBlock ?? amount.ToString()} Block."),
                "weak" or "vulnerable" or "poison" => all ? Format($"Apply {amount} {Text(key)} to ALL enemies.") : Format($"Apply {amount} {Text(key)}."),
                _ => Format($"Gain {amount} {Text(key)}.") });
        }
        if (Gene("heal") > 0) lines.Add(Format($"Heal {Gene("heal")} HP."));
        if (Mercy) lines.Add(Format($"Apply {MercyPoison} Poison. This inherited starter is a Skill."));
        if (Row.Text("power") == "reservoir") lines.Add(Format($"Each Arcane Charge adds {Magic} extra damage to every hit of your next Attack."));
        else if (Row.Text("power") == "quiver") lines.Add(Format($"Hunter Rhythm draws {Magic} additional card(s)."));
        else if (Row.Text("power") == "skill_echo") lines.Add(Text("After you play 3 Skills in a turn, your next Attack that turn is played twice. Triggers once per turn."));
        else if (Row.Text("power") != "none") lines.Add(Text(Design.Get("power_effects", Row.Text("power")).Text("summary")).Replace("!M!", Magic.ToString()));
        if (Row.Text("special") is not ("none" or "scry")) lines.Add(Text(Design.Get("special_effects", Row.Text("special")).Text("summary")).Replace("{n}", specialBlock ?? SpecialAmount.ToString()));
        // Unowned (Compendium) cards list every class line; an heir's copy shows only its own.
        if (Reaction is {} reaction)
            foreach (var cls in classId is null ? new[] { "knight", "mage", "ranger" } : [classId])
                lines.Add(Text(Design.Get("classes", cls).Text("name")) + ": " + Text(reaction.Text(cls)).Replace("{n}", ReactionAmount(cls).ToString()));
        return string.Join("\n", lines);
    }
}
