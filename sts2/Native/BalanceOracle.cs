using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

// No ordinary gameplay entry point: called only by the isolated opt-in bridge.
public static class BalanceOracle
{
    private static SceneTree Tree=>(SceneTree)Engine.GetMainLoop();
    private static async Task Wait(Func<bool> done)
    {
        var until=Time.GetTicksMsec()+30000;
        while(!done()){if(Time.GetTicksMsec()>until)throw new TimeoutException("Balance fixture did not settle.");await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);}
    }
    internal static async Task Play(CardModel card,Creature? preferredTarget=null)
    {
        var enemy=preferredTarget??card.Owner.Creature.CombatState!.GetOpponentsOf(card.Owner.Creature).FirstOrDefault(e=>e.IsAlive);
        if(!card.TryManualPlay(card.TargetType==TargetType.AnyEnemy?enemy:null))throw new InvalidDataException("Paid balance play refused "+card.Id);
        await Wait(()=>!card.Owner.Creature.IsAlive||card.Pile?.Type is not (PileType.Hand or PileType.Play));
        await Wait(()=>!card.Owner.Creature.IsAlive||NCard.FindOnTable(card)==null);
    }
    private static async Task<LegacyCard> Add(Player player,string key,bool upgraded=false,PileType pile=PileType.Hand)
    {
        var card=(LegacyCard)player.Creature.CombatState!.CreateCard(NativeCards.Get(key),player);
        if(upgraded)CardCmd.Upgrade(card);await CardPileCmd.Add(card,pile,skipVisuals:true);return card;
    }
    internal static async Task End(Player player,bool protect)
    {
        NModalContainer.Instance?.Clear();
        CombatManager.Instance.Unpause();
        await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        if(protect)await CreatureCmd.GainBlock(player.Creature,999,ValueProp.Unpowered,null);
        var combat=player.Creature.CombatState!;
        var turn=player.PlayerCombatState!.TurnNumber;
        CombatManager.Instance.SetReadyToEndTurn(player,false);
        await Wait(()=>!player.Creature.IsAlive||!combat.GetOpponentsOf(player.Creature).Any(e=>e.IsAlive)||CombatManager.Instance.IsEnding||player.PlayerCombatState.Phase==PlayerTurnPhase.Play&&player.PlayerCombatState.TurnNumber>turn);
    }
    private static async Task CompleteProtectedTurn(Player player){
        var turn=player.PlayerCombatState!.TurnNumber;await End(player,true);
        await Wait(()=>player.PlayerCombatState.Phase==PlayerTurnPhase.Play&&player.PlayerCombatState.TurnNumber>turn);
    }
    public static async Task<object> Probe(RunState run,string key,bool upgraded,IDisposable selector,bool supported=false,int startCharges=0)
    {
        using(selector) {
            var player=run.Players.Single();var hand=PileType.Hand.GetPile(player);var context=new BlockingPlayerChoiceContext();
            foreach(var old in hand.Cards.ToArray())await CardPileCmd.Add(old,PileType.Draw,skipVisuals:true);
            for(var i=0;i<20;i++)await Add(player,Runtime.Heir.classId+"_guard",pile:PileType.Draw);
            var targets=player.Creature.CombatState!.GetOpponentsOf(player.Creature).Where(e=>e.IsAlive).ToArray();
            foreach(var target in targets){target.SetMaxHpInternal(10000);target.SetCurrentHpInternal(10000);}
            var card=await Add(player,key,upgraded);
            var beforeEnergy=player.PlayerCombatState!.Energy;var beforeBlock=player.Creature.Block;
            if (key is "mage_woven_incantation" or "mage_rune_storm") {
                await Play(card);
                await PlayerCmd.GainEnergy(8,player);
                var skill = key == "mage_woven_incantation" ? "mage_kindle" : "mage_warding_verse";
                beforeBlock=player.Creature.Block;
                var beforeHp=targets.Select(t=>t.CurrentHp).ToArray();
                var threshold=key=="mage_woven_incantation"?3:5;
                var blockBySkill=new List<int>();
                var damageBySkill=new List<int[]>();
                for(var i=0;i<threshold;i++) {
                    await Play(await Add(player,skill));
                    blockBySkill.Add(player.Creature.Block-beforeBlock);
                    damageBySkill.Add(targets.Select((t,j)=>beforeHp[j]-t.CurrentHp).ToArray());
                }
                return new { key,upgraded,blockBySkill,damageBySkill };
            }
            if(key is "mage_slow_incantation" or "ranger_second_quiver" or "mage_mana_fountain" or "mage_eternal_bookmark" or "knight_battlefield_recovery" or "knight_iron_avalanche"){
                var setupSpent=0;
                if(key=="knight_iron_avalanche"&&supported){await Play(await Add(player,"fortify"));setupSpent=beforeEnergy-player.PlayerCombatState.Energy;}
                player.Creature.SetCurrentHpInternal(player.Creature.MaxHp-20);
                beforeEnergy=player.PlayerCombatState.Energy;beforeBlock=player.Creature.Block;
                var beforeHp=player.Creature.CurrentHp;var beforeHand=hand.Cards.Count;
                var targetHp=targets.Select(t=>t.CurrentHp).ToArray();var targetBlock=targets.Select(t=>t.Block).ToArray();
                await Play(card);
                var energyDelta=player.PlayerCombatState.Energy-beforeEnergy;
                var blockDelta=player.Creature.Block-beforeBlock;var healing=player.Creature.CurrentHp-beforeHp;
                var drawn=hand.Cards.Count-beforeHand+1;var pile=card.Pile?.Type.ToString();
                var damage=targets.Select((t,i)=>targetHp[i]-t.CurrentHp+targetBlock[i]-t.Block).ToArray();
                var restored=(LegacyCard)run.LoadCard(card.ToSerializable(),player);
                var roundTrip=restored.EnergyCost.GetWithModifiers(CostModifiers.All)==card.DesignCard.Cost&&restored.DesignCard.Rules()==card.DesignCard.Rules();run.RemoveCard(restored);
                if(key=="mage_slow_incantation"){
                    var queuedEnergy=player.Creature.GetPowerAmount<EnergyNextTurnPower>();var queuedDraw=player.Creature.GetPowerAmount<DrawCardsNextTurnPower>();var queuedBlock=player.Creature.GetPowerAmount<BlockNextTurnPower>();
                    await CompleteProtectedTurn(player);var firstEnergy=player.PlayerCombatState.Energy;var firstHand=hand.Cards.Count;var firstBlock=player.Creature.Block;
                    await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);beforeEnergy=player.PlayerCombatState.Energy;await Play(card);var replaySpent=beforeEnergy-player.PlayerCombatState.Energy;
                    await CompleteProtectedTurn(player);
                    return new{key,upgraded,energyDelta,blockDelta,queuedEnergy,queuedDraw,queuedBlock,firstEnergy,firstHand,firstBlock,replaySpent,
                        secondEnergy=player.PlayerCombatState.Energy,secondHand=hand.Cards.Count,secondBlock=player.Creature.Block,roundTrip,pile};
                }
                if(key=="mage_eternal_bookmark"){
                    var fuel=new List<LegacyCard>();for(var i=0;i<4;i++)fuel.Add(await Add(player,"mage_guard"));
                    var automatic=await Add(player,"mage_crystal_guard");
                    var amount=player.Creature.Powers.OfType<LegacyPower>().Single(p=>p.Key=="retained_draw").Amount;
                    await CompleteProtectedTurn(player);
                    return new{key,upgraded,energyDelta,amount,retained=fuel.Count(c=>hand.Cards.Contains(c)),automaticRetained=hand.Cards.Contains(automatic),handAfterTurn=hand.Cards.Count,roundTrip,pile};
                }
                if(key=="mage_mana_fountain"){
                    var countdown = player.Creature.GetPowerAmount<P_mana_fountain>();
                    var energyByTurn = new List<int>();
                    for (var i = 0; i <= countdown; i++)
                    {
                        await CompleteProtectedTurn(player);
                        energyByTurn.Add(player.PlayerCombatState.Energy);
                    }
                    return new { key, upgraded, energyDelta, countdown, energyByTurn, drawn, healing, roundTrip, pile };
                }
                return new{key,upgraded,supported,energyDelta,blockDelta,healing,drawn,damage,setupSpent,roundTrip,pile};
            }
            if(key is "knight_royal_execution" or "mage_celestial_spear" or "ranger_arrow_cascade"){
                if(supported){
                    if(key=="knight_royal_execution")targets[0].SetCurrentHpInternal(5000);
                    // Mage setup uses paid Skills (only Energy-paid Skills grant Arcane Charge); top up so the 3-cost Spear stays playable.
                    else{
                        // Overload (2.0.22) needs 3 charges.
                        if(key=="mage_celestial_spear")await PlayerCmd.GainEnergy(3,player);
                        for(var i=0;i<(key=="mage_celestial_spear"?3:2);i++)await Play(await Add(player,key=="mage_celestial_spear"?"mage_guard":"ranger_quick_nock"));
                    }
                }
                var precedingAttacks=player.Creature.GetPower<P_class>()?.AttacksThisTurn??0;
                var charges=player.Creature.GetPower<P_class>()?.Charges??0;
                var hp=targets.Select(t=>t.CurrentHp).ToArray();var block=targets.Select(t=>t.Block).ToArray();
                beforeEnergy=player.PlayerCombatState.Energy;
                await Play(card);
                var restored=(LegacyCard)run.LoadCard(card.ToSerializable(),player);
                var roundTrip=restored.Key==key&&restored.IsUpgraded==upgraded&&restored.DesignCard.Rules()==card.DesignCard.Rules();run.RemoveCard(restored);
                return new{key,upgraded,supported,precedingAttacks,charges,damage=targets.Select((t,i)=>hp[i]-t.CurrentHp+block[i]-t.Block).ToArray(),
                    energySpent=beforeEnergy-player.PlayerCombatState.Energy,cost=card.DesignCard.Cost,pile=card.Pile?.Type.ToString(),roundTrip};
            }
            if(key is "ranger_pursuit_volley" or "banner_volley" or "knight_banner_charge" or "birthright"){
                // Near-duplicate fixes: Pursuit Volley pays off its own Vulnerable on the next copy, Banner Volley's
                // Knight line gains Vigor for the next Attack, Banner Charge spreads Vulnerable, Birthright deals 12 base plus its class bonus.
                var plays=new List<object>();
                for(var i=0;i<2;i++){
                    var next=i==0?card:await Add(player,key,upgraded);await PlayerCmd.GainEnergy(3,player);
                    var hp=targets.Select(t=>t.CurrentHp+t.Block).ToArray();var strength=player.Creature.GetPowerAmount<StrengthPower>();
                    // Birthright's second copy gets 2 Discipline or Arcane Charges so its class bonus shows (Ranger counts the first copy).
                    if(key=="birthright"&&i==1&&Runtime.Heir.classId!="ranger"&&player.Creature.GetPower<P_class>() is {} primed)primed.Charges=2;
                    var block=player.Creature.Block;var charges=player.Creature.GetPower<P_class>()?.Charges??0;var attacks=player.Creature.GetPower<P_class>()?.AttacksThisTurn??0;
                    await Play(next,targets[0]);
                    plays.Add(new{damage=targets.Select((t,j)=>hp[j]-t.CurrentHp-t.Block).ToArray(),strengthBefore=strength,strengthAfter=player.Creature.GetPowerAmount<StrengthPower>(),
                        blockGained=player.Creature.Block-block,chargesBefore=charges,attacksBefore=attacks,vulnerable=targets.Select(t=>t.GetPowerAmount<VulnerablePower>()).ToArray()});
                    // Pursuit Volley keeps its own Vulnerable so the second copy shows the payoff.
                    if(key!="ranger_pursuit_volley")foreach(var t in targets)await PowerCmd.Remove<VulnerablePower>(t);
                }
                return new{key,upgraded,cls=Runtime.Heir.classId,targets=targets.Length,plays};
            }
            if(key=="mage_tower_library"){
                // Retain and turn discounts last until the card is played; a returned copy is back at its printed cost.
                await PlayerCmd.GainEnergy(2,player);await Play(card);
                var prism=await Add(player,"mage_memory_prism");var printed=prism.EnergyCost.GetWithModifiers(CostModifiers.All);
                await CompleteProtectedTurn(player);
                var retainedCost=prism.EnergyCost.GetWithModifiers(CostModifiers.All);var retainedInHand=prism.Pile?.Type==PileType.Hand;
                beforeEnergy=player.PlayerCombatState.Energy;await Play(prism);var retainedSpent=beforeEnergy-player.PlayerCombatState.Energy;
                await CardPileCmd.Add(prism,PileType.Hand,skipVisuals:true);var afterRetainPlay=prism.EnergyCost.GetWithModifiers(CostModifiers.All);
                foreach(var other in hand.Cards.Where(c=>c!=prism).ToArray())await CardPileCmd.Add(other,PileType.Draw,skipVisuals:true);
                await PlayerCmd.GainEnergy(2,player);await Play(await Add(player,"mage_enchanted_ink"));
                var inkCost=prism.EnergyCost.GetWithModifiers(CostModifiers.All);
                beforeEnergy=player.PlayerCombatState.Energy;await Play(prism);var inkSpent=beforeEnergy-player.PlayerCombatState.Energy;
                await CardPileCmd.Add(prism,PileType.Hand,skipVisuals:true);var afterInkPlay=prism.EnergyCost.GetWithModifiers(CostModifiers.All);
                return new{key,upgraded,printed,retainedInHand,retainedCost,retainedSpent,afterRetainPlay,inkCost,inkSpent,afterInkPlay};
            }
            if(key=="lineage_strike"){
                // Replays the reported Ranger loop: Panache-style and Unseen Hunter powers, two Lineage Strikes, upgraded Motto.
                if(supported)foreach(var power in new[]{"ranger_hunting_tactics","ranger_unseen_hunter"}){await PlayerCmd.GainEnergy(1,player);await Play(await Add(player,power));}
                var powersPlayed=player.Creature.GetPower<P_class>()?.PowersPlayed??0;
                var hp=targets.Select(t=>t.CurrentHp+t.Block).ToArray();
                beforeEnergy=player.PlayerCombatState.Energy;var strikeCost=card.EnergyCost.GetWithModifiers(CostModifiers.All);
                await Play(card);var strikeSpent=beforeEnergy-player.PlayerCombatState.Energy;var damage=hp[0]-targets[0].CurrentHp-targets[0].Block;
                var motto=await Add(player,"family_motto",true);var mottoInnate=motto.Keywords.Contains(CardKeyword.Innate);
                await Add(player,"lineage_strike",upgraded);
                foreach(var old in PileType.Draw.GetPile(player).Cards.ToArray())await CardPileCmd.Add(old,PileType.Exhaust,skipVisuals:true);
                for(var i=0;i<12;i++)await Add(player,i%3==2?"family_motto":"lineage_strike",i%3==2||upgraded,PileType.Draw);
                var loopEnergy=player.PlayerCombatState.Energy;var plays=0;var mottoDraw=-1;
                while(plays<40&&hand.Cards.OfType<LegacyCard>().FirstOrDefault(c=>c.Key is "family_motto" or "lineage_strike"&&c.EnergyCost.GetWithModifiers(CostModifiers.All)<=player.PlayerCombatState.Energy) is {} next){
                    var before=hand.Cards.Count;await Play(next);plays++;
                    if(next.Key=="family_motto"&&mottoDraw<0)mottoDraw=hand.Cards.Count-before+1;
                }
                return new{key,upgraded,supported,powersPlayed,strikeCost,strikeSpent,damage,mottoInnate,mottoCost=motto.DesignCard.Cost,mottoDraw,loopEnergy,plays,energyLeft=player.PlayerCombatState.Energy};
            }
            if(key=="knight_second_wind"){
                await Add(player,"knight_guard");await Add(player,"knight_guard");
                await Play(card);
                var ordinary=player.Creature.Block-beforeBlock;var fuel=PileType.Exhaust.GetPile(player).Cards.Count;
                await PlayerCmd.GainEnergy(1,player);
                await PowerCmd.Apply<FeelNoPainPower>(context,player.Creature,2,player.Creature,null);
                await Add(player,"knight_guard");await Add(player,"knight_guard");card=await Add(player,key,upgraded);
                beforeBlock=player.Creature.Block;await Play(card);
                return new{key,upgraded,ordinaryBlock=ordinary,engineBlock=player.Creature.Block-beforeBlock,fuelExhausted=fuel,cost=card.DesignCard.Cost};
            }
            if(key=="mage_rune_familiar"){
                await Play(card);var first=hand.Cards.Count;
                var power=await Add(player,"surge");await Play(power);
                return new{key,upgraded,firstDraw=first,secondDraw=hand.Cards.Count-first,cost=card.DesignCard.Cost,energySpent=beforeEnergy-player.PlayerCombatState.Energy};
            }
            if(key=="ranger_long_vigil"){
                var values=new List<decimal>{card.DynamicVars.Damage.BaseValue};
                for(var i=0;i<2;i++){await End(player,true);values.Add(card.DynamicVars.Damage.BaseValue);}
                foreach(var debuff in player.Creature.Powers.Where(p=>p.Type==MegaCrit.Sts2.Core.Entities.Powers.PowerType.Debuff).ToArray())await PowerCmd.Remove(debuff);
                var hp=targets[0].CurrentHp;var block=targets[0].Block;beforeEnergy=player.PlayerCombatState.Energy;
                await Play(card);
                var restored=(LegacyCard)run.LoadCard(card.ToSerializable(),player);var roundTrip=restored.DynamicVars.Damage.BaseValue==card.DynamicVars.Damage.BaseValue;run.RemoveCard(restored);
                return new{key,upgraded,values,damage=hp-targets[0].CurrentHp+block-targets[0].Block,energySpent=beforeEnergy-player.PlayerCombatState.Energy,roundTrip};
            }
            if(key=="mage_toxic_cloud"){
                // 2.0.13 Withering Cloud: Vulnerable to ALL enemies, +1 per Arcane Charge (up to 2).
                if(player.Creature.GetPower<P_class>() is {} counter)counter.Charges=startCharges;
                beforeEnergy=player.PlayerCombatState.Energy;await Play(card);
                return new{key,upgraded,charges=startCharges,initial=targets.Select(e=>e.GetPowerAmount<VulnerablePower>()).ToArray(),cost=card.DesignCard.Cost,energySpent=beforeEnergy-player.PlayerCombatState.Energy,rules=card.DesignCard.Rules()};
            }
            if(key=="ranger_double_dose"){
                if(player.Creature.GetPower<P_class>() is {} counter)counter.Charges=startCharges;
                await Play(card);var initial=targets.Select(e=>e.GetPowerAmount<PoisonPower>()).ToArray();
                var hp=targets.Select(e=>e.CurrentHp).ToArray();await End(player,true);await End(player,true);
                return new{key,upgraded,charges=startCharges,initial,twoTurnDamage=targets.Select((e,i)=>hp[i]-e.CurrentHp).ToArray(),cost=card.DesignCard.Cost,rules=card.DesignCard.Rules()};
            }
            if(key=="mage_rekindle"){
                var fuel=await Add(player,"mage_guard",pile:PileType.Exhaust);await Play(card);
                return new{key,upgraded,returned=hand.Cards.Contains(fuel),cost=card.DesignCard.Cost,pile=card.Pile?.Type.ToString()};
            }
            throw new ArgumentException("Unknown balance probe card.");
        }
    }
    public static async Task<object> RecoveryLoop(RunState run,IDisposable selector,bool discard=false)
    {
        using(selector){
            var player=run.Players.Single();var hand=PileType.Hand.GetPile(player);
            foreach(var old in hand.Cards.ToArray())await CardPileCmd.Add(old,PileType.Draw,skipVisuals:true);
            if(discard)foreach(var enemy in player.Creature.CombatState!.GetOpponentsOf(player.Creature)){enemy.SetMaxHpInternal(10000);enemy.SetCurrentHpInternal(10000);}
            var b=await Add(player,discard?"ranger_hooked_arrow":"mage_returned_prophecy",pile:discard?PileType.Discard:PileType.Exhaust);
            var a=await Add(player,discard?"mage_memory_prism":"knight_arms_vault");a.EnergyCost.SetThisCombat(0);b.EnergyCost.SetThisCombat(0);
            var energy=player.PlayerCombatState!.Energy;await Play(a);var returnedB=hand.Cards.Contains(b);
            if(returnedB)await Play(b);
            return new{returnedRecovery=returnedB,returnedOriginal=hand.Cards.Contains(a),energySpent=energy-player.PlayerCombatState.Energy};
        }
    }
    public static async Task<object> RetentionSnapshots(RunState run)
    {
        var player=run.Players.Single();var checks=0;
        // The reset checks play attacks; keep the fight going.
        foreach(var enemy in player.Creature.CombatState!.GetOpponentsOf(player.Creature)){enemy.SetMaxHpInternal(10000);enemy.SetCurrentHpInternal(10000);}
        foreach(var row in Design.Rows("cards").Where(r=>LegacyCard.GrowthStat(r.Text("special")) is not null))
        foreach(var upgraded in new[]{false,true}){
            // A full hand would send the card to the discard pile, so the play below would not happen.
            foreach(var old in PileType.Hand.GetPile(player).Cards.ToArray())await CardPileCmd.Add(old,PileType.Draw,skipVisuals:true);
            var card=await Add(player,row.Text("id"),upgraded);
            if(card.Pile?.Type!=PileType.Hand)throw new InvalidDataException("Retention fixture card not in hand: "+card.Key);
            // Fireball grows from wasted Arcane Charges, the others from being Retained.
            for(var i=0;i<2;i++)if(row.Text("special")=="overflow_damage_reset")card.OnChargesWasted(1);else await card.AfterFlush(new BlockingPlayerChoiceContext(),player,[],[card]);
            if(card.RetainedGrowth==0)throw new InvalidDataException("Card did not grow: "+card.Key);
            var saved=(LegacyCard)run.LoadCard(card.ToSerializable(),player);
            decimal Value(LegacyCard c)=>LegacyCard.GrowthStat(row.Text("special"))=="damage"?c.DynamicVars.Damage.BaseValue:c.DynamicVars.Block.BaseValue;
            if(Value(saved)!=Value(card)||saved.RetainedGrowth!=card.RetainedGrowth)throw new InvalidDataException("Retained growth lost: "+card.Key);
            var growth=saved.RetainedGrowth;CardCmd.Downgrade(saved);CardCmd.Upgrade(saved);
            if(saved.RetainedGrowth!=growth)throw new InvalidDataException("Retained growth lost during upgrade: "+card.Key);
            if(row.Text("special").EndsWith("_reset")){
                // Playing spends the growth: the play uses it, then the card starts over.
                var grown=Value(card);var block=player.Creature.Block;card.EnergyCost.SetThisCombat(0);await Play(card);
                var designed=LegacyCard.GrowthStat(row.Text("special"))=="damage"?card.DesignCard.Damage:card.DesignCard.Block;
                if(card.RetainedGrowth!=0||Value(card)!=designed||grown<=designed)throw new InvalidDataException($"Retained growth kept after play: {card.Key} up={card.IsUpgraded}");
                if(LegacyCard.GrowthStat(row.Text("special"))=="block"&&player.Creature.Block-block<grown)throw new InvalidDataException("Play did not use retained growth: "+card.Key);
            }
            await saved.BeforeCombatStart();
            var baseline=LegacyCard.GrowthStat(row.Text("special"))=="damage"?saved.DesignCard.Damage:saved.DesignCard.Block;
            if(saved.RetainedGrowth!=0||Value(saved)!=baseline)throw new InvalidDataException("Retained growth leaked to a new combat: "+card.Key);
            run.RemoveCard(saved);checks++;
        }
        return new{checks,saveRoundTrip=true,newCombatReset=true,upgradePreservesGrowth=true};
    }
    public static async Task<object> Encounter(RunState run,string build,IDisposable selector,bool audit=false,bool item=false)
    {
        using(selector){
            var player=run.Players.Single();var oldScale=Engine.TimeScale;Engine.TimeScale=6;
            try{
                var additions=audit?BalanceAuditOracle.Builds[build]:build switch{
                    "exhaust"=>new[]{"knight_second_wind","knight_burnished_legacy","knight_cast_off","knight_forge_sparks"},
                    "powers"=>new[]{"mage_rune_familiar","reservoir","mage_spell_threads","surge"},
                    "retention"=>new[]{"ranger_long_vigil","ranger_ambush","ranger_perch_discipline","mage_crystal_seed"},
                    "poison"=>new[]{"ranger_double_dose","ranger_barbed_arrow","ranger_razor_fletching","ranger_double_dose"},
                    _=>throw new ArgumentException("Unknown balance deck.")};
                foreach(var key in additions)await CardPileCmd.Add(run.CreateCard(NativeCards.Get(key),player),PileType.Deck,skipVisuals:true);
                if(item)await RelicCmd.Obtain(HeirDropRelics.Get("family_seal").ToMutable(),player);
                await RunManager.Instance.EnterRoomDebug(MegaCrit.Sts2.Core.Rooms.RoomType.Monster,model:ModelDb.Encounter<MegaCrit.Sts2.Core.Models.Encounters.NibbitsNormal>().ToMutable(),showTransition:false);
                RunManager.Instance.ActionExecutor.Unpause();await Wait(()=>player.PlayerCombatState?.Phase==PlayerTurnPhase.Play);
                NModalContainer.Instance?.Clear();
                CombatManager.Instance.Unpause();
                var hp=player.Creature.CurrentHp;var seen=new Dictionary<string,int>();var played=new Dictionary<string,int>();var dead=new Dictionary<string,int>();
                var energySpent=0;var endedTurns=0;var exhaustedBudget=false;
                for(var turn=0;turn<20&&player.Creature.IsAlive&&!CombatManager.Instance.IsEnding;turn++){
                    var hand=PileType.Hand.GetPile(player);foreach(var c in hand.Cards)Count(seen,c);
                    var plays=0;
                    while(player.Creature.IsAlive&&!CombatManager.Instance.IsEnding){
                        var enemies=player.Creature.CombatState!.GetOpponentsOf(player.Creature).Where(e=>e.IsAlive).ToArray();if(enemies.Length==0)break;
                        var incoming=enemies.Sum(e=>e.Monster!.NextMove.Intents.OfType<AttackIntent>().Sum(i=>i.GetTotalDamage(new[]{player.Creature},e)));
                        var next=hand.Cards.Where(c=>c.CanPlay()).OrderByDescending(c=>Score(c,incoming-player.Creature.Block)).ThenBy(c=>c.Id.ToString(),StringComparer.Ordinal).FirstOrDefault();
                        if(next==null)break;
                        if(++plays>30){exhaustedBudget=true;break;}
                        var energy=player.PlayerCombatState!.Energy;await Play(next);energySpent+=energy-player.PlayerCombatState.Energy;Count(played,next);
                    }
                    foreach(var c in hand.Cards)Count(dead,c);
                    if(exhaustedBudget||!player.Creature.IsAlive||CombatManager.Instance.IsEnding)break;
                    if(!player.Creature.CombatState!.GetOpponentsOf(player.Creature).Any(e=>e.IsAlive))break;
                    await End(player,false);endedTurns++;
                }
                var victory=!player.Creature.CombatState!.GetOpponentsOf(player.Creature).Any(e=>e.IsAlive);
                if(victory){await Wait(()=>!CombatManager.Instance.IsInProgress);for(var frame=0;frame<30;frame++)await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);}
                return new{build,additions,item,traits=PlayerBloodlines.Heir(player).traits,seed=run.Rng.StringSeed,manor=Runtime.Profile.manor,initialHp=hp,finalHp=player.Creature.CurrentHp,damageTaken=hp-player.Creature.CurrentHp,victory,deadPlayer=!player.Creature.IsAlive,endedTurns,energySpent,seen,played,unplayedEndTurn=dead,exhaustedBudget};
            }finally{Engine.TimeScale=oldScale;}
        }
    }
    private static void Count(Dictionary<string,int> counts,CardModel card){var key=card is LegacyCard lc?lc.Key:card.Id.ToString();counts[key]=counts.GetValueOrDefault(key)+1;}
    public static IDisposable MaxChoices()=>NativeTestBridge.UseTestSelector(new MaximumSelector());
    private sealed class MaximumSelector:ICardSelector{
        public Task<IEnumerable<CardModel>> GetSelectedCards(IEnumerable<CardModel> options,int minSelect,int maxSelect)=>Task.FromResult(options.Take(maxSelect));
        public CardRewardSelection GetSelectedCardReward(IReadOnlyList<CardCreationResult> options,IReadOnlyList<CardRewardAlternative> alternatives)=>new(){card=options.FirstOrDefault()?.Card};
    }
    internal static double Score(CardModel card,int needBlock)
    {
        if(card.Type==CardType.Power)return 100;
        if(card is not LegacyCard lc)return card.Type==CardType.Attack?20:10;
        var d=lc.DesignCard;
        if(needBlock>0&&d.Block>0)return 80+Math.Min(needBlock,d.Block);
        if(d.Amount("energy")>0)return 70;
        if(d.Amount("draw")>0)return 60;
        if(d.Amount("poison")>0||d.Row.Text("special") is "double_poison" or "poison_twice")return 50;
        if(card.Type==CardType.Attack)return 30+(double)card.DynamicVars.Damage.BaseValue*d.Hits/Math.Max(1,d.Cost);
        return 10;
    }
}
