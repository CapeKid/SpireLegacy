using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Hooks;
namespace SpireLegacy;
public static class LegacyPowers
{
 private static readonly Dictionary<string,string> NativeNames=new(){
  ["strength"]="StrengthPower",["dexterity"]="DexterityPower",["poison"]="PoisonPower",["weak"]="WeakPower",["vulnerable"]="VulnerablePower",["vigor"]="VigorPower",["thorns"]="ThornsPower",["nextEnergy"]="EnergyNextTurnPower",["nextDraw"]="DrawCardsNextTurnPower",["nextBlock"]="BlockNextTurnPower",["no_draw"]="NoDrawPower",
  ["juggernaut"]="JuggernautPower",["rupture"]="RupturePower",["feel_no_pain"]="FeelNoPainPower",["barricade"]="BarricadePower",["demon_form"]="DemonFormPower",["dark_embrace"]="DarkEmbracePower",["buffer"]="BufferPower",["panache"]="PanachePower",["tools"]="ToolsOfTheTradePower",["after_image"]="AfterimagePower",["envenom"]="EnvenomPower",["burst"]="BurstPower",["noxious"]="NoxiousFumesPower"};
 private static readonly Dictionary<string,Type> CustomTypes=typeof(LegacyPower).Assembly.GetTypes().Where(t=>!t.IsAbstract&&typeof(LegacyPower).IsAssignableFrom(t)).ToDictionary(t=>t.Name[2..]);
 static LegacyPowers() { NativeNames["flame_barrier"] = "FlameBarrierPower"; NativeNames["intangible"] = "IntangiblePower"; }
 public static PowerModel Get(string key){var type=NativeNames.TryGetValue(key,out var name)?typeof(PowerModel).Assembly.GetType("MegaCrit.Sts2.Core.Models.Powers."+name,true)!:CustomTypes[key];return ModelDb.GetById<PowerModel>(ModelDb.GetId(type));}
 public static PowerModel? NativeIconSource(string key)=>NativeNames.ContainsKey(key)?Get(key):null;
}
public abstract class LegacyPower:CustomPowerModel
{
 public string Key=>GetType().Name[2..];
 public override PowerType Type=>Key=="quarry_mark"?PowerType.Debuff:PowerType.Buff;
 public override PowerStackType StackType=>PowerStackType.Counter;
 // Co-op powers placed on another creature belong to whoever applied them, like native Impaled.
 public override PowerInstanceType InstanceType=>Key=="mana_fountain"?PowerInstanceType.Instanced:Key is "sworn_protector" or "arcane_tether" or "quarry_mark"?PowerInstanceType.InstancedPerApplier:base.InstanceType;
 // Choose the same source for the status-bar and tooltip icons. Never silently
 // turn a new draw/defense/utility power into the Strength sword again.
 private PowerModel IconSource=>LegacyPowers.NativeIconSource(Key)??Key switch {
  "discard_next_block"=>ModelDb.Power<BlockNextTurnPower>(),
  "berserk" or "valor_energy" or "skill_energy" or "discard_energy" or "retained_attack_energy" or "establishment" or "mana_fountain" or "flow_draw"=>ModelDb.Power<EnergyNextTurnPower>(),
  "brutality" or "power_draw" or "evolve" or "arcane_echo" or "quiver"=>ModelDb.Power<DrawCardsNextTurnPower>(),
  "well_laid"=>ModelDb.Power<WellLaidPlansPower>(),
  "equilibrium"=>ModelDb.Power<RetainHandPower>(),
  "prophecy_return" or "discard_return" or "pocket_stash" or "retained_draw"=>ModelDb.Power<ReboundPower>(),
  "attack_vigor" or "exhaust_vigor" or "hunt_momentum"=>ModelDb.Power<VigorPower>(),
  "double_tap" or "cheap_double" or "skill_echo" or "thesis_ready"=>ModelDb.Power<EchoFormPower>(),
  "thousand_cuts" or "sadistic" or "exhaust_damage" or "fire_breathing" or "combust" or "bloodfire" or "exhaust_burst"=>ModelDb.Power<InfernoPower>(),
  "old_grudges"=>ModelDb.Power<InfernoPower>(),
  "ember_oath"=>ModelDb.Power<EnergyNextTurnPower>(),
  "echoing_tome"=>ModelDb.Power<EchoFormPower>(),
  "quiver_of_ages"=>ModelDb.Power<RetainHandPower>(),
  "rune_storm" or "rune_storm_plus"=>ModelDb.Power<PanachePower>(),
  "block_retaliate"=>ModelDb.Power<FlameBarrierPower>(),
  "squire_edge" or "household_guard"=>ModelDb.Power<VigorPower>(),
  "discipline_draw"=>ModelDb.Power<DrawCardsNextTurnPower>(),
  _=>throw new InvalidOperationException($"No power icon assigned for {Key}.")
 };
 // Original icons (#257, #259) for powers whose closest native icon meant something else.
 // The class counter shows the owner's class: Discipline, Arcane Charges or Hunter Rhythm.
 internal string? OriginalIcon=>Key switch {
  "class"=>"class-"+(IsMutable&&Owner?.Player is {} player?PlayerBloodlines.Heir(player).classId:Runtime.Heir.classId),
  "debuff_charge" or "exhaust_charge" or "arcane_tether"=>"arcane-charge-gain",
  "counterguard_plus" or "unbroken_vow" or "endless_hunt" or "charge_persist" or "reservoir" or "heraldry" or "quarry_mark"
   or "unbound_codex" or "generations" or "lead_the_hunt" or "foresight"
   // #259: Block powers no longer borrow Plating, whose native Block decays each turn.
   or "discard_block" or "skill_block" or "scry_block" or "status_furnace" or "hearth_memory" or "sworn_protector" or "metallicize" or "plated"=>Key,
  "blood_block"=>"metallicize",
  "every_discard_block"=>"scry_block",
  "overload_weak"=>"reservoir",
  _=>null
 };
 public override string CustomPackedIconPath=>OriginalIcon is {} icon?HeirPresentation.PowerIconPath(icon,false):IconSource.PackedIconPath;
 public override string CustomBigIconPath=>OriginalIcon is {} icon?HeirPresentation.PowerIconPath(icon,true):IconSource.ResolvedBigIconPath;
 public override List<(string,string)> Localization=>[("title",HeirLocalization.Text(Key switch {
  "class"=>"{ClassTitle}",
  "well_laid"=>"Measured Breath",
  "cheap_double"=>"Spring Nock",
  "discard_return"=>"Ghost Luggage",
  "pocket_stash"=>"Pocket Arsenal",
  "retained_draw"=>"Eternal Bookmark",
  "establishment"=>"Tower Library",
  "retained_attack_energy"=>"Patient Perch",
  "discipline_draw"=>"Veteran Training",
  "valor_energy"=>"Valor",
  "counterguard_plus"=>"Bastion",
  "debuff_charge"=>"Toxic Theory",
  "exhaust_charge" or "overload_weak"=>"Book of Embers",
  "flow_draw"=>"Infinite Script",
  "blood_block"=>"Bulwark",
  "every_discard_block"=>"Forest Refuge",
  "rune_storm_plus"=>"Rune Storm",
  "quiver_of_ages"=>"Quiver of Ages",
  "squire_edge"=>"Squire's Edge",
  "quarry_mark"=>"Quarry",
  "lead_the_hunt"=>"Lead the Hunt",
  _=>System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Key.Replace('_',' '))
 })),("description",DescriptionText),("selectionScreenPrompt",HeirLocalization.Text("Choose up to {Amount} card(s) to Retain this turn."))];
 public override LocString Title {get {var title=base.Title;if(Key=="class")title.Add("ClassTitle",Design.Get("class_mechanics",PlayerBloodlines.Heir(Owner.Player).classId).Localized("name"));return title;}}
 private string DescriptionText=>Key switch {
  "class"=>HeirLocalization.Text("{ClassRules} {CounterLabel}: {Counter}.")+"{State}",
  "plated"=>HeirLocalization.Text("At turn end, gain {Amount} Block. Lose a stack when attacked for HP damage."),
  "reservoir"=>HeirLocalization.Text("Overload deals {Counter}% more damage instead of 50% more."),
  "retained_draw"=>HeirLocalization.Text("At the start of your turn, return your bookmarked cards to your hand from your draw or discard pile."),
  "quiver"=>HeirLocalization.Text("Hunter Rhythm draws {Amount} additional cards."),
  "exhaust_burst"=>HeirLocalization.Text("Whenever you Exhaust 3 cards, deal {Amount} damage to ALL enemies. Progress: {Counter}/3."),
  "rune_storm"=>HeirLocalization.Text("Every 4 cards played in a turn, deal {Amount} damage to ALL enemies. Progress: {Counter}/4."),
  "rune_storm_plus"=>HeirLocalization.Text("Every 3 cards played in a turn, deal {Amount} damage to ALL enemies. Progress: {Counter}/3."),
  "skill_echo"=>PowerRules+" {ThesisProgress}",
  "skill_block" or "skill_energy"=>PowerRules+" "+HeirLocalization.Text("Skills left: {Counter}."),
  "attack_vigor"=>PowerRules+" "+HeirLocalization.Text("Attacks left: {Counter}."),
  "heraldry" when IsMutable&&Owner?.Player is {} heir=>PowerRules+" "+HeirLocalization.Text(Design.Get("class_reactions","heraldry").Text(PlayerBloodlines.Heir(heir).classId)).Replace("{n}","{Amount}"),
  _=>PowerRules
 };
 private string PowerRules=>Design.Get("power_effects",Key).Localized("summary").Replace("!M!","{Amount}");
 private const int PlayThreshold = 3;
 // Tracking Rhythm counts two Attacks; the Skill countdowns count three.
 private int CountdownFrom=>Key=="attack_vigor"?2:PlayThreshold;
 // Tracking Rhythm's Vigor lasts this turn. The Vigor power is replaced once an Attack spends it, so its identity shows what is left.
 private PowerModel? trackedVigor;private int unusedVigor;
 // Endless Hunt makes Hunter Rhythm trigger every second Attack.
 private int RhythmThreshold=>FindAmount("endless_hunt")>0?2:PlayThreshold;
 private bool burningTop;
 private bool RepeatsOnPlayThreshold=>Key is "skill_block" or "skill_energy" or "attack_vigor";
 // Retain rework: combat counters on the class power, which is new each combat.
 // Counters stay off [SavedProperty]: the game never saves powers, and BaseLib logs a warning for each one on every
 // power class at startup (1,870 lines, about a second).
 public int OverloadsThisCombat {get;set;}
 public int SkillsThisCombat {get;set;}
 public int RhythmTriggersThisCombat {get;set;}
 public int CardsThisTurn {get;set;}
 // HP lost to enemies since the owner's last turn ended; HurtSinceTurn instead covers a whole Discipline round.
 public bool HurtSinceLastTurn {get;set;}
 private int skillsAtPlay;
 // Lie in Wait: Attack cards played this turn (a replay is the same card), and its plays waiting for the turn to end.
 internal int AttackCardsThisTurn {get;private set;}
 private CardPlay[] lyingInWait=[];
 internal void LieInWait(CardPlay play)=>lyingInWait=[..lyingInWait,play];
 internal int SkillsBefore(CardModel card)=>playing==card?skillsAtPlay:SkillsThisTurn;
 // Tower Library: the card its last cost check discounted.
 private CardModel? libraryCard;
 // Combat-only references, like Ghost Luggage's history; replaced (never mutated) so clones do not share pockets.
 private CardModel[] pocketed=[];
 public IReadOnlyList<CardModel> Pocketed=>pocketed;
 public void Pocket(CardModel card)=>pocketed=[..pocketed,card];
 // Poison Tip: Poison each tipped Attack applies this combat, and the enemies its current play has already poisoned.
 private Dictionary<CardModel,int> tips=[];private (CardModel Card,Creature Target)[] tipHits=[];
 internal int TipOn(CardModel card)=>tips.GetValueOrDefault(card);
 internal void Tip(CardModel card,int amount)=>tips=new(tips){[card]=TipOn(card)+amount};
 private int plays;private CardModel? runeSource;
 // Amounts these powers had when each card in play began, like native Afterimage.
 private Dictionary<CardModel,int>? amountsAtPlay;
 // Co-op state: Household Guard's pending bonus and triggers this turn, Lead the Hunt's paid Attacks, Quarry's last counted card.
 private int guardBonus,guardTriggers,huntAttacks;private CardModel? quarryCard;private bool discardPaid;private bool cyclingDamage;
 private int charges,attacks;
 public int Charges {get=>charges;set{var old=charges;charges=IsMutable&&IsMage?Math.Min(MageChargeCap,value):value;if(IsMutable){InvokeDisplayAmountChanged();ChargeCue(old,charges);if(IsMage&&value>MageChargeCap)WasteCharges(value-MageChargeCap);}}}
 // Fireball grows from every Arcane Charge gained above the cap.
 private void WasteCharges(int wasted){foreach(var card in Owner.Player!.PlayerCombatState?.AllCards.OfType<LegacyCard>().ToArray()??[])card.OnChargesWasted(wasted);}
 // Arcane Flow (2.0.22): paid Skills build charges (max 3) that last between turns; paid Attacks remove 1,
 // and a paid Attack at 3 Overloads: 50% more damage, spends them all and draws 2.
 internal const int MageChargeCap=3, OverloadDraw=2;
 internal bool IsMage=>Key=="class"&&Owner?.Player is {} heir&&PlayerBloodlines.Heir(heir).classId=="mage";
 // Unbound Codex lowers the Overload threshold to 2.
 internal int OverloadAt=>FindAmount("unbound_codex")>0?2:MageChargeCap;
 // Spell Surge spares the first paid Attacks each turn; Arcane Refill spares every Attack this turn.
 public int MagePaidAttacks {get;set;}
 public bool ChargesHeld {get;set;}
 // Gaining Discipline or Arcane Charge plays the class cue (#229); spending is cued where it happens.
 private void ChargeCue(int old,int value){if(Key=="class"&&value>old&&Owner?.Player is {} player&&PlayerBloodlines.Heir(player).classId is "mage" or "knight")HeirPresentation.Cue(player,"prime");}
 // Knight Discipline: HurtSinceTurn blocks the next natural gain; GritGuard limits the next enemy loss.
 public bool HurtSinceTurn {get;set;}
 public int GritGuard {get;set;}
 // Patient Hunter: Attacks counted toward Hunter Rhythm at the start of the next turn.
 public int NextRhythmPrime {get;set;}
 internal bool IsKnight=>Key=="class"&&PlayerBloodlines.Heir(Owner.Player).classId=="knight";
 internal int DisciplineCap=>FindAmount("counterguard_plus")>0?5:3;
 internal async Task GainDiscipline(int amount){
  if(!IsKnight||amount<=0)return;
  var cap=DisciplineCap;var old=Charges;if(old>=cap)return;
  Charges=Math.Min(cap,old+amount);
  if(Charges>=cap)await TriggerCrest();
 }
 private async Task TriggerCrest(){foreach(var crest in Owner.Player!.Relics.OfType<R_triune_crest>().Where(relic=>!relic.IsMelted).ToArray())await crest.OnClassMechanic();}
 public int AttacksThisTurn {get=>attacks;set{attacks=value;if(IsMutable)InvokeDisplayAmountChanged();}}
 // Hunter Rhythm counts Attacks the Ranger spent Energy on or discarded; AttacksThisTurn counts every Attack played, for chain cards.
 private int rhythm;
 public int RhythmAttacks {get=>rhythm;set{rhythm=value;if(IsMutable)InvokeDisplayAmountChanged();}}
 private bool flowUsed;
 public bool ArcaneDrawUsed {get=>flowUsed;set{flowUsed=value;if(IsMutable)InvokeDisplayAmountChanged();}}
 // Set when an owned card is played; read by damage bonuses before AfterCardPlayed advances Hunter Rhythm.
 private bool paidPlay;
 private CardModel? playing;
 internal bool RhythmReady=>Key=="class"&&paidPlay&&PlayerBloodlines.Heir(Owner.Player).classId=="ranger"&&(RhythmAttacks+1)%RhythmThreshold==0;
 // Card previews run outside a play: predict whether playing this card now would spend Energy and complete the Rhythm.
 internal bool RhythmReadyFor(CardModel card)=>ClassReactions.Is(card,"challenge","ranger")?false:playing==card?RhythmReady:
  Key=="class"&&card.EnergyCost.GetWithModifiers(CostModifiers.All)>0&&PlayerBloodlines.Heir(Owner.Player).classId=="ranger"&&(RhythmAttacks+1)%RhythmThreshold==0;
 // Would this Attack Overload now? Read by damage and Overload cards before AfterCardPlayed spends the charges.
 internal bool OverloadReadyFor(CardModel card)=>IsMage&&card.Type==CardType.Attack&&Charges>=OverloadAt&&!ClassReactions.ChargeNeutral(card)
  &&(playing==card?overloadPlay:card.EnergyCost.GetWithModifiers(CostModifiers.All)>0);
 // Trail Sense: count Attacks toward Hunter Rhythm, but never complete it from a Skill.
 // Attacks counted toward the next Hunter Rhythm this turn (Challenge and Last Stand spend them).
 internal int RhythmProgress=>RhythmAttacks%RhythmThreshold;
 internal void StepRhythm(int steps){
  if(Key!="class"||PlayerBloodlines.Heir(Owner.Player).classId!="ranger")return;
  for(var i=0;i<steps;i++)if((RhythmAttacks+1)%RhythmThreshold!=0)RhythmAttacks++;
 }
 // Tooltip line under the class counter: what the mechanic will do next.
 private string ClassState(string classId)=>classId switch {
  "knight" when HurtSinceTurn=>HeirLocalization.Text("Streak broken: no Discipline next turn."),
  "knight" when Charges<DisciplineCap=>HeirLocalization.Text("Next turn: +1 Discipline."),
  "knight"=>HeirLocalization.Text("Discipline is full."),
  "mage" when Charges>=OverloadAt=>HeirLocalization.Text("Your next paid Attack Overloads."),
  "ranger" when (RhythmAttacks+1)%RhythmThreshold==0=>HeirLocalization.Text("The next Attack you pay for or discard triggers Hunter Rhythm."),
  _=>""
 };
 public override Task BeforeCardPlayed(CardPlay play){
  if(Key=="class"&&play.Card.Owner.Creature==Owner){
   paidPlay=play.Resources.EnergySpent>0;playing=null;tipHits=tipHits.Where(hit=>hit.Card!=play.Card).ToArray();
   // Lock the Overload in before hits, so charges gained mid-Attack (Toxic Theory) cannot change it.
   overloadPlay=paidPlay&&OverloadReadyFor(play.Card);playing=play.Card;
   // Replays share the state their first play started with.
   if(play.IsFirstInSeries){skillsAtPlay=SkillsThisTurn;CardsThisTurn++;}}
  // Tower Library: ask for the cost again so every co-op client spends the discount on the same card.
  if(Key=="establishment"&&!EchoTriggered&&play.Card.Owner.Creature==Owner&&play.IsFirstInSeries&&!play.IsAutoPlay){
   libraryCard=null;play.Card.EnergyCost.GetWithModifiers(CostModifiers.All);
   if(libraryCard==play.Card){EchoTriggered=true;InvokeDisplayAmountChanged();}
  }
  // The card that applies or stacks the power must not trigger what it just added.
  if(Key is "power_draw" or "thousand_cuts"&&play.Card.Owner.Creature==Owner)(amountsAtPlay??=[])[play.Card]=Amount;
  return Task.CompletedTask;}
 private bool overloadPlay;
 public int SkillsThisTurn {get;set;}
 // Powers played this combat, for Lineage Strike. The class power is new each combat.
 public int PowersPlayed {get;set;}
 // Retain the saved field name for compatibility; Phoenix now carries 0–2
 // Exhausts across turns. Legacy capped values are normalized on the next event.
 public int ExhaustsThisTurn {get;set;}
 public bool RetainedLastTurn {get;set;}
 public bool EchoTriggered {get;set;}
 public int MomentumAttacks {get;set;}
 public int GhostRecoveryTurn {get;set;} = -1;
 // Knight self-HP payoffs: times the owner lost HP from a card (Executioner Axe per turn, Bloodied Blade per combat).
 public int CardHpLossesThisTurn {get;set;}
 public int CardHpLossesThisCombat {get;set;}
 public override int DisplayAmount=>Key switch {
  "household_guard"=>guardBonus,
  "class"=>PlayerBloodlines.Heir(Owner.Player).classId=="ranger"?RhythmThreshold-RhythmAttacks%RhythmThreshold:Charges,
  "skill_echo"=>EchoTriggered?0:PlayThreshold-Math.Clamp(SkillsThisTurn,0,PlayThreshold),
  "echoing_tome" or "establishment"=>EchoTriggered?0:Amount,
  _=>RepeatsOnPlayThreshold?CountdownFrom-plays:Amount
 };
 public override LocString Description
 {
  get
  {
   var text=base.Description;
   var classId=PlayerBloodlines.Heir(Owner.Player).classId;
   text.Add("Amount",Amount);
   text.Add("ClassRules",Design.Get("classes",classId).Localized("summary"));
   text.Add("CounterLabel",HeirLocalization.Text(classId=="ranger"?"Attacks left":"Current"));
   if(Key=="class")text.Add("State",ClassState(classId) is {Length:>0} state?" "+state:"");
   text.Add("Counter",Key=="exhaust_burst"?Math.Max(0,ExhaustsThisTurn)%3:Key is "rune_storm" or "rune_storm_plus"?plays:Key=="reservoir"?(int)(100*(.5m+ReservoirBonus*Amount)):DisplayAmount);
   if(Key=="skill_echo")
    text.Add("ThesisProgress",EchoTriggered?HeirLocalization.Text("Triggered this turn."):HeirLocalization.Format($"Skills left: {DisplayAmount}."));
   return text;
  }
 }
 public override Task AfterApplied(Creature? applier,CardModel? cardSource)
 {
  // Hunt asks about last turn's Attacks, including those played before this
  // Power in its setup turn. Later plays are tracked by the power itself.
  // Like native Panache, the Rune Storm+ that applies the power is not counted.
  if(Key is "rune_storm" or "rune_storm_plus")runeSource=cardSource;
  if(Key=="hunt_momentum"&&Owner.CombatState?.CurrentSide==Owner.Side)MomentumAttacks=Math.Clamp(Owner.GetPower<P_class>()?.AttacksThisTurn??0,0,3);
  return Task.CompletedTask;
 }
 public override async Task AfterPlayerTurnStart(PlayerChoiceContext context,Player player)
 {
  if(player!=Owner.Player!)return;
  var refreshCountdown=RepeatsOnPlayThreshold&&plays!=0 || Key=="skill_echo"&&(SkillsThisTurn!=0||EchoTriggered) || Key=="establishment"&&EchoTriggered;
  plays=0;discardPaid=false;guardTriggers=0;huntAttacks=0;AttacksThisTurn=0;CardHpLossesThisTurn=0;RhythmAttacks=0;heldRhythms=0;ArcaneDrawUsed=false;MagePaidAttacks=0;ChargesHeld=false;SkillsThisTurn=0;CardsThisTurn=0;EchoTriggered=false;AttackCardsThisTurn=0;lyingInWait=[];
  if(refreshCountdown)InvokeDisplayAmountChanged();
  if(Key=="ember_oath")ExhaustsThisTurn=0;
  if(Key=="class"){
   var heraldry=FindAmount("heraldry");var charter=0;var firstTurn=player.PlayerCombatState?.TurnNumber==1;
   if(firstTurn)
    charter=player.Relics.OfType<R_family_charter>().Where(relic=>relic.TryOpenCombat()).Sum(relic=>relic.Row.Number("amount"));
   switch(PlayerBloodlines.Heir(player).classId){
    case "knight":
     // Discipline: one point for each turn no enemy made the Knight lose HP.
     var steady=!firstTurn&&!HurtSinceTurn;HurtSinceTurn=false;GritGuard=0;
     await GainDiscipline((steady?1:0)+charter);
     if(heraldry>0&&Charges==0)await GainDiscipline(heraldry);
     if(Charges>0&&FindAmount("discipline_draw") is var veteran&&veteran>0)await CardPileCmd.Draw(context,veteran,player);
     // Valor: steady Knights hold 3 Discipline most turns once the streak is built.
     if(Charges>=3&&FindAmount("valor_energy") is var valor&&valor>0)await PlayerCmd.GainEnergy(valor,player);
     break;
    case "mage":
     // Heraldry: one charge on odd-numbered turns. Charges above the cap (older saves) are trimmed here.
     var herald=player.PlayerCombatState?.TurnNumber%2==1?heraldry:0;
     Charges=Math.Min(MageChargeCap,Charges)+herald+charter;break;
    case "ranger":
     var primed=heraldry+charter+NextRhythmPrime;NextRhythmPrime=0;
     if(primed>0)RhythmAttacks=Math.Min(RhythmThreshold-1,primed);break;
   }
  }
  switch(Key){
   case "discard_return":await GhostLuggage.Recover(this,context,player);break;
   case "retained_draw":
    // Exhausted, played-as-Power and other cards that left combat's piles stay gone.
    foreach(var marked in pocketed)if(marked.Owner==player&&marked.Pile?.Type is PileType.Draw or PileType.Discard)await CardPileCmd.Add(marked,PileType.Hand);
    break;
   case "hunt_momentum":var priorAttacks=Math.Clamp(MomentumAttacks,0,3);MomentumAttacks=0;if(priorAttacks>0)await CardEffects.Apply(context,"vigor",Owner,Amount*priorAttacks,Owner,null);break;
   case "brutality":await CreatureCmd.Damage(context,Owner,Amount,ValueProp.Unblockable|ValueProp.Unpowered,Owner);await CardPileCmd.Draw(context,Amount,player);break;
   case "berserk":await PlayerCmd.GainEnergy(Amount,player);break;
   case "mana_fountain":await PlayerCmd.GainEnergy(1,player);await PowerCmd.Decrement(this);break;
   case "foresight":await CardEffects.Scry(player,context,Amount);break;
   case "generations":await Generations(player);break;
   case "pocket_stash":
    // Claim the pocketed cards before any await; only cards still in this player's Exhaust pile return.
    var pocket=pocketed;pocketed=[];await PowerCmd.Remove(this);
    foreach(var held in pocket){
     if(held.Owner!=player||held.Pile?.Type!=PileType.Exhaust)continue;
     await CardPileCmd.Add(held,PileType.Hand);
     if(held.Pile?.Type==PileType.Hand&&!held.EnergyCost.CostsX)held.SetToFreeThisTurn();
    }
    break;
   case "prophecy_return":
    // Claim before the asynchronous choice. Replays add stacks, not additional
    // recovery actions, and no live card references survive a run. The card costs 0 (2.0.23).
    await PowerCmd.Remove(this);
    await CardEffects.RecoverFromExhaust(player,context,attacksOnly:false,free:true);break;
  }
 }
 public override async Task BeforeSideTurnEnd(PlayerChoiceContext context,CombatSide side,IEnumerable<Creature> participants)
 {
  if(!participants.Contains(Owner))return;
  if(Key is "metallicize" or "plated")await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
  if(Key=="class"&&AttackCardsThisTurn==1)foreach(var waited in lyingInWait)await CreatureCmd.GainBlock(Owner,((LegacyCard)waited.Card).SpecialBlock,waited);
  // Counted before Ethereal cards leave the hand, like native Cloak Clasp.
  if(Key=="hearth_memory"&&Owner.Player is {} reader&&PileType.Hand.GetPile(reader).Cards.Count is var left&&left>0)await CreatureCmd.GainBlock(Owner,Amount*left,ValueProp.Unpowered,null);
  if(Key=="attack_vigor"){
   var lost=trackedVigor is {} held&&Owner.GetPower<VigorPower>()==held?Math.Min(unusedVigor,held.Amount):0;trackedVigor=null;unusedVigor=0;
   if(lost>0)await PowerCmd.ModifyAmount(context,Owner.GetPower<VigorPower>()!,-lost,Owner,null);
  }
  if(Key=="retained_attack_energy"&&(Owner.GetPower<P_class>()?.AttacksThisTurn??0)<=2)await CardEffects.Apply(context,"nextEnergy",Owner,Amount,Owner,null);
  if(Key=="combust"){await CreatureCmd.Damage(context,Owner,1,ValueProp.Unblockable|ValueProp.Unpowered,Owner);await DamageAll(context,Amount);}
  // Ember Oath burns the top card of the draw pile. That Exhaust grants no Energy.
  if(Key=="ember_oath"&&Owner.Player is {} player&&PileType.Draw.GetPile(player).Cards.FirstOrDefault() is {} top){
   burningTop=true;try{await BranchCommands.Exhaust(context,top);}finally{burningTop=false;}
  }
 }
 public override async Task AfterCardPlayed(PlayerChoiceContext context,CardPlay play)
 {
  var card=play.Card;
  await AfterAnyCardPlayed(context,play);
  if(card.Owner.Creature!=Owner)return;
  if(card.Type==CardType.Attack){
   if(Key=="squire_edge"){await PowerCmd.Remove(this);return;}
   if(Key=="household_guard"&&guardBonus>0){guardBonus=0;InvokeDisplayAmountChanged();}
  }
  if(Owner.CombatState?.CurrentSide==Owner.Side){
   if(Key=="hunt_momentum"&&card.Type==CardType.Attack)MomentumAttacks=Math.Min(3,MomentumAttacks+1);
   if(Key is "rune_storm" or "rune_storm_plus"){
    if(card==runeSource)runeSource=null;
    else{var stormed=++plays>=(Key=="rune_storm_plus"?3:4);if(stormed)plays=0;InvokeDisplayAmountChanged();if(stormed)await DamageAll(context,Amount);}
   }
   if(Key=="echoing_tome"&&card.Type==CardType.Skill&&!EchoTriggered){EchoTriggered=true;InvokeDisplayAmountChanged();}
   if(Key=="skill_echo"&&card.Type==CardType.Skill&&!EchoTriggered){
    SkillsThisTurn=Math.Min(PlayThreshold,SkillsThisTurn+1);
    EchoTriggered=SkillsThisTurn==PlayThreshold;
    InvokeDisplayAmountChanged();
    if(EchoTriggered)await CardEffects.Apply(context,"thesis_ready",Owner,Amount,Owner,card);
   }
  }
  if(Key=="class"){
   if(card.Type==CardType.Power)PowersPlayed++;
   if(card.Type==CardType.Skill){SkillsThisCombat++;SkillsThisTurn=Math.Min(3,SkillsThisTurn+1);// Only Skills paid with Energy grant a charge; the setter caps it.
    if(IsMage&&play.Resources.EnergySpent>0)Charges++;}
   if(card.Type==CardType.Attack){AttacksThisTurn++;if(play.IsFirstInSeries)AttackCardsThisTurn++;
    if(card is LegacyCard{Key:"knight_muster"}&&IsKnight&&CardEffects.AllyAttacked(card,play.Target))await GainDiscipline(1);
    // Birthright and Challenge neither lose a charge nor Overload. Knight Discipline is kept through Attacks.
    if(IsMage&&play.Resources.EnergySpent>0&&!ClassReactions.ChargeNeutral(card)){
     var overload=overloadPlay;var spared=MagePaidAttacks<FindAmount("charge_persist");MagePaidAttacks++;
     if(overload){
      // Claim before awaiting so replays cannot Overload again.
      Charges=0;ArcaneDrawUsed=true;OverloadsThisCombat++;HeirPresentation.Cue(Owner.Player!,"release");
      await CardPileCmd.Draw(context,OverloadDraw,Owner.Player!);
      // Infinite Script (2.0.23): Overload also gains Energy.
      if(FindAmount("flow_draw") is var flowEnergy&&flowEnergy>0)await PlayerCmd.GainEnergy(flowEnergy,Owner.Player!);
      // Book of Embers: after the charges are spent, so Toxic Theory can start refilling them.
      if(FindAmount("overload_weak") is var embers&&embers>0&&Owner.CombatState is {} field)
       foreach(var enemy in field.HittableEnemies.ToArray())if(enemy.IsAlive)await CardEffects.Apply(context,"weak",enemy,embers,Owner,card);
      await TriggerCrest();
     }
     else if(Charges>0&&!spared&&!ChargesHeld)Charges--;
    }
    // Ranger Challenge resets Hunter Rhythm and does not count itself.
    if(PlayerBloodlines.Heir(Owner.Player).classId=="ranger"&&play.Resources.EnergySpent>0&&!ClassReactions.Is(card,"challenge","ranger")&&++RhythmAttacks%RhythmThreshold==0)await RhythmReward(context,card,play);}
  }
  if(Key=="class"){paidPlay=false;overloadPlay=false;playing=null;}
  var heldAmount=0;amountsAtPlay?.Remove(card,out heldAmount);
  if(Key=="power_draw"&&card.Type==CardType.Power&&heldAmount>0)await CardPileCmd.Draw(context,heldAmount,Owner.Player!);
  if(Key=="arcane_echo"&&card.Type==CardType.Skill&&++plays==1){GainArcaneCharges(1);await CardPileCmd.Draw(context,Amount,Owner.Player!);}
  if(Key=="thousand_cuts"&&heldAmount>0)await DamageAll(context,heldAmount);
  if((Key is "skill_block" or "skill_energy"&&card.Type==CardType.Skill)||(Key=="attack_vigor"&&card.Type==CardType.Attack)){
   var triggered=++plays==CountdownFrom;
   if(triggered)plays=0;
   InvokeDisplayAmountChanged();
   if(triggered){
    if(Key=="skill_block")await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
    if(Key=="skill_energy")await CardEffects.Apply(context,"nextEnergy",Owner,Amount,Owner,card);
    if(Key=="attack_vigor"){
     await CardEffects.Apply(context,"vigor",Owner,Amount,Owner,card);
     var vigor=Owner.GetPower<VigorPower>();if(vigor!=trackedVigor){trackedVigor=vigor;unusedVigor=0;}
     if(vigor is not null)unusedVigor+=Amount;
    }
   }
  }
 }
 // Co-op powers (#220) that react to cards played by other players on this side.
 private async Task AfterAnyCardPlayed(PlayerChoiceContext context,CardPlay play)
 {
  var card=play.Card;var player=card.Owner;var actor=player.Creature;
  if(Key=="quarry_mark"){quarryCard=null;return;}
  if(Key=="sworn_protector"&&actor==Applier&&card.Type==CardType.Skill&&Owner.IsAlive)await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
  if(Key=="arcane_tether"&&actor==Owner&&card.Type==CardType.Skill&&play.Resources.EnergySpent>0&&Applier is {IsAlive:true,Player:{} mage}&&PlayerBloodlines.Heir(mage).classId=="mage"&&Applier.GetPower<P_class>() is {} counter)counter.Charges+=Amount;
  if(Key=="household_guard"&&actor!=Owner&&actor.Side==Owner.Side&&actor.IsPlayer&&card.Type==CardType.Skill&&guardTriggers<3){guardTriggers++;guardBonus+=Amount;InvokeDisplayAmountChanged();}
  if(Key=="lead_the_hunt"&&actor.Side==Owner.Side&&actor.IsPlayer&&card.Type==CardType.Attack&&play.Resources.EnergySpent>0&&++huntAttacks%3==0){
   if(actor.IsAlive){if(player==Owner.Player)await CardPileCmd.Draw(context,Amount,player);else await CardPileCmd.DrawWithoutBlockingOnOtherPlayers(context,Amount,player,card);}
   IEnumerable<Creature> marked=card.TargetType==TargetType.AllEnemies?Owner.CombatState?.GetOpponentsOf(Owner).ToArray()??[]:play.Target is {} target&&target.Side!=Owner.Side?[target]:[];
   foreach(var enemy in marked.Where(e=>e.IsAlive))await CardEffects.Apply(context,"vulnerable",enemy,1,Owner,card);
  }
 }
 // Shared family cards can count extra Attacks toward Hunter Rhythm.
 internal async Task AdvanceRhythm(PlayerChoiceContext context,CardModel card,CardPlay play,int steps,bool rhythm=true){
  if(Key!="class"||PlayerBloodlines.Heir(Owner.Player).classId!="ranger")return;
  for(var i=0;i<steps;i++){AttacksThisTurn++;if(rhythm&&++RhythmAttacks%RhythmThreshold==0)await RhythmReward(context,card,play);}
 }
 // Scry discards straight from the draw pile. Its rewards wait until every chosen card is gone, so they cannot draw one of them.
 private bool holdRhythm;
 private int heldRhythms;
 internal async Task HoldRhythm(PlayerChoiceContext context,CardModel[] discarded,Func<Task> discard){
  holdRhythm=true;
  try{await discard();}finally{holdRhythm=false;}
  for(;heldRhythms>0;heldRhythms--)await RhythmReward(context,discarded[^1],null);
 }
 // No play means a discard triggered it: the Vulnerable lands on a random enemy.
 internal async Task RhythmReward(PlayerChoiceContext context,CardModel card,CardPlay? play){
  if(CombatManager.Instance.IsOverOrEnding)return;
  RhythmTriggersThisCombat++;HeirPresentation.Cue(Owner.Player,"release");
  await CardPileCmd.Draw(context,1+FindAmount("quiver"),Owner.Player!);
  var opponents=Owner.CombatState!.GetOpponentsOf(Owner).Where(e=>e.IsAlive).ToArray();
  var random=play is null||card is LegacyCard legacy&&legacy.DesignCard.Row.Text("special")=="random_attack";
  var all=play is not null&&card.TargetType==TargetType.AllEnemies||ClassReactions.Is(card,"birthright","ranger");
  IEnumerable<Creature> targets=random&&opponents.Length>0?new[]{opponents[Owner.Player!.RunState.Rng.CombatTargets.NextInt(opponents.Length)]}:all?opponents:play?.Target is {} target?new[]{target}:[];
  var survivingTargets=targets.Where(e=>e.IsAlive).ToArray();
  foreach(var enemy in survivingTargets.Where(e=>e.IsAlive))await CardEffects.Apply(context,"vulnerable",enemy,1,Owner,card);
  await TriggerCrest();
 }
 private async Task Generations(Player player){
  var classId=PlayerBloodlines.Heir(player).classId;
  for(var i=0;i<Amount&&RandomClassCard(player,classId) is {} card;i++){
   card.SetToFreeThisTurn();card.AddKeyword(CardKeyword.Exhaust);
   await CardPileCmd.AddGeneratedCardToCombat(card,PileType.Hand,player,CardPilePosition.Bottom);
  }
 }
 // A random non-Basic card from one class's own pool, created for this combat (Generations, Rewrite).
 internal static CardModel? RandomClassCard(Player player,string classId){
  if(player.Creature.CombatState is not {} combat)return null;
  var options=Design.Rows("card_pools").Where(r=>r.Text("classId")==classId&&r.Text("scope")=="unique").Select(r=>r.Text("cardId")).Where(id=>Design.Get("cards",id).Text("rarity")!="BASIC").ToArray();
  return options.Length==0?null:combat.CreateCard(NativeCards.Get(options[player.RunState.Rng.CombatCardGeneration.NextInt(options.Length)]),player);
 }
 public decimal InheritedDamageAdditive(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? card)
 {
  // Like native additive attack bonuses (Strength), apply to every powered hit and to the in-hand
  // preview, which has no target. Charges remain available for the whole card and are consumed in AfterCardPlayed.
  if(dealer!=Owner||card?.Type!=CardType.Attack||!props.IsPoweredAttack())return 0;
  if(Key=="squire_edge")return Amount;
  if(Key=="household_guard")return guardBonus;
  if(Key!="class")return 0;
  return PlayerBloodlines.Heir(Owner.Player).classId switch{"knight"=>Charges,_=>0};
 }
 // Overload: 50% more damage on every powered hit of the Attack, plus 25% for each Arcane Reservoir played.
 internal const decimal ReservoirBonus=.25m;
 public decimal InheritedDamageMultiplicative(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? card)
  =>Key=="class"&&dealer==Owner&&card is not null&&props.IsPoweredAttack()&&OverloadReadyFor(card)?1.5m+ReservoirBonus*FindAmount("reservoir"):1m;
 private void GainArcaneCharges(int amount){if(Owner.GetPower<P_class>() is {} counter&&PlayerBloodlines.Heir(Owner.Player).classId=="mage")counter.Charges+=amount;}
 private int FindAmount(string key)=>Owner.Powers.OfType<LegacyPower>().Where(p=>p.Key==key).Sum(p=>p.Amount);
 public override async Task AfterCardDiscarded(PlayerChoiceContext context,CardModel card)
 {
  if(card.Owner.Creature!=Owner||Owner.Player?.PlayerCombatState?.Phase==PlayerTurnPhase.End || Owner.CombatState?.CurrentSide!=Owner.Side)return;
  if(Key=="class"&&card.Type==CardType.Attack&&PlayerBloodlines.Heir(Owner.Player).classId=="ranger"&&++RhythmAttacks%RhythmThreshold==0){
   if(holdRhythm)heldRhythms++;else await RhythmReward(context,card,null);}
  if(Key=="discard_block"&&!discardPaid){discardPaid=true;await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);}
  if(Key=="every_discard_block")await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
  if(Key=="discard_next_block")await CardEffects.Apply(context,"nextBlock",Owner,Amount,Owner,null);
  if(Key=="discard_energy"&&!discardPaid){discardPaid=true;await PlayerCmd.GainEnergy(Amount,Owner.Player!);}
 }
 public override async Task AfterCardExhausted(PlayerChoiceContext context,CardModel card,bool causedByEthereal){
  if(card.Owner.Creature!=Owner)return;
  if(Key=="exhaust_damage")await DamageAll(context,Amount);
  if(Key=="exhaust_charge")GainArcaneCharges(Amount);
  if(Key=="exhaust_vigor")await CardEffects.Apply(context,"vigor",Owner,Amount,Owner,null);
  if(Key=="ember_oath"&&!burningTop&&ExhaustsThisTurn<2&&Owner.CombatState?.CurrentSide==Owner.Side&&Owner.Player?.PlayerCombatState?.Phase==PlayerTurnPhase.Play){
   ExhaustsThisTurn++;await PlayerCmd.GainEnergy(Amount,Owner.Player!);
  }
  if(Key=="exhaust_burst"){
   ExhaustsThisTurn=Math.Max(0,ExhaustsThisTurn)%3+1;
   if(ExhaustsThisTurn==3){ExhaustsThisTurn=0;await DamageAll(context,Amount);}
  }
 }
 public override async Task AfterCardDrawn(PlayerChoiceContext context,CardModel card,bool fromHandDraw)
 {
  if(card.Owner.Creature!=Owner)return;
  if(Key=="evolve"&&card.Type==CardType.Status)await CardPileCmd.Draw(context,Amount,Owner.Player!);
  if(Key=="fire_breathing"&&card.Type is CardType.Status or CardType.Curse)await DamageAll(context,Amount);
  if(Key=="status_furnace"&&card.Type==CardType.Status&&card.Pile?.Type==PileType.Hand){
   await BranchCommands.Exhaust(context,card);
   await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
  }
 }
 public override Task BeforeFlush(PlayerChoiceContext context,Player player)
 {
  // Quiver of Ages Retains every Attack.
  if(Key=="quiver_of_ages"&&player==Owner.Player&&player.PlayerCombatState is {} state)
   foreach(var card in state.Hand.Cards.Where(c=>c.Type==CardType.Attack&&!c.ShouldRetainThisTurn))card.GiveSingleTurnRetain();
  return Task.CompletedTask;
 }
 public override async Task BeforeFlushLate(PlayerChoiceContext context,Player player)
 {
  if(Key!="well_laid"||player!=Owner.Player||player.Creature.CombatState is not {} combat||!Hook.ShouldFlush(combat,player))return;
  // Beta's native Well-Laid Plans now keeps the whole hand. Measured Breath
  // instead offers a fresh bounded choice each turn, without permanent keywords.
  var chosen=await CardSelectCmd.FromHand(context,player,new CardSelectorPrefs(SelectionScreenPrompt,0,Amount),c=>!c.ShouldRetainThisTurn,this);
  foreach(var card in chosen)card.GiveSingleTurnRetain();
 }
 public override decimal ModifyHandDraw(Player player,decimal count)=>Key=="quiver_of_ages"&&player==Owner.Player?Math.Max(0,count-Amount):count;
 public override Task BeforeHandDraw(Player player,PlayerChoiceContext context,ICombatState combatState)
 {
  // The Attacks still in hand were Retained. Discount them for this turn only.
  if(Key=="quiver_of_ages"&&player==Owner.Player&&player.PlayerCombatState is {} state)
   foreach(var card in state.Hand.Cards.Where(c=>c.Type==CardType.Attack&&!c.EnergyCost.CostsX))card.EnergyCost.AddThisTurn(-Amount,true);
  return Task.CompletedTask;
 }
 public override bool ShouldFlush(Player player)=>Key!="equilibrium"||player!=Owner.Player;
 public override async Task AfterSideTurnEnd(PlayerChoiceContext context,CombatSide side,IEnumerable<Creature> participants){if(Key=="quarry_mark"&&Applier?.Side==side){await PowerCmd.Remove(this);return;}if(!participants.Contains(Owner))return;if(Key=="class")HurtSinceLastTurn=false;if(Key=="squire_edge"){await PowerCmd.Remove(this);return;}if(Key=="equilibrium")await PowerCmd.Decrement(this);else if(Key is "double_tap" or "cheap_double" or "thesis_ready")await PowerCmd.Remove(this);}
 public override int ModifyCardPlayCount(CardModel card,Creature? target,int count)=>card.Owner.Creature!=Owner?count:card.Type==CardType.Attack?Key switch{"double_tap"=>count+1,"cheap_double" when !card.EnergyCost.CostsX&&card.EnergyCost.GetWithModifiers(CostModifiers.All)<=1=>count+1,"thesis_ready"=>count+Amount,_=>count}:EchoPending(card)?count+1:count;
 public override async Task AfterModifyingCardPlayCount(CardModel card){if(Key is "double_tap" or "cheap_double")await PowerCmd.Decrement(this);else if(Key=="thesis_ready")await PowerCmd.Remove(this);else if(EchoPending(card)){EchoTriggered=true;InvokeDisplayAmountChanged();}}
 // Echoing Tome: the first Skill each turn is played twice and costs more.
 private bool EchoPending(CardModel card)=>Key=="echoing_tome"&&!EchoTriggered&&card.Owner.Creature==Owner&&card.Type==CardType.Skill&&Owner.CombatState?.CurrentSide==Owner.Side&&(Owner.GetPower<P_class>()?.SkillsThisTurn??0)==0;
 public override bool TryModifyEnergyCostInCombat(CardModel card,decimal originalCost,out decimal modifiedCost)
 {
  modifiedCost=originalCost;
  if(Key=="establishment"){
   if(EchoTriggered||card.Owner?.Creature!=Owner||card.EnergyCost.CostsX||originalCost<2)return false;
   libraryCard=card;modifiedCost=Math.Max(0,originalCost-Amount);return true;
  }
  if(!EchoPending(card)||card.EnergyCost.CostsX)return false;
  modifiedCost=originalCost+Amount;return true;
 }
 public override async Task AfterPowerAmountChanged(PlayerChoiceContext context,PowerModel power,decimal amount,Creature? applier,CardModel? card)
 {
  if(Key=="sadistic"&&power.Owner!=Owner&&power.Owner.IsAlive&&power.Type==PowerType.Debuff&&applier==Owner&&amount>0&&!cyclingDamage){cyclingDamage=true;try{await CreatureCmd.Damage(context,power.Owner,Amount,ValueProp.Unpowered,Owner);}finally{cyclingDamage=false;}}
  if(Key=="old_grudges"&&power is WeakPower or VulnerablePower&&power.Owner!=Owner&&power.Owner.IsAlive&&applier==Owner&&amount>0&&!cyclingDamage){cyclingDamage=true;try{await DamageAll(context,Amount);}finally{cyclingDamage=false;}}
  if(Key=="debuff_charge"&&power.Owner!=Owner&&power.Type==PowerType.Debuff&&applier==Owner&&amount>0)GainArcaneCharges(Amount);
 }
 public override async Task AfterDamageReceived(PlayerChoiceContext context,Creature target,DamageResult result,ValueProp props,Creature? dealer,CardModel? card){
  // Like native Rupture: HP lost from one of the owner's cards (hpLoss costs, Blood Price and the like).
  if(target==Owner&&card?.Owner?.Creature==Owner&&result.UnblockedDamage>0){
   if(Key=="class"){CardHpLossesThisTurn++;CardHpLossesThisCombat++;}
   if(Key=="bloodfire")await DamageAll(context,Amount);
   if(Key=="blood_block")await CreatureCmd.GainBlock(Owner,Amount,ValueProp.Unpowered,null);
  }
  if(Key=="class"&&card!=null&&dealer==Owner&&target.Side!=Owner.Side&&target.IsAlive&&props.IsPoweredAttack()&&TipOn(card) is >0 and var tip&&!tipHits.Contains((card,target))){
   tipHits=[..tipHits,(card,target)];await CardEffects.Apply(context,"poison",target,tip,Owner,card);
  }
  // Discipline: HP lost to an enemy, Thorns included, removes it (only GritGuard points with Grit Teeth or Unbroken Vow).
  if(IsKnight&&target==Owner&&dealer!=null&&dealer.Side!=Owner.Side&&result.UnblockedDamage>0){
   HurtSinceTurn=true;HurtSinceLastTurn=true;
   var limit=FindAmount("unbroken_vow")>0?1:GritGuard;
   if(Charges>0)Charges=limit>0?Math.Max(0,Charges-limit):0;
  }
  // Quarry: once per card, a powered attack from a player other than the Ranger who marked it adds Poison.
  if(Key=="quarry_mark"&&target==Owner&&Owner.IsAlive&&card!=null&&card!=quarryCard&&props.IsPoweredAttack()&&dealer is {IsPlayer:true}&&Applier is {} ranger&&dealer!=ranger&&dealer.Side==ranger.Side){
   quarryCard=card;await CardEffects.Apply(context,"poison",Owner,Amount,ranger,card);
  }
  if(Key=="plated"&&target==Owner&&dealer!=Owner&&result.UnblockedDamage>0&&props.IsPoweredAttack())await PowerCmd.Decrement(this);
  // Vengeful Armor: each enemy attack hit stopped entirely by Block strikes back.
  if(Key=="block_retaliate"&&target==Owner&&dealer is {IsAlive:true}&&dealer.Side!=Owner.Side&&props.IsPoweredAttack()&&result.WasFullyBlocked&&result.BlockedDamage>0)
   await CreatureCmd.Damage(context,dealer,Amount,ValueProp.Unpowered,Owner);
 }
 private async Task DamageAll(PlayerChoiceContext context,int amount){var opponents=Owner.CombatState?.GetOpponentsOf(Owner).Where(e=>e.IsAlive).ToArray()??[];if(opponents.Length>0)await CreatureCmd.Damage(context,opponents,amount,ValueProp.Unpowered,Owner);}
}
