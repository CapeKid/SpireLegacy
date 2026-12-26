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
    // Knight Discipline and Ranger Hunter Rhythm payoffs; reached from ClassTheme with the fixture already set up.
    private static async Task<object> DisciplineTheme(Player player,Creature[] enemies,LegacyCard card,string key,bool up,string mode)
    {
        var enemy=enemies[0];var owner=player.Creature;var counter=owner.GetPower<P_class>()!;var d=card.DesignCard;
        var hand=PileType.Hand.GetPile(player);var exhaust=PileType.Exhaust.GetPile(player);var discard=PileType.Discard.GetPile(player);
        async Task<int> Hit(CardModel attack,Creature target){var hp=target.CurrentHp;await Play(attack,target);return hp-target.CurrentHp;}
        async Task<CardModel> Strike()=>await Add(player,ModelDb.Card<StrikeIronclad>());
        async Task EnemyHit(int amount=1,ValueProp props=ValueProp.Unblockable|ValueProp.Unpowered)=>await CreatureCmd.Damage(Context,owner,amount,props,enemy);
        async Task NextTurn(){await BalanceOracle.End(player,true);await PlayerCmd.GainEnergy(30,player);}
        switch(key){
            case "fortify":{
                if(mode=="some")await counter.GainDiscipline(2);
                await Play(card);var expected=mode=="some"?2:1;
                Require(counter.Charges==expected&&owner.Block==(up?8:6),$"Fortify {mode}: Discipline {counter.Charges} (expected {expected}), Block {owner.Block}.");
                return new{key,up,mode,discipline=counter.Charges};
            }
            case "knight_shield_drill":{
                var fuel=await Add(player,ModelDb.Card<DefendIronclad>());var exhausted=exhaust.Cards.Count;
                await Play(card);
                Require(fuel.Pile?.Type==PileType.Exhaust&&exhaust.Cards.Count-exhausted==1&&counter.Charges==1&&owner.Block==(up?6:4),
                    $"Shield Drill must Exhaust 1 and gain 1 Discipline: exhausted {exhaust.Cards.Count-exhausted}, Discipline {counter.Charges}, Block {owner.Block}.");
                return new{key,up,mode,discipline=counter.Charges};
            }
            case "knight_tower_guard":{
                if(mode=="guarded")await CreatureCmd.GainBlock(owner,1,ValueProp.Unpowered,null);
                var block=owner.Block;await Play(card);var expected=mode=="guarded"?1:0;
                Require(counter.Charges==expected&&owner.Block-block==(up?8:5)&&card.Pile?.Type==PileType.Discard&&owner.GetPowerAmount<StrengthPower>()==0,
                    $"Tower Guard {mode}: Discipline {counter.Charges} (expected {expected}), Block +{owner.Block-block}, pile {card.Pile?.Type}.");
                return new{key,up,mode,discipline=counter.Charges};
            }
            case "knight_pommel_knock":{
                await counter.GainDiscipline(2);var damage=await Hit(card,enemy);var expected=5+2+2*(up?3:2);
                Require(damage==expected&&counter.Charges==2,$"Pommel Knock dealt {damage} (expected {expected}); Discipline {counter.Charges}.");
                return new{key,up,mode,damage};
            }
            case "knight_royal_execution" when mode=="auto":{
                // An auto-play pays no Energy, so it spends no Discipline.
                await counter.GainDiscipline(2);var energy=player.PlayerCombatState!.Energy;var hp=enemy.CurrentHp;
                await CardCmd.AutoPlay(Context,card,enemy);var damage=hp-enemy.CurrentHp;var expected=(up?26:20)+2;
                Require(player.PlayerCombatState.Energy==energy&&damage==expected&&counter.Charges==2,$"Auto-played Royal Execution dealt {damage} (expected {expected}), Energy {energy}->{player.PlayerCombatState.Energy}; Discipline {counter.Charges} (expected 2).");
                return new{key,up,mode,damage,discipline=counter.Charges};
            }
            case "knight_royal_execution" when mode=="replay":{
                // With Bastion's cap of 5, only the paid play spends its 3 discounted Discipline.
                await Apply(player,"counterguard_plus",1);await Apply(player,"double_tap",1);await counter.GainDiscipline(5);
                var primed=counter.Charges;var damage=await Hit(card,enemy);var expected=2*(up?26:20)+5+2;
                Require(primed==5&&damage==expected&&counter.Charges==2,$"Replayed Royal Execution dealt {damage} (expected {expected}); Discipline {primed}->{counter.Charges} (expected 5->2).");
                return new{key,up,mode,damage,discipline=counter.Charges};
            }
            case "mage_rune_familiar":{
                // Only later Powers draw. A second copy draws for the first, not for itself.
                var n=up?2:1;await Play(card);var own=hand.Cards.Count;
                await Play(await Add(player,NativeCards.Get(key),up));var second=hand.Cards.Count-own;
                await Play(await Add(player,NativeCards.Get("mage_astral_mantle")));var third=hand.Cards.Count-own-second;
                Require(own==0&&second==n&&third==2*n,$"Rune Familiar drew {own} from its own play (expected 0), {second} from a second copy (expected {n}) and {third} from another Power (expected {2*n}).");
                return new{key,up,mode,own,second,third};
            }
            case "mage_spell_threads":{
                // Only later cards deal damage. A second copy triggers the first, not itself.
                var n=up?2:1;var hp=enemy.CurrentHp;await Play(card);var own=hp-enemy.CurrentHp;
                hp=enemy.CurrentHp;await Play(await Add(player,NativeCards.Get(key),up));var second=hp-enemy.CurrentHp;
                hp=enemy.CurrentHp;await Play(await Add(player,ModelDb.Card<DefendIronclad>()));var third=hp-enemy.CurrentHp;
                Require(own==0&&second==n&&third==2*n,$"Spell Threads dealt {own} from its own play (expected 0), {second} from a second copy (expected {n}) and {third} from a Defend (expected {2*n}).");
                return new{key,up,mode,own,second,third};
            }
            case "knight_royal_execution":{
                // "low": the target is at half HP, so the card's own damage gains 50%.
                if(mode=="low")enemy.SetCurrentHpInternal(enemy.MaxHp/2);
                await counter.GainDiscipline(2);var cost=card.EnergyCost.GetWithModifiers(CostModifiers.All);
                var damage=await Hit(card,enemy);var expected=(up?26:20)*(mode=="low"?3:2)/2+2;
                Require(cost==1&&damage==expected&&counter.Charges==0,$"Royal Execution cost {cost} (expected 1), dealt {damage} (expected {expected}); Discipline {counter.Charges} (expected 0: it spends what it used).");
                return new{key,up,mode,cost,damage};
            }
            case "challenge" when counter.IsMage:{
                // Mage: spends every Arcane Charge for damage, without losing a charge or Overloading first.
                counter.Charges=3;var damage=await Hit(card,enemy);var expected=(up?13:11)+5*3;
                Require(damage==expected&&counter.Charges==0,$"Mage Challenge dealt {damage} (expected {expected}) and left {counter.Charges} charges.");
                return new{key,up,mode,damage};
            }
            case "challenge" when PlayerBloodlines.Heir(player).classId=="ranger":{
                // Ranger: 2 counted Attacks pay 7 each; Challenge itself does not count or trigger the Rhythm.
                for(var i=0;i<2;i++)await Hit(await Strike(),enemy);var vulnerable=enemy.GetPowerAmount<VulnerablePower>();
                var damage=await Hit(card,enemy);var expected=(up?13:11)+7*2;
                Require(damage==expected&&counter.RhythmAttacks==0&&enemy.GetPowerAmount<VulnerablePower>()==vulnerable+(up?3:2),$"Ranger Challenge dealt {damage} (expected {expected}); Rhythm {counter.RhythmAttacks}; Vulnerable {vulnerable}->{enemy.GetPowerAmount<VulnerablePower>()}.");
                return new{key,up,mode,damage};
            }
            case "challenge":{
                await counter.GainDiscipline(3);var damage=await Hit(card,enemy);var expected=(up?13:11)+3+5*3;
                Require(damage==expected&&counter.Charges==0,$"Challenge dealt {damage} (expected {expected}) and left {counter.Charges} Discipline.");
                return new{key,up,mode,damage};
            }
            case "knight_grit_teeth":{
                // Its own HP cost is self damage: Discipline stays. Enemy hits remove only 1 each until next turn.
                await counter.GainDiscipline(3);var hp=owner.CurrentHp;await Play(card);var selfLoss=hp-owner.CurrentHp;var afterSelf=counter.Charges;
                await EnemyHit();var afterOne=counter.Charges;await EnemyHit();var afterTwo=counter.Charges;
                await NextTurn();var nextTurn=counter.Charges;await EnemyHit();var expired=counter.Charges;
                Require(selfLoss==2&&afterSelf==3&&afterOne==2&&afterTwo==1&&nextTurn==1&&expired==0,
                    $"Grit Teeth: self {selfLoss}/{afterSelf}, hits {afterOne},{afterTwo}, next turn {nextTurn} (no gain after a hit), expired {expired}.");
                return new{key,up,mode,afterSelf,afterOne,afterTwo,nextTurn,expired};
            }
            case "knight_guardian_angel" when mode=="streak":{
                // Natural gain: protected turns add 1; Block and Buffer keep the streak; an enemy HP loss resets it and skips the next gain.
                var gains=new List<int>();await Play(card);
                await NextTurn();gains.Add(counter.Charges);
                await CreatureCmd.GainBlock(owner,5,ValueProp.Unpowered,null);await EnemyHit(3,ValueProp.Move);
                await NextTurn();gains.Add(counter.Charges);
                var hp=owner.CurrentHp;await EnemyHit();var buffered=hp-owner.CurrentHp;
                await NextTurn();gains.Add(counter.Charges);
                await EnemyHit();gains.Add(counter.Charges);
                await NextTurn();gains.Add(counter.Charges);
                await NextTurn();gains.Add(counter.Charges);
                Require(buffered==0&&gains.SequenceEqual(new[]{1,2,3,0,0,1}),$"Discipline streak [{string.Join(",",gains)}] (expected 1,2,3,0,0,1); Buffer let {buffered} HP through.");
                return new{key,up,mode,gains};
            }
            case "knight_guardian_angel" when mode=="thorns":{
                // Thorns counts as enemy damage.
                await PowerCmd.Apply<ThornsPower>(Context,enemy,3,enemy,null);await counter.GainDiscipline(2);
                var hp=owner.CurrentHp;await Hit(await Strike(),enemy);
                Require(hp>owner.CurrentHp&&counter.Charges==0,$"Thorns must remove Discipline: lost {hp-owner.CurrentHp} HP, Discipline {counter.Charges}.");
                return new{key,up,mode,thorns=hp-owner.CurrentHp};
            }
            case "volley":{
                var lead=mode=="rhythm"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                var damage=await Hit(card,enemy);var expected=(up?4:3)*(mode=="rhythm"?5:3);
                Require(damage==expected,$"Volley {mode} dealt {damage} (expected {expected}).");
                return new{key,up,mode,damage};
            }
            case "ranger_barbed_arrow":{
                var lead=mode=="rhythm"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                var damage=await Hit(card,enemy);var poison=enemy.GetPowerAmount<PoisonPower>();var basePoison=up?3:2;var expected=basePoison+(mode=="rhythm"?3:0);
                Require(damage==(up?7:5)&&poison==expected,$"Barbed Arrow {mode} dealt {damage}, Poison {poison} (expected {expected}).");
                return new{key,up,mode,damage,poison};
            }
            case "ranger_hooked_arrow":{
                var lead=mode=="rhythm"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                for(var i=0;i<(mode=="recovery"?1:3);i++)await Add(player,mode=="recovery"?NativeCards.Get("mage_memory_prism"):ModelDb.Card<DefendIronclad>(),false,PileType.Discard);
                // Hunter Rhythm also draws 1 card.
                await Play(card,enemy);var expected=mode=="rhythm"?3:1;
                Require(hand.Cards.Count==expected,$"Hooked Arrow {mode} returned {hand.Cards.Count} (expected {expected}).");
                return new{key,up,mode,returned=hand.Cards.Count};
            }
            case "ranger_patient_hunter":{
                await Play(card);var vigor=owner.GetPowerAmount<VigorPower>();var handAfter=hand.Cards.Count;
                await NextTurn();var rhythm=counter.RhythmAttacks;
                Require(vigor==(up?6:5)&&handAfter==0&&rhythm==1,$"Patient Hunter: Vigor {vigor}, hand {handAfter} (no draw), next-turn Rhythm {rhythm} (expected 1).");
                return new{key,up,mode,vigor,rhythm};
            }
            case "shieldwall":{
                if(mode=="some")await counter.GainDiscipline(2);
                await Play(card);var expected=(up?10:8)+(mode=="some"?2:0);
                Require(owner.Block==expected&&counter.Charges==(mode=="some"?2:0),$"Shield Wall {mode}: Block {owner.Block} (expected {expected}), Discipline {counter.Charges}.");
                return new{key,up,mode,block=owner.Block};
            }
            case "valor":{
                // Energy resets each turn: compare a turn below 3 Discipline with one at 3.
                await Play(card);var strength=owner.GetPowerAmount<StrengthPower>();
                await BalanceOracle.End(player,true);var low=player.PlayerCombatState!.Energy;var lowDiscipline=counter.Charges;
                await counter.GainDiscipline(2);await BalanceOracle.End(player,true);var full=player.PlayerCombatState!.Energy;
                Require(strength==0&&lowDiscipline<3&&counter.Charges==3&&full-low==1,$"Valor: Strength {strength}, energy {low} at {lowDiscipline} Discipline, {full} at {counter.Charges} (expected +1).");
                await PlayerCmd.GainEnergy(30,player);
                return new{key,up,mode,low,full};
            }
            case "knight_last_stand" when counter.IsMage:{
                counter.Charges=3;await Play(card);var expected=(up?8:6)+3*3;
                Require(owner.Block==expected&&counter.Charges==0&&card.Pile?.Type==PileType.Exhaust,$"Mage Last Stand: Block {owner.Block} (expected {expected}), charges {counter.Charges}, pile {card.Pile?.Type}.");
                return new{key,up,mode,block=owner.Block};
            }
            case "knight_last_stand" when PlayerBloodlines.Heir(player).classId=="ranger":{
                for(var i=0;i<2;i++)await Hit(await Strike(),enemy);var expected=(up?8:6)+4*2;
                await Play(card);
                Require(owner.Block==expected&&counter.RhythmAttacks==0&&card.Pile?.Type==PileType.Exhaust,$"Ranger Last Stand: Block {owner.Block} (expected {expected}), Rhythm {counter.RhythmAttacks}, pile {card.Pile?.Type}.");
                return new{key,up,mode,block=owner.Block};
            }
            case "knight_last_stand":{
                await counter.GainDiscipline(3);await Play(card);var expected=(up?8:6)+3*3;
                Require(owner.Block==expected&&counter.Charges==0&&card.Pile?.Type==PileType.Exhaust,$"Last Stand: Block {owner.Block} (expected {expected}), Discipline {counter.Charges}, pile {card.Pile?.Type}.");
                return new{key,up,mode,block=owner.Block};
            }
            case "knight_measured_cut":{
                if(mode=="some")await counter.GainDiscipline(2);
                await Play(card,enemy);var expected=mode=="some"?1:0;
                Require(hand.Cards.Count==expected,$"Measured Cut {mode} drew {hand.Cards.Count} (expected {expected}).");
                return new{key,up,mode,drawn=hand.Cards.Count};
            }
            case "knight_tactical_pause":{
                await Play(card);
                Require(card.Keywords.Contains(CardKeyword.Retain)&&counter.Charges==1&&owner.Block==(up?5:3),$"Tactical Pause must Retain and gain 1 Discipline: Discipline {counter.Charges}, Block {owner.Block}.");
                return new{key,up,mode,discipline=counter.Charges};
            }
            case "ranger_trail_sense":{
                var lead=mode=="ready"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                await Play(card);var counted=counter.RhythmAttacks;var expected=mode=="ready"?2:1;
                Require(counted==expected&&enemy.GetPowerAmount<VulnerablePower>()==0,$"Trail Sense {mode}: Rhythm {counted} (expected {expected}); it must not trigger Rhythm.");
                var damageCheck=await Hit(await Strike(),enemy);
                if(mode=="ready")Require(enemy.GetPowerAmount<VulnerablePower>()>0,"The next paid Attack after Trail Sense must trigger Hunter Rhythm.");
                return new{key,up,mode,counted};
            }
            case "ranger_deadeye":{
                var lead=mode=="rhythm"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                var damage=await Hit(card,enemy);var baseDamage=up?16:14;var expected=mode=="rhythm"?baseDamage*3/2:baseDamage;
                var vulnerable=enemy.GetPowerAmount<VulnerablePower>();var expectedVulnerable=(up?3:2)+(mode=="rhythm"?1:0);
                Require(damage==expected&&vulnerable==expectedVulnerable,$"Deadeye {mode} dealt {damage} (expected {expected}), Vulnerable {vulnerable} (expected {expectedVulnerable}).");
                return new{key,up,mode,damage,vulnerable};
            }
            case "ranger_running_shot":{
                var lead=mode=="rhythm"?2:0;for(var i=0;i<lead;i++)await Hit(await Strike(),enemy);
                await Play(card,enemy,mode=="rhythm"?1:0);
                return new{key,up,mode};
            }
            case "ranger_crippling_bolt":{
                if(mode=="vulnerable")await PowerCmd.Apply<VulnerablePower>(Context,enemy,1,owner,null);
                var damage=await Hit(card,enemy);var baseDamage=up?12:10;var expected=mode=="vulnerable"?(baseDamage+4)*3/2:baseDamage;
                Require(damage==expected,$"Crippling Bolt {mode} dealt {damage} (expected {expected}).");
                return new{key,up,mode,damage};
            }
            case "mage_mana_shield":{
                counter.Charges=mode=="charged"?2:0;await Play(card);var expected=(up?3:1)+(mode=="charged"?4:0);
                Require(owner.Block==expected,$"Mana Shield {mode}: Block {owner.Block} (expected {expected}).");
                return new{key,up,mode,block=owner.Block};
            }
            case "mage_conduit_lance":{
                // 2.0.22: Overload (3 charges) adds 2 hits and x1.5 damage per hit.
                counter.Charges=mode=="flow"?P_class.MageChargeCap:0;var damage=await Hit(card,enemy);var hit=up?4:3;var expected=mode=="flow"?6*(int)(hit*1.5m):4*hit;
                Require(damage==expected&&counter.Charges==0,$"Conduit Lance {mode} dealt {damage} (expected {expected}).");
                return new{key,up,mode,damage};
            }
            case "mage_mystic_echo":{
                counter.Charges=0;counter.ArcaneDrawUsed=mode=="used";var discarded=discard.Cards.Count;
                await Play(card,enemy);var kept=hand.Cards.Count;var expected=mode=="used"?(up?2:1):0;
                Require(kept==expected&&discard.Cards.Count-discarded==(mode=="used"?2:1),$"Mystic Echo {mode}: hand {kept} (expected {expected}), discard +{discard.Cards.Count-discarded}.");
                return new{key,up,mode,kept};
            }
            case "mage_arcane_refill":{
                // 2.0.22: paid Attacks keep their Arcane Charges for the rest of the turn.
                counter.Charges=0;
                await Play(card);var held=counter.ChargesHeld;var kept=hand.Cards.Count;var charges=counter.Charges;
                await Hit(await Strike(),enemy);await Hit(await Strike(),enemy);var drawn=hand.Cards.Count-kept;
                Require(held&&charges==1&&counter.Charges==1&&kept==(up?2:1)&&drawn==0,$"Arcane Refill: held {held}, charges {charges}->{counter.Charges}, hand {kept}, drew {drawn}.");
                return new{key,up,mode,kept,drawn};
            }
            default:return await RetainRework(player,enemies,card,key,up,mode);
        }
    }
}
