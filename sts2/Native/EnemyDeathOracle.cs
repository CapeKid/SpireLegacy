using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;

namespace SpireLegacy;

public static partial class PowerAuditOracle
{
    // Old Grudges can kill an enemy while a card is still applying its debuffs to ALL enemies.
    // The card must finish, reach the other enemies and count as played (Ripple Basin).
    public static async Task<object> EnemyDeathMidCard(RunState run,string key,bool up)
    {
        var player=run.Players.Single();var owner=player.Creature;var enemies=await Setup(player);
        while(enemies.Length<3){
            var extra=await CreatureCmd.Add(enemies[0].Monster!.CanonicalInstance.ToMutable(),owner.CombatState!,enemies[0].Side,null);
            extra.SetMaxHpInternal(10000);extra.SetCurrentHpInternal(10000);
            enemies=owner.CombatState!.GetOpponentsOf(owner).Where(e=>e.IsAlive).ToArray();
        }
        var basin=player.Relics.OfType<RippleBasin>().FirstOrDefault()??(RippleBasin)await RelicCmd.Obtain(ModelDb.Relic<RippleBasin>().ToMutable(),player);
        await Apply(player,"old_grudges",3);
        var card=(LegacyCard)await Add(player,NativeCards.Get(key),up);var design=card.DesignCard;
        // Survives the card's own hits, then dies to the first Old Grudges trigger.
        enemies[1].SetCurrentHpInternal(design.Damage*design.Hits+2);
        await Play(card);
        Require(enemies[1].IsDead,"The weakened enemy should die to Old Grudges.");
        var debuffs=new[]{enemies[0],enemies[2]}.Select(e=>new{weak=e.GetPowerAmount<WeakPower>(),vulnerable=e.GetPowerAmount<VulnerablePower>()}).ToArray();
        Require(debuffs.All(d=>d.weak==design.Amount("weak")&&d.vulnerable==design.Amount("vulnerable")),"Every surviving enemy must get the debuffs.");
        var block=owner.Block;await basin.BeforeSideTurnEnd(Context,owner.Side,[owner]);
        var basinBlock=owner.Block-block;
        Require(basinBlock>0==(card.Type!=CardType.Attack),"Ripple Basin must trigger only when no Attack was played.");
        return new{key,up,pile=card.Pile?.Type.ToString(),debuffs,basinBlock};
    }
}
