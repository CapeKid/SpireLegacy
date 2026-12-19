using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

public static partial class PowerAuditOracle
{
    // Class-theme pass after 2.0.0: paid native plays of each redesigned card; entered only via HEIR_TEST_MODE.
    public static async Task<object> ClassTheme(RunState run,string key,bool up,string mode,IDisposable selector)
    {
        using(selector) {
            var player=run.Players.Single();var enemies=await Setup(player);var enemy=enemies[0];
            var owner=player.Creature;var counter=owner.GetPower<P_class>()!;
            var hand=PileType.Hand.GetPile(player);var exhaust=PileType.Exhaust.GetPile(player);var discard=PileType.Discard.GetPile(player);
            var card=(LegacyCard)await Add(player,NativeCards.Get(key),up);var d=card.DesignCard;
            async Task<int> Hit(CardModel attack,Creature target){var hp=target.CurrentHp;await Play(attack,target);return hp-target.CurrentHp;}
            async Task<CardModel> Strike()=>await Add(player,ModelDb.Card<StrikeIronclad>());
            switch(key){
                case "bastion":{
                    // Discipline caps at 3, or 5 with Bastion; each point adds 1 to every hit and Attacks keep it.
                    await counter.GainDiscipline(9);var cap=counter.Charges;var before=await Hit(await Strike(),enemy);
                    await Play(card);Require(owner.GetPowerAmount<DexterityPower>()==2&&d.Cost==(up?0:1),"Bastion must grant 2 Dexterity.");
                    await counter.GainDiscipline(9);var raised=counter.Charges;var after=await Hit(await Strike(),enemy);
                    Require(cap==3&&before==9&&raised==5&&after==11&&counter.Charges==5,$"Bastion must raise the Discipline cap to 5 (cap {cap}->{raised}, damage {before}->{after}).");
                    return new{key,up,mode,cap,raised,before,after};
                }
                case "knight_executioner_axe":{
                    // 2.0.13: hits twice after any card cost HP this turn. Its own cost is paid after it hits.
                    var lead=0;
                    if(mode=="blood"){
                        lead=await Hit(await Add(player,NativeCards.Get(key)),enemy);
                        Require(lead==11&&counter.CardHpLossesThisTurn==1,$"Lead Executioner Axe dealt {lead} with {counter.CardHpLossesThisTurn} card HP losses.");
                    }
                    var hp=owner.CurrentHp;var damage=await Hit(card,enemy);var expected=(up?13:11)*(mode=="blood"?2:1);
                    Require(damage==expected&&hp-owner.CurrentHp==2,$"Executioner Axe dealt {damage} (expected {expected}) and cost {hp-owner.CurrentHp} HP (expected 2).");
                    return new{key,up,mode,lead,damage,hpLoss=2};
                }
                case "knight_battlefield_recovery":{
                    for(var i=0;i<3;i++)await Add(player,ModelDb.Card<DefendIronclad>());
                    owner.SetCurrentHpInternal(owner.MaxHp-30);var hp=owner.CurrentHp;var exhausted=exhaust.Cards.Count;
                    await Play(card);var n=mode=="none"?0:d.SpecialAmount;
                    Require(owner.CurrentHp-hp==3*n&&exhaust.Cards.Count-exhausted==n+1&&hand.Cards.Count==3&&card.Pile?.Type==PileType.Exhaust,
                        $"Battlefield Recovery must Exhaust {n}, draw {n} and heal {3*n}: healed {owner.CurrentHp-hp}, exhausted {exhaust.Cards.Count-exhausted}, hand {hand.Cards.Count}.");
                    return new{key,up,mode,recovered=n,healed=owner.CurrentHp-hp};
                }
                case "knight_vengeful_armor":{
                    await Play(card);Require(owner.Block==3,"Vengeful Armor must grant 3 Block.");
                    var hp=enemy.CurrentHp;await CreatureCmd.Damage(Context,owner,2,ValueProp.Move,enemy);var full=hp-enemy.CurrentHp;
                    hp=enemy.CurrentHp;await CreatureCmd.Damage(Context,owner,5,ValueProp.Move,enemy);var partial=hp-enemy.CurrentHp;
                    hp=enemy.CurrentHp;await CreatureCmd.Damage(Context,owner,3,ValueProp.Move,enemy);var open=hp-enemy.CurrentHp;
                    await CreatureCmd.GainBlock(owner,10,ValueProp.Unpowered,null);
                    hp=enemy.CurrentHp;await CreatureCmd.Damage(Context,owner,2,ValueProp.Unpowered,enemy);var unpowered=hp-enemy.CurrentHp;
                    Require(full==(up?5:4)&&partial==0&&open==0&&unpowered==0,$"Vengeful Armor must strike back only at fully Blocked attacks: full {full}, partial {partial}, open {open}, unpowered {unpowered}.");
                    return new{key,up,mode,full,partial,open,unpowered};
                }
                case "snipe":{
                    Require(card.Keywords.Contains(CardKeyword.Retain)&&d.Cost==(up?1:2),"Snipe must Retain; the upgrade lowers its cost.");
                    var lead=mode=="plain"?0:2;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                    if(mode=="free")card.SetToFreeThisTurn();
                    var damage=await Hit(card,enemy);var expected=mode=="rhythm"?26:16;var rhythm=counter.RhythmAttacks;
                    Require(damage==expected&&rhythm==(mode=="free"?2:lead+1)&&card.Pile?.Type==PileType.Exhaust,$"Snipe {mode} dealt {damage} (expected {expected}); Rhythm {rhythm}.");
                    return new{key,up,mode,damage,rhythm};
                }
                case "retreat":{
                    await Play(card);
                    Require(owner.Block==(up?8:6)&&hand.Cards.Count==0&&discard.Cards.Count==2,$"Retreat must Block, draw 1, then discard 1: block {owner.Block}, hand {hand.Cards.Count}, discard {discard.Cards.Count}.");
                    return new{key,up,mode,block=owner.Block};
                }
                case "fireball":{
                    Require(card.Keywords.Contains(CardKeyword.Retain),"Fireball must Retain.");
                    var damage=await Hit(card,enemy);Require(damage==(up?20:16),$"Fireball dealt {damage}.");
                    return new{key,up,mode,damage};
                }
                case "mage_inferno_wave":{
                    if(mode=="flow")counter.ArcaneDrawUsed=true;
                    var before=enemies.Select(e=>e.CurrentHp).ToArray();await Play(card);
                    var dealt=enemies.Select((e,i)=>before[i]-e.CurrentHp).ToArray();var expected=(up?14:10)+(mode=="flow"?4:0);
                    Require(dealt.All(x=>x==expected),$"Inferno Wave {mode} dealt [{string.Join(",",dealt)}], expected {expected} to each enemy.");
                    return new{key,up,mode,dealt};
                }
                case "mage_blood_to_mana":{
                    var hp=owner.CurrentHp;var charges=counter.Charges;await Play(card,null,up?2:1);
                    Require(hp-owner.CurrentHp==3&&counter.Charges==charges+1&&card.Pile?.Type==PileType.Exhaust,$"Blood to Mana must cost 3 HP and grant 1 Charge: HP {hp-owner.CurrentHp}, charges {counter.Charges-charges}.");
                    return new{key,up,mode,charges=counter.Charges};
                }
                case "surge":{
                    // 2.0.22: the first paid Attack each turn does not lose an Arcane Charge.
                    Require(!card.Keywords.Contains(CardKeyword.Ethereal)&&d.Cost==(up?0:1),"Spell Surge must not be Ethereal and costs 1 (0 upgraded).");
                    await Play(card);counter.Charges=2;
                    await Hit(await Strike(),enemy);var afterOne=counter.Charges;
                    await Hit(await Strike(),enemy);var afterTwo=counter.Charges;
                    await BalanceOracle.End(player,true);var carried=counter.Charges;
                    await Hit(await Strike(),enemy);var nextTurn=counter.Charges;
                    Require(afterOne==2&&afterTwo==1&&carried==1&&nextTurn==1,$"Spell Surge must spare the first paid Attack each turn: {afterOne}, {afterTwo}, carried {carried}, next turn {nextTurn}.");
                    return new{key,up,mode,afterOne,afterTwo,carried,nextTurn};
                }
                default:return await DisciplineTheme(player,enemies,card,key,up,mode);
            }
        }
    }
}
