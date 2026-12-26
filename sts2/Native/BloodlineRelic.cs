using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Saves.Runs;
using System.Text.Json;

namespace SpireLegacy;

/// <summary>Run-wide inheritance hooks; the visible manor panel supplies the full trait descriptions.</summary>
public class BloodlineRelic : CustomRelicModel
{
    private HeirInheritance Inheritance=>PlayerBloodlines.Traits(Owner);
    public BloodlineRelic() : base(false) { }
    public override RelicRarity Rarity => RelicRarity.Starter;
    public override RelicModel? GetUpgradeReplacement()=>ModelDb.Relic<RefinedBloodlineRelic>();
    private string IdentityClass=>IsMutable&&Owner!=null?HeirPresentation.ClassFor(Owner):HeirPresentation.ClassId;
    public override string PackedIconPath=>HeirPresentation.TexturePath(IdentityClass+"-energy-icon");
    protected override string PackedIconOutlinePath=>HeirPresentation.TexturePath(IdentityClass+"-outline");
    protected override string BigIconPath=>PackedIconPath;
    public override List<(string,string)> Localization => HeirLocalization.Entries(("title", "Family Bloodline"), ("description", "Your class, inherited traits and purchased manor upgrades shape this climb. Open the Family Manor to read every trait."), ("library", "Library"), ("garden", "Healing Garden"), ("flavor", "Every climb ends. Your bloodline grows."));
    private bool firstSkill, firstAttack, firstHurt, shocked;
    private HashSet<Creature> firstAttackTargets = new();
    private Dictionary<CardModel,int> costlyDrawTurns = new();
    private int pendingEnergy;
    private int divaAttackDepth, pendingDivaVigor;
    private bool HasBlitzDiva => BlitzTraits.IsBlitz(Owner.RunState.GameMode) && Inheritance.Has("diva");
    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        firstAttackTargets=new();
        costlyDrawTurns=new();
    }
    // The Healing Garden counts won fights, so reloading or losing a fight never uses one up.
    private int fightsWon;
    [SavedProperty] public int FightsWon { get => fightsWon; set { fightsWon = value; InvokeDisplayAmountChanged(); } }
    // Turns between Library cards or fights between Garden heals. 0 means no such upgrade, or a climb begun before the change, which keeps its flat bonus.
    private int Every(string effect) => IsMutable && Owner != null && PlayerBloodlines.State(Owner) is { manorRules: > 0 } run
        ? FamilyProfile.BonusInterval(run.bonuses.GetValueOrDefault(effect)) : 0;
    private int FlatBonus(string effect) => PlayerBloodlines.State(Owner) is { manorRules: 0 } ? PlayerBloodlines.Bonus(Owner, effect) : 0;
    private int Turn => IsMutable && Owner?.PlayerCombatState is { } combat && MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress ? combat.TurnNumber : 0;
    private bool LibraryDraws(int turn) => Every("draw") is > 0 and var every && turn > 0 && turn % every == 0;
    // 1 means the next turn draws the extra card. The count starts over each fight.
    private int LibraryTurnsLeft => Turn is > 0 and var turn && Every("draw") is > 0 and var every ? every - turn % every : 0;
    // 1 means the current or next fight heals.
    private int GardenFightsLeft => Every("heal") is > 0 and var every ? every - FightsWon % every : 0;
    // The counter follows the Library's turns during a fight, and the Garden's fights otherwise.
    private int Counter => LibraryTurnsLeft is > 0 and var turns ? turns : GardenFightsLeft;
    public override bool ShowCounter => Counter > 0;
    public override int DisplayAmount => Counter;
    private void RefreshCounter() { Status = Counter == 1 ? RelicStatus.Active : RelicStatus.Normal; InvokeDisplayAmountChanged(); }
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (Every("draw") is > 0 and var turns)
                yield return new HoverTip(new LocString("relics", Id.Entry + ".library"), HeirLocalization.Format($"Every {turns} turns, draw 1 extra card.")
                    + (LibraryTurnsLeft is > 0 and var wait ? "\n" + HeirLocalization.Format($"Turns until the extra card: {wait}.") : ""));
            if (Every("heal") is > 0 and var fights)
                yield return new HoverTip(new LocString("relics", Id.Entry + ".garden"), HeirLocalization.Format($"Every {fights} fights, heal {FamilyProfile.GardenHeal} HP after that fight.")
                    + "\n" + (GardenFightsLeft == 1 ? HeirLocalization.Text("This applies to your current or next fight.") : HeirLocalization.Format($"Fights until the bonus: {GardenFightsLeft}.")));
        }
    }
    [SavedProperty] public string FamilyRunSnapshot { get; set; } = "";
    [SavedProperty] public string SelectedHeir { get; set; } = "";
    [SavedProperty] public bool StartingRelicsGranted { get; set; }
    public override async Task AfterActEntered()
    {
        if (!StartingRelicsGranted)
        {
            StartingRelicsGranted = true;
            for (var i = 0; i < Inheritance.Amount("relics"); i++)
            {
                // Some branches (v0.114) don't refill an exhausted bag; use the native depleted-bag relic like rewards do.
                var relic = Owner.RunState.SharedRelicGrabBag.PullFromFront(RelicRarity.Common,Owner.RunState) ?? MegaCrit.Sts2.Core.Factories.RelicFactory.FallbackRelic;
                await RelicCmd.Obtain(relic.ToMutable(),Owner);
            }
        }
        // Lab runs only: skip Neow and go straight to the first fight.
        if (NativeTestBridge.QuickStart && Owner.RunState.TotalFloor == 0)
        {
            NativeTestBridge.QuickStart = false;
            await MegaCrit.Sts2.Core.Runs.RunManager.Instance.EnterMapCoord(Owner.RunState.Map.StartingMapPoint.coord);
        }
    }
    private Task Apply(PlayerChoiceContext context, string key, Creature target, int value) => value == 0 ? Task.CompletedTask : CardEffects.Apply(context,key,target,value,Owner.Creature,null);
    public override decimal ModifyHandDraw(Player player, decimal count) => player == Owner ? count + FlatBonus("draw") + (LibraryDraws(player.PlayerCombatState?.TurnNumber ?? 0) ? 1 : 0) + Inheritance.Stat("draw") + (player.PlayerCombatState?.TurnNumber == 1 ? Inheritance.Amount("opening_draw_energy") : 0) : count;
    public override decimal ModifyMaxEnergy(Player player, decimal amount) => player == Owner ? amount + Inheritance.Amount("energy") + Inheritance.Amount("overcharge") : amount;
    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal cost) => player == Owner ? cost * (1 - Inheritance.Amount("shop") / 100m) : cost;
    public override bool ShouldPlay(CardModel card, AutoPlayType type) => card.Owner != Owner || !Inheritance.Has("pacifist") || card.Type != CardType.Attack;
    public override async Task BeforeCombatStart()
    {
        firstSkill = firstAttack = firstHurt = true; firstAttackTargets.Clear(); costlyDrawTurns.Clear(); shocked = false; pendingEnergy = 0;
        divaAttackDepth = pendingDivaVigor = 0;
        RefreshCounter();
        var context = new BlockingPlayerChoiceContext();
        await Apply(context,"strength",Owner.Creature,PlayerBloodlines.Bonus(Owner,"strength") + Inheritance.Stat("strength"));
        await Apply(context,"dexterity",Owner.Creature,PlayerBloodlines.Bonus(Owner,"dexterity") + Inheritance.Stat("dexterity"));
        await Apply(context,"class",Owner.Creature,1);
        foreach (var enemy in Owner.Creature.CombatState!.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive))
        {
            await Apply(context,"poison",enemy,Inheritance.Amount("poison"));
            await Apply(context,"weak",enemy,Inheritance.Amount("weak"));
            await Apply(context,"strength",enemy,Inheritance.Amount("enemy_strength"));
            if (Inheritance.Amount("enemy_guard") > 0) await CreatureCmd.GainBlock(enemy,Inheritance.Amount("enemy_guard"),ValueProp.Unpowered,null);
        }
        await Apply(context,"thorns",Owner.Creature,Inheritance.Amount("thorns"));
        await Apply(context,"weak",Owner.Creature,Inheritance.Amount("opening_weak"));
        if (Inheritance.Has("diva")) await Apply(context,"vulnerable",Owner.Creature,1);
    }
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner) return;
        RefreshCounter(); if (LibraryDraws(Turn)) Flash();
        firstSkill = firstAttack = firstHurt = true; firstAttackTargets.Clear();
        foreach (var card in PileType.Hand.GetPile(player).Cards.ToArray()) TaxCostly(card);
        if (player.PlayerCombatState!.TurnNumber == 1 && Inheritance.Amount("opening_draw_energy") > 0) await PlayerCmd.LoseEnergy(Inheritance.Amount("opening_draw_energy"),player);
        if (Inheritance.Has("overcharge")) await Apply(context,"vulnerable",player.Creature,1);
        if (Inheritance.Has("exhausted") && player.PlayerCombatState!.TurnNumber % 2 == 0) await PlayerCmd.LoseEnergy(Inheritance.Amount("exhausted"),player);
        if (pendingEnergy > 0) { var amount = pendingEnergy; pendingEnergy = 0; await PlayerCmd.GainEnergy(amount,player); }
        if (Inheritance.Amount("turn_block") > 0) await CreatureCmd.GainBlock(player.Creature,Inheritance.Amount("turn_block"),ValueProp.Unpowered,null);
    }
    public override Task BeforeCardPlayed(CardPlay play)
    {
        if (play.Card.Owner == Owner) HeirVisuals.Animate(Owner.Creature,play.Card.Type switch { CardType.Attack => "attack", CardType.Power => "power", _ => "skill" }, play.Target);
        return Task.CompletedTask;
    }
    public override Task BeforeAttack(AttackCommand command)
    {
        if (command.Attacker == Owner.Creature && HasBlitzDiva) divaAttackDepth++;
        return Task.CompletedTask;
    }
    public override async Task AfterAttack(PlayerChoiceContext context, AttackCommand command)
    {
        if (command.Attacker != Owner.Creature || divaAttackDepth == 0 || --divaAttackDepth != 0 || pendingDivaVigor == 0) return;
        // Existing Vigor has already resolved for this attack. Save the new stacks for the next one.
        var earned = pendingDivaVigor;
        pendingDivaVigor = 0;
        if (Owner.Creature.IsAlive) await Apply(context, "vigor", Owner.Creature, earned);
    }
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play)
    {
        if (play.Card.Owner != Owner) return;
        if (play.Card.Type == CardType.Skill)
        {
            if (Inheritance.Amount("skill_block") > 0) await CreatureCmd.GainBlock(Owner.Creature,Inheritance.Amount("skill_block"),ValueProp.Unpowered,null);
            if (firstSkill) { firstSkill = false;
                if (Inheritance.Amount("first_skill_block") > 0) await CreatureCmd.GainBlock(Owner.Creature,Inheritance.Amount("first_skill_block"),ValueProp.Unpowered,null);
                if (Inheritance.Amount("skill_draw") > 0) await CardPileCmd.Draw(context,Inheritance.Amount("skill_draw"),Owner); }
        }
        if (play.Card.Type == CardType.Attack && firstAttack)
        {
            firstAttack = false;
            if (Inheritance.Amount("first_attack_block") > 0) await CreatureCmd.GainBlock(Owner.Creature,Inheritance.Amount("first_attack_block"),ValueProp.Unpowered,null);
            if (Inheritance.Amount("first_attack_block_loss") > 0) await LoseInheritedBlock(context,Inheritance.Amount("first_attack_block_loss"));
        }
    }
    // Regular uses (creature, amount); public-beta adds choice context and remover.
    private Task LoseInheritedBlock(PlayerChoiceContext context, int amount) => LoseBlock(context,Owner.Creature,amount);
    private Task LoseBlock(PlayerChoiceContext context, Creature target, int amount) =>
        BranchCommands.LoseBlock(context,target,amount,Owner.Creature);
    public override async Task BeforeDamageReceived(PlayerChoiceContext context, Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? card)
    {
        // Apply inherited first-Attack effects once per hit target, including multi-hit/AoE cards.
        if (firstAttack && dealer == Owner.Creature && target.Side != Owner.Creature.Side && card?.Type == CardType.Attack && props.IsPoweredAttack() && amount > 0 && (Inheritance.Amount("first_attack_shred") > 0 || Inheritance.Amount("first_attack_weak") > 0) && firstAttackTargets.Add(target))
        {
            if (Inheritance.Amount("first_attack_shred") > 0) await LoseBlock(context,target,Inheritance.Amount("first_attack_shred"));
            await Apply(context,"weak",target,Inheritance.Amount("first_attack_weak"));
        }
    }
    public override async Task AfterCardDrawn(PlayerChoiceContext context, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner || card.Type != CardType.Attack) return;
        TaxCostly(card);
        if (shocked) { shocked = false; await CardCmd.Discard(context,card); }
    }
    // Overcompensation taxes each fixed-cost Attack once per turn: when drawn, or at turn start if Retain kept it in hand.
    private void TaxCostly(CardModel card)
    {
        if (!Inheritance.Has("costly") || card.Type != CardType.Attack || card.EnergyCost.CostsX) return;
        var turn=Owner.PlayerCombatState!.TurnNumber;
        if(costlyDrawTurns.TryGetValue(card,out var taxedTurn)&&taxedTurn==turn) return;
        costlyDrawTurns[card]=turn;
        card.EnergyCost.AddThisTurn(1);
    }
    public decimal InheritedDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? card) => dealer == Owner.Creature && props.IsPoweredAttack() ? Inheritance.Amount("piercing") + (firstAttack && card?.Type == CardType.Attack ? Inheritance.Amount("first_attack_damage") : 0) : 0;
    public decimal InheritedDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? card)
    {
        if (dealer != Owner.Creature || !props.IsPoweredAttack()) return 1;
        var factor = 1 + Inheritance.Amount("costly") / 100m;
        if (Inheritance.Has("perfectionist")) factor *= Owner.Creature.Block > 0 ? 1.5m : .75m;
        return factor;
    }
    // v0.115 adds a DamagePreviewTiming parameter, so BloodlineHpLostHook dispatches this on every branch.
    public decimal InheritedHpLostAfterOsty(Creature target, decimal amount, ValueProp props) => target == Owner.Creature && amount > 0 && props.IsPoweredAttack() ? amount + Inheritance.Amount("algesia") : amount;
    public override async Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? card)
    {
        if(target==Owner.Creature && result.UnblockedDamage>0)HeirVisuals.DamageFlash(target);
        if (target != Owner.Creature || dealer == null || dealer == target || result.UnblockedDamage <= 0 || !props.IsPoweredAttack()) return;
        if (firstHurt)
        {
            firstHurt = false;
            if (target.IsAlive && Inheritance.Amount("first_hurt_block") > 0) await CreatureCmd.GainBlock(target,Inheritance.Amount("first_hurt_block"),ValueProp.Unpowered,null);
        }
        pendingEnergy += Inheritance.Amount("hurt_energy");
        await Apply(context,"weak",target,Inheritance.Amount("hurt_weak"));
        if (Inheritance.Has("shock")) shocked = true;
    }
    internal async Task AfterEnemyDeath(PlayerChoiceContext context, Creature creature, bool wasRemovalPrevented)
    {
        if (wasRemovalPrevented || creature == Owner.Creature || creature.Side == Owner.Creature.Side || Owner.Creature.IsDead) return;
        var diva = Inheritance.Amount("diva");
        if (diva > 0)
        {
            if (HasBlitzDiva)
            {
                if (divaAttackDepth > 0) pendingDivaVigor += diva;
                else await Apply(context, "vigor", Owner.Creature, diva);
            }
            else await PlayerCmd.GainGold(diva, Owner);
        }
        if (Inheritance.Amount("explosions") > 0) await CreatureCmd.Damage(context,Owner.Creature,Inheritance.Amount("explosions"),ValueProp.Unblockable | ValueProp.Unpowered,Owner.Creature);
    }
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        RefreshCounter();
        if (room is TreasureRoom && Inheritance.Amount("chest") > 0) await CreatureCmd.Damage(new BlockingPlayerChoiceContext(),Owner.Creature,Inheritance.Amount("chest"),ValueProp.Unblockable | ValueProp.Unpowered,Owner.Creature);
        if (room is TreasureRoom && !Owner.Creature.IsDead)
        {
            var gold = Inheritance.Traits.Where(trait => trait.Text("effect") == "treasure_gold" &&
                !(BlitzTraits.IsBlitz(Owner.RunState.GameMode) && trait.Text("id") == "bonuschestgold")).Sum(trait => trait.Number("amount"));
            if (gold > 0) await PlayerCmd.GainGold(gold, Owner);
        }
        if (PlayerBloodlines.State(Owner) is {} run) {
            run.floors=Math.Max(run.floors,Owner.RunState.TotalFloor);FamilyRunSnapshot=FamilySnapshot.Serialize(run);
            if(FamilySnapshot.CanSettle(Runtime.Profile,run,MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService.NetId))Runtime.Profile.Save(Runtime.FamilyPath);
        }
    }
    public override bool TryModifyRewards(Player player, List<Reward> rewards, AbstractRoom? room)
    {
        if (player != Owner || room is not TreasureRoom || !BlitzTraits.IsBlitz(Owner.RunState.GameMode) ||
            !Inheritance.Traits.Any(trait => trait.Text("id") == "bonuschestgold")) return false;
        rewards.Add(new PotionReward(Owner));
        return true;
    }
    public override async Task AfterCombatVictory(CombatRoom room)
    {
        var garden = GardenFightsLeft == 1 ? FamilyProfile.GardenHeal : FlatBonus("heal");
        FightsWon++; RefreshCounter();
        if (Owner.Creature.IsDead) return;
        HeirVisuals.Animate(Owner.Creature,"victory");
        var heal = garden + Inheritance.Stat("heal") + Design.Get("classes",PlayerBloodlines.Heir(Owner).classId).Number("heal");
        if (heal > 0) await CreatureCmd.Heal(Owner.Creature,heal);
        if (Inheritance.Amount("gold") > 0) await PlayerCmd.GainGold(Inheritance.Amount("gold"),Owner);
        if (Inheritance.Amount("coin_loss") > 0) await PlayerCmd.LoseGold(Inheritance.Amount("coin_loss"),Owner);
    }
}
