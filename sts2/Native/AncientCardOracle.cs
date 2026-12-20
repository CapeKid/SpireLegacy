using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

// Opt-in owned-game fixture; native paid play remains the source of truth.
// Each class Ancient is a rule-changing Power. After the paid play, the oracle
// exercises the rule and its drawback through real plays and turn ends.
public static class AncientCardOracle
{
    public static async Task<object> Check(RunState run,string key,bool upgrade,IDisposable selector)
    {
        using(selector) {
            var player=run.Players.Single();var creature=player.Creature;var combat=creature.CombatState!;
            var context=new BlockingPlayerChoiceContext();var hand=PileType.Hand.GetPile(player);var draw=PileType.Draw.GetPile(player);
            var cls=PlayerBloodlines.Heir(player).classId;
            var played=await PoolExpansionOracle.Play(run,key,upgrade,selector:new NoopScope());
            var tree=(SceneTree)Engine.GetMainLoop();
            var power=creature.Powers.OfType<LegacyPower>().SingleOrDefault(p=>p.Key==Design.Get("cards",key).Text("power"));
            Require(power is not null,"Ancient Power was not applied.");
            var amount=power!.Amount;var details=new Dictionary<string,object>{["power"]=power.Key,["amount"]=amount};
            Creature Enemy()=>combat.GetOpponentsOf(creature).First(e=>e.IsAlive);
            async Task<CardModel> Add(string id,PileType pile=PileType.Hand,CardPilePosition position=CardPilePosition.Bottom)
            {
                var card=combat.CreateCard(NativeCards.Get(id),player);
                await CardPileCmd.Add(card,pile,position,skipVisuals:true);return card;
            }
            async Task Settle(){var deadline=Time.GetTicksMsec()+15000;while(RunManager.Instance.ActionExecutor.IsRunning&&Time.GetTicksMsec()<deadline)await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);}
            async Task<int> Play(CardModel card)
            {
                var energy=player.PlayerCombatState!.Energy;var cost=card.EnergyCost.GetWithModifiers(CostModifiers.All);
                if(!card.TryManualPlay(card.TargetType==TargetType.AnyEnemy?Enemy():null))throw new InvalidDataException("Ancient check play refused "+card.Id);
                var deadline=Time.GetTicksMsec()+15000;
                while((card.Pile?.Type is PileType.Hand or PileType.Play||RunManager.Instance.ActionExecutor.IsRunning)&&Time.GetTicksMsec()<deadline)await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                Require(card.Pile?.Type is not (PileType.Hand or PileType.Play)&&player.PlayerCombatState.Energy==energy-cost,"Ancient check payment/resolution "+card.Id);
                return cost;
            }
            async Task NextTurn()
            {
                await CreatureCmd.GainBlock(creature,999,ValueProp.Unpowered,null);
                var turn=player.PlayerCombatState!.TurnNumber;CombatManager.Instance.SetReadyToEndTurn(player,false);
                var deadline=Time.GetTicksMsec()+20000;
                while((player.PlayerCombatState.Phase!=PlayerTurnPhase.Play||player.PlayerCombatState.TurnNumber<=turn||RunManager.Instance.ActionExecutor.IsRunning)&&Time.GetTicksMsec()<deadline)await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                if(player.PlayerCombatState.TurnNumber<=turn)throw new TimeoutException("Ancient check next turn.");
            }
            async Task Fuel(){for(var i=0;i<12;i++)await Add(cls+"_guard",PileType.Draw);}
            async Task RetainIsDiscarded()
            {
                var kept=await Add(cls+"_guard");kept.GiveSingleTurnRetain();
                await NextTurn();
                Require(kept.Pile?.Type==PileType.Discard,"No-Retain Ancient kept a Retained card.");
                details["retainedDiscarded"]=true;
            }
            int Charges()=>creature.GetPower<P_class>()?.Charges??-1;
            switch(power.Key){
                case "unbroken_vow": {
                    Require(amount==3,"Unbroken Vow amount.");
                    await Fuel();var hp=creature.CurrentHp;await NextTurn();
                    details["noSkillHpLoss"]=hp-creature.CurrentHp;
                    // 2.0.23: no drawback, so a turn without Skills costs no HP.
                    Require(hp==creature.CurrentHp,"Unbroken Vow cost HP after a turn without Skills.");
                    await PlayerCmd.GainEnergy(5,player);
                    // Enemy damage removes only 1 Discipline, and Attacks keep it.
                    await creature.GetPower<P_class>()!.GainDiscipline(3);Require(Charges()==3,"Discipline did not fill.");
                    await CreatureCmd.Damage(context,creature,1,ValueProp.Unblockable|ValueProp.Unpowered,Enemy());
                    details["disciplineAfterHit"]=Charges();
                    Require(Charges()==2,"Unbroken Vow let enemy damage remove more than 1 Discipline.");
                    await Play(await Add("knight_guard"));
                    await Play(await Add("knight_strike"));Require(Charges()==2,"An Attack spent Discipline.");
                    hp=creature.CurrentHp;await NextTurn();
                    details["skillTurnHpLoss"]=hp-creature.CurrentHp;
                    Require(hp==creature.CurrentHp,"Unbroken Vow cost HP on a turn with a Skill.");
                    break;
                }
                case "ember_oath": {
                    await Fuel();var energy=player.PlayerCombatState!.Energy;
                    for(var i=0;i<3;i++)await BranchCommands.Exhaust(context,await Add("knight_guard"));
                    await Settle();
                    details["exhaustEnergy"]=player.PlayerCombatState.Energy-energy;
                    Require(player.PlayerCombatState.Energy-energy==2*amount,"Ember Oath Energy was not limited to twice per turn.");
                    var top=await Add("knight_guard",PileType.Draw,CardPilePosition.Top);
                    await NextTurn();
                    Require(top.Pile?.Type==PileType.Exhaust,"Ember Oath did not Exhaust the top card of the draw pile.");
                    energy=player.PlayerCombatState.Energy;
                    await BranchCommands.Exhaust(context,await Add("knight_guard"));await Settle();
                    Require(player.PlayerCombatState.Energy-energy==amount,"Ember Oath limit did not reset next turn.");
                    details["topExhausted"]=true;
                    break;
                }
                case "unbound_codex": {
                    await Fuel();await PlayerCmd.GainEnergy(6,player);var draws=new List<int>();
                    // 2.0.22: Overload at 2 charges, with no drawback.
                    for(var i=0;i<2;i++){
                        await Play(await Add("mage_guard"));await Play(await Add("mage_guard"));Require(Charges()==2,"Paid Skills did not grant two Arcane Charges.");
                        var before=draw.Cards.Count;await Play(await Add("mage_strike"));draws.Add(before-draw.Cards.Count);
                        Require(Charges()==0,"Overload at 2 did not spend the charges.");
                    }
                    details["flowDraws"]=draws;
                    Require(draws.All(d=>d==P_class.OverloadDraw),"Unbound Codex did not Overload at 2 Arcane Charges.");
                    break;
                }
                case "echoing_tome": {
                    await PlayerCmd.GainEnergy(6,player);
                    var first=await Add("mage_guard");var second=await Add("mage_guard");
                    var firstCost=first.EnergyCost.GetWithModifiers(CostModifiers.All);
                    var block=creature.Block;await Play(first);var firstBlock=creature.Block-block;
                    var secondCost=second.EnergyCost.GetWithModifiers(CostModifiers.All);
                    block=creature.Block;await Play(second);var secondBlock=creature.Block-block;
                    details["costs"]=new[]{firstCost,secondCost};details["blocks"]=new[]{firstBlock,secondBlock};
                    Require(firstCost==secondCost+amount,"Echoing Tome did not raise the first Skill's cost.");
                    Require(firstBlock==2*secondBlock&&secondBlock>0,"Echoing Tome did not play the first Skill twice.");
                    Require(Charges()>=1,"Echoed Skill was not paid for an Arcane Charge.");
                    await NextTurn();
                    Require((await Add("mage_guard")).EnergyCost.GetWithModifiers(CostModifiers.All)==firstCost,"Echoing Tome did not reset next turn.");
                    break;
                }
                case "endless_hunt": {
                    await Fuel();await PlayerCmd.GainEnergy(6,player);var enemy=Enemy();
                    var vulnerable=enemy.GetPowerAmount<VulnerablePower>();
                    await Play(await Add("ranger_strike"));
                    Require(enemy.GetPowerAmount<VulnerablePower>()==vulnerable,"Hunter Rhythm triggered on the first Attack.");
                    await Play(await Add("ranger_strike"));
                    details["vulnerableAfterTwo"]=enemy.GetPowerAmount<VulnerablePower>()-vulnerable;
                    Require(enemy.GetPowerAmount<VulnerablePower>()>vulnerable,"Endless Hunt did not trigger Hunter Rhythm on the second Attack.");
                    await RetainIsDiscarded();
                    break;
                }
                case "quiver_of_ages": {
                    await Fuel();
                    Require(power.ModifyHandDraw(player,5)==5-amount,"Quiver of Ages did not reduce hand draw.");
                    var strike=await Add("ranger_strike");var guard=await Add("ranger_guard");
                    var cost=strike.EnergyCost.GetWithModifiers(CostModifiers.All);
                    await NextTurn();
                    Require(strike.Pile?.Type==PileType.Hand,"Quiver of Ages did not Retain an Attack.");
                    Require(guard.Pile?.Type!=PileType.Hand,"Quiver of Ages Retained a Skill.");
                    var retainedCost=strike.EnergyCost.GetWithModifiers(CostModifiers.All);
                    details["costs"]=new[]{cost,retainedCost};
                    Require(retainedCost==Math.Max(0,cost-amount),"Retained Attack was not discounted.");
                    break;
                }
                default:throw new InvalidDataException("No Ancient check for "+power.Key);
            }
            return new{key,upgrade,played,details};
        }
    }
    private static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
    private sealed class NoopScope:IDisposable {public void Dispose() {}}
}
