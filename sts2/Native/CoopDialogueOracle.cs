using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Runs;

namespace SpireLegacy;

// #246 co-op checks through the native paths: real end-turn pings between peers and the lethal event-choice guard.
// Entered only via HEIR_TEST_MODE.
public static class CoopDialogueOracle
{
    private static RunState Run => (RunState)AccessTools.Property(typeof(RunManager), "State").GetValue(RunManager.Instance)!;
    private static FlavorSynchronizer Flavor => RunManager.Instance.FlavorSynchronizer;
    private static int clicks;

    public static object Ping()
    {
        AccessTools.Field(typeof(FlavorSynchronizer), "_nextAllowedPingTime").SetValue(Flavor, 0UL);
        Flavor.SendEndTurnPing();
        return new { sent = PlayerBloodlines.LocalPlayer!.NetId };
    }

    // The speech bubble each player's latest ping left on this client.
    public static object Bubbles() =>
        ((Dictionary<Player, NSpeechBubbleVfx>)AccessTools.Field(typeof(FlavorSynchronizer), "_endTurnPingDialogues").GetValue(Flavor)!)
        .Where(entry => GodotObject.IsInstanceValid(entry.Value))
        .Select(entry => (Player: entry.Key, Bubble: entry.Value))
        .Select(pair => new
        {
            owner = pair.Player.NetId, character = pair.Player.Character.Id.Entry, dead = pair.Player.Creature.IsDead,
            text = (string?)AccessTools.Field(typeof(NSpeechBubbleVfx), "_text").GetValue(pair.Bubble),
        }).ToArray();

    // Local-only HP change, so a ping can be read for a defeated player; restored by the driver.
    public static object SetHp(ulong owner, int hp)
    {
        var creature = Run.Players.Single(p => p.NetId == owner).Creature;
        var before = creature.CurrentHp;
        AccessTools.PropertySetter(typeof(Creature), nameof(Creature.CurrentHp)).Invoke(creature, [hp]);
        return new { before, after = creature.CurrentHp, dead = creature.IsDead };
    }

    // Releases a local event option the game treats as lethal, as a click would. The native guard shows the
    // character's warning and must not choose the option.
    public static async Task<object> LethalEvent()
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var deadline = Time.GetTicksMsec() + 25000;
        NEventOptionButton? button;
        while ((button = Buttons().FirstOrDefault(b => !b.Option.IsLocked)) == null)
        {
            if (Time.GetTicksMsec() > deadline) throw new TimeoutException("No unlocked event option.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        var option = button.Option;
        var original = option.WillKillPlayer;
        var harmony = new Harmony("spirelegacy.test.lethal-event");
        harmony.Patch(AccessTools.Method(typeof(NEventRoom), "OptionButtonClicked"), prefix: new HarmonyMethod(typeof(CoopDialogueOracle), nameof(Clicked)));
        clicks = 0;
        try
        {
            AccessTools.PropertySetter(typeof(MegaCrit.Sts2.Core.Events.EventOption), "WillKillPlayer").Invoke(option, [new Func<Player, bool>(_ => true)]);
            AccessTools.Method(typeof(NEventOptionButton), "OnRelease").Invoke(button, []);
            var vfx = AccessTools.Field(typeof(NEventOptionButton), "_deathPreventionVfx").GetValue(button) as NThoughtBubbleVfx;
            return new
            {
                owner = button.Event.Owner!.NetId, character = button.Event.Owner.Character.Id.Entry, players = Run.Players.Count,
                text = vfx == null ? null : (string?)AccessTools.Field(typeof(NThoughtBubbleVfx), "_text").GetValue(vfx),
                chosen = clicks,
            };
        }
        finally
        {
            AccessTools.PropertySetter(typeof(MegaCrit.Sts2.Core.Events.EventOption), "WillKillPlayer").Invoke(option, [original]);
            harmony.UnpatchAll(harmony.Id);
        }
    }

    private static void Clicked() => clicks++;

    private static IEnumerable<NEventOptionButton> Buttons() =>
        NEventRoom.Instance is { } room ? room.FindChildren("*", "", true, false).OfType<NEventOptionButton>() : [];
}
