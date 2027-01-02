using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
namespace SpireLegacy;
public static class CardEffects
{
 // Would this Mage Attack Overload? Locked in when the play starts.
 internal static bool OverloadReady(CardModel card) => card.Owner.Creature.GetPower<P_class>() is {} flow && flow.OverloadReadyFor(card);

 // limit: remove only that many debuffs, chosen at random (X-cost Clean Armor).
 private static async Task Cleanse(Player player, int? limit = null)
 {
    var creature = player.Creature;
    var hadChains = creature.GetPower<ChainsOfBindingPower>() is not null;
    var debuffs = creature.Powers.Where(power => power.Type == PowerType.Debuff).ToList();
    if (limit is {} count)
    {
        var chosen = new List<PowerModel>();
        for (var i = 0; i < count && debuffs.Count > 0; i++) { var index = player.RunState.Rng.CombatCardSelection.NextInt(debuffs.Count); chosen.Add(debuffs[index]); debuffs.RemoveAt(index); }
        debuffs = chosen;
    }
    foreach (var debuff in debuffs)
        await PowerCmd.Remove(debuff);

    // Chains normally clears Bound at turn end. Removing the power skips that cleanup.
    if (!hadChains || creature.GetPower<ChainsOfBindingPower>() is not null || player.PlayerCombatState is not { } combat)
        return;
    foreach (var boundCard in combat.AllCards.Where(card => card.Affliction is Bound).ToArray())
    {
        CardCmd.ClearAffliction(boundCard);
        // The affliction event redraws the overlay. Refresh the hand text as well.
        if (boundCard.Pile?.Type == PileType.Hand)
            NPlayerHand.Instance?.GetCard(boundCard)?.UpdateVisuals(PileType.Hand, CardPreviewMode.Normal);
    }
 }

 public static async Task Apply(PlayerChoiceContext context,string key,Creature target,int amount,Creature source,CardModel? card)
 {
  if(amount==0)return;
  var canonical=LegacyPowers.Get(key);var power=PowerCmd.FindExistingInstanceForStacking(canonical,target,source);
  if(power is null)await PowerCmd.Apply(context,canonical.ToMutable(),target,amount,source,card);
  else await PowerCmd.ModifyAmount(context,power,amount,source,card);
 }
 // Damage an enemy's shown intent would deal to this player, all hits together.
 internal static int IntendedDamage(Player player,Creature enemy)=>enemy.IsAlive&&enemy.Monster?.NextMove is {} move?move.Intents.OfType<MegaCrit.Sts2.Core.MonsterMoves.Intents.AttackIntent>().Sum(a=>a.GetTotalDamage(new[]{player.Creature},enemy)):0;
 // Withering Cloud's extra Vulnerable, also shown live on the card (#219).
 public static int ChargeVulnerable(LegacyCard card)=>card.DesignCard.Row.Text("special")=="charge_vulnerable"&&PlayerBloodlines.Heir(card.Owner).classId=="mage"?Math.Min(2,(card.Owner.Creature.GetPower<P_class>()?.Charges??0)*card.DesignCard.SpecialAmount):0;
 // Black Arrow's extra Poison, also shown live on the card. Scry discards count.
 public static int DiscardedPoison(LegacyCard card)=>card.DesignCard.Row.Text("special")=="discarded_poison"?card.DesignCard.SpecialAmount*Math.Min(3,CombatManager.Instance.History.Entries.OfType<CardDiscardedEntry>().Count(e=>e.Card.Owner==card.Owner&&e.HappenedThisTurn(card.CombatState))):0;
 // Powers like Old Grudges can kill enemies between debuffs, which changes the live enemy list.
 // Loop over a copy and skip anyone who has died since.
 internal static IEnumerable<Creature> Living(IEnumerable<Creature> creatures){foreach(var creature in creatures.ToArray())if(creature.IsAlive)yield return creature;}
 public static async Task Execute(LegacyCard card,PlayerChoiceContext context,CardPlay play,bool repeatPoison=false)
 {
  var d=card.DesignCard;var row=d.Row;var player=card.Owner;var creature=player.Creature;
  IEnumerable<Creature> enemies=row.Flag("aoe")?card.CombatState!.GetOpponentsOf(creature):play.Target is {} target?new[]{target}:[];
  // Toxic Cloud reads the Mage's charges once, before Toxic Theory can add more mid-cloud. Skills never spend charges.
  var chargePoison=row.Text("special")=="charge_poison"&&PlayerBloodlines.Heir(player).classId=="mage"?Math.Min(4,(creature.GetPower<P_class>()?.Charges??0)*d.SpecialAmount):0;
  chargePoison+=DiscardedPoison(card);
  // Withering Cloud reads charges the same way, capped at 2 extra Vulnerable.
  var chargeVulnerable=ChargeVulnerable(card);
  if(d.Amount("hpLoss")>0)await BranchCommands.DamageFromCard(context,creature,d.Amount("hpLoss"),ValueProp.Unblockable|ValueProp.Unpowered,creature,card,play);
  if(d.Amount("heal")+d.Gene("heal")>0)await CreatureCmd.Heal(creature,d.Amount("heal")+d.Gene("heal"));
  foreach(var key in new[]{"vigor","thorns","plated","nextEnergy","nextDraw"})await Apply(context,key,creature,d.Amount(key),creature,card);
  // Match native delayed-Block cards: apply enchantments and powered modifiers at
  // play time. BlockNextTurnPower delivers that amount unpowered next turn.
  if(row.Number("nextBlock")>0) {
   var block=card.NextBlock;
   var amount=Hook.ModifyBlock(card.CombatState!,creature,block.BaseValue,block.Props,card,play,out _);
   await PowerCmd.Apply<BlockNextTurnPower>(context,creature,Math.Max(0,amount),creature,card);
  }
  if(row.Text("special")=="scry")await Scry(card,context,d.SpecialAmount);
  if(d.Amount("draw")>0)await CardPileCmd.Draw(context,d.Amount("draw"),player);
  if(d.Amount("discard")>0){var discarded=(await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHandForDiscard(context,player,new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt,d.Amount("discard")),null,card))).ToArray();await CardCmd.Discard(context,discarded);if(row.Text("special")=="discard_attack_energy"&&discarded.Any(c=>c.Type==CardType.Attack)&&player.PlayerCombatState is {} turnState&&card.DiscardRewardTurn!=turnState.TurnNumber){card.DiscardRewardTurn=turnState.TurnNumber;await PlayerCmd.GainEnergy(d.SpecialAmount,player);}}
  if(d.Amount("energy")>0)await PlayerCmd.GainEnergy(d.Amount("energy"),player);
  await Apply(context,"strength",creature,d.Amount("strength"),creature,card);await Apply(context,"dexterity",creature,d.Amount("dexterity"),creature,card);
  foreach(var enemy in Living(enemies)){
   foreach(var key in new[]{"poison","weak","vulnerable"})if(enemy.IsAlive&&!(key=="vulnerable"&&card.VulnerableFirst))await Apply(context,key,enemy,d.Amount(key)+(key=="poison"?chargePoison:key=="vulnerable"?chargeVulnerable:0),creature,card);
   if(repeatPoison&&enemy.IsAlive)await Apply(context,"poison",enemy,d.Amount("poison"),creature,card);
   if(d.Mercy&&enemy.IsAlive)await Apply(context,"poison",enemy,d.MercyPoison,creature,card);
  }
  if(d.Power!="none")await Apply(context,d.Power,creature,d.Magic,creature,card);
  if(d.Power=="retained_draw")await Bookmark(card,context);
  await Special(card,context,play,enemies);
 }
 // Like native Gang Up: another player on this side hit the target with a powered attack this turn.
 internal static bool AllyAttacked(CardModel card,Creature? target)=>target!=null&&CombatManager.Instance.History.Entries.OfType<DamageReceivedEntry>().Any(e=>e.Receiver==target&&e.Result.Props.IsPoweredAttack()&&e.HappenedThisTurn(card.CombatState)&&e.Dealer!=null&&e.Dealer!=card.Owner.Creature&&e.Dealer.Side==card.Owner.Creature.Side);
 private static void GainCharges(Player player,int amount){if(amount>0&&PlayerBloodlines.Heir(player).classId=="mage"&&player.Creature.GetPower<P_class>() is {} counter)counter.Charges+=amount;}
 public static Task Scry(CardModel card,PlayerChoiceContext context,int amount)=>Scry(card.Owner,context,amount);
 public static async Task<bool> RecoverFromExhaust(Player player,PlayerChoiceContext context,bool attacksOnly,int discount=0,bool free=false)
 {
  var prompt=new MegaCrit.Sts2.Core.Localization.LocString("cards",ModelDb.Card<C_knight_arms_vault>().Id.Entry+".returnPrompt");
  if(attacksOnly)prompt=new MegaCrit.Sts2.Core.Localization.LocString("cards",ModelDb.Card<C_ranger_second_quiver>().Id.Entry+".attackReturnPrompt");
  var chosen=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromCombatPile(context,PileType.Exhaust.GetPile(player),player,new CardSelectorPrefs(prompt,0,1),
   candidate=>(!attacksOnly||candidate.Type==CardType.Attack)&&(candidate is not LegacyCard legacy||legacy.DesignCard.RecoverableFromExhaust)));
  var returned=false;
  foreach(var card in chosen){await CardPileCmd.Add(card,PileType.Hand);if(card.Pile?.Type!=PileType.Hand)continue;returned=true;
   if(free&&!card.EnergyCost.CostsX){card.SetToFreeThisTurn();continue;}
   if(discount>0&&!card.EnergyCost.CostsX){var reduction=Math.Min(discount,Math.Max(0,card.EnergyCost.GetWithModifiers(CostModifiers.All)));if(reduction>0)card.EnergyCost.AddThisTurnOrUntilPlayed(-reduction);}}
  return returned;
 }
 public static async Task Scry(Player player,PlayerChoiceContext context,int amount)
 {
  var top=PileType.Draw.GetPile(player).Cards.Take(amount).ToArray();
  if(top.Length>0){var chosen=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromSimpleGrid(context,top,player,new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt,0,top.Length)));var scried=chosen.ToArray();
   // Native discard fires AfterCardDiscarded hooks.
   if(scried.Length>0){if(player.Creature.GetPower<P_class>() is {} counter)await counter.HoldRhythm(context,scried,()=>CardCmd.Discard(context,scried));else await CardCmd.Discard(context,scried);}}
  foreach(var engine in player.Creature.Powers.OfType<LegacyPower>().Where(p=>p.Key=="scry_block"))await CreatureCmd.GainBlock(player.Creature,engine.Amount,ValueProp.Unpowered,null);
 }
 // Eternal Bookmark: P_retained_draw returns this exact card each turn. Any other card in hand qualifies.
 private static async Task Bookmark(LegacyCard card,PlayerChoiceContext context)
 {
  var player=card.Owner;var prompt=new LocString("cards",card.Id.Entry+".bookmarkPrompt");
  var marked=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(prompt,1),candidate=>candidate!=card&&player.Creature.GetPower<P_retained_draw>()?.Pocketed.Contains(candidate)!=true,card));
  foreach(var held in marked)player.Creature.GetPower<P_retained_draw>()?.Pocket(held);
 }
 private static async Task Special(LegacyCard card,PlayerChoiceContext context,CardPlay play,IEnumerable<Creature> enemies)
 {
  var row=card.DesignCard.Row;var amount=card.DesignCard.SpecialAmount;var player=card.Owner;var creature=player.Creature;var hand=PileType.Hand.GetPile(player);
  switch(row.Text("special")){
   case "guarded_strength":if(creature.Block>0)await Apply(context,"strength",creature,amount,creature,card);return;
   case "upgrade_attacks":foreach(var held in hand.Cards.Where(c=>c.Type==CardType.Attack&&c.IsUpgradable).ToArray())CardCmd.Upgrade(held);return;
   case "none":case "charged_damage":case "discard_damage":case "discard_poison":case "discarded_poison":case "discipline_hits":case "unhurt_bonus":case "overload_memory":case "rhythm_memory":case "skill_flow_block":case "overload_discount":case "grudge_repeat":case "power_discount":case "power_damage":case "crown_breaker":case "discard_attack_energy":case "guard_block":case "guard_strength":case "guard_discipline":case "discipline_damage":case "discard_guard":case "arcane_aftershock":case "arcane_poison":case "charge_burst":case "charge_poison":case "charge_vulnerable":case "hex_bonus":case "blood_double":case "blood_scaling":case "full_charge_bonus":case "skill_damage":case "block_damage":case "chain_damage":case "chain_volley":case "random_attack":case "execute":case "full_hp_bonus":case "hand_shot":case "guard_bonus":case "marked_bonus":case "scry":case "exhaust_damage":case "retain_damage":case "retain_block":case "retain_damage_reset":case "retain_block_reset":case "discard_draw":case "discard_energy":case "discard_energy_exhaust":case "discard_block":case "discard_double":case "discard_damage_all":case "hit_poison":case "discipline_block":case "charge_block":case "flow_hits":case "vulnerable_bonus":case "rhythm_vulnerable_first":case "sweep_discipline":return;
   // Lie in Wait pays when the turn ends, once it is known to be the only Attack.
   case "lone_attack_block":creature.GetPower<P_class>()?.LieInWait(play);break;
   // Arrow for Arrow: read after its shots, so a kill or a stun leaves nothing to answer. Dexterity does not apply.
   case "intent_block":
    if(play.Target is { IsAlive: true } shooter&&IntendedDamage(player,shooter)/2 is >0 and var answered)await CreatureCmd.GainBlock(creature,answered,ValueProp.Unpowered,play);
    break;
   case "thunder_splash":
    var otherEnemies = card.CombatState!.GetOpponentsOf(creature).Where(enemy => enemy.IsAlive && enemy != play.Target).ToArray();
    if(otherEnemies.Length>0)await CreatureCmd.Damage(context,otherEnemies,amount,ValueProp.Unpowered,creature);
    break;
   case "skill_poison":
    var poison = amount * Math.Min(3,creature.GetPower<P_class>()?.SkillsThisTurn ?? 0);
    if(play.Target is { IsAlive: true } poisoned)await Apply(context,"poison",poisoned,poison,creature,card);
    break;
   case "skill_weak":
    var weak = amount * Math.Min(3,creature.GetPower<P_class>()?.SkillsThisTurn ?? 0);
    if(play.Target is { IsAlive: true } hexed)await Apply(context,"weak",hexed,weak,creature,card);
    break;
   case "wounds":for(var i=0;i<amount;i++)await CardPileCmd.AddGeneratedCardToCombat(card.CombatState!.CreateCard(ModelDb.Card<MegaCrit.Sts2.Core.Models.Cards.Wound>(),player),PileType.Draw,player,CardPilePosition.Random);break;
   // The native combined command defers Sly autoplay until the exchange draw
   // finishes. Separate Discard/Draw calls let Reflex redraw the discarded fuel.
   case "refill_hand":var exchanged=hand.Cards.ToArray();await CardCmd.DiscardAndDraw(context,exchanged,exchanged.Length+amount);break;
   case "exhaust_block":
    var exhausted=Math.Min(10,PileType.Exhaust.GetPile(player).Cards.Count);
    // Keep the original single unpowered gain, with the enchantment included in
    // its printed per-card amount. Do not turn it into multiple relic triggers.
    var perCard=Hook.ModifyBlock(card.CombatState!,creature,card.SpecialBlock.BaseValue,card.SpecialBlock.Props,card,play,out _);
    if(exhausted>0)await CreatureCmd.GainBlock(creature,Math.Max(0,perCard)*exhausted,ValueProp.Unpowered,null);
    break;
   case "exhaust_nonattacks":foreach(var fuel in hand.Cards.Where(c=>c.Type!=CardType.Attack).ToArray()){await BranchCommands.Exhaust(context,fuel);await CreatureCmd.GainBlock(creature,card.SpecialBlock,play);}break;
   case "double_block":await CreatureCmd.GainBlock(creature,creature.Block,ValueProp.Unpowered,play);break;
   case "cleanse":await Cleanse(player);break;
   case "cleanse_x":if(card.XValue>0)await Cleanse(player,card.XValue);break;
   case "cleanse_charge":
    await Cleanse(player);
    if(PlayerBloodlines.Heir(player).classId=="mage"&&creature.GetPower<P_class>() is {} cleansedCharge)cleansedCharge.Charges+=amount;break;
   case "pocket_stash":
   {
    // Pocket Arsenal: Exhaust one card now; P_pocket_stash returns that exact card next turn at 0 cost.
    // Any other card qualifies, even another Pocket Arsenal: each play still uses up one copy.
    var prompt=new LocString("cards",card.Id.Entry+".stashPrompt");
    var stashed=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(prompt,1),
     candidate=>candidate!=card,card));
    foreach(var held in stashed.Where(c=>c.Pile?.Type==PileType.Hand).ToArray()){
     await BranchCommands.Exhaust(context,held);
     if(held.Pile?.Type!=PileType.Exhaust)continue;
     await Apply(context,"pocket_stash",creature,1,creature,card);
     creature.GetPower<P_pocket_stash>()?.Pocket(held);
    }
    break;
   }
   case "transcribe":
   {
    // Spell Notes: copy a non-Power, non-Exhaust card from hand into the draw pile; copies Exhaust, and are upgraded when Spell Notes is.
    var prompt=new LocString("cards",card.Id.Entry+".transcribePrompt");
    var chosen=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(prompt,1),
     candidate=>candidate!=card&&candidate.Type!=CardType.Power&&!candidate.Keywords.Contains(CardKeyword.Exhaust),card));
    foreach(var source in chosen){
     for(var i=0;i<amount;i++){
      var copy=source.CreateClone();
      if(card.IsUpgraded&&copy.IsUpgradable)CardCmd.Upgrade(copy);
      copy.AddKeyword(CardKeyword.Exhaust);
      await CardPileCmd.AddGeneratedCardToCombat(copy,PileType.Draw,player,CardPilePosition.Random);
     }
    }
    break;
   }
   case "exhume_next_turn":await Apply(context,"prophecy_return",creature,amount,creature,card);break;
   case "exhume_attack":if(await RecoverFromExhaust(player,context,attacksOnly:true))await Apply(context,"vigor",creature,amount,creature,card);break;
   // Knight Discipline cards; the class power applies the cap.
   case "discipline_gain":if(creature.GetPower<P_class>() is {} gain)await gain.GainDiscipline(amount);break;
   case "discipline_if_none":if(creature.GetPower<P_class>() is {IsKnight:true,Charges:0} none)await none.GainDiscipline(amount);break;
   case "grit_guard":if(creature.GetPower<P_class>() is {IsKnight:true} grit)grit.GritGuard=grit.GritGuard>0?Math.Min(grit.GritGuard,amount):amount;break;
   // Challenge and Last Stand already read the Discipline, Arcane Charges or Hunter Rhythm they spend (2.0.23: Mage and Ranger lines).
   case "discipline_cashout":case "discipline_bulwark":
    if(creature.GetPower<P_class>() is not {} cashout)break;
    if(cashout.IsKnight&&cashout.Charges>0||ClassReactions.ClassOf(card)=="mage"&&cashout.IsMage&&cashout.Charges>0){cashout.Charges=0;HeirPresentation.Cue(player,"release");}
    else if(ClassReactions.ClassOf(card)=="ranger"&&cashout.RhythmAttacks>0)cashout.RhythmAttacks=0;
    break;
   // Royal Execution's damage already read its Discipline; spend only what lowered its cost.
   case "royal_execute":if(card.RoyalSpend>0&&creature.GetPower<P_class>() is {IsKnight:true,Charges:>0} royal){royal.Charges=Math.Max(0,royal.Charges-card.RoyalSpend);HeirPresentation.Cue(player,"release");}break;
   case "discipline_cut_draw":if(creature.GetPower<P_class>() is {IsKnight:true,Charges:>0})await CardPileCmd.Draw(context,amount,player);break;
   // Hunter Rhythm and Arcane Flow payoffs.
   case "rhythm_step":creature.GetPower<P_class>()?.StepRhythm(amount);break;
   case "rhythm_energy":if(card.RhythmReadyNow)await PlayerCmd.GainEnergy(amount,player);break;
   case "flow_reset":if(PlayerBloodlines.Heir(player).classId=="mage"&&creature.GetPower<P_class>() is {} reset)reset.ChargesHeld=true;break;
   case "flow_cycle":
    if(PlayerBloodlines.Heir(player).classId=="mage"&&creature.GetPower<P_class>() is {ArcaneDrawUsed:true}){
     await CardPileCmd.Draw(context,amount,player);
     var cycled=(await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHandForDiscard(context,player,new CardSelectorPrefs(CardSelectorPrefs.DiscardSelectionPrompt,1),null,card))).ToArray();
     await CardCmd.Discard(context,cycled);
    }
    break;
   case "discipline_drill":
    foreach(var fuel in await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,
     amount>1?new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,0,amount):new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,amount),null,card)))await BranchCommands.Exhaust(context,fuel);
    if(creature.GetPower<P_class>() is {} drill)await drill.GainDiscipline(1);break;
   // Hunter Rhythm payoffs read the Rhythm before AfterCardPlayed advances it.
   case "rhythm_poison":if(card.RhythmReadyNow)foreach(var enemy in Living(enemies))await Apply(context,"poison",enemy,amount,creature,card);break;
   case "rhythm_prime":if(creature.GetPower<P_class>() is {} prime&&PlayerBloodlines.Heir(player).classId=="ranger")prime.NextRhythmPrime+=amount;break;
   case "exhaust_one":foreach(var fuel in await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,// One card is exact; larger upgraded amounts read "up to" and may exhaust none.
    amount>1?new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,0,amount):new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,amount),null,card)))await BranchCommands.Exhaust(context,fuel);break;
   case "reforge":
   {
    var fuel=(await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,1),null,card))).FirstOrDefault();
    if(fuel is null)break;
    await BranchCommands.Exhaust(context,fuel);
    if(fuel.Pile?.Type!=PileType.Exhaust)break;
    foreach(var forged in await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt,1),c=>c.IsUpgradable,card)))
     if(forged.IsUpgradable)CardCmd.Upgrade(forged);
    break;
   }
   case "lesson":await card.AdvanceLesson(context);break;
   case "rewrite":
   {
    var source=(await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt,1),null,card))).FirstOrDefault();
    if(source is null||LegacyPower.RandomClassCard(player,"mage") is not {} rewritten)break;
    if(card.IsUpgraded&&rewritten.IsUpgradable)CardCmd.Upgrade(rewritten);
    rewritten.SetToFreeThisTurn();
    await CardCmd.Transform(source,rewritten);
    break;
   }
   case "exhaust_recover":
   {
    // Each card Exhausted this way draws 1 and heals 3; choosing none is allowed.
    var chosen=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt,0,amount),candidate=>candidate!=card,card));
    var recovered=0;
    foreach(var fuel in chosen.Where(fuel=>fuel.Pile?.Type==PileType.Hand)){await BranchCommands.Exhaust(context,fuel);if(fuel.Pile?.Type==PileType.Exhaust)recovered++;}
    if(recovered==0)break;
    await CardPileCmd.Draw(context,recovered,player);
    await CreatureCmd.Heal(creature,3*recovered);
    break;
   }
   case "tip_attack":
   {
    var tipPrompt=new CardSelectorPrefs(new LocString("cards",card.Id.Entry+".tipPrompt"),1);
    foreach(var arrow in (await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,tipPrompt,candidate=>candidate.Type==CardType.Attack,card))).ToArray())
     creature.GetPower<P_class>()?.Tip(arrow,amount);
    break;
   }
   case "transmute":
   {
    // Choosing fewer cards, or none, is allowed.
    var sources=(await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt,0,amount),candidate=>candidate!=card,card))).ToArray();
    foreach(var source in sources.Where(source=>source.Pile?.Type==PileType.Hand)){
     if(LegacyPower.RandomClassCard(player,"mage") is not {} transmuted)break;
     transmuted.SetToFreeThisTurn();
     await CardCmd.Transform(source,transmuted);
    }
    break;
   }
   case "reload_attacks":
    var reloaded=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromCombatPile(context,PileType.Discard.GetPile(player),player,new CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("cards",card.Id.Entry+".attackReturnPrompt"),0,amount),
     candidate=>candidate.Type==CardType.Attack));
    foreach(var attack in reloaded)await CardPileCmd.Add(attack,PileType.Hand);break;
   case "retrieve":case "exhume":case "rhythm_retrieve":
    var pile=row.Text("special")=="exhume"?PileType.Exhaust:PileType.Discard;
    var returns=amount+(row.Text("special")=="rhythm_retrieve"&&card.RhythmReadyNow?1:0);
    var selected=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromCombatPile(context,pile.GetPile(player),player,new CardSelectorPrefs(new MegaCrit.Sts2.Core.Localization.LocString("cards",card.Id.Entry+".returnPrompt"),returns),
     candidate=>pile!=PileType.Exhaust||candidate is not LegacyCard legacy||legacy.DesignCard.RecoverableFromExhaust));
    foreach(var retrieved in selected)await CardPileCmd.Add(retrieved,PileType.Hand);break;
   case "charge_gain":if(creature.GetPower<P_class>() is {} cls && PlayerBloodlines.Heir(player).classId=="mage")cls.Charges+=amount;break;
   case "overload_vulnerable":if(OverloadReady(card))foreach(var enemy in Living(enemies))await Apply(context,"vulnerable",enemy,amount,creature,card);break;
   case "charged_energy":if(OverloadReady(card))await PlayerCmd.GainEnergy(amount,player);break;
   // Fireball grows in P_class.WasteCharges, whenever a charge is gained above the cap.
   case "overflow_damage_reset":case "skill_memory":case "heirloom_growth":break;
   case "memory_prism":
   {
    var recalled=await CardChoiceLifetime.Run(player,()=>CardSelectCmd.FromCombatPile(context,PileType.Discard.GetPile(player),player,new CardSelectorPrefs(new LocString("cards",card.Id.Entry+".returnPrompt"),1)));
    foreach(var recovered in recalled.ToArray()){
     await CardPileCmd.Add(recovered,PileType.Hand);
     if(recovered.Type==CardType.Skill)await CreatureCmd.GainBlock(creature,card.SpecialBlock,play);
     else if(recovered.Type==CardType.Attack)await Apply(context,"vigor",creature,amount,creature,card);
    }
    break;
   }
   case "discount_hand":var eligible=hand.Cards.Where(c=>!c.EnergyCost.CostsX&&c.EnergyCost.GetWithModifiers(CostModifiers.All)>0).ToList();for(var i=0;i<amount&&eligible.Count>0;i++){var index=player.RunState.Rng.CombatCardSelection.NextInt(eligible.Count);var discounted=eligible[index];eligible.RemoveAt(index);discounted.EnergyCost.AddThisTurnOrUntilPlayed(-1);}break;
   case "discount_card":
   case "discount_choice":
   {
    var chooseMultiple = row.Text("special") == "discount_choice";
    var prompt = new LocString("cards", card.Id.Entry + ".discountPrompt");
    var prefs = chooseMultiple ? new CardSelectorPrefs(prompt, 0, amount) : new CardSelectorPrefs(prompt, 1);
    var chosen = await CardChoiceLifetime.Run(player, () => CardSelectCmd.FromHand(context, player, prefs,
        candidate => candidate != card && !candidate.EnergyCost.CostsX && candidate.EnergyCost.GetWithModifiers(CostModifiers.All) > 0, card));
    foreach (var discounted in chosen)
        discounted.EnergyCost.AddThisTurnOrUntilPlayed(-Math.Min(chooseMultiple ? 1 : amount, discounted.EnergyCost.GetWithModifiers(CostModifiers.All)));
    if (!chooseMultiple && card.IsUpgraded) await CardPileCmd.Draw(context, 1, player); // Hourglass+
    break;
   }
   case "free_hand":foreach(var held in hand.Cards.Where(c=>!c.EnergyCost.CostsX))held.SetToFreeThisTurn();await Apply(context,"no_draw",creature,1,creature,card);break;
   case "poison_twice":
    foreach(var enemy in Living(enemies))
     for(var dose=0;dose<2&&enemy.IsAlive;dose++)await Apply(context,"poison",enemy,amount,creature,card);
    break;
   case "double_poison":foreach(var enemy in Living(enemies))await Apply(context,"poison",enemy,enemy.GetPowerAmount<PoisonPower>(),creature,card);break;
   // Co-op cards (#220). Ally targets are chosen like native Lift and Tutor.
   case "ally_guard":if(play.Target is {IsAlive:true} guarded)await Apply(context,"squire_edge",guarded,amount,creature,card);break;
   case "cover_allies":foreach(var ally in card.OtherPlayers)await PowerCmd.Apply<CoveredPower>(context,ally,1,creature,card);break;
   // Muster gains Discipline in P_class.AfterCardPlayed, after its own hits.
   case "muster":break;
   case "sworn_protector":if(play.Target is {IsAlive:true} sworn)await Apply(context,"sworn_protector",sworn,amount,creature,card);break;
   case "arcane_tether":if(play.Target is {IsAlive:true} tethered)await Apply(context,"arcane_tether",tethered,amount,creature,card);break;
   case "ally_draw_charge":
    if(play.Target is {IsAlive:true,Player:{} reader})await CardPileCmd.DrawWithoutBlockingOnOtherPlayers(context,amount,reader,card);
    GainCharges(player,1);break;
   case "charge_gift":
   {
    var spent=0;
    if(PlayerBloodlines.Heir(player).classId=="mage"&&creature.GetPower<P_class>() is {} gift){spent=gift.Charges;gift.Charges=0;}
    if(spent+amount>0&&play.Target is {IsAlive:true,Player:{} receiver})await CardPileCmd.DrawWithoutBlockingOnOtherPlayers(context,spent+amount,receiver,card);
    break;
   }
   case "ward_circle":GainCharges(player,card.OtherPlayers.Count());break;
   case "margin_notes":
    if(play.Target is {IsAlive:true,Player:{} student}){
     // The other player chooses from their own hand, like native Tutor.
     var notes=await CardChoiceLifetime.Run(student,()=>CardSelectCmd.FromHand(context,student,new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt,0,amount),c=>c.IsUpgradable,card));
     foreach(var noted in notes.Where(c=>c.IsUpgradable))CardCmd.Upgrade(noted);
    }
    break;
   case "quarry_call":HeirPresentation.Cue(player,"prime");foreach(var quarry in Living(enemies))await Apply(context,"quarry_mark",quarry,amount,creature,card);break;
   case "loaned_arrows":
    if(play.Target is {IsAlive:true,Player:{} archer})
     for(var i=0;i<amount;i++)await CardPileCmd.AddGeneratedCardToCombat(card.CombatState!.CreateCard(NativeCards.Get("ranger_loaned_arrow"),archer),PileType.Hand,archer);
    break;
   case "screen_allies":foreach(var ally in card.OtherPlayers)await CreatureCmd.GainBlock(ally,card.SpecialBlock,play);break;
   case "crossfire":
    if(AllyAttacked(card,play.Target)&&PlayerBloodlines.Heir(player).classId=="ranger"&&creature.GetPower<P_class>() is {} hunter)await hunter.RhythmReward(context,card,play);
    break;
   default:throw new InvalidDataException("Unmapped StS2 card effect: "+row.Text("special"));
  }
 }
}
