using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Saves;

namespace SpireLegacy;

internal static class SelectionMotionOracle
{
    internal static async Task<object> Check()
    {
        SaveManager.Instance.SetFtuesEnabled(false);
        var stack = NGame.Instance!.MainMenu!.SubmenuStack;
        var tree = (SceneTree)Engine.GetMainLoop();
        var modes = new Dictionary<string, bool>();
        var visibleMotion = new Dictionary<string, int>();
        async Task CheckMode(string name, Type? type, Action<Control, NCharacterSelectButton> select)
        {
            if (type is null) return;
            var submenu = stack.GetSubmenuType(type);
            var screen = (Control)submenu;
            AccessTools.Method(type, "InitializeSingleplayer").Invoke(screen, []);
            stack.Push(submenu);
            try
            {
                NModalContainer.Instance?.Clear();
                var buttons = NativeTestBridge.Descendants(screen).OfType<NCharacterSelectButton>().ToArray();
                var heir = buttons.Single(button => button.Character is HeirCharacter);
                var native = buttons.Single(button => button.Character is Ironclad);
                var background = (Control)AccessTools.Field(type, "_bgContainer").GetValue(screen)!;

                for (var repetition = 0; repetition < 2; repetition++)
                {
                    select(screen, heir);
                    Require(background.GetNodeOrNull<TextureRect>(HeirSelectionBackground.NodeName) is { Material: ShaderMaterial } art
                        && art.Texture == Runtime.Texture(HeirSelectionBackground.TexturePath) && art.IsVisibleInTree()
                        && background.GetChildren().OfType<CanvasItem>().Count(node => node.Visible) == 1,
                        name + " did not show exactly one animated Heir background.");
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    var selectedArt = background.GetNode<TextureRect>(HeirSelectionBackground.NodeName);
                    var bounds = selectedArt.GetGlobalTransformWithCanvas() * new Rect2(Vector2.Zero, selectedArt.Size);
                    var display = selectedArt.GetViewportRect();
                    Require(bounds.Position.DistanceTo(display.Position) < 2 && bounds.Size.DistanceTo(display.Size) < 2,
                        $"{name} background extends past the viewport: art={bounds}, viewport={display}.");
                    if (name == "standard" && repetition == 0)
                    {
                        await tree.ToSignal(tree.CreateTimer(2.5), SceneTreeTimer.SignalName.Timeout);
                        var liveMaterial = (ShaderMaterial)selectedArt.Material;
                        async Task<Image> RenderPhase(float phase)
                        {
                            liveMaterial.SetShaderParameter("phase_override", phase);
                            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                            return tree.Root.GetTexture().GetImage();
                        }
                        using var screenshot = await RenderPhase(0);
                        using var movingScreen = await RenderPhase(1.17f);
                        liveMaterial.SetShaderParameter("phase_override", -1f);
                        visibleMotion.Add("clouds", ChangedRegion(screenshot, movingScreen, new(.31f, .07f, .24f, .12f)));
                        visibleMotion.Add("banner", ChangedRegion(screenshot, movingScreen, new(.93f, .12f, .04f, .21f)));
                        visibleMotion.Add("crystal", ChangedRegion(screenshot, movingScreen, new(.36f, .23f, .09f, .13f)));
                        Require(visibleMotion.Values.All(pixels => pixels > 12),
                            "Motion is cropped or too faint on the live selector: " +
                            string.Join(", ", visibleMotion.Select(zone => $"{zone.Key}={zone.Value}")));
                        Require(screenshot.SavePng(Path.Combine(Runtime.DataDirectory, "heir-selection.png")) == Error.Ok,
                            "Could not capture the visible Heir selection screen.");
                    }
                    select(screen, native);
                    Require(background.GetNodeOrNull<TextureRect>(HeirSelectionBackground.NodeName) is null
                        && background.GetChildren().OfType<Control>().Any(node => node.IsVisibleInTree() && node.SceneFilePath == native.Character.CharacterSelectBg),
                        name + " did not restore the native background.");
                }
                modes[name] = true;
            }
            finally { stack.Pop(); }
        }

        await CheckMode("standard", typeof(NCharacterSelectScreen), (screen, button) => ManorCharacterMenu.Select((NCharacterSelectScreen)screen, button));
        await CheckMode("blitz", HeirBlitzBackground.ScreenType, (screen, button) => HeirBlitzBackground.Selection!.Invoke(screen, [button]));
        await CheckMode("dread", HeirDreadBackground.ScreenType, (screen, button) =>
            AccessTools.Method(screen.GetType(), "SetSelectedCharacterVisuals", [typeof(CharacterModel)]).Invoke(screen, [button.Character]));

        var viewport = new SubViewport { Size = new(960, 600), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        tree.Root.AddChild(viewport);
        try
        {
            var layer = new Control { Size = new(960, 600) };
            viewport.AddChild(layer);
            HeirSelectionBackground.Apply(layer);
            var art = layer.GetNode<TextureRect>(HeirSelectionBackground.NodeName);
            var material = (ShaderMaterial)art.Material;
            async Task<byte[]> Capture(float phase)
            {
                material.SetShaderParameter("phase_override", phase);
                for (var i = 0; i < 3; i++) await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                using var image = viewport.GetTexture().GetImage();
                return image.GetData();
            }
            var start = await Capture(0);
            var middle = await Capture(1.17f);
            var end = await Capture(Mathf.Tau);
            static int Changed(byte[] first, byte[] other, int tolerance) =>
                first.Zip(other).Count(bytes => Math.Abs(bytes.First - bytes.Second) > tolerance);
            var moving = Changed(start, middle, 2);
            var loop = Changed(start, end, 2);
            Require(moving > 300 && loop == 0, $"Background shader pixels moving={moving}, seams={loop}.");

            var rid = viewport.GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(rid, true);
            async Task<(int Draws, double Cpu, double Gpu)> Measure(Material? visibleMaterial)
            {
                art.Material = visibleMaterial;
                var cpu = new List<double>();
                var gpu = new List<double>();
                for (var i = 0; i < 28; i++)
                {
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    if (i < 8) continue;
                    cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid));
                    gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid));
                }
                return (viewport.GetRenderInfo(Viewport.RenderInfoType.Canvas, Viewport.RenderInfo.DrawCallsInFrame),
                    cpu.Order().ElementAt(cpu.Count / 2), gpu.Order().ElementAt(gpu.Count / 2));
            }
            var still = await Measure(null);
            material.SetShaderParameter("phase_override", -1f);
            var animated = await Measure(material);
            Require(animated.Draws == still.Draws, "The animation added draw calls to the selection background.");
            return new
            {
                modes, moving, loop, visibleMotion, fallback = HeirSelectionBackground.CreateMotion(false) is null,
                still = new { still.Draws, still.Cpu, still.Gpu },
                animated = new { animated.Draws, animated.Cpu, animated.Gpu }
            };
        }
        finally { viewport.QueueFree(); }
    }

    private static int ChangedRegion(Image first, Image second, Rect2 region)
    {
        var width = first.GetWidth();
        var height = first.GetHeight();
        var changed = 0;
        for (var y = (int)(height * region.Position.Y); y < height * region.End.Y; y += 2)
        {
            for (var x = (int)(width * region.Position.X); x < width * region.End.X; x += 2)
            {
                var a = first.GetPixel(x, y);
                var b = second.GetPixel(x, y);
                if (Mathf.Abs(a.R - b.R) + Mathf.Abs(a.G - b.G) + Mathf.Abs(a.B - b.B) > .024f)
                    changed++;
            }
        }
        return changed;
    }

    private static void Require(bool condition, string context)
    {
        if (!condition) throw new InvalidOperationException(context);
    }
}
