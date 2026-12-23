using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

public static partial class PowerAuditOracle
{
    // Cards that lost Retain and gained a new condition; reached from ClassTheme with the fixture already set up.
    private static async Task<object> RetainRework(Player player,Creature[] enemies,LegacyCard card,string key,bool up,string mode)
    {
        var enemy=enemies[0];var owner=player.Creature;var counter=owner.GetPower<P_class>()!;var d=card.DesignCard;
        var hand=PileType.Hand.GetPile(player);var n=d.SpecialAmount;
        int Cost(CardModel c)=>c.EnergyCost.GetWithModifiers(CostModifiers.All);
        async Task<int> Hit(CardModel attack){var hp=enemy.CurrentHp;await Play(attack,enemy);return hp-enemy.CurrentHp;}
        async Task<CardModel> New(CardModel model,PileType pile=PileType.Hand)=>await Add(player,model,false,pile);
        Task<CardModel> Strike()=>New(ModelDb.Card<StrikeIronclad>());
        Task<CardModel> Skill()=>New(ModelDb.Card<DefendIronclad>());
        async Task NextTurn(){await BalanceOracle.End(player,true);await Clean();}
        async Task Clean(){
            foreach(var p in owner.Powers.Where(p=>p.Type==MegaCrit.Sts2.Core.Entities.Powers.PowerType.Debuff).ToArray())await PowerCmd.Remove(p);
            foreach(var e in enemies){foreach(var p in e.Powers.Where(p=>p is not PoisonPower).ToArray())await PowerCmd.Remove(p);e.LoseBlockInternal(e.Block);}
        }
        Require(!card.Keywords.Contains(CardKeyword.Retain),key+" must not Retain.");
        object Done(object value)=>new{key,up,mode,value};
        switch(key){
            case "mage_memory_prism":{
                CardModel old=mode switch{"attack"=>await New(ModelDb.Card<StrikeIronclad>(),PileType.Discard),"recovery"=>await New(NativeCards.Get(key),PileType.Discard),"power"=>await New(ModelDb.Card<Inflame>(),PileType.Discard),_=>await New(ModelDb.Card<DefendIronclad>(),PileType.Discard)};
                if(mode=="dexterity")await Apply(player,"dexterity",2);
                await Play(card);
                var block=mode switch{"skill"=>n,"dexterity"=>n+2,_=>0};var vigor=mode=="attack"?n:0;
                Require(n==(up?6:4)&&owner.Block==block&&owner.GetPowerAmount<VigorPower>()==vigor&&(old.Pile?.Type==PileType.Hand)==(mode!="recovery"),
                    $"Memory Prism {mode}: Block {owner.Block} (expected {block}), Vigor {owner.GetPowerAmount<VigorPower>()} (expected {vigor}), returned to {old.Pile?.Type}.");
                return Done(block+vigor);
            }
            case "mage_eternal_bookmark":{
                var marked=await Strike();await Play(card);
                var power=owner.GetPower<P_retained_draw>()!;
                Require(power.Pocketed.Single()==marked&&marked.Pile?.Type==PileType.Hand,"Eternal Bookmark must mark the chosen card and leave it in hand.");
                if(mode=="stacked"){
                    var second=await Skill();await Play(await Add(player,NativeCards.Get(key),up));
                    Require(power.Pocketed.SequenceEqual([marked,second]),"A second Bookmark must mark a second card.");
                    await NextTurn();Require(marked.Pile?.Type==PileType.Hand&&second.Pile?.Type==PileType.Hand&&hand.Cards.Count==7,$"Both bookmarked cards must return: hand {hand.Cards.Count}.");
                    return Done(hand.Cards.Count);
                }
                if(mode=="draw-pile")await CardPileCmd.Add(marked,PileType.Draw,CardPilePosition.Bottom,skipVisuals:true);
                if(mode=="exhaust")await CardPileCmd.Add(marked,PileType.Exhaust,skipVisuals:true);
                if(mode=="hand-cap"){
                    await CardPileCmd.Add(marked,PileType.Discard,skipVisuals:true);
                    while(hand.Cards.Count<CardPile.MaxCardsInHand)await Skill();
                    await power.AfterPlayerTurnStart(Context,player);
                    Require(marked.Pile?.Type==PileType.Discard&&hand.Cards.Count==CardPile.MaxCardsInHand,"Bookmark must respect the hand limit.");
                    return Done(hand.Cards.Count);
                }
                for(var turn=0;turn<2;turn++){
                    await NextTurn();var back=mode!="exhaust";
                    Require((marked.Pile?.Type==PileType.Hand)==back&&hand.Cards.Count==(back?6:5),$"Bookmark {mode} turn {turn}: card in {marked.Pile?.Type}, hand {hand.Cards.Count}.");
                    if(back)await Play(marked,enemy);
                }
                return Done(true);
            }
            case "hearth_memory":{
                await Play(card);var left=mode=="empty"?0:3;for(var i=0;i<left;i++)await Skill();
                await owner.GetPower<P_hearth_memory>()!.BeforeSideTurnEnd(Context,owner.Side,[owner]);
                Require(owner.Block==left*(up?3:2),$"Hearth Memory granted {owner.Block} Block for {left} cards.");
                return Done(owner.Block);
            }
            case "knight_sword_dance":{
                var points=mode switch{"one"=>1,"two"=>2,_=>0};if(points>0)await counter.GainDiscipline(points);
                var damage=await Hit(card);var expected=(points>=2?4:3)*((up?3:2)+points);
                Require(damage==expected,$"Sword Dance {mode} dealt {damage} (expected {expected}).");return Done(damage);
            }
            case "knight_patient_riposte":{
                if(mode is "hurt" or "next-turn")await CreatureCmd.Damage(Context,owner,1,ValueProp.Unblockable|ValueProp.Unpowered,enemy);
                if(mode=="self")await CreatureCmd.Damage(Context,owner,1,ValueProp.Unblockable|ValueProp.Unpowered,owner);
                if(mode=="next-turn"){
                    // The enemy turn that follows is fully blocked, so the older wound no longer counts.
                    await CardPileCmd.Add(card,PileType.Draw,skipVisuals:true);await NextTurn();counter.Charges=0;
                    if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);
                }
                var damage=await Hit(card);var expected=(up?12:10)+(mode=="hurt"?0:up?8:6);
                Require(damage==expected,$"Patient Riposte {mode} dealt {damage} (expected {expected}).");return Done(damage);
            }
            case "knight_unbroken_wall":{
                await Play(card);Require(owner.Block==(up?26:20)&&counter.Charges==(up?2:1)&&card.Pile?.Type==PileType.Exhaust,$"Unbroken Wall: Block {owner.Block}, Discipline {counter.Charges}, {card.Pile?.Type}.");
                return Done(counter.Charges);
            }
            case "fireball":{
                var start=mode switch{"two"=>2,"overload" or "free"=>3,_=>0};counter.Charges=start;if(mode=="free")card.SetToFreeThisTurn();
                var damage=await Hit(card);var basis=up?20:16;var expected=mode=="overload"?basis*3/2:basis;
                var after=mode switch{"overload"=>0,"empty"=>1,_=>start};
                Require(damage==expected&&counter.Charges==after,$"Fireball {mode} dealt {damage} (expected {expected}); charges {start}->{counter.Charges} (expected {after}).");
                return Done(damage);
            }
            case "mage_ember_dart":{
                counter.Charges=mode=="two"?2:1;var held=counter.Charges;if(mode=="strength"){counter.Charges=held=2;await Apply(player,"strength",2);}
                var damage=await Hit(card);var expected=(up?2:1)+(mode=="one"?0:up?4:3)+(mode=="strength"?2:0);
                Require(damage==expected&&hand.Cards.Count==0&&counter.Charges==held,$"Ember Dart {mode} dealt {damage} (expected {expected}), hand {hand.Cards.Count}, charges {counter.Charges}.");return Done(damage);
            }
            case "mage_rewrite":{
                CardModel? source=mode=="empty"?null:owner.CombatState!.CreateCard(mode=="status"?ModelDb.Card<Wound>():ModelDb.Card<StrikeIronclad>(),player);
                // Native Transform animates the hand card, so this fixture needs its real hand node.
                if(source is not null)await CardPileCmd.Add(source,PileType.Hand);
                await Play(card);
                if(source is null){Require(hand.Cards.Count==0,"Rewrite made a card from an empty hand.");return Done(0);}
                var made=hand.Cards.Single();
                var pool=Design.Rows("card_pools").Where(r=>r.Text("classId")=="mage"&&r.Text("scope")=="unique").Select(r=>r.Text("cardId"));
                Require(made!=source&&source.Pile is null&&made is LegacyCard spell&&pool.Contains(spell.Key)&&(made.IsUpgraded||!up||!made.IsUpgradable)&&(up||!made.IsUpgraded)&&Cost(made)==0,$"Rewrite {mode} made {made.Id} at cost {Cost(made)}.");
                Require(!player.Deck.Cards.Contains(made),"Rewrite changed the deck.");
                return Done(made.Id.Entry);
            }
            case "knight_reforge":{
                CardModel? fuel=mode=="empty"?null:await Strike();CardModel? forged=mode=="pair"?await Skill():null;
                await Play(card);
                Require(owner.Block==(up?7:4)&&(fuel is null||fuel.Pile?.Type==PileType.Exhaust)&&(forged is null||forged.IsUpgraded&&forged.Pile?.Type==PileType.Hand)&&hand.Cards.Count==(forged is null?0:1),
                    $"Reforge {mode}: Block {owner.Block}, fuel {fuel?.Pile?.Type}, upgraded {forged?.IsUpgraded}, hand {hand.Cards.Count}.");return Done(owner.Block);
            }
            case "knight_clean_armor":{
                await Play(card);
                Require(owner.Block==3*(up?5:4)&&owner.GetPowerAmount<VigorPower>()==3&&hand.Cards.Count==0,$"Ranger Clean Armor: Block {owner.Block}, Vigor {owner.GetPowerAmount<VigorPower>()}, hand {hand.Cards.Count}.");return Done(owner.Block);
            }
            case "knight_battle_meditation":{
                var pile=PileType.Draw.GetPile(player).Cards.Count;await Play(card);
                var scried=PileType.Discard.GetPile(player).Cards.Count-1;
                Require(owner.GetPowerAmount<VigorPower>()==(up?6:4)&&n==(up?5:3)&&hand.Cards.Count==0&&scried<=n&&PileType.Draw.GetPile(player).Cards.Count==pile-scried,
                    $"Battle Meditation: Vigor {owner.GetPowerAmount<VigorPower>()}, discarded {scried}, hand {hand.Cards.Count}.");return Done(scried);
            }
            case "ranger_reposition":{
                var fuel=await Strike();await Play(card);
                Require(owner.Block==(up?8:5)&&fuel.Pile?.Type==PileType.Discard&&hand.Cards.Count==0&&owner.GetPowerAmount<EnergyNextTurnPower>()==1,
                    $"Reposition: Block {owner.Block}, fuel {fuel.Pile?.Type}, next-turn Energy {owner.GetPowerAmount<EnergyNextTurnPower>()}.");return Done(owner.Block);
            }
            case "ranger_hidden_knife":{
                int Lost(int[] before)=>enemies.Select((e,i)=>before[i]-e.CurrentHp).Sum();
                int[] Hp()=>enemies.Select(e=>e.CurrentHp).ToArray();
                if(mode=="play"){var hit=await Hit(card);Require(hit==(up?4:2)&&card.Pile?.Type==PileType.Discard&&hand.Cards.Count==0,$"Hidden Knife dealt {hit}, went to {card.Pile?.Type}.");return Done(hit);}
                if(mode=="end-turn"){
                    var start=Hp();await BalanceOracle.End(player,true);
                    Require(Lost(start)==0,$"Hidden Knife dealt {Lost(start)} from the end-of-turn discard.");return Done(0);
                }
                if(mode=="strength")await Apply(player,"strength",2);
                var hp=Hp();var times=mode=="repeat"?3:1;
                for(var i=0;i<times;i++){
                    if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);
                    await CardCmd.Discard(Context,card);
                }
                Require(Lost(hp)==times*(up?6:4)&&card.Pile?.Type==PileType.Discard,$"Hidden Knife {mode} dealt {Lost(hp)} over {times} discards.");return Done(Lost(hp));
            }
            case "mage_warding_verse":{
                var skills=mode switch{"one"=>1,"two"=>2,_=>0};for(var i=0;i<skills;i++)await Play(await Skill());
                if(mode=="replay"){await Play(await Skill());await Apply(player,"burst",1);}
                var block=owner.Block;await Play(card);var gained=owner.Block-block;var basis=up?5:3;
                // One earlier Skill plus this card's own replay must not count as two other Skills.
                var expected=mode=="replay"?2*basis:basis+(skills==2?3:0);
                Require(gained==expected,$"Warding Verse {mode} gained {gained} Block (expected {expected}).");return Done(gained);
            }
            case "mage_geode_ward":{
                if(mode=="overloaded"){counter.Charges=3;await Hit(await Strike());}
                var cost=Cost(card);await Play(card);
                Require(cost==(mode=="overloaded"?1:2)&&owner.Block==(up?15:12),$"Geode Ward {mode} cost {cost} for {owner.Block} Block.");return Done(cost);
            }
            case "mage_sun_in_a_bottle":{
                var overloads=mode=="two"?2:0;for(var i=0;i<overloads;i++){counter.Charges=3;await Hit(await Strike());}
                if(mode=="next-turn"){overloads=1;counter.Charges=3;await Hit(await Strike());await NextTurn();if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);}
                counter.Charges=mode=="self"?3:0;var before=enemies.Select(e=>e.CurrentHp).ToArray();await Play(card);
                var dealt=enemies.Select((e,i)=>before[i]-e.CurrentHp).ToArray();var expected=(up?15:13)+overloads*(up?7:6);if(mode=="self")expected=expected*3/2;
                Require(dealt.All(x=>x==expected)&&counter.OverloadsThisCombat==overloads+(mode=="self"?1:0),$"Sun in a Bottle {mode} dealt [{string.Join(",",dealt)}] (expected {expected}); Overloads {counter.OverloadsThisCombat}.");
                return Done(expected);
            }
            case "mage_hourglass":{
                var spear=await New(NativeCards.Get("mage_celestial_spear"));var held=hand.Cards.Count;await Play(card);
                Require(Cost(spear)==1&&hand.Cards.Count==held-1+(up?1:0)&&card.Pile?.Type==PileType.Exhaust,$"Hourglass: cost {Cost(spear)}, hand {held}->{hand.Cards.Count}, {card.Pile?.Type}.");
                return Done(hand.Cards.Count);
            }
            case "mage_tower_library":{
                await Play(card);var power=owner.GetPower<P_establishment>()!;
                var cheap=await Strike();var first=await New(ModelDb.Card<Bash>());var second=await New(ModelDb.Card<Bash>());
                Require(Cost(cheap)==1&&Cost(first)==1&&Cost(second)==1,"Tower Library must preview its discount on cards that cost 2 or more only.");
                await Play(cheap,enemy);Require(Cost(first)==1&&power.DisplayAmount==1,"A 1-cost card must not use Tower Library.");
                await Play(first,enemy);Require(Cost(second)==2&&power.DisplayAmount==0,"Tower Library must discount one card a turn.");
                await NextTurn();var third=await New(ModelDb.Card<Bash>());
                Require(Cost(third)==1&&power.DisplayAmount==1,"Tower Library must reset next turn.");
                if(mode=="free"){third.SetToFreeThisTurn();await Play(third,enemy);Require(power.DisplayAmount==1,"A free card must not use Tower Library.");}
                return Done(true);
            }
            case "snipe":{
                var lead=mode=="plain"?0:2;for(var i=0;i<lead;i++)await Hit(await Strike());
                if(mode=="free")card.SetToFreeThisTurn();
                var damage=await Hit(card);var expected=(up?20:16)+(mode=="rhythm"?10:0);
                Require(d.Cost==2&&damage==expected&&card.Pile?.Type==PileType.Discard,$"Snipe {mode} dealt {damage} (expected {expected}), {card.Pile?.Type}.");return Done(damage);
            }
            case "ranger_ambush":{
                if(mode=="second")await Play(await Skill());if(mode=="replay")await Apply(player,"double_tap",1);
                var preview=card.FirstCardNow;var damage=await Hit(card);var expected=((up?8:6)+(mode=="second"?0:up?8:6))*(mode=="replay"?2:1);
                Require(preview==(mode!="second")&&damage==expected&&!card.FirstCardNow,$"Ambush {mode} dealt {damage} (expected {expected}).");
                if(mode=="first"){await NextTurn();Require(card.FirstCardNow,"Ambush must be ready again next turn.");}
                return Done(damage);
            }
            case "ranger_venom_reserve":{
                var dose=up?6:4;int Poisoned()=>enemies.Sum(e=>e.GetPowerAmount<PoisonPower>());
                async Task Toss(){if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);await CardCmd.Discard(Context,card);}
                if(mode=="play"){await Play(card,enemy);Require(enemy.GetPowerAmount<PoisonPower>()==dose&&Poisoned()==dose&&card.Pile?.Type==PileType.Discard,$"Venom Reserve left {Poisoned()} Poison.");return Done(dose);}
                // The end-of-turn discard must not pay.
                if(mode=="end-turn"){await BalanceOracle.End(player,true);Require(Poisoned()==0,$"Venom Reserve left {Poisoned()} Poison from the end-of-turn discard.");return Done(0);}
                await Toss();if(mode=="repeat")await Toss();
                Require(Poisoned()==dose&&card.Pile?.Type==PileType.Discard,$"Venom Reserve {mode} left {Poisoned()} Poison (expected {dose}).");
                if(mode=="next-turn"){await NextTurn();var before=Poisoned();await Toss();Require(Poisoned()==before+dose,$"Venom Reserve must pay again next turn: {before} to {Poisoned()}.");}
                return Done(Poisoned());
            }
            case "mage_book_of_embers":{
                await Play(card);var weak=up?2:1;
                if(mode=="toxic")await Play(await Add(player,NativeCards.Get("mage_toxic_theory"),false));
                for(var i=0;i<(mode=="plain"?1:3);i++)await Play(await Skill());
                await Play(await Strike(),enemy);var overloaded=mode!="plain";
                Require(enemies.All(e=>e.GetPowerAmount<WeakPower>()==(overloaded?weak:0)),$"Book of Embers {mode} applied {string.Join(",",enemies.Select(e=>e.GetPowerAmount<WeakPower>()))} Weak.");
                // Toxic Theory gains 1 charge for each enemy Weakened, after the Overload spent the old ones.
                var kept=mode=="toxic"?Math.Min(P_class.MageChargeCap,enemies.Length):0;
                Require(counter.Charges==kept,$"Book of Embers {mode} left {counter.Charges} charges (expected {kept}).");
                return Done(new{weak,enemies=enemies.Length,charges=counter.Charges});
            }
            case "knight_bulwark":{
                await Play(card);var gain=up?6:4;
                if(mode=="stacked"){await Play(await Add(player,NativeCards.Get(key),up));gain*=2;}
                Require(owner.Block==0,"Bulwark must wait for a card's HP cost.");
                // Only HP lost from the Knight's own cards pays: not an enemy hit, and not the end of the turn.
                if(mode=="enemy"){await CreatureCmd.Damage(Context,owner,3,ValueProp.Unblockable|ValueProp.Unpowered,enemy);await BalanceOracle.End(player,false);Require(owner.Block==0,$"Bulwark gained {owner.Block} Block without a card's HP cost.");return Done(0);}
                await Play(await Add(player,NativeCards.Get("knight_bloodied_blade"),false),enemy);Require(owner.Block==gain,$"Bulwark {mode} gained {owner.Block} Block (expected {gain}).");
                await Play(await Add(player,NativeCards.Get("knight_bloodied_blade"),false),enemy);Require(owner.Block==2*gain,$"Bulwark {mode} gained {owner.Block} Block after two HP costs (expected {2*gain}).");
                return Done(owner.Block);
            }
            case "ranger_black_arrow":{
                var tossed=mode switch{"one"=>1,"four" or "next-turn"=>4,_=>0};
                for(var i=0;i<tossed;i++)await CardCmd.Discard(Context,await Skill());
                if(mode=="next-turn"){await NextTurn();if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);tossed=0;}
                var shown=CardEffects.DiscardedPoison(card);var damage=await Hit(card);var venom=enemy.GetPowerAmount<PoisonPower>();
                var expected=(up?4:3)+2*Math.Min(3,tossed);
                Require(damage==(up?15:13)&&venom==expected&&shown==2*Math.Min(3,tossed),$"Black Arrow {mode}: {damage} damage, {venom} Poison (expected {expected}), shown bonus {shown}.");return Done(venom);
            }
            case "ranger_long_vigil":{
                var triggers=mode=="none"?0:1;if(triggers>0)for(var i=0;i<3;i++)await Hit(await Strike());
                if(mode=="next-turn")await NextTurn();else await Clean();
                if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);
                var damage=await Hit(card);var expected=(up?15:12)+triggers*(up?7:6);
                Require(counter.RhythmTriggersThisCombat==triggers&&damage==expected,$"Long Vigil {mode} dealt {damage} (expected {expected}) after {counter.RhythmTriggersThisCombat} Rhythms.");return Done(damage);
            }
            case "ranger_serpent_oil":{
                await Play(card,enemy);Require(enemy.GetPowerAmount<PoisonPower>()==(up?16:10)&&card.Pile?.Type==PileType.Exhaust,$"Serpent Oil left {enemy.GetPowerAmount<PoisonPower>()} Poison.");return Done(true);
            }
            case "ranger_perch_discipline":{
                await Play(card);var attacks=mode=="three"?3:mode=="two"?2:0;for(var i=0;i<attacks;i++)await Hit(await Strike());
                await BalanceOracle.End(player,true);var energy=player.PlayerCombatState!.Energy;
                Require(energy==(attacks>2?3:4),$"Patient Perch gave {energy} Energy after {attacks} Attacks.");return Done(energy);
            }
            default:throw new InvalidDataException("No Retain rework case for "+key);
        }
    }
}
