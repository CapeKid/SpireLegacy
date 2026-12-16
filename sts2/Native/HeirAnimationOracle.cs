using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.ValueProps;

namespace SpireLegacy;

internal static class HeirAnimationOracle
{
    internal static async Task<object> Capture(Player player, string pose)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var creature = player.Creature;
        var actor = NCombatRoom.Instance?.GetCreatureNode(creature) ?? throw new InvalidOperationException("Missing combat actor.");
        var folder = Path.Combine(Runtime.DataDirectory, "animation-review");
        Directory.CreateDirectory(folder);
        var frames = new List<object>();
        var screenshots = new List<(Image Crop, string Path)>();
        var lastSample = 0UL;
        var start = Time.GetTicksMsec();
        var elapsed = 0UL;
        var action = Task.CompletedTask;
        var ended = pose == "Dead";
        var heir = actor.Visuals.GetNodeOrNull<HeirSprite>("SpireLegacyHeir");
        var combat = creature.CombatState!;
        var enemy = combat.GetOpponentsOf(creature).First();
        var startingHp = creature.CurrentHp;
        var woundedAttack = pose == "WoundedAttack";
        CardModel? strike = null;
        if (pose == "Attack" || woundedAttack)
        {
            var model = heir is null ? ModelDb.Card<StrikeIronclad>() : NativeCards.Get(heir.ClassId + "_strike");
            strike = combat.CreateCard(model, player);
            await CardPileCmd.Add(strike, PileType.Hand);
        }
        try
        {
            if (woundedAttack)
            {
                creature.SetCurrentHpInternal(Math.Max(1, creature.MaxHp / 5));
                await tree.ToSignal(tree.CreateTimer(.3), SceneTreeTimer.SignalName.Timeout);
            }
            start = Time.GetTicksMsec();
            var duration = pose switch { "Dead" => 2700UL, "Victory" => 2300UL, _ => 1550UL };
            while (elapsed < duration)
            {
                await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                elapsed = Time.GetTicksMsec() - start;
                string? path = null;
                if (frames.Count == 0 || elapsed >= lastSample + 72)
                {
                    lastSample = elapsed;
                    using var image = tree.Root.GetTexture().GetImage();
                    var cropRect = new Rect2I(
                        (int)(image.GetWidth() * .12f), (int)(image.GetHeight() * .21f),
                        (int)(image.GetWidth() * .77f), (int)(image.GetHeight() * .58f));
                    var label = heir?.ClassId ?? player.Character.Id.Entry;
                    path = Path.Combine(folder, $"{label}-{pose}-{screenshots.Count:D2}.png");
                    screenshots.Add((image.GetRegion(cropRect), path));
                }
                var ending = NativeTestBridge.Descendants(tree.Root).OfType<NGameOverScreen>().Any(screen => screen.IsVisibleInTree());
                var nativeVisible = actor.Visuals.Body.IsVisibleInTree() || actor.Visuals.GetNodeOrNull<Node2D>("%PhobiaModeVisuals")?.IsVisibleInTree() == true;
                var sprites = NativeTestBridge.Descendants(tree.Root).OfType<HeirSprite>().Count(sprite => sprite.IsVisibleInTree());
                frames.Add(new { elapsed, path, ending, nativeVisible, sprites, rig = heir?.ShowsRig,
                    wounded = heir?.WoundedWeight, enemyHp = enemy.CurrentHp, victoryClothAngle = heir?.VictoryClothAngle,
                    pose = heir?.Animation.ToString(), frame = heir?.Frame,
                    projectile = actor.Visuals.GetChildren().OfType<Node2D>().Any(node => node.Name == "HeirAttackProjectile") });
                if (frames.Count != 1) continue;
                if (ended)
                    action = CreatureCmd.Damage(new BlockingPlayerChoiceContext(), creature, 999999,
                        ValueProp.Unblockable | ValueProp.Unpowered, enemy);
                else if (strike != null)
                {
                    if (!strike.TryManualPlay(enemy)) throw new InvalidOperationException("The fixture strike could not be played.");
                }
                else if (pose == "Wounded")
                {
                    creature.SetCurrentHpInternal(Math.Max(1, creature.MaxHp / 5));
                    actor.SetAnimationTrigger("Idle");
                }
                else if (pose == "Victory" && heir is not null) heir.PlayPose("victory");
                else if (pose != "Idle") actor.SetAnimationTrigger(pose);
            }
            await action;
            // Encoding every screenshot during capture can skip a short hit or release frame.
            foreach (var (crop, path) in screenshots)
                if (crop.SavePng(path) != Error.Ok) throw new IOException("Could not capture the animation.");
        }
        finally
        {
            if (pose == "Wounded" || woundedAttack)
            {
                creature.SetCurrentHpInternal(startingHp);
                actor.SetAnimationTrigger("Idle");
            }
            foreach (var (crop, _) in screenshots) crop.Dispose();
        }
        return frames;
    }
}
