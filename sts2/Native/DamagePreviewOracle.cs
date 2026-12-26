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
    public static async Task<object> DamagePreview(RunState run,string key,bool up,IDisposable selector,bool primed=true,int discipline=0)
    {
        using(selector) {
            var player=run.Players.Single();var enemies=await Setup(player);var enemy=enemies[0];
            var owner=player.Creature;var counter=owner.GetPower<P_class>()!;
            var card=(LegacyCard)await Add(player,NativeCards.Get(key),up);var special=card.DesignCard.Row.Text("special");
            switch(special){
                case "charge_burst":counter.Charges=3;break;
                case "full_charge_bonus":counter.Charges=primed?3:2;break;
                case "charged_damage":counter.Charges=primed?2:1;break;
                case "arcane_aftershock":counter.ArcaneDrawUsed=true;break;
                case "chain_damage" or "chain_volley":for(var i=0;i<2;i++)await Play(await Add(player,ModelDb.Card<StrikeIronclad>()),enemy);break;
                case "power_damage":await Play(await Add(player,ModelDb.Card<Inflame>()));await PowerCmd.Remove(owner.GetPower<StrengthPower>()!);break;
                case "exhaust_damage":for(var i=0;i<3;i++)await Add(player,ModelDb.Card<DefendIronclad>(),false,PileType.Exhaust);break;
                case "skill_damage":for(var i=0;i<2;i++)await Play(await Add(player,ModelDb.Card<DefendIronclad>()));break;
                case "block_damage" or "guard_bonus":await CreatureCmd.GainBlock(owner,7,ValueProp.Unpowered,null);break;
                case "execute" or "royal_execute":enemy.SetCurrentHpInternal(4000);break;
                case "discipline_damage" or "discipline_cashout":await counter.GainDiscipline(2);break;
                case "rhythm_bonus" or "rhythm_hits":for(var i=0;i<(primed?2:0);i++)await Play(await Add(player,ModelDb.Card<StrikeIronclad>()),enemy);break;
                case "overload_memory":counter.OverloadsThisCombat=2;break;
                case "rhythm_memory":counter.RhythmTriggersThisCombat=2;break;
                case "marked_bonus":await CardEffects.Apply(Context,"poison",enemy,5,owner,null);break;
                case "hex_bonus":await CardEffects.Apply(Context,"weak",enemy,1,owner,null);break;
                case "blood_double":counter.CardHpLossesThisTurn=primed?1:0;break;
                case "grudge_repeat":if(primed)await CardEffects.Apply(Context,"weak",enemy,1,owner,null);break;
                case "blood_scaling":counter.CardHpLossesThisCombat=9;break;
                case "skill_memory":counter.SkillsThisCombat=5;break;
            }
            if(discipline>0)await counter.GainDiscipline(discipline);
            // Native gold border for a ready bonus hit (#239), in hand and while aiming at each enemy.
            card.AimedTarget=null;var glow=card.ShouldGlowGold;
            var aimedGlow=enemies.Select(e=>{card.AimedTarget=e;return card.ShouldGlowGold;}).ToArray();card.AimedTarget=null;
            // In hand (no target) the card already shows target-independent bonuses such as Discipline.
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal,null,card.DynamicVars);var hand=card.DynamicVars.Damage.PreviewValue;
            card.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,card.DynamicVars);
            var shown=card.DynamicVars.Damage.PreviewValue;var text=card.GetDescriptionForPile(PileType.Hand);
            var hits=card.AttackHits(enemy) is var h&&(h>0||special=="chain_volley")?h:1;
            // Play pays X=3 for X-cost cards; outside a play X reads 0.
            if(card.EnergyCost.CostsX)hits+=card.DesignCard.XHits*3;
            var hp=enemy.CurrentHp;await Play(card,enemy);var dealt=hp-enemy.CurrentHp;
            return new{key,up,special,shown=(int)shown,hand=(int)hand,perHit=hits==0?0:dealt/hits,hits,dealt,text,glow,aimedGlow};
        }
    }
    // Withering Cloud must show the Vulnerable total it applies (#219); entered only via HEIR_TEST_MODE.
    public static async Task<object> VulnerablePreview(RunState run,bool up,int charges)
    {
        var player=run.Players.Single();var enemies=await Setup(player);var enemy=enemies[0];
        player.Creature.GetPower<P_class>()!.Charges=charges;
        var card=(LegacyCard)await Add(player,NativeCards.Get("mage_toxic_cloud"),up);
        var text=card.GetDescriptionForPile(PileType.Hand);
        var before=enemies.Select(e=>e.GetPowerAmount<VulnerablePower>()).ToArray();
        await Play(card,enemy);
        var applied=enemies.Select((e,i)=>e.GetPowerAmount<VulnerablePower>()-before[i]).ToArray();
        return new{up,charges,text,applied};
    }
}
