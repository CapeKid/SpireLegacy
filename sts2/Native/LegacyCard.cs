using BaseLib.Utils;
using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Saves.Runs;
using System.Text.Json;

namespace SpireLegacy;

public abstract class LegacyCard : CustomCardModel
{
    public string Key => GetType().Name[2..];
    [SavedProperty] public string TraitSnapshot { get; set; } = "";
    [SavedProperty] public int DiscardRewardTurn { get; set; } = -1;
    [SavedProperty] public int RetainedGrowth { get; set; }
    // Heirloom Blade: damage the deck card has earned from Elites and Bosses this run.
    [SavedProperty] public int HeirloomGrowth { get; set; }
    public override Task AfterCombatVictory(MegaCrit.Sts2.Core.Rooms.CombatRoom room) { InheritVictory(room.RoomType); return Task.CompletedTask; }
    internal void InheritVictory(MegaCrit.Sts2.Core.Rooms.RoomType room)
    {
        if (Row.Text("special") != "heirloom_growth" || Pile?.Type != PileType.Deck || room is not (MegaCrit.Sts2.Core.Rooms.RoomType.Elite or MegaCrit.Sts2.Core.Rooms.RoomType.Boss)) return;
        HeirloomGrowth += DesignCard.SpecialAmount;
        DynamicVars.Damage.BaseValue += DesignCard.SpecialAmount;
    }
    // Study: combats in which this deck card has been played.
    [SavedProperty] public int LessonCombats { get; set; }
    private object? lessonCombat;
    // Replays and repeat plays count once per combat. The deck card holds the count; the combat copy mirrors it for its text.
    internal async Task AdvanceLesson(PlayerChoiceContext context)
    {
        if (DeckVersion is not LegacyCard { Pile.Type: PileType.Deck } lesson || CombatState is null || lesson.lessonCombat == CombatState) return;
        lesson.lessonCombat = CombatState;
        LessonCombats = ++lesson.LessonCombats;
        if (LessonCombats < DesignCard.SpecialAmount) return;
        await CardPileCmd.RemoveFromDeck(lesson);
        DeckVersion = null;
        var pupils = PileType.Deck.GetPile(Owner).Cards.Where(c => c.IsUpgradable).ToArray();
        if (pupils.Length == 0) return;
        if (!IsUpgraded) { CardCmd.Upgrade(pupils[Owner.RunState.Rng.CombatCardSelection.NextInt(pupils.Length)]); return; }
        foreach (var pupil in (await CardChoiceLifetime.Run(Owner, () => CardSelectCmd.FromSimpleGrid(context, pupils, Owner, new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, 1)))).ToArray())
            if (pupil.IsUpgradable) CardCmd.Upgrade(pupil);
    }
    private string LessonLine => Row.Text("special") == "lesson" && IsMutable && LessonCombats > 0 ? "\n" + HeirLocalization.Format($"({LessonCombats} of {DesignCard.SpecialAmount} combats)") : "";
    // Which stat grows: while Retained, or from wasted Arcane Charges (Fireball). The "_reset" forms spend the growth when played.
    internal static string? GrowthStat(string special) => special switch {
        "retain_damage" or "retain_damage_reset" or "overflow_damage_reset" => "damage",
        "retain_block" or "retain_block_reset" => "block",
        _ => null };
    private string? Growth => GrowthStat(Row.Text("special"));
    public CardDesign DesignCard => new(Key, IsUpgraded, IsMutable && TraitSnapshot.Length > 0 ? JsonSerializer.Deserialize<string[]>(TraitSnapshot)! : IsMutable && Owner!=null ? PlayerBloodlines.Heir(Owner).traits : PlayerBloodlines.Creating.Value?.heir.traits ?? Runtime.Heir.traits);
    protected Design.Row Row => Design.Get("cards", Key);
    protected LegacyCard(string key) : base(Design.Get("cards", key).Number("cost"), Enum.Parse<CardType>(Design.Get("cards", key).Text("type"), true), Enum.Parse<CardRarity>(Design.Get("cards", key).Text("rarity"), true), GetTarget(key), autoAdd: false) { }
    private static TargetType GetTarget(string key)
    {
        var row = Design.Get("cards", key);
        if (row.Flag("aoe") || row.Text("special") == "random_attack") return TargetType.AllEnemies;
        if (AllyTargeted(row.Text("special"))) return TargetType.AnyAlly;
        return row.Text("type") == "ATTACK" || row.Number("poison") + row.Number("weak") + row.Number("vulnerable") > 0 || row.Text("special") is "double_poison" or "poison_twice" ? TargetType.AnyEnemy : TargetType.Self;
    }
    // Co-op cards choose another player, like native Lift or Tutor.
    internal static bool AllyTargeted(string special) => special is "ally_guard" or "sworn_protector" or "ally_draw_charge" or "charge_gift" or "arcane_tether" or "margin_notes" or "loaned_arrows";
    public override CardMultiplayerConstraint MultiplayerConstraint => Design.Rows("coop_cards").Any(r => r.Text("cardId") == Key) ? CardMultiplayerConstraint.MultiplayerOnly : CardMultiplayerConstraint.None;
    // Living players on the owner's side, other than the owner.
    internal IEnumerable<Creature> OtherPlayers => CombatState?.GetTeammatesOf(Owner.Creature).Where(c => c != null && c != Owner.Creature && c.IsAlive && c.IsPlayer).ToArray() ?? [];
    public override CardPoolModel Pool => IsMutable && Owner?.Character is HeirCharacter heir ? heir.CardPool : ModelDb.Character<HeirCharacter>().CardPool;
    protected override bool HasEnergyCostX => Row.Json.TryGetProperty("xCost", out var x) && x.GetBoolean();
    // X for the current play, including Chemical X style bonuses; 0 outside a play.
    internal int XValue;
    public override CardType Type => DesignCard.Mercy ? CardType.Skill : base.Type;
    // BaseLib infers this from the presence of a BlockVar, including our zero-value
    // compatibility slot. Enchantment eligibility must reflect actual card effects.
    public override bool GainsBlock => DesignCard.Block > 0 || Row.Number("nextBlock") > 0 || HasSpecialBlock || Row.Text("special") == "double_block";
    public bool HasSpecialBlock => Row.Text("special") is "discard_block" or "exhaust_block" or "exhaust_nonattacks" or "guard_block" or "screen_allies" or "memory_prism" or "discard_guard" or "lone_attack_block";
    public BlockVar NextBlock => (BlockVar)DynamicVars["BlockNextTurn"];
    public BlockVar SpecialBlock => (BlockVar)DynamicVars["SpecialBlock"];
    // Other upgradable special amounts (such as Counter Lunge's Block bonus) use a plain variable so
    // the upgrade preview and upgraded cards show the number in green, like Damage and Block.
    // Memory Prism prints its amount as Block and as Vigor, so it carries both variables.
    public bool HasSpecialAmount => (!HasSpecialBlock || Row.Text("special") == "memory_prism") && Row.Text("special") is not ("none" or "") && Row.Number("upgradeSpecial") != 0;
    public DynamicVar SpecialAmount => DynamicVars["SpecialAmount"];
    public override Texture2D CustomPortrait => Runtime.Texture(Design.Get("card_art", Row.Text("art")).Text("path"));
    public override string PortraitPath => MissingPortraitPath;
    public override string BetaPortraitPath => MissingPortraitPath;
    public override IEnumerable<string> AllPortraitPaths => [];
    public override List<(string, string)> Localization
    {
        get
        {
            var entries = HeirLocalization.Entries(("title", Row.Text("name")), ("description", "{Rules}"), ("returnPrompt", "Choose cards to return to your hand."), ("attackReturnPrompt", "Choose Attacks to return to your hand."));
            if (Row.Text("special") == "discount_card") entries.Add(("discountPrompt", HeirLocalization.Text("Choose a card to discount this turn.")));
            if (Row.Text("special") == "transcribe") entries.Add(("transcribePrompt", HeirLocalization.Text("Choose a card to copy.")));
            if (Row.Text("special") == "pocket_stash") entries.Add(("stashPrompt", HeirLocalization.Text("Choose a card to pocket until next turn.")));
            if (Row.Text("power") == "retained_draw") entries.Add(("bookmarkPrompt", HeirLocalization.Text("Choose a card to bookmark.")));
            if (Row.Text("special") == "tip_attack") entries.Add(("tipPrompt", HeirLocalization.Text("Choose an Attack to tip with Poison.")));
            if (Row.Text("special") == "discount_choice") entries.Add(("discountPrompt", HeirLocalization.Text("Choose cards to discount this turn.")));
            return entries;
        }
    }
    protected override void AddExtraArgsToDescription(LocString description) => description.Add("Rules", DesignCard.Rules(
        Row.Number("nextBlock") > 0 ? NextBlock.ToHighlightedString(false) : null,
        HasSpecialBlock ? SpecialBlock.ToHighlightedString(false) : HasSpecialAmount ? SpecialAmount.ToHighlightedString(false) : null, HeirLocalization.Text, ClassReactions.ClassOf(this), StatText, HasMagicVar ? DynamicVars["PowerMagic"].ToHighlightedString(false) : null, HasHitsVar ? DynamicVars["HitCount"].ToHighlightedString(false) : null, HasSpecialBlock && HasSpecialAmount ? SpecialAmount.ToHighlightedString(false) : null).Replace("{Damage}", DynamicVars.Damage.ToHighlightedString(false)).Replace("{Block}", DynamicVars.Block.ToHighlightedString(false)) + LessonLine + HitsLine + MottoLine);
    // Stat lines whose number an upgrade changes (Barbed Arrow's Poison, for example) get their own
    // variable so the upgrade preview and upgraded cards show that number in green.
    internal static readonly string[] UpgradableStats = ["heal", "poison", "vigor", "thorns", "plated", "nextEnergy", "nextDraw", "draw", "energy", "strength", "dexterity", "weak", "vulnerable", "discard"];
    private int StatUpgrade(string key) => new CardDesign(Key, true).Amount(key) - new CardDesign(Key).Amount(key);
    internal bool HasStatVar(string key) => new CardDesign(Key).Amount(key) > 0 && StatUpgrade(key) != 0;
    // Power-line numbers (!M!) and upgraded hit counts are highlighted the same way.
    internal bool HasMagicVar => Row.Text("power") is { Length: > 0 } and not "none" && Row.Number("upgradeMagic") != 0;
    internal bool HasHitsVar => Row.Json.TryGetProperty("upgradeHits", out var extra) && extra.GetInt32() != 0;
    internal string? StatText(string key, int amount) => DynamicVars.TryGetValue("Stat_" + key, out var stat) && (int)stat.BaseValue == amount ? stat.ToHighlightedString(false) : null;
    // Hit count for a play, shared by the card text and the attack itself (#219).
    // Executioner Axe's own HP loss lands after its hits, so it never primes the same play.
    internal int AttackHits(Creature? target) => Row.Text("special") == "chain_volley" ? Owner.Creature.GetPower<P_class>()?.AttacksThisTurn ?? 0
        : DesignCard.Hits + DesignCard.XHits * XValue + (Row.Text("special") == "blood_double" && Owner.Creature.GetPower<P_class>() is { CardHpLossesThisTurn: > 0 } ? 1 : 0)
        + (Row.Text("special") == "grudge_repeat" && target is {} marked && (marked.GetPowerAmount<WeakPower>() > 0 || marked.GetPowerAmount<VulnerablePower>() > 0) ? 1 : 0)
        + (Row.Text("special") == "flow_hits" && OverloadReadyNow ? DesignCard.SpecialAmount : 0)
        + (Row.Text("special") == "discipline_hits" && Discipline >= 2 ? DesignCard.SpecialAmount : 0);
    // Overload cards (Conduit Lance, Moonstone Lance, Rune Detonation...): would this Attack Overload?
    internal bool OverloadReadyNow => CardEffects.OverloadReady(this);
    // Barbed Arrow and Hooked Arrow: would this play trigger Hunter Rhythm?
    internal bool RhythmReadyNow => PlayerBloodlines.Heir(Owner).classId == "ranger" && Owner.Creature.GetPower<P_class>() is {} rhythm && rhythm.RhythmReadyFor(this);
    // Knight Discipline, read live for card text and damage.
    internal int Discipline => Owner.Creature.GetPower<P_class>() is { IsKnight: true } counter ? counter.Charges : 0;
    // Patient Riposte: no HP lost to enemies since the owner's last turn ended.
    internal bool Unhurt => Owner.Creature.GetPower<P_class>() is { HurtSinceLastTurn: false };
    // Ember Dart: a Mage holding 2 or more Arcane Charges.
    internal bool ChargedDamageReady => Owner.Creature.GetPower<P_class>() is { IsMage: true, Charges: >= 2 };
    // Warding Verse counts Skills played before it, and a replay does not count its own first play.
    internal int OtherSkillsThisTurn => Owner.Creature.GetPower<P_class>()?.SkillsBefore(this) ?? 0;
    // Lie in Wait: no Attack has been played yet this turn, so it can still be the only one.
    internal bool LoneAttackOpen => Owner.Creature.GetPower<P_class>() is { AttackCardsThisTurn: 0 };
    // Like native variable multi-hit cards (My Shinies, Flechettes), show live values in combat.
    // Target the native card text is rendered for (NCard passes it while aiming); null otherwise.
    internal static readonly AsyncLocal<Creature?> DescriptionTarget = new();
    // Enemy this card's text was last rendered for while aiming; null once it renders untargeted again.
    internal Creature? AimedTarget;
    // Native gold border for a ready bonus hit, like Dismantle (#239). While aiming, Inherited Grudge
    // follows the selected target so the border agrees with the live hit preview.
    protected override bool ShouldGlowGoldInternal => InCombat && Row.Text("special") switch
    {
        "blood_double" => AttackHits(null) > DesignCard.Hits,
        "rhythm_poison" or "rhythm_retrieve" or "rhythm_energy" or "rhythm_vulnerable_first" => RhythmReadyNow,
        "flow_hits" or "full_charge_bonus" or "charged_energy" or "arcane_poison" or "overload_vulnerable" => OverloadReadyNow,
        "discarded_poison" => CardEffects.DiscardedPoison(this) > 0,
        "flow_cycle" => PlayerBloodlines.Heir(Owner).classId == "mage" && Owner.Creature.GetPower<P_class>() is { ArcaneDrawUsed: true },
        "discipline_cut_draw" => Discipline > 0,
        "discipline_hits" => Discipline >= 2,
        "unhurt_bonus" => Unhurt,
        "charged_damage" => ChargedDamageReady,
        "skill_flow_block" => OtherSkillsThisTurn >= 2,
        "lone_attack_block" => LoneAttackOpen,
        "intent_block" => AimedTarget is { IsAlive: true } eyed && CombatState!.HittableEnemies.Contains(eyed)
            ? CardEffects.IntendedDamage(Owner, eyed) > 1
            : CombatState!.HittableEnemies.Any(e => CardEffects.IntendedDamage(Owner, e) > 1),
        "grudge_repeat" => AimedTarget is { IsAlive: true } aimed && CombatState!.HittableEnemies.Contains(aimed)
            ? AttackHits(aimed) > DesignCard.Hits
            : CombatState!.HittableEnemies.Any(e => AttackHits(e) > DesignCard.Hits),
        _ => false
    };
    private bool InCombat => IsMutable && CombatState != null && Owner?.Creature.GetPower<P_class>() != null;
    private string HitsLine => !InCombat ? "" : Row.Text("special") switch
    {
        "chain_volley" or "blood_double" or "flow_hits" or "discipline_hits" when AttackHits(null) is var hits => "\n" + (hits == 1 ? HeirLocalization.Format($"(Hits {hits} time)") : HeirLocalization.Format($"(Hits {hits} times)")),
        // Inherited Grudge depends on the target, so it shows only while one is being aimed at (#233).
        "grudge_repeat" when DescriptionTarget.Value is {} aimed && AttackHits(aimed) is var hits => "\n" + (hits == 1 ? HeirLocalization.Format($"(Hits {hits} time)") : HeirLocalization.Format($"(Hits {hits} times)")),
        // Finishing Flurry deals one hit, so it shows the count its damage is multiplied by.
        "chain_damage" => "\n" + HeirLocalization.Format($"(Other Attacks this turn: {Owner.Creature.GetPower<P_class>()!.AttacksThisTurn})"),
        "charge_vulnerable" =>"\n" + HeirLocalization.Format($"(Applies {DesignCard.Amount("vulnerable") + CardEffects.ChargeVulnerable(this)} Vulnerable)"),
        // Arrow for Arrow depends on the target, like Inherited Grudge.
        "intent_block" when DescriptionTarget.Value is { IsAlive: true, IsPlayer: false } shooter => "\n" + HeirLocalization.Format($"(Gains {CardEffects.IntendedDamage(Owner, shooter) / 2} Block)"),
        "discarded_poison" => "\n" + HeirLocalization.Format($"(Applies {DesignCard.Amount("poison") + CardEffects.DiscardedPoison(this)} Poison)"),
        _ => ""
    };
    // Flavor only: the owner's family motto, quoted under Family Motto's rules. Written mottos are
    // validated to letters, digits and plain punctuation, so they carry no markup or format braces.
    private string MottoLine => Key == "family_motto" && PlayerBloodlines.Motto(IsMutable ? Owner : null) is { Length: > 0 } motto ? "\n“" + (FamilyChronicle.PresetMottos.Contains(motto) ? HeirLocalization.Text(motto) : motto) + "”" : "";
    protected override IEnumerable<DynamicVar> CanonicalVars {
        get {
            var design = new CardDesign(Key);
            yield return new DamageVar(design.Damage, ValueProp.Move);
            yield return new BlockVar(design.Block, ValueProp.Move);
            if (Row.Number("nextBlock") > 0) yield return new BlockVar("BlockNextTurn", design.Amount("nextBlock"), ValueProp.Move);
            // Screening Volley's ally Block is card Block, so the Heir's Dexterity applies (like Lift). Cast Off and
            // Spell Pyre apply it to each Exhausted card, like Second Wind. Crosswind and Lie in Wait pay card Block too.
            if (HasSpecialBlock) yield return new BlockVar("SpecialBlock", design.SpecialAmount, Row.Text("special") is "screen_allies" or "exhaust_nonattacks" or "memory_prism" or "discard_guard" or "lone_attack_block" ? ValueProp.Move : ValueProp.Unpowered);
            if (HasSpecialAmount) yield return new DynamicVar("SpecialAmount", design.SpecialAmount);
            if (HasMagicVar) yield return new DynamicVar("PowerMagic", design.Magic);
            if (HasHitsVar) yield return new DynamicVar("HitCount", design.Hits);
            foreach (var key in UpgradableStats.Where(HasStatVar)) yield return new DynamicVar("Stat_" + key, design.Amount(key));
        }
    }
    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        if (TraitSnapshot.Length > 0) return;
        if (PlayerBloodlines.Creating.Value is not {} creating) return;
        TraitSnapshot = JsonSerializer.Serialize(creating.heir.traits);
        RefreshInheritedStats();
    }
    public void CaptureOwnerTraits() {
        if(Owner==null)return;
        var traits=JsonSerializer.Serialize(PlayerBloodlines.Heir(Owner).traits);
        if(TraitSnapshot==traits)return;
        // Rebinding replaces the inherited contribution without erasing
        // card-local buffs, enchantments or retained growth.
        var previous=new CardDesign(Key,IsUpgraded,TraitSnapshot.Length>0?JsonSerializer.Deserialize<string[]>(TraitSnapshot)!:[]);
        TraitSnapshot=traits;
        DynamicVars.Damage.BaseValue+=DesignCard.Damage-previous.Damage;
        DynamicVars.Block.BaseValue+=DesignCard.Block-previous.Block;
    }
    protected override void AfterDeserialized() { base.AfterDeserialized(); RefreshInheritedStats(); }
    protected override void AfterDowngraded() { base.AfterDowngraded(); RefreshInheritedStats(); }
    private void RefreshInheritedStats()
    {
        DynamicVars.Damage.BaseValue = DesignCard.Damage + HeirloomGrowth + (Growth=="damage" ? RetainedGrowth : 0);
        DynamicVars.Block.BaseValue = DesignCard.Block + (Growth=="block" ? RetainedGrowth : 0);
        if (Row.Number("nextBlock") > 0) NextBlock.BaseValue = DesignCard.Amount("nextBlock");
        if (HasSpecialBlock) SpecialBlock.BaseValue = DesignCard.SpecialAmount;
    }
    // Like native cards, explain each native power the card applies, and the class mechanic it names (#232).
    private static readonly string[] TipPowers = ["weak", "vulnerable", "poison", "strength", "dexterity", "vigor", "thorns"];
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            var design = DesignCard; var special = Row.Text("special");
            var keys = TipPowers.Where(k => design.Amount(k) != 0).ToList();
            if (design.Power is "intangible" or "buffer" or "thorns") keys.Add(design.Power);
            keys.AddRange(special switch {
                "charge_vulnerable" or "vulnerable_bonus" or "overload_vulnerable" => ["vulnerable"],
                "double_poison" or "poison_twice" or "hit_poison" or "arcane_poison" or "charge_poison" or "discard_poison" or "tip_attack" => ["poison"],
                "hex_bonus" or "grudge_repeat" => ["weak", "vulnerable"],
                "marked_bonus" => ["vulnerable", "poison"],
                "exhume_attack" or "memory_prism" => ["vigor"],
                "guard_strength" => ["strength"],
                _ => [] });
            var tips = base.ExtraHoverTips.Concat(keys.Distinct().Select(k => HoverTipFactory.FromPower(LegacyPowers.Get(k)))).ToList();
            var cls = ClassReactions.ClassOf(this) ?? Row.Text("classId");
            var rules = design.Rules(null, null, null, cls is "knight" or "mage" or "ranger" ? cls : null);
            foreach (var mechanic in Design.Rows("class_mechanics"))
                if (rules.Contains(mechanic.Text("name")) || mechanic.Text("id") == "mage" && rules.Contains("Arcane Charge"))
                    tips.Add(ClassMechanicTip(mechanic.Text("id")));
            return tips;
        }
    }
    internal static IHoverTip ClassMechanicTip(string cls)
    {
        var title = new LocString("powers", ModelDb.Power<P_class>().Id.Entry + ".title");
        title.Add("ClassTitle", Design.Get("class_mechanics", cls).Localized("name"));
        return new HoverTip(title, Design.Get("classes", cls).Localized("summary"), Runtime.Texture("heir/presentation/power-" + (cls == "knight" ? "discipline" : "class-" + cls) + ".png"));
    }
    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { ("exhaust", CardKeyword.Exhaust), ("retain", CardKeyword.Retain), ("ethereal", CardKeyword.Ethereal), ("innate", CardKeyword.Innate) }.Where(e => Row.Flag(e.Item1)).Select(e => e.Item2);
    // Native Strike is a name family (Twin Strike, Pommel Strike); native Defend is only the
    // starter Defend. Tower Guard, Household Guard etc. must not pass Defend checks (Fasten, Goopy) (#230).
    internal static readonly HashSet<string> StarterDefends = ["knight_guard", "mage_guard", "ranger_guard"];
    protected override HashSet<CardTag> CanonicalTags => Key.EndsWith("_strike") ? [CardTag.Strike] : StarterDefends.Contains(Key) ? [CardTag.Defend] : [];
    protected override async Task OnPlay(PlayerChoiceContext context, CardPlay play)
    {
        var design = DesignCard;
        XValue = HasEnergyCostX ? ResolveEnergyXValue() : 0;
        try { await PlayCard(context, play, design); } finally { XValue = 0; ShotCards = null; }
    }
    private async Task PlayCard(PlayerChoiceContext context, CardPlay play, CardDesign design)
    {
        if (Key is "knight_banner_charge" or "knight_crimson_banner" or "banner_volley") HeirVisuals.BannerReaction(Owner.Creature);
        // Lock in the Discipline that lowered the cost before hits can change it.
        // Auto-plays and replays pay no cost, so they spend none.
        RoyalSpend = Row.Text("special") == "royal_execute" && !play.IsAutoPlay && play.IsFirstInSeries ? DisciplineDiscount : 0;
        var repeatPoison = Row.Text("special") == "arcane_poison" && OverloadReadyNow;
        // Cards drawn by these discards stay in hand and add no damage.
        if (Row.Text("special") == "hand_shot")
        {
            var thrown = PileType.Hand.GetPile(Owner).Cards.Where(c => c != this).ToArray();
            ShotCards = thrown.Length;
            if (thrown.Length > 0) await CardCmd.Discard(context, thrown);
        }
        // Deadeye: on Hunter Rhythm its Vulnerable lands before the hit, and Execute skips it.
        VulnerableFirst = Row.Text("special") == "rhythm_vulnerable_first" && RhythmReadyNow && play.Target is { IsAlive: true };
        if (VulnerableFirst) await CardEffects.Apply(context, "vulnerable", play.Target!, design.Amount("vulnerable"), Owner.Creature, this);
        // Every Attack resolves its hits, even at 0 base damage, so Strength and
        // Manor bonuses still apply (Double Shot starts at 0).
        if (!design.Mercy && (DynamicVars.Damage.BaseValue > 0 || Type == CardType.Attack))
            {
                // Native Vigor and other attack-scoped effects last for the complete
                // multi-hit command, rather than being consumed by its first hit.
                // Arrow Cascade makes one separate hit per OTHER Attack counted this turn.
                var hits = AttackHits(play.Target);
                // Snipe's discards can kill its target first (Hidden Knife, Scattershot).
                if (ShotCards != null && play.Target is { IsAlive: false }) hits = 0;
                if (hits > 0) {
                var attack = DamageCmd.Attack(DynamicVars.Damage.BaseValue).WithHitCount(hits).FromCardCompatibility(this, play);
                var (hitVfx, hitSfx) = HeirPresentation.HitFx(PlayerBloodlines.Heir(Owner).classId, DynamicVars.Damage.BaseValue);
                attack.WithHitFx(hitVfx, null, hitSfx);
                var victim = play.Target; var victimAlive = victim?.IsAlive == true;
                // Sweeping Edge: counts the enemies alive when it swings, before any die.
                var swept = Row.Text("special") == "sweep_discipline" ? CombatState!.GetOpponentsOf(Owner.Creature).Count(e => e.IsAlive) : 0;
                if (Row.Flag("aoe") || ClassReactions.Is(this, "birthright", "ranger")) attack.TargetingAllOpponents(CombatState!);
                else if (Row.Text("special") == "random_attack") attack.TargetingRandomOpponents(CombatState!);
                else attack.Targeting(play.Target!);
                await attack.Execute(context);
                // Only a kill made by this play pays out, not a replay on a corpse.
                if (Row.Text("special") == "crown_breaker" && victimAlive && victim is { IsAlive: false })
                {
                    await PlayerCmd.GainEnergy(1, Owner);
                    await CardPileCmd.Draw(context, 2, Owner);
                }
                if (swept >= 2 && Owner.Creature.GetPower<P_class>() is {} sweep) await sweep.GainDiscipline(DesignCard.SpecialAmount);
                }
            }
        var hadBlock = Owner.Creature.Block > 0;
        // Card Block given to another player uses the card owner's Dexterity, like native Lift.
        if (DynamicVars.Block.BaseValue > 0) {
            if (Row.Text("special") == "ally_guard") { if (play.Target is { IsAlive: true } ally) await CreatureCmd.GainBlock(ally, DynamicVars.Block, play); }
            else {
                // Clean Armor gains its Block once per X.
                for (var times = HasEnergyCostX ? XValue : 1; times > 0; times--) await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, play);
                if (Row.Text("special") == "ward_circle") foreach (var ally in OtherPlayers) await CreatureCmd.GainBlock(ally, DynamicVars.Block, play);
            }
        }
        if (Row.Text("special") == "guard_block" && hadBlock) await CreatureCmd.GainBlock(Owner.Creature, SpecialBlock, play);
        // Checked before this card's own Block, like guard_block.
        if (Row.Text("special") == "guard_strength" && hadBlock) await CardEffects.Apply(context, "strength", Owner.Creature, DesignCard.SpecialAmount, Owner.Creature, this);
        if (Row.Text("special") == "guard_discipline" && hadBlock && Owner.Creature.GetPower<P_class>() is {} guard) await guard.GainDiscipline(DesignCard.SpecialAmount);
        try { await CardEffects.Execute(this, context, play, repeatPoison); } finally { VulnerableFirst = false; }
        await ClassReactions.OnPlay(this, context, play);
        if (Row.Text("special").EndsWith("_reset")) SpendRetainedGrowth();
    }
    // Fireball: each Arcane Charge gained above the cap adds damage, in any combat pile.
    internal void OnChargesWasted(int wasted) { if (Row.Text("special") == "overflow_damage_reset") Grow(wasted); }
    private void Grow(int times)
    {
        if (Growth is null) return;
        var next = (int)Math.Min(int.MaxValue, RetainedGrowth + (long)DesignCard.SpecialAmount * times);
        var added = next - RetainedGrowth; RetainedGrowth = next;
        if (Growth == "damage") DynamicVars.Damage.BaseValue += added;
        if (Growth == "block") DynamicVars.Block.BaseValue += added;
    }
    private void SpendRetainedGrowth()
    {
        if (Growth == "damage") DynamicVars.Damage.BaseValue -= RetainedGrowth;
        if (Growth == "block") DynamicVars.Block.BaseValue -= RetainedGrowth;
        RetainedGrowth = 0;
    }
    protected override void OnUpgrade()
    {
        // Native UpgradeValueBy(0) still marks a variable as upgraded, which
        // falsely colors unchanged stats green in cost-only upgrade previews.
        if (!DesignCard.Mercy && Row.Number("upgradeDamage") != 0) DynamicVars.Damage.UpgradeValueBy(Row.Number("upgradeDamage"));
        if (!DesignCard.Mercy && Row.Number("upgradeBlock") != 0) DynamicVars.Block.UpgradeValueBy(Row.Number("upgradeBlock"));
        if (Row.Number("nextBlock") > 0 && DesignCard.UpgradeIncrement("nextBlock") != 0) NextBlock.UpgradeValueBy(DesignCard.UpgradeIncrement("nextBlock"));
        if (HasSpecialBlock && Row.Number("upgradeSpecial") != 0) SpecialBlock.UpgradeValueBy(Row.Number("upgradeSpecial"));
        if (HasSpecialAmount) SpecialAmount.UpgradeValueBy(Row.Number("upgradeSpecial"));
        foreach (var key in UpgradableStats.Where(HasStatVar)) DynamicVars["Stat_" + key].UpgradeValueBy(StatUpgrade(key));
        if (HasMagicVar) DynamicVars["PowerMagic"].UpgradeValueBy(Row.Number("upgradeMagic"));
        if (HasHitsVar) DynamicVars["HitCount"].UpgradeValueBy(Row.Json.GetProperty("upgradeHits").GetInt32());
        if (Row.Flag("upgradeCost")) EnergyCost.UpgradeBy(-1);
        if (!Row.Flag("retain") && DesignCard.Retain) AddKeyword(CardKeyword.Retain);
        if (!Row.Flag("innate") && DesignCard.Innate) AddKeyword(CardKeyword.Innate);
        if (Row.Flag("exhaust") && !DesignCard.Exhaust) RemoveKeyword(CardKeyword.Exhaust);
        if (Row.Flag("ethereal") && !DesignCard.Ethereal) RemoveKeyword(CardKeyword.Ethereal);
    }
    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card == this && Row.Text("special") == "royal_execute") DisciplineDiscount = 0;
        if (card == this && Row.Text("special") == "royal_execute" && Owner?.Creature.GetPower<P_class>() is { IsKnight: true, Charges: > 0 } knight)
        {
            modifiedCost = Math.Max(0, modifiedCost - knight.Charges);
            DisciplineDiscount = (int)(originalCost - modifiedCost);
            return true;
        }
        // Geode Ward: cheaper once the Mage has Overloaded this turn.
        if (card == this && Row.Text("special") == "overload_discount" && Owner?.Creature.GetPower<P_class>() is { ArcaneDrawUsed: true })
        {
            modifiedCost = Math.Max(0, modifiedCost - DesignCard.SpecialAmount);
            return true;
        }
        if (card != this || Row.Text("special") != "power_discount" || Owner?.Creature.GetPower<P_class>() is not { PowersPlayed: > 0 } counter) return false;
        modifiedCost = Math.Max(0, modifiedCost - counter.PowersPlayed);
        return true;
    }
    // Royal Execution spends the Discipline its last cost check discounted (2.0.21).
    internal int DisciplineDiscount, RoyalSpend;
    // Snipe: cards discarded by the play in progress. Null outside a play, when the card previews its hand.
    private int? ShotCards;
    internal bool VulnerableFirst;
    // Shield Wall, Last Stand and Mana Shield: live Block bonus on the card's own Block, like native previews.
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this || Owner?.Creature is not {} owner || target != owner) return 0;
        var n = DesignCard.SpecialAmount;
        return Row.Text("special") switch {
            "discipline_block" or "discipline_bulwark" => Discipline * n,
            "charge_block" when PlayerBloodlines.Heir(Owner).classId == "mage" => (owner.GetPower<P_class>()?.Charges ?? 0) * n,
            // Only the card's own Block; it has no second Block line.
            "skill_flow_block" when OtherSkillsThisTurn >= 2 => n,
            _ => 0 } + ClassReactions.BlockBonus(this);
    }
    public decimal InheritedDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? source)
    {
        if (source != this || !props.IsPoweredAttack()) return 0;
        var n = DesignCard.SpecialAmount; var basis = DynamicVars.Damage.BaseValue;
        return Row.Text("special") switch {
            "block_damage" => Owner.Creature.Block - basis,
            "chain_damage" => (Owner.Creature.GetPower<P_class>()?.AttacksThisTurn ?? 0) * n - basis,
            "chain_volley" => n - basis,
            "power_damage" => (Owner.Creature.GetPower<P_class>()?.PowersPlayed ?? 0) * n,
            "exhaust_damage" => Math.Min(10, PileType.Exhaust.GetPile(Owner).Cards.Count) * n,
            "arcane_aftershock" when PlayerBloodlines.Heir(Owner).classId=="mage" && Owner.Creature.GetPower<P_class>() is {ArcaneDrawUsed:true} => n,
            "charge_burst" when PlayerBloodlines.Heir(Owner).classId=="mage" => (Owner.Creature.GetPower<P_class>()?.Charges ?? 0)*n,
            "full_charge_bonus" when OverloadReadyNow => n,
            "skill_damage" => Math.Min(3,Owner.Creature.GetPower<P_class>()?.SkillsThisTurn ?? 0)*n,
            "unhurt_bonus" when Unhurt => n,
            "charged_damage" when ChargedDamageReady => n,
            "overload_memory" => (Owner.Creature.GetPower<P_class>()?.OverloadsThisCombat ?? 0) * n,
            "rhythm_memory" => (Owner.Creature.GetPower<P_class>()?.RhythmTriggersThisCombat ?? 0) * n,
            "guard_bonus" when Owner.Creature.Block > 0 => n,
            "execute" when target is not null && target.CurrentHp * 2 <= target.MaxHp => basis * (n - 1),
            // Royal Execution (2.0.23): its amount is a percentage bonus.
            "royal_execute" when target is not null && target.CurrentHp * 2 <= target.MaxHp => basis * n / 100m,
            "discipline_damage" or "discipline_cashout" => Discipline * n,
            "hand_shot" => (ShotCards ?? PileType.Hand.GetPile(Owner).Cards.Count(c => c != this)) * n,
            "full_hp_bonus" when target is not null && target.CurrentHp == target.MaxHp => n,
            "blood_scaling" => (Owner.Creature.GetPower<P_class>()?.CardHpLossesThisCombat ?? 0) * n,
            "skill_memory" => (Owner.Creature.GetPower<P_class>()?.SkillsThisCombat ?? 0) * n,
            "vulnerable_bonus" when target is not null && target.GetPowerAmount<VulnerablePower>() > 0 => n,
            "hex_bonus" when target is not null && (target.GetPowerAmount<WeakPower>() > 0 || target.GetPowerAmount<VulnerablePower>() > 0) => n,
            "marked_bonus" when target is not null && (target.GetPowerAmount<VulnerablePower>() > 0 || target.GetPowerAmount<PoisonPower>() > 0) => n,
            _ => 0 } + ClassReactions.DamageBonus(this);
    }
    public override Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? card)
    {
        if (card != this || Row.Text("special") != "hit_poison" || dealer != Owner.Creature ||
            !props.IsPoweredAttack() || !target.IsAlive || target.Side == Owner.Creature.Side)
            return Task.CompletedTask;

        return CardEffects.Apply(context, "poison", target, DesignCard.SpecialAmount, Owner.Creature, this);
    }
    public override async Task AfterCardDiscarded(PlayerChoiceContext context, CardModel card)
    {
        // Start-of-turn discards (Tools of the Trade, Foresight Scry) count as "during your turn"; end-of-turn discards do not.
        if (card != this || Owner.PlayerCombatState is not { Phase: not PlayerTurnPhase.End } || CombatState?.CurrentSide != Owner.Creature.Side) return;
        var special = Row.Text("special");
        if (special is not ("discard_draw" or "discard_energy" or "discard_block" or "discard_double" or "discard_energy_exhaust" or "discard_damage" or "discard_damage_all" or "discard_poison" or "discard_guard")) return;
        if (special == "discard_energy_exhaust")
        {
            if (Pile?.Type != PileType.Discard) return;
            await BranchCommands.Exhaust(context, this);
            await PlayerCmd.GainEnergy(DesignCard.SpecialAmount, Owner);
            return;
        }
        if (special == "discard_guard")
        {
            // Crosswind pays on every discard. Dexterity and enchantments apply as if played; the gain itself is not a card play.
            var guard = Hook.ModifyBlock(CombatState, Owner.Creature, SpecialBlock.BaseValue, SpecialBlock.Props, this, null, out _);
            await CreatureCmd.GainBlock(Owner.Creature, Math.Max(0, guard), ValueProp.Unpowered, null);
            return;
        }
        if (special == "discard_damage")
        {
            // Hidden Knife pays on every discard, like native Tingsha: unpowered damage to one random enemy.
            if (Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies) is {} struck)
            {
                await CreatureCmd.Damage(context, struck, DesignCard.SpecialAmount, ValueProp.Unpowered, Owner.Creature);
                // A tipped Hidden Knife poisons the enemy it hits this way too.
                if (struck.IsAlive && Owner.Creature.GetPower<P_class>()?.TipOn(this) is > 0 and var tip) await CardEffects.Apply(context, "poison", struck, tip, Owner.Creature, this);
            }
            return;
        }
        if (special == "discard_damage_all")
        {
            // Scattershot: Hidden Knife's reward, against every enemy.
            var struckAll = CombatState.HittableEnemies.ToList();
            await CreatureCmd.Damage(context, struckAll, DesignCard.SpecialAmount, ValueProp.Unpowered, Owner.Creature);
            if (Owner.Creature.GetPower<P_class>()?.TipOn(this) is > 0 and var tipAll)
                foreach (var enemy in struckAll.Where(e => e.IsAlive)) await CardEffects.Apply(context, "poison", enemy, tipAll, Owner.Creature, this);
            return;
        }
        var turn = Owner.PlayerCombatState.TurnNumber;
        // Only Energy (Pocket Wind) and the retired Block reward are limited to once per copy each turn: repeatable Energy would pay for its own redraws.
        if (special is "discard_energy" or "discard_block")
        {
            if (DiscardRewardTurn == turn) return;
            DiscardRewardTurn = turn;
        }
        var n = DesignCard.SpecialAmount;
        if (Row.Text("special") == "discard_draw") await CardPileCmd.Draw(context, n, Owner);
        if (Row.Text("special") == "discard_energy") await PlayerCmd.GainEnergy(n, Owner);
        if (Row.Text("special") == "discard_double") await CardEffects.Apply(context,"cheap_double",Owner.Creature,n,Owner.Creature,this);
        // Venom Reserve: one random enemy, like Hidden Knife.
        if (Row.Text("special") == "discard_poison" && Owner.RunState.Rng.CombatTargets.NextItem(CombatState.HittableEnemies) is {} dosed)
            await CardEffects.Apply(context, "poison", dosed, n, Owner.Creature, this);
        if (Row.Text("special") == "discard_block") {
            // This is a discard trigger rather than a card play. Resolve the card's
            // enchantment once, then deliver the result without powered Block hooks.
            decimal block = SpecialBlock.BaseValue;
            if (Enchantment is {} enchantment) {
                block += enchantment.EnchantBlockAdditive(block);
                block *= enchantment.EnchantBlockMultiplicative(block);
            }
            await CreatureCmd.GainBlock(Owner.Creature, block, ValueProp.Unpowered, null);
        }
    }
    public override Task BeforeCombatStart() {
        DiscardRewardTurn = -1;
        SpendRetainedGrowth();
        return Task.CompletedTask;
    }
    public override Task AfterFlush(PlayerChoiceContext context, Player player, IReadOnlyCollection<CardModel> flushed, IReadOnlyCollection<CardModel> retained)
    {
        if (player == Owner && retained.Contains(this)) {
            if(Row.Text("special").StartsWith("retain_")) Grow(1);
        }
        return Task.CompletedTask;
    }
}

[HarmonyLib.HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForPile), [typeof(PileType), typeof(Creature)])]
public static class LegacyCardDescriptionTarget
{
    public static void Prefix(CardModel __instance, Creature? target, out Creature? __state) { __state = LegacyCard.DescriptionTarget.Value; if (__instance is LegacyCard card) { LegacyCard.DescriptionTarget.Value = target; card.AimedTarget = target; } }
    // Poison Tip: any tipped Attack, native cards included, says what it now applies.
    public static void Postfix(CardModel __instance, ref string __result)
    {
        if (__instance.IsMutable && __instance.CombatState != null && __instance.Owner?.Creature.GetPower<P_class>()?.TipOn(__instance) is > 0 and var tip)
            __result += "\n" + HeirLocalization.Format($"Applies {tip} Poison to each enemy it hits.");
    }
    public static void Finalizer(Creature? __state) => LegacyCard.DescriptionTarget.Value = __state;
}
