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
                CardModel old=mode switch{"attack"=>await New(ModelDb.Card<StrikeIronclad>(),PileType.Discard),"recovery"=>await New(NativeCards.Get(key),PileType.Discard),"arrow"=>await New(NativeCards.Get("ranger_hooked_arrow"),PileType.Discard),"power"=>await New(ModelDb.Card<Inflame>(),PileType.Discard),_=>await New(ModelDb.Card<DefendIronclad>(),PileType.Discard)};
                if(mode=="dexterity")await Apply(player,"dexterity",2);
                await Play(card);
                var block=mode switch{"skill" or "recovery"=>n,"dexterity"=>n+2,_=>0};var vigor=mode is "attack" or "arrow"?n:0;
                Require(n==(up?6:4)&&owner.Block==block&&owner.GetPowerAmount<VigorPower>()==vigor&&old.Pile?.Type==PileType.Hand,
                    $"Memory Prism {mode}: Block {owner.Block} (expected {block}), Vigor {owner.GetPowerAmount<VigorPower>()} (expected {vigor}), returned to {old.Pile?.Type}.");
                if(mode=="recovery"){
                    // The returned Prism can bring the first one back, and each play still costs 1 Energy.
                    Require(Cost(old)==1,$"A returned Memory Prism costs {Cost(old)}.");await Play(old);
                    Require(card.Pile?.Type==PileType.Hand&&owner.Block==block+4,$"Second Memory Prism: Block {owner.Block}, first Prism in {card.Pile?.Type}.");
                }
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
            case "knight_bloodied_blade":{
                counter.CardHpLossesThisCombat=9;var damage=await Hit(card);var expected=(up?6:4)+9*n;
                Require(n==2&&damage==expected&&counter.CardHpLossesThisCombat==10,$"Bloodied Blade dealt {damage} (expected {expected}) after {counter.CardHpLossesThisCombat-1} HP losses.");return Done(damage);
            }
            case "mage_celestial_spear":{
                var skills=mode switch{"none"=>0,"overload"=>3,_=>5};for(var i=0;i<skills;i++)await Play(await Skill());
                if(mode=="next-turn"){await NextTurn();if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);}
                counter.Charges=mode=="overload"?3:0;var damage=await Hit(card);var expected=(up?28:20)+2*skills;if(mode=="overload")expected=expected*3/2;
                Require(damage==expected&&counter.SkillsThisCombat==skills&&card.Pile?.Type==PileType.Exhaust,$"Celestial Spear {mode} dealt {damage} (expected {expected}), Skills {counter.SkillsThisCombat}, {card.Pile?.Type}.");return Done(damage);
            }
            case "reservoir":{
                var copies=mode switch{"one"=>1,"two"=>2,_=>3};await Play(card);
                for(var i=1;i<copies;i++)await Play(await Add(player,NativeCards.Get(key),up));
                var power=owner.Powers.OfType<LegacyPower>().Single(p=>p.Key==key);var text=power.Description.GetFormattedText();
                counter.Charges=3;var damage=await Hit(await Strike());var expected=(int)(6*(1.5m+.25m*copies));
                Require(damage==expected&&text.Contains($"{50+25*copies}%"),$"{copies} Reservoirs: Overload dealt {damage} (expected {expected}); tooltip: {text}");return Done(damage);
            }
            case "ranger_poison_tip":{
                int Poison(int i=0)=>enemies[i].GetPowerAmount<PoisonPower>();
                if(mode=="empty"){await Skill();await Play(card);Require(card.Pile?.Type==PileType.Exhaust&&Poison()==0,"Poison Tip without an Attack must just Exhaust.");return Done(0);}
                await Skill();var arrow=mode switch{"volley"=>await New(NativeCards.Get("volley")),"area"=>await New(NativeCards.Get("ranger_scattershot")),"knife"=>await New(NativeCards.Get("ranger_hidden_knife")),_=>await Strike()};
                await Play(card);var copies=1;
                if(mode=="stack"){await Play(await Add(player,NativeCards.Get(key),up));copies=2;}
                var text=arrow.GetDescriptionForPile(PileType.Hand);Require(text.Contains($"Applies {n*copies} Poison to each enemy it hits."),"Tipped card text: "+text);
                Require(card.Pile?.Type==PileType.Exhaust&&Poison()==0,"Tipping must not poison by itself.");
                if(mode=="knife"){await CardCmd.Discard(Context,[arrow]);Require(enemies.Sum(e=>e.GetPowerAmount<PoisonPower>())==n,"A tipped Hidden Knife must poison when discarded.");return Done(n);}
                if(mode=="replay")await Apply(player,"double_tap",1);
                if(mode=="blocked")await CreatureCmd.GainBlock(enemy,50,ValueProp.Unpowered,null);
                await Play(arrow,enemy);var expected=n*copies*(mode=="replay"?2:1);
                Require(Poison()==expected&&(enemies.Length<2||Poison(1)==(mode=="area"?n:0)),$"Poison Tip {mode} applied {Poison()} (expected {expected}).");
                await Play(await Strike(),enemy);Require(Poison()==expected,"An untipped Attack applied Poison.");
                if(mode=="again"){await CardPileCmd.Add(arrow,PileType.Hand);await Play(arrow,enemy);Require(Poison()==2*n,"A tipped Attack must keep applying Poison.");}
                return Done(expected);
            }
            case "heirloom_blade":{
                var run=(MegaCrit.Sts2.Core.Runs.RunState)player.RunState;var blade=(LegacyCard)run.CreateCard(NativeCards.Get(key),player);if(up)CardCmd.Upgrade(blade);
                await CardPileCmd.Add(blade,PileType.Deck,skipVisuals:true);
                Require(run.IterateHookListeners(owner.CombatState).Contains(blade),"The deck's Heirloom Blade must hear about victories.");
                foreach(var room in new[]{MegaCrit.Sts2.Core.Rooms.RoomType.Monster,MegaCrit.Sts2.Core.Rooms.RoomType.Elite,MegaCrit.Sts2.Core.Rooms.RoomType.Boss})blade.InheritVictory(room);
                card.InheritVictory(MegaCrit.Sts2.Core.Rooms.RoomType.Elite); // A combat copy earns nothing itself.
                var basis=up?9:7;var grown=basis+(up?4:2);
                var saved=(LegacyCard)run.LoadCard(blade.ToSerializable(),player);
                Require(blade.DynamicVars.Damage.BaseValue==grown&&saved.DynamicVars.Damage.BaseValue==grown&&card.DynamicVars.Damage.BaseValue==basis,$"Heirloom Blade damage {blade.DynamicVars.Damage.BaseValue}, saved {saved.DynamicVars.Damage.BaseValue}, copy {card.DynamicVars.Damage.BaseValue} (expected {grown}, {grown}, {basis}).");
                if(!up){CardCmd.Upgrade(blade);Require(blade.DynamicVars.Damage.BaseValue==grown+2,"Upgrading must keep the earned damage.");CardCmd.Downgrade(blade);Require(blade.DynamicVars.Damage.BaseValue==grown,"Downgrading must keep the earned damage.");}
                await CardPileCmd.Add(saved,PileType.Deck,skipVisuals:true);
                var inherited=owner.CombatState!.CloneCard(saved);await CardPileCmd.Add(inherited,PileType.Hand);
                var damage=await Hit(inherited);Require(damage==grown,$"Heirloom Blade dealt {damage} (expected {grown}).");
                return Done(damage);
            }
            case "study":{
                var run=(MegaCrit.Sts2.Core.Runs.RunState)player.RunState;var deck=PileType.Deck.GetPile(player);
                Require(card.Keywords.Contains(CardKeyword.Exhaust)&&card.Rarity==CardRarity.Uncommon,"Study must be an uncommon that Exhausts.");
                int Upgraded()=>deck.Cards.Count(c=>c.IsUpgraded);
                if(mode=="generated"){var size=deck.Cards.Count;await Play(card);Require(deck.Cards.Count==size&&card.LessonCombats==0,"A generated Study must not touch the deck.");return Done(0);}
                var lesson=(LegacyCard)run.CreateCard(NativeCards.Get(key),player);if(up)CardCmd.Upgrade(lesson);
                await CardPileCmd.Add(lesson,PileType.Deck,skipVisuals:true);card.DeckVersion=lesson;
                if(mode is "finish" or "maxed")lesson.LessonCombats=2;
                if(mode=="maxed")foreach(var c in deck.Cards.Where(c=>c!=lesson&&c.IsUpgradable).ToArray())CardCmd.Upgrade(c);
                if(mode=="replay")await Apply(player,"burst",1);
                var count=deck.Cards.Count;var before=Upgraded()-(up?1:0);await Play(card);
                if(mode is "first" or "replay"){
                    var saved=(LegacyCard)run.LoadCard(lesson.ToSerializable(),player);
                    Require(lesson.LessonCombats==1&&saved.LessonCombats==1&&deck.Cards.Count==count&&Upgraded()-(up?1:0)==before,$"Study {mode}: {lesson.LessonCombats} combats counted, {saved.LessonCombats} saved.");
                    Require(lesson.GetDescriptionForPile(PileType.Deck).Contains("(1 of 3 combats)"),"Study must show its progress: "+lesson.GetDescriptionForPile(PileType.Deck));
                    return Done(1);
                }
                Require(!deck.Cards.Contains(lesson)&&deck.Cards.Count==count-1,"Study must leave the deck after its last lesson.");
                Require(Upgraded()==before+(mode=="maxed"?0:1),$"Study {mode} upgraded {Upgraded()-before} deck cards.");
                return Done(3);
            }
            case "hearth_memory":{
                await Play(card);var left=mode=="empty"?0:3;for(var i=0;i<left;i++)await Skill();
                await owner.GetPower<P_hearth_memory>()!.BeforeSideTurnEnd(Context,owner.Side,[owner]);
                Require(owner.Block==left*(up?2:1),$"Hearth Memory granted {owner.Block} Block for {left} cards.");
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
                // Skills played at 3 charges feed Fireball wherever it is; the growth is spent when it is played.
                var pile=mode switch{"draw"=>PileType.Draw,"discard"=>PileType.Discard,_=>PileType.Hand};if(pile!=PileType.Hand)await CardPileCmd.Add(card,pile);
                var start=mode=="empty"?0:3;var wasted=mode switch{"empty" or "overload"=>0,"double"=>2,_=>1};counter.Charges=start;
                if(mode=="double")counter.Charges+=2;else if(mode is "one" or "draw" or "discard")await Play(await Skill());
                if(mode=="free"){counter.Charges++;card.SetToFreeThisTurn();}
                Require(counter.Charges==start,$"Fireball {mode}: charges {counter.Charges} (expected {start}).");
                if(pile!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand);
                var damage=await Hit(card);var basis=(up?18:14)+wasted*(up?4:3);var overloads=start==3&&mode!="free";var expected=overloads?basis*3/2:basis;
                Require(damage==expected&&counter.Charges==(overloads?0:start),$"Fireball {mode} dealt {damage} (expected {expected}); charges {start}->{counter.Charges}.");
                Require(((LegacyCard)card).RetainedGrowth==0&&card.DynamicVars.Damage.BaseValue==(up?18:14),$"Fireball {mode} kept {((LegacyCard)card).RetainedGrowth} growth after being played.");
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
                var block=owner.Block;await Play(card);var gained=owner.Block-block;var basis=up?3:1;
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
                int basis=up?13:10,each=up?6:5;
                if(mode=="kill"){
                    // Its own discards kill the target: the shot must still finish cleanly.
                    if(enemies.Length<2){var extra=await CreatureCmd.Add(enemy.Monster!.CanonicalInstance.ToMutable(),owner.CombatState!,enemy.Side,null);extra.SetMaxHpInternal(10000);extra.SetCurrentHpInternal(10000);}
                    enemy.SetCurrentHpInternal(1);await New(NativeCards.Get("ranger_scattershot"));await Play(card,enemy);
                    Require(enemy.IsDead&&card.Pile?.Type==PileType.Discard,$"Snipe left {card.Pile?.Type} after its discard killed the target.");return Done(true);
                }
                var thrown=new List<CardModel>();
                if(mode is "four" or "replay")for(var i=0;i<4;i++)thrown.Add(await Skill());
                // Falcon Courier refunds 2 Energy; Loose Fletching draws a card that must stay and add nothing.
                if(mode=="payoffs"){thrown.Add(await New(NativeCards.Get("ranger_falcon_courier")));thrown.Add(await New(NativeCards.Get("ranger_loose_fletching")));}
                if(mode=="replay")await Apply(player,"double_tap",1);
                var left=PileType.Hand.GetPile(player);var hp=enemy.CurrentHp;await Play(card,enemy,mode=="payoffs"?2:0);var damage=hp-enemy.CurrentHp;
                var expected=basis+each*thrown.Count+(mode=="replay"?basis:0);
                Require(d.Cost==2&&damage==expected&&card.Pile?.Type==PileType.Discard&&thrown.All(c=>c.Pile?.Type is PileType.Discard or PileType.Exhaust),$"Snipe {mode} dealt {damage} (expected {expected}), {card.Pile?.Type}.");
                Require(mode=="payoffs"?left.Cards.Count>0:left.Cards.Count==0,$"Snipe {mode} left {left.Cards.Count} cards in hand.");return Done(damage);
            }
            case "ranger_ambush":{
                // The class power pays as the turn ends; calling its hook shows the Block before enemies act.
                async Task<int> Ending(){var held=owner.Block;await counter.BeforeSideTurnEnd(Context,owner.Side,[owner]);return owner.Block-held;}
                var open=card.LoneAttackOpen;var gain=n;
                if(mode=="earlier"){await Play(await Strike(),enemy);Require(!card.LoneAttackOpen,"Lie in Wait must see the earlier Attack.");gain=0;}
                if(mode=="dexterity"){await Apply(player,"dexterity",2);gain+=2;}
                if(mode=="replay"){await Apply(player,"double_tap",1);gain*=2;}
                if(mode=="turn")await Apply(player,"barricade",1);
                var damage=await Hit(card);
                if(mode=="later"){await Play(await Strike(),enemy);gain=0;}
                if(mode=="pair"){await Play(await Add(player,NativeCards.Get(key),up),enemy);gain=0;}
                if(mode=="skill"){await Play(await Skill());}
                Require(open&&n==(up?8:5)&&damage==(up?8:6)*(mode=="replay"?2:1),$"Lie in Wait {mode} dealt {damage}, amount {n}, open {open}.");
                if(mode=="turn"){
                    // A real end of turn: 999 protective Block, this card's Block, minus the shown attack.
                    var incoming=TacticalPilot.Incoming(player);await BalanceOracle.End(player,true);
                    Require(owner.Block==999+gain-incoming,$"Lie in Wait left {owner.Block} Block after a real turn (expected {999+gain-incoming}).");
                    Require(card.LoneAttackOpen&&await Ending()==0,"Lie in Wait must reset next turn.");return Done(gain);
                }
                var got=await Ending();Require(got==gain,$"Lie in Wait {mode} gained {got} Block (expected {gain}).");return Done(got);
            }
            case "ranger_watch_the_wind":{
                async Task Toss(){if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);await CardCmd.Discard(Context,card);}
                var each=n;var basis=up?8:6;Require(n==(up?4:3),$"Crosswind amount {n}.");
                if(mode=="dexterity"){await Apply(player,"dexterity",2);each+=2;basis+=2;}
                if(mode=="end-turn"){
                    await Apply(player,"barricade",1);var incoming=TacticalPilot.Incoming(player);await BalanceOracle.End(player,true);
                    Require(owner.Block==999-incoming,$"Crosswind left {owner.Block} Block after the end-of-turn discard (expected {999-incoming}).");return Done(0);
                }
                var total=0;
                if(mode is "play" or "dexterity"){await Play(card);total+=basis;Require(owner.Block==total,$"Crosswind {mode} gained {owner.Block} Block (expected {total}).");}
                if(mode!="play"){await Toss();total+=each;}if(mode=="repeat"){await Toss();total+=each;}
                Require(owner.Block==total&&card.Pile?.Type==PileType.Discard,$"Crosswind {mode} gained {owner.Block} Block (expected {total}).");return Done(total);
            }
            case "ranger_forest_oracle":{
                await Play(card);var each=up?4:3;
                if(mode=="stacked"){await Play(await Add(player,NativeCards.Get(key),up));each*=2;}
                if(mode=="dexterity")await Apply(player,"dexterity",2);
                Require(owner.Block==0,"Forest Refuge must wait for a discard.");
                if(mode=="end-turn"){
                    await Apply(player,"barricade",1);await Skill();var incoming=TacticalPilot.Incoming(player);await BalanceOracle.End(player,true);
                    Require(owner.Block==999-incoming,$"Forest Refuge left {owner.Block} Block after the end-of-turn discard (expected {999-incoming}).");return Done(0);
                }
                await CardCmd.Discard(Context,await Skill());await CardCmd.Discard(Context,new[]{await Skill(),await Strike()});
                Require(owner.Block==3*each,$"Forest Refuge {mode} gained {owner.Block} Block (expected {3*each}).");return Done(owner.Block);
            }
            case "volley":{
                // Wait for an attack intent, or Stun the enemy for the mode that needs none.
                var quiet=mode=="idle";if(quiet)await CreatureCmd.Stun(enemy);
                for(var turn=0;turn<6&&!quiet&&TacticalPilot.Threat(player,enemy)==0;turn++){await NextTurn();owner.LoseBlockInternal(owner.Block);}
                var threat=TacticalPilot.Threat(player,enemy);Require((threat>0)!=quiet,$"Arrow for Arrow {mode}: no suitable intent, threat {threat}.");
                if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);
                if(mode=="dexterity")await Apply(player,"dexterity",2);if(mode=="replay")await Apply(player,"double_tap",1);
                if(mode=="kill"){
                    if(enemies.Length<2){var extra=await CreatureCmd.Add(enemy.Monster!.CanonicalInstance.ToMutable(),owner.CombatState!,enemy.Side,null);extra.SetMaxHpInternal(10000);extra.SetCurrentHpInternal(10000);}
                    enemy.SetCurrentHpInternal(1);
                }
                card.AimedTarget=enemy;var glow=card.ShouldGlowGold;card.AimedTarget=null;
                var text=card.GetDescriptionForPile(PileType.Hand,enemy);var start=owner.Block;var damage=await Hit(card);
                var block=owner.Block-start;var expected=mode=="kill"?0:threat/2*(mode=="replay"?2:1);
                Require(block==expected&&(mode=="kill"?enemy.IsDead:damage==3*(up?4:3)*(mode=="replay"?2:1)),$"Arrow for Arrow {mode} dealt {damage} and gained {block} Block (expected {expected}) against {threat}.");
                Require(glow==(threat>1)&&text.Contains($"(Gains {threat/2} Block)"),$"Arrow for Arrow {mode} preview: glow {glow}, {text}");
                return Done(new{threat,block,damage});
            }
            case "ranger_venom_reserve":{
                var dose=up?6:4;int Poisoned()=>enemies.Sum(e=>e.GetPowerAmount<PoisonPower>());
                async Task Toss(){if(card.Pile?.Type!=PileType.Hand)await CardPileCmd.Add(card,PileType.Hand,skipVisuals:true);await CardCmd.Discard(Context,card);}
                if(mode=="play"){await Play(card,enemy);Require(enemy.GetPowerAmount<PoisonPower>()==dose&&Poisoned()==dose&&card.Pile?.Type==PileType.Discard,$"Venom Reserve left {Poisoned()} Poison.");return Done(dose);}
                // The end-of-turn discard must not pay.
                if(mode=="end-turn"){await BalanceOracle.End(player,true);Require(Poisoned()==0,$"Venom Reserve left {Poisoned()} Poison from the end-of-turn discard.");return Done(0);}
                await Toss();if(mode=="repeat"){await Toss();dose*=2;}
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
            case "ranger_spring_nock":{
                if(mode=="play"){var dealt=await Hit(card);Require(dealt==(up?8:6)&&owner.GetPower<P_cheap_double>()==null,$"Spring Nock dealt {dealt}.");return Done(dealt);}
                if(mode=="end-turn"){await BalanceOracle.End(player,true);Require(owner.GetPower<P_cheap_double>()==null,"The end-of-turn discard must not trigger Spring Nock.");return Done(0);}
                await CardCmd.Discard(Context,card);
                if(mode=="twice")await CardCmd.Discard(Context,await Add(player,NativeCards.Get(key),up));
                var ready=owner.GetPower<P_cheap_double>()!;Require(ready.Amount==(mode=="twice"?2:1),$"Spring Nock readied {ready.Amount} Attacks.");
                if(mode=="expire"){await NextTurn();Require(owner.GetPower<P_cheap_double>()==null,"Spring Nock must expire at end of turn.");return Done(0);}
                if(mode is "costly" or "discounted"){
                    // Snipe costs 2: skipped at full price, doubled once something makes it cost 1.
                    var snipe=await New(NativeCards.Get("snipe"));var basis=(int)snipe.DynamicVars.Damage.BaseValue;if(mode=="discounted")snipe.EnergyCost.AddThisTurn(-1);
                    Require(Cost(snipe)==(mode=="costly"?2:1),$"Snipe costs {Cost(snipe)}.");var shot=await Hit(snipe);
                    Require((shot>=2*basis)==(mode=="discounted")&&(owner.GetPower<P_cheap_double>()==null)==(mode=="discounted"),$"Spring Nock {mode}: Snipe dealt {shot} from {basis}.");
                    if(mode=="discounted")return Done(shot);
                }
                await Play(await Skill());Require(owner.GetPower<P_cheap_double>()!=null,"A Skill must not use Spring Nock.");
                // A doubled Attack counts twice for Hunter Rhythm, so clear its Vulnerable between Strikes. Discarded Spring Nocks count too: with two, or one and a paid Snipe, the first doubled play completes the Rhythm and marks the target for the second.
                var hits=new List<int>();for(var i=0;i<3;i++){await Clean();hits.Add(await Hit(await Strike()));}
                Require(hits.SequenceEqual(mode=="twice"?[15,12,6]:mode=="costly"?[15,6,6]:[12,6,6]),$"Spring Nock {mode} Strikes dealt {string.Join(", ",hits)}.");return Done(hits);
            }
            case "ranger_light_pack":{
                await Play(card);if(mode=="stacked")await Play(await Add(player,NativeCards.Get(key),up));var gain=(up?7:5)*(mode=="stacked"?2:1);
                for(var turn=0;turn<2;turn++){
                    var start=owner.Block;for(var i=0;i<2;i++)await CardCmd.Discard(Context,await Skill());
                    Require(owner.Block-start==gain,$"Light Pack gained {owner.Block-start} Block on turn {turn} (expected {gain}).");
                    if(turn==0){await BalanceOracle.End(player,true);await Clean();}
                }
                return Done(gain);
            }
            case "ranger_scattershot":{
                var health=enemies.Select(e=>e.CurrentHp).ToArray();int[] Lost()=>enemies.Select((e,i)=>health[i]-e.CurrentHp).ToArray();
                var filler=await Skill();
                if(mode=="play")await Play(card);
                else if(mode=="end-turn")await BalanceOracle.End(player,true);
                else{
                    if(mode=="strength")await Apply(player,"strength",3);
                    if(mode=="tipped")await Play(await Add(player,NativeCards.Get("ranger_poison_tip"),false));
                    await CardCmd.Discard(Context,card);
                    if(mode=="repeat"){await CardPileCmd.Add(card,PileType.Hand);await CardCmd.Discard(Context,card);}
                }
                var expected=mode switch{"play"=>up?6:4,"end-turn"=>0,"repeat"=>up?10:6,_=>up?5:3};var struck=Lost();
                Require(struck.All(loss=>loss==expected),$"Scattershot {mode} dealt {string.Join(", ",struck)} (expected {expected}).");
                if(mode=="play")Require(filler.Pile?.Type==PileType.Hand,"Scattershot must no longer discard.");
                if(mode=="tipped")Require(enemies.All(e=>e.GetPowerAmount<PoisonPower>()==4),"A tipped Scattershot must poison every enemy when discarded.");
                return Done(struck);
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
