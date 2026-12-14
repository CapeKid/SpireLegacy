using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;

namespace SpireLegacy;

// The game owns the gesture pivot coordinates. Record the original canvas and used rect without exporting game art.
internal static class HeirHandOracle
{
    internal static object Textures()
    {
        return new[] { "rock", "paper", "scissors", "point" }.Select(gesture =>
        {
            var path = ImageHelper.GetImagePath($"ui/hands/multiplayer_hand_ironclad_{gesture}.png");
            var texture = ResourceLoader.Load<Texture2D>(path);
            using var image = texture.GetImage();
            var rect = image.GetUsedRect();
            return new { gesture, width = image.GetWidth(), height = image.GetHeight(), x = rect.Position.X, y = rect.Position.Y,
                usedWidth = rect.Size.X, usedHeight = rect.Size.Y };
        }).ToArray();
    }

    internal static object Gesture(string gesture)
    {
        var tree = (SceneTree)Engine.GetMainLoop();
        var hands = NativeTestBridge.Descendants(tree.Root).OfType<NHandImage>()
            .Where(hand => hand.IsVisibleInTree()).ToArray();
        if (hands.Length != 2) throw new InvalidOperationException("Expected two visible native treasure-room hands.");

        var changeGesture = AccessTools.Method(typeof(NHandImage), "SetTextureToFightMove");
        return hands.Select(hand =>
        {
            hand.SetFrozenForRelicAwards(false);
            if (gesture != "point")
            {
                hand.SetFrozenForRelicAwards(true);
                var move = Enum.Parse(changeGesture.GetParameters()[0].ParameterType, gesture, ignoreCase: true);
                changeGesture.Invoke(hand, [move]);
            }
            var texture = hand.GetNode<TextureRect>("TextureRect").Texture;
            return new { owner = hand.Player.NetId, character = hand.Player.Character.Id.ToString(),
                heirClass = (hand.Player.Character as HeirCharacter)?.ClassId, texture.ResourcePath,
                width = texture.GetWidth(), height = texture.GetHeight() };
        }).ToArray();
    }

    internal static async Task OpenChest()
    {
        MegaCrit.Sts2.Core.Saves.SaveManager.Instance.MarkFtueAsComplete("obtain_relic_ftue");
        var tree = (SceneTree)Engine.GetMainLoop();
        var room = NativeTestBridge.Descendants(tree.Root).OfType<NTreasureRoom>().Single();
        var chest = room.GetNode<Control>("%Chest");
        AccessTools.Method(typeof(NTreasureRoom), "OnChestButtonReleased").Invoke(room, [chest]);
        var deadline = Time.GetTicksMsec() + 8000;
        while (!NativeTestBridge.Descendants(room).OfType<NHandImage>().Any(hand => hand.IsVisibleInTree()))
        {
            if (Time.GetTicksMsec() >= deadline) throw new TimeoutException("Opening the co-op chest did not show the native hands.");
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
