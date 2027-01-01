using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace SpireLegacy;

public static class HeirDropRelics
{
    private static readonly Dictionary<string,Type> types=typeof(HeirDropRelics).Assembly.GetTypes()
        .Where(t=>!t.IsAbstract&&typeof(FamilyDropRelic).IsAssignableFrom(t)).ToDictionary(t=>t.Name[2..]);
    public static RelicModel Get(string key)=>ModelDb.GetById<RelicModel>(ModelDb.GetId(types[key]));
    public static IEnumerable<RelicModel> All=>Design.Rows("heir_relics").Select(r=>Get(r.Text("id")));
}

/// <summary>Bounded, owner-scoped family synergies. Claims precede asynchronous effects.</summary>
public abstract class FamilyDropRelic : CustomRelicModel
{
    private HeirInheritance Inheritance=>PlayerBloodlines.Traits(Owner);
    protected FamilyDropRelic():base(false) { }
    public string Key=>GetType().Name[2..];
    public Design.Row Row=>Design.Get("heir_relics",Key);
    private string TexturePath(string field)
    {
        var path="res://SpireLegacy/"+Design.Get("relic_art",Key).Text(field);
        var texture=Runtime.Texture(Design.Get("relic_art",Key).Text(field));
        if(texture.ResourcePath!=path)texture.TakeOverPath(path);
        return path;
    }
    // Native UI code may inline texture getters. Virtual paths point to cached,
    // mod-owned textures so those call sites use the same original artwork.
    public override string PackedIconPath=>TexturePath("path");
    protected override string PackedIconOutlinePath=>TexturePath("outline");
    protected override string BigIconPath=>TexturePath("path");
    public override RelicRarity Rarity=>Enum.Parse<RelicRarity>(Row.Text("rarity"));
    public override List<(string,string)> Localization=>HeirLocalization.Entries(("title",Row.Text("title")),("description",Row.Text("description")),("flavor",Row.Text("flavor")));
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if(Key=="guardian_knot")yield return HoverTipFactory.Static(StaticHoverTip.Block);
            if(Key=="heirloom_brooch")yield return HoverTipFactory.FromCard(NativeCards.Get(ClassCard(ClassId)));
            if(Key=="trail_compass"){yield return HoverTipFactory.FromPower<StrengthPower>();yield return HoverTipFactory.FromPower<DexterityPower>();}
            if(Key=="scholar_bookmark"&&IsMutable&&Bookmarked is {} marked)yield return HoverTipFactory.FromCard(marked);
            if(Key=="training_dummy")yield return HoverTipFactory.FromPower<VigorPower>();
            if(Key is "family_charter" or "triune_crest")yield return LegacyCard.ClassMechanicTip(ClassId);
        }
    }
    internal string ClassId=>IsMutable && Owner != null ? PlayerBloodlines.Heir(Owner).classId : Runtime.Heir.classId;
    // The card each class starts with beside its Strikes and Defends.
    internal static string ClassCard(string classId)=>classId switch{"knight"=>"shield","mage"=>"flame",_=>"aim"};
    private bool IsClassCard(CardModel card)=>card.Owner==Owner&&card is LegacyCard legacy&&legacy.Key==ClassCard(ClassId);
    protected override IEnumerable<DynamicVar> CanonicalVars=>Key=="heirloom_brooch"?[new ClassCardVar()]:[];
    // Reads the owner when shown, because a relic gets its owner after its variables exist.
    private sealed class ClassCardVar() : StringVar("Card")
    {
        public override string ToString()=>Design.Get("cards",ClassCard((_owner as FamilyDropRelic)?.ClassId??Runtime.Heir.classId)).Localized("name");
    }
    internal bool IsAllowedForFamily(IRunState runState)=>PlayerBloodlines.EligibilityOwner.Value is {} player
        ?PlayerBloodlines.Eligible(player,Key):runState.Players.Any(p=>PlayerBloodlines.Eligible(p,Key));
    [SavedProperty] public bool CombatClaimed { get; set; }
    [SavedProperty] public int TriggerTurn { get; set; }=-1;
    [SavedProperty] public int TypeMask { get; set; }
    [SavedProperty] public int MaskTurn { get; set; }=-1; // Historical save field.
    [SavedProperty] public bool HourglassPending { get; set; }
    [SavedProperty] public bool SpentVisual {get=>Status==RelicStatus.Disabled;set=>Status=value?RelicStatus.Disabled:RelicStatus.Normal;}
    // Scholar Bookmark: the deck position of the last card played, or -1. Cards can leave the deck between combats,
    // so the card itself is tracked and its position is read only when saving.
    [SavedProperty] public int BookmarkIndex
    {
        get=>Bookmarked is {} card?Owner.Deck.Cards.ToList().IndexOf(card):savedBookmark; // Unresolved until it has an owner.
        set{bookmarked=null;savedBookmark=value;}
    }
    private CardModel? bookmarked;
    private int savedBookmark=-1;
    internal CardModel? Bookmarked
    {
        get
        {
            if(!IsMutable||Owner==null)return null;
            if(savedBookmark>=0){bookmarked=Owner.Deck.Cards.ElementAtOrDefault(savedBookmark);savedBookmark=-1;}
            return bookmarked!=null&&Owner.Deck.Cards.Contains(bookmarked)?bookmarked:null;
        }
    }
    // Resolve a loaded bookmark before the deck can change.
    public override Task AfterRoomEntered(AbstractRoom room){_=Bookmarked;return Task.CompletedTask;}
    private CardModel? compassCard;
    private int lentStrength,lentDexterity;
    public override bool ShowCounter=>CombatManager.Instance.IsInProgress&&Key!="scholar_bookmark";
    private const int AllCardTypes = 7;
    public override int DisplayAmount=>CombatClaimed ? 0 : Key=="family_seal"
        ? System.Numerics.BitOperations.PopCount((uint)TypeMask)
        : IsMutable&&TriggerTurn==Owner?.PlayerCombatState?.TurnNumber ? 0 : 1;
    private void Display(bool spent) {Status=spent?RelicStatus.Disabled:RelicStatus.Normal;InvokeDisplayAmountChanged();}
    private bool ClaimTurn()
    {
        var turn=Owner.PlayerCombatState!.TurnNumber;
        if(TriggerTurn==turn)return false;
        TriggerTurn=turn;Display(true);Flash();return true;
    }
    protected bool ClaimCombat()
    {
        if(CombatClaimed)return false;
        CombatClaimed=true;Display(true);Flash();return true;
    }
    public override Task BeforeCombatStart()
    {
        CombatClaimed=false;HourglassPending=false;TriggerTurn=MaskTurn=-1;TypeMask=0;compassCard=null;lentStrength=lentDexterity=0;Display(false);return Task.CompletedTask;
    }
    public override Task AfterCombatEnd(CombatRoom room) {Status=RelicStatus.Normal;return Task.CompletedTask;}
    public override Task BeforeSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (Key == "legacy_hourglass" && side == Owner.Creature.Side && Owner.Creature.IsAlive && participants.Contains(Owner.Creature) &&
            Owner.PlayerCombatState!.Energy >= Row.Number("threshold") && ClaimCombat())
            HourglassPending = true;
        return Task.CompletedTask;
    }
    // Trail Compass takes back what it lent, like the native "this turn" powers.
    public override async Task AfterSideTurnEnd(PlayerChoiceContext context,CombatSide side,IEnumerable<Creature> participants)
    {
        if(!participants.Contains(Owner.Creature))return;
        var (strength,dexterity)=(lentStrength,lentDexterity);lentStrength=lentDexterity=0;
        if(strength>0)await PowerCmd.Apply<StrengthPower>(context,Owner.Creature,-strength,Owner.Creature,null);
        if(dexterity>0)await PowerCmd.Apply<DexterityPower>(context,Owner.Creature,-dexterity,Owner.Creature,null);
    }
    // Scholar Bookmark: on top of the normal draw, so this runs before it.
    public override async Task BeforeHandDraw(Player player,PlayerChoiceContext context,ICombatState combat)
    {
        if(Key!="scholar_bookmark"||player!=Owner||Owner.PlayerCombatState!.TurnNumber>1||Bookmarked is not {} marked)return;
        bookmarked=null;
        if(PileType.Draw.GetPile(Owner).Cards.FirstOrDefault(card=>card.DeckVersion==marked) is not {} copy)return;
        Flash();await CardPileCmd.Add(copy,PileType.Hand);
    }
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context,Player player)
    {
        if(player!=Owner)return;
        Display(CombatClaimed);
        if(Key=="legacy_hourglass"&&HourglassPending)
        {
            HourglassPending=false;
            await PlayerCmd.GainEnergy(Row.Number("amount"),Owner);
            await CardPileCmd.Draw(context,Row.Number("extra"),Owner);
        }
    }
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if(play.Card.Owner!=Owner||!play.IsFirstInSeries)return Task.CompletedTask;
        switch(Key)
        {
            // Powers and Exhausted cards use up the Ribbon without returning.
            case "wayfarer_ribbon":ClaimCombat();break;
            // Marked before it resolves: the card that ends the combat has no after-play step.
            case "scholar_bookmark" when play.Card.DeckVersion is {} original&&Owner.Deck.Cards.Contains(original):
                savedBookmark=-1;bookmarked=original;break;
            case "trail_compass" when ClaimTurn():compassCard=play.Card;break;
        }
        return Task.CompletedTask;
    }
    public override async Task AfterCardPlayed(PlayerChoiceContext context,CardPlay play)
    {
        if(play.Card.Owner!=Owner||!CombatManager.Instance.IsInProgress||!Owner.Creature.IsAlive)return;
        switch(Key)
        {
            // After the last repeat, so the card that sets the direction never benefits.
            case "trail_compass" when play.Card==compassCard&&play.IsLastInSeries:
                compassCard=null;
                if(play.Card.Type==CardType.Attack){lentStrength+=Row.Number("amount");await PowerCmd.Apply<StrengthPower>(context,Owner.Creature,Row.Number("amount"),Owner.Creature,null);}
                else if(play.Card.Type==CardType.Skill){lentDexterity+=Row.Number("amount");await PowerCmd.Apply<DexterityPower>(context,Owner.Creature,Row.Number("amount"),Owner.Creature,null);}
                break;
            case "training_dummy" when play.Card.Type==CardType.Attack&&Owner.Creature.Block>0:
                if(ClaimTurn())await CardEffects.Apply(context,"vigor",Owner.Creature,Row.Number("amount"),Owner.Creature,null);break;
            case "family_seal" when !CombatClaimed:
                TypeMask|=play.Card.Type switch {CardType.Attack=>1,CardType.Skill=>2,CardType.Power=>4,_=>0};
                InvokeDisplayAmountChanged();
                break;
        }
    }
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int count) =>
        Key == "family_seal" && !CombatClaimed && TypeMask == AllCardTypes &&
        card.Owner == Owner && card.Type is CardType.Attack or CardType.Skill ||
        Key == "heirloom_brooch" && !CombatClaimed && IsClassCard(card) ? count + Row.Number("amount") : count;
    public override Task AfterModifyingCardPlayCount(CardModel card)
    {
        if (Key is "family_seal" or "heirloom_brooch") ClaimCombat();
        return Task.CompletedTask;
    }
    public override CardLocation ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation location)
    {
        if (Key == "wayfarer_ribbon" && !CombatClaimed && card.Owner == Owner && location.player == Owner &&
            location.pileType is PileType.Discard or PileType.Draw)
            location.pileType = PileType.Hand;
        return location;
    }
    public override Task AfterModifyingCardPlayResultLocation(CardModel card, CardLocation location)
    {
        if (Key == "wayfarer_ribbon") ClaimCombat();
        return Task.CompletedTask;
    }
    public override Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (Key == "guardian_knot" && target == Owner.Creature && dealer != null && dealer.Side != target.Side &&
            props.IsPoweredAttack() && result.WasFullyBlocked && result.BlockedDamage > 0 && ClaimCombat())
            return dealer.IsAlive ? CreatureCmd.Damage(context,dealer,result.BlockedDamage,ValueProp.Unpowered,Owner.Creature) : Task.CompletedTask;
        return Task.CompletedTask;
    }
    public override async Task AfterCardExhausted(PlayerChoiceContext context,CardModel card,bool causedByEthereal)
    {
        if(Key=="threadbound_ledger"&&card.Owner==Owner&&CombatManager.Instance.IsInProgress&&Owner.Creature.IsAlive&&Owner.Creature.CombatState?.CurrentSide==Owner.Creature.Side
            &&Owner.PlayerCombatState?.Phase!=PlayerTurnPhase.End&&ClaimTurn())await CardPileCmd.Draw(context,Row.Number("amount"),Owner);
    }
}
public sealed class R_heirloom_brooch : FamilyDropRelic { }
public sealed class R_training_dummy : FamilyDropRelic { }
public sealed class R_threadbound_ledger : FamilyDropRelic { }
public sealed class R_wayfarer_ribbon : FamilyDropRelic { }
public sealed class R_triune_crest : FamilyDropRelic
{
    // Discipline reaching its cap, an Overload, or Hunter Rhythm.
    internal async Task OnClassMechanic()
    {
        if(!ClaimCombat())return;
        var others=new[]{"knight","mage","ranger"}.Where(cls=>cls!=ClassId).ToArray();
        if(LegacyPower.RandomClassCard(Owner,others[Owner.RunState.Rng.CombatCardGeneration.NextInt(others.Length)]) is not {} card)return;
        card.SetToFreeThisTurn();
        await CardPileCmd.AddGeneratedCardToCombat(card,PileType.Hand,Owner,CardPilePosition.Bottom);
    }
}
public sealed class R_legacy_hourglass : FamilyDropRelic { }
public sealed class R_family_seal : FamilyDropRelic { }
public sealed class R_guardian_knot : FamilyDropRelic { }
public sealed class R_scholar_bookmark : FamilyDropRelic { }
public sealed class R_family_charter : FamilyDropRelic
{
    internal bool TryOpenCombat() => !IsMelted && ClaimCombat();
}
public sealed class R_trail_compass : FamilyDropRelic { }

// Load distributed SVGs directly, as with the original trait icons. Only our drop
// relics are affected; native relics and the existing Bloodline icon retain their hooks.
[HarmonyPatch]
public static class HeirDropRelicArt
{
    public static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>new[]{"get_Icon","get_IconOutline","get_BigIcon"}.Select(name=>AccessTools.Method(typeof(RelicModel),name));
    public static bool Prefix(RelicModel __instance,System.Reflection.MethodBase __originalMethod,ref Texture2D __result)
    {
        if(__instance is not FamilyDropRelic relic)return true;
        __result=Runtime.Texture(Design.Get("relic_art",relic.Key).Text(__originalMethod.Name=="get_IconOutline"?"outline":"path"));return false;
    }
}
