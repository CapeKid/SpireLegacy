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
    public bool Ethereal => Row.Flag("ethereal") && !(upgraded && Row.Json.TryGetProperty("upgradeNoEthereal", out var keep) && keep.GetBoolean());
    public bool Exhaust => Row.Flag("exhaust") && !(upgraded && Row.Json.TryGetProperty("upgradeNoExhaust", out var keep) && keep.GetBoolean());
    public int Hits => Row.Number("hits") + (upgraded && Row.Json.TryGetProperty("upgradeHits", out var extra) ? extra.GetInt32() : 0);
    // X-cost cards (3.0.1): the cost orb shows X, and xHits adds that many hits per X.
    public bool XCost => Row.Json.TryGetProperty("xCost", out var x) && x.GetBoolean();
    public int XHits => Row.Json.TryGetProperty("xHits", out var x) ? x.GetInt32() : 0;
    // Hit count as printed: "X+2" or "2X+2" for X-cost cards.
    public string HitsText => HitsTextWith(null);
    // hits replaces the fixed hit number, so an upgraded count can be highlighted.
    public string HitsTextWith(string? hits) => XHits == 0 ? hits ?? Hits.ToString() : (XHits == 1 ? "X" : XHits + "X") + (Hits > 0 ? "+" + (hits ?? Hits.ToString()) : "");
    public string Power => upgraded && Row.Json.TryGetProperty("upgradePower", out var power) ? power.GetString()! : Row.Text("power");
    // Shared family cards may carry one extra line per class; only the owner's line applies in combat.
    public Design.Row? Reaction => Design.Rows("class_reactions").FirstOrDefault(r => r.Text("id") == id);
    public int ReactionAmount(string classId) => Reaction is {} reaction ? reaction.Number(classId + "Amount") + (upgraded ? reaction.Number(classId + "Upgrade") : 0) : 0;
    public int SpecialAmount => Row.Number("specialAmount") + (upgraded ? Row.Number("upgradeSpecial") : 0);
    // Exhaust-recovery cards cannot retrieve one another: Returned Prophecy makes its card free. Discard recovery has no limit, like native Hologram.
    public bool RecoverableFromExhaust => Row.Text("special") is not ("exhume" or "exhume_attack" or "exhume_next_turn" or "pocket_stash");
    private IEnumerable<Design.Row> Genes => Row.Text("rarity") == "BASIC" ? Design.Rows("starter_genes").Where(r => inherited?.Contains(r.Text("id")) == true) : [];
    public bool Mercy => Row.Text("type") == "ATTACK" && Genes.Any(r => r.Flag("mercy"));
    public int Gene(string key) => Genes.Where(r => Row.Text("type") == "ATTACK" ? key is "damage" or "heal" or "poison" || key == "block" && r.Flag("mercy") : key is "block" or "draw").Sum(r => r.Number(key));
    public int Amount(string key)
    {
        if (key == "discard") return Row.Number(key) + (upgraded ? Row.Number("upgradeDiscard") : 0);
        return Row.Number(key) + (key == "draw" ? Gene(key) : 0) + (upgraded && key != "hpLoss" && Row.Number(key) > 0 ? UpgradeIncrement(key) : 0);
    }
    public int UpgradeIncrement(string key)
    {
        var overrideKey = key switch { "draw" => "upgradeDraw", "strength" => "upgradeStrength", "nextDraw" => "upgradeNextDraw", "nextBlock" => "upgradeNextBlock", _ => null };
        // Missing overrides and the historical -1 draw sentinel use the shared increment.
        if (overrideKey != null && Row.Json.TryGetProperty(overrideKey, out var statUpgrade) && statUpgrade.GetInt32() >= 0)
            return statUpgrade.GetInt32();
        return Row.Number("upgradeMagic");
    }
    // Upgrades that change how a special reads use a separate summary row.
    private string SpecialTextKey => (Row.Text("special"), SpecialAmount) switch {
        ("discount_card", _) when upgraded => "discount_card_plus",
        ("exhaust_one", > 1) => "exhaust_up_to",
        ("refill_hand", > 0) => "refill_hand_plus",
        ("transcribe", _) when upgraded => "transcribe_plus",
        ("rewrite", _) when upgraded => "rewrite_plus",
        ("lesson", _) when upgraded => "lesson_plus",
        ("charge_gift", > 0) => "charge_gift_plus",
        _ => Row.Text("special") };
    public int Magic => Row.Number("magic") + (upgraded ? Row.Number("upgradeMagic") : 0);
    public string Rules(string? nextBlock = null, string? specialBlock = null, Func<string, string>? translate = null, string? classId = null, Func<string, int, string?>? stat = null, string? magic = null, string? hits = null, string? specialValue = null)
    {
        string Text(string english) => translate?.Invoke(english) ?? english;
        string Format(FormattableString text) => string.Format(Text(text.Format), text.GetArguments());
        var lines = new List<string>();
        var all = Row.Flag("aoe");
        var hitsText = HitsTextWith(hits);
        // Snipe discards before it hits, so its text reads in that order.
        if (Row.Text("special") == "hand_shot") lines.Add(Text("Discard your hand."));
        if (!Mercy && (Damage > 0 || Row.Text("type") == "ATTACK" && Row.Text("special") is "none" or "")) lines.Add((all, XHits > 0 || Hits > 1) switch
        {
            (true, true) => Format($"Deal {{Damage}} damage to ALL enemies {hitsText} times."),
            (true, false) => Text("Deal {Damage} damage to ALL enemies."),
            (false, true) => Format($"Deal {{Damage}} damage {hitsText} times."),
            _ => Text("Deal {Damage} damage.")
        });
        // Ally-targeted Block reads in the special line instead.
        if (Block > 0 && Row.Text("special") is not ("ally_guard" or "ward_circle")) lines.Add(XCost ? Text("Gain {Block} Block X times.") : Text("Gain {Block} Block."));
        foreach (var key in new[] { "hpLoss", "heal", "poison", "vigor", "thorns", "plated", "nextEnergy", "nextDraw", "nextBlock", "draw", "energy", "strength", "dexterity", "weak", "vulnerable", "discard" })
        {
            if (key == "draw" && Row.Text("special") == "scry") lines.Add(Text(Design.Get("special_effects", "scry").Text("summary")).Replace("{n}", specialBlock ?? SpecialAmount.ToString()));
            var amount = Amount(key); if (amount <= 0) continue;
            // The native card text colors an upgraded number green only through its card variable.
            var shown = stat?.Invoke(key, amount) ?? amount.ToString();
            lines.Add(key switch {
                "hpLoss" => Format($"Lose {shown} HP."), "heal" => Format($"Heal {shown} HP."),
                "draw" => Format($"Draw {shown} card(s)."), "discard" => Format($"Discard {shown} card(s)."),
                "nextEnergy" => Format($"Next turn, gain {shown} Energy."), "nextDraw" => Format($"Next turn, draw {shown} card(s)."), "nextBlock" => Format($"Next turn, gain {nextBlock ?? shown} Block."),
                "weak" or "vulnerable" or "poison" => all ? Format($"Apply {shown} {Text(key)} to ALL enemies.") : Format($"Apply {shown} {Text(key)}."),
                _ => Format($"Gain {shown} {Text(key)}.") });
        }
        if (Gene("heal") > 0) lines.Add(Format($"Heal {Gene("heal")} HP."));
        if (Mercy) lines.Add(Format($"Apply {MercyPoison} Poison. This inherited starter is a Skill."));
        var powerKey = Power;
        if (powerKey == "reservoir") lines.Add(Text("Overload deals 75% more damage instead of 50% more. Each additional copy played adds 25%."));
        else if (powerKey == "quiver") lines.Add(Format($"Hunter Rhythm draws {magic ?? Magic.ToString()} additional card(s)."));
        else if (powerKey == "skill_echo") lines.Add(Text("After you play 3 Skills in a turn, your next Attack that turn is played twice. Triggers once per turn."));
        else if (powerKey != "none") lines.Add(Text(Design.Get("power_effects", powerKey).Text("summary")).Replace("!M!", magic ?? Magic.ToString()));
        var special = Row.Text("special") is not ("none" or "scry") ? Text(Design.Get("special_effects", SpecialTextKey).Text("summary")).Replace("{n}", specialBlock ?? SpecialAmount.ToString()).Replace("{v}", specialValue ?? SpecialAmount.ToString()) : null; // {v}: the amount without Block modifiers (Memory Prism's Vigor).
        // A blank Knight line means the card's own special is the Knight line (Challenge, Last Stand):
        // the Compendium labels it Knight, and Mage and Ranger copies show only their own line.
        var knightSpecial = Reaction is {} own && own.Text("knight") == "" && special != null;
        if (special != null && !(knightSpecial && classId != "knight")) lines.Add(special);
        // Unowned (Compendium) cards list every class line; an heir's copy shows only its own.
        if (Reaction is {} reaction)
            foreach (var cls in classId is null ? new[] { "knight", "mage", "ranger" } : [classId])
            {
                var line = reaction.Text(cls) is { Length: > 0 } text ? Text(text).Replace("{n}", ReactionAmount(cls).ToString()) : classId is null && knightSpecial ? special : null;
                if (line != null) lines.Add(Text(Design.Get("classes", cls).Text("name")) + ": " + line);
            }
        return string.Join("\n", lines);
    }
}
