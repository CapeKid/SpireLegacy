using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

public static partial class PowerAuditOracle
{
    // Scaling Attacks must preview the damage their next hit will deal; entered only via HEIR_TEST_MODE.
    public static async Task<object> DamagePreview(RunState run,string key,bool up,IDisposable selector)
    {
        using(selector) {
            var player=run.Players.Single();var enemies=await Setup(player);var enemy=enemies[0];
            var owner=player.Creature;var counter=owner.GetPower<P_class>()!;
            var card=(LegacyCard)await Add(player,NativeCards.Get(key),up);var special=card.DesignCard.Row.Text("special");
            switch(special){
                case "charge_burst" or "full_charge_bonus":counter.Charges=3;break;
                case "arcane_aftershock":counter.ArcaneDrawUsed=true;break;
                case "chain_damage" or "chain_volley":for(var i=0;i<2;i++)await Play(await Add(player,ModelDb.Card<StrikeIronclad>()),enemy);break;
                case "power_damage":await Play(await Add(player,ModelDb.Card<Inflame>()));await PowerCmd.Remove(owner.GetPower<StrengthPower>()!);break;
                case "exhaust_damage":for(var i=0;i<3;i++)await Add(player,ModelDb.Card<DefendIronclad>(),false,PileType.Exhaust);break;
                case "skill_damage":for(var i=0;i<2;i++)await Play(await Add(player,ModelDb.Card<DefendIronclad>()));break;
                case "block_damage" or "guard_bonus":await CreatureCmd.GainBlock(owner,7,ValueProp.Unpowered,null);break;
                case "execute":enemy.SetCurrentHpInternal(4000);break;
                case "rhythm_bonus":for(var i=0;i<2;i++)await Play(await Add(player,ModelDb.Card<StrikeIronclad>()),enemy);break;
                case "marked_bonus":await CardEffects.Apply(Context,"poison",enemy,5,owner,null);break;
                case "hex_bonus":await CardEffects.Apply(Context,"weak",enemy,1,owner,null);break;
                case "blood_double":counter.CardHpLossesThisTurn=1;break;
                case "blood_scaling":counter.CardHpLossesThisCombat=3;break;
            }
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,card.DynamicVars);
            var shown=card.DynamicVars.Damage.PreviewValue;var text=card.GetDescriptionForPile(PileType.Hand);
            var hits=card.DesignCard.Hits is var h&&h>0?h:1;if(special=="chain_volley")hits=counter.AttacksThisTurn;if(special=="blood_double")hits=2;
            var hp=enemy.CurrentHp;await Play(card,enemy);var dealt=hp-enemy.CurrentHp;
            return new{key,up,special,shown=(int)shown,perHit=hits==0?0:dealt/hits,hits,dealt,text};
        }
    }
}
