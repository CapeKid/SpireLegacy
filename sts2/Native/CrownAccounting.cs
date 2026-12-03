using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.History;

namespace SpireLegacy;

public static class CrownAccounting
{
    public static (int floors,int gold) Earned(RunState state,Player player)
    {
        var finished=state.CurrentRoom?.IsPreFinished==true||state.CurrentRoom?.IsVictoryRoom==true;
        var diedAfterPlay=!RunManager.Instance.IsAbandoned&&!player.Creature.IsAlive&&state.CurrentRoom is CombatRoom {IsPreFinished:false}&&
            CombatManager.Instance.History.CardPlaysFinished.Any(e=>e.CardPlay.Card.Owner==player&&!e.CardPlay.IsAutoPlay);
        return Earned(state.MapPointHistory,finished,diedAfterPlay,player.NetId,player.Gold);
    }

    // Shared by live runs and saved runs abandoned from the main menu. The current point is the
    // last entry of the current act and counts only once its room has finished.
    public static (int floors,int gold) Earned(IEnumerable<IEnumerable<MapPointHistoryEntry>> history,bool currentFinished,bool diedAfterPlay,ulong netId,int gold)
    {
        var acts=history.Select(a=>a.ToArray()).ToArray();
        var points=acts.SelectMany(a=>a).ToArray();
        var current=acts.LastOrDefault()?.LastOrDefault();
        var complete=points.Where(p=>!ReferenceEquals(p,current)||currentFinished).ToArray();
        var combat=complete.Any(p=>p.Rooms.Any(r=>r.RoomType is RoomType.Monster or RoomType.Elite or RoomType.Boss));
        var stats=points.SelectMany(p=>p.PlayerStats).Where(p=>p.PlayerId==netId).ToArray();
        return CrownEarnings.Qualify(complete.Count(p=>p.MapPointType is not (MapPointType.Ancient or MapPointType.Unassigned)),combat,diedAfterPlay,
            stats.Sum(s=>(long)s.GoldGained),stats.Sum(s=>(long)s.GoldSpent),stats.Sum(s=>(long)s.GoldLost),stats.Sum(s=>(long)s.GoldStolen),gold);
    }
}
