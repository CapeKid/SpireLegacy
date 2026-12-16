using System.Reflection;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;

namespace SpireLegacy;

internal static class HeirSelectionBackground
{
    internal const string NodeName = "SpireLegacyBackground";
    internal const string TexturePath = "heir/ui/select-bg-current.png";
    private const string LegacyTexturePath = "heir/ui/select-bg.png";
    private const string MotionPath = "heir/ui/select-motion.png";
    private static readonly Lazy<Shader> MotionShader = new(() => new Shader
    {
        Code = """
            shader_type canvas_item;
            uniform sampler2D motion_mask : filter_linear, repeat_disable;
            uniform float phase_override = -1.0;

            void fragment() {
                vec4 zones = texture(motion_mask, UV);
                float phase = phase_override < 0.0 ? TIME * TAU / 30.0 : phase_override;
                vec2 clouds = vec2(0.010 * sin(phase), 0.002 * sin(phase * 2.0));
                vec2 banners = vec2(0.004 * sin(phase * 5.0 - UV.y * 34.0), 0.001 * sin(phase * 5.0));
                vec2 leaves = vec2(0.003 * sin(phase * 4.0 - UV.x * 18.0), 0.002 * cos(phase * 4.0));
                vec2 offset = clouds * zones.r + banners * zones.g + leaves * zones.a;
                vec4 art = texture(TEXTURE, clamp(UV + offset, vec2(0.0), vec2(1.0)));
                art.rgb += vec3(0.18, 0.80, 1.0) * zones.b
                    * (0.042 + 0.029 * sin(phase * 7.0) + 0.012 * cos(phase * 13.0));
                COLOR = art;
            }
            """
    });

    internal static ShaderMaterial? CreateMotion(bool enabled)
    {
        if (!enabled || !File.Exists(Path.Combine(Runtime.ModDirectory, MotionPath))) return null;
        var material = new ShaderMaterial { Shader = MotionShader.Value };
        material.SetShaderParameter("motion_mask", Runtime.Texture(MotionPath));
        return material;
    }

    internal static void Apply(Control background)
    {
        foreach (var child in background.GetChildren().OfType<CanvasItem>())
            child.Hide();

        var art = background.GetNodeOrNull<TextureRect>(NodeName);
        if (art is null)
        {
            var currentArt = File.Exists(Path.Combine(Runtime.ModDirectory, TexturePath));
            art = new TextureRect
            {
                Name = NodeName,
                Texture = Runtime.Texture(currentArt ? TexturePath : LegacyTexturePath),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = Control.MouseFilterEnum.Ignore,
                Material = CreateMotion(currentArt)
            };
            FrameToViewport(background, art);
            background.AddChild(art);
        }
        art.Show();
    }

    private static void FrameToViewport(Control background, TextureRect art)
    {
        SceneTree? tree = null;
        void Fit()
        {
            if (!art.IsVisibleInTree()) return;
            var transform = background.GetGlobalTransformWithCanvas();
            if (Mathf.IsZeroApprox(transform.Determinant())) return;
            // The native animated-background control overscans the viewport. Fit the
            // illustration to the visible area while keeping it under the native Dread filter.
            var bounds = transform.AffineInverse() * background.GetViewportRect();
            if (!art.Position.IsEqualApprox(bounds.Position)) art.Position = bounds.Position;
            if (!art.Size.IsEqualApprox(bounds.Size)) art.Size = bounds.Size;
        }

        art.TreeEntered += () =>
        {
            tree = art.GetTree();
            tree.ProcessFrame += Fit;
            Fit();
        };
        art.TreeExiting += () =>
        {
            if (tree is not null) tree.ProcessFrame -= Fit;
            tree = null;
        };
    }
}

[HarmonyPatch]
internal static class HeirRandomSelectionBackground
{
    internal static MethodBase[] RevealMethods()
    {
        return new[] { typeof(NCharacterSelectScreen), HeirBlitzBackground.ScreenType }.OfType<Type>()
            .Select(screen => AccessTools.Method(screen, "DoRandomCharacterChange", [typeof(Player)]))
            .OfType<MethodBase>().ToArray();
    }
    private static IEnumerable<MethodBase> TargetMethods() => RevealMethods();

    private static bool Prefix(Player __0, Control ____bgContainer, ref Task __result)
    {
        if (__0.Character is not HeirCharacter heir) return true;

        // The native reveal looks up the character's packed scene, which falls back to Ironclad for the Heir.
        Reveal(heir, ____bgContainer);
        __result = Cmd.Wait(1, false);
        return false;
    }

    internal static void Reveal(HeirCharacter heir, Control background)
    {
        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short, 90);
        SfxCmd.Play(heir.CharacterSelectSfx);
        HeirSelectionBackground.Apply(background);
    }
}

[HarmonyPatch]
internal static class HeirRegularRandomBackground
{
    internal static readonly MethodInfo? Selection = AccessTools.Method(typeof(NCharacterSelectScreen),
        "OnLocalCharacterChangedForRandom", [typeof(CharacterModel)]);

    private static MethodBase? TargetMethod() => Selection;

    private static bool Prefix(CharacterModel __0, Control ____bgContainer, ref bool ____delayEmbarkForCharacterSelect)
    {
        if (__0 is not HeirCharacter heir) return true;
        HeirRandomSelectionBackground.Reveal(heir, ____bgContainer);
        ____delayEmbarkForCharacterSelect = true;
        return false;
    }
}

[HarmonyPatch]
internal static class HeirBlitzBackground
{
    internal static readonly Type? ScreenType = typeof(CharacterModel).Assembly
        .GetType("MegaCrit.Sts2.Core.Nodes.Screens.Blitz.NBlitzScreen");
    internal static readonly MethodInfo? Selection = ScreenType == null ? null :
        AccessTools.Method(ScreenType, "SelectCharacter", [typeof(NCharacterSelectButton)]);

    private static MethodBase? TargetMethod() => Selection;

    private static void Postfix(Control __instance, NCharacterSelectButton __0, Control ____bgContainer, Control ____backButton)
    {
        var showsHeir = __0.Character is HeirCharacter;
        ManorUi.AttachMode(__instance, ____backButton, showsHeir);
        if (showsHeir && !__0.IsLocked)
            HeirSelectionBackground.Apply(____bgContainer);
    }
}

[HarmonyPatch]
internal static class HeirDreadBackground
{
    internal static readonly Type? ScreenType = typeof(CharacterModel).Assembly
        .GetType("MegaCrit.Sts2.Core.Nodes.Screens.Dread.NDreadScreen");
    private static readonly Type? RotatingCharacter = typeof(CharacterModel).Assembly
        .GetType("MegaCrit.Sts2.Core.Models.Characters.RotatingCharacter");
    internal static readonly MethodInfo? SetVisuals = ScreenType == null ? null :
        AccessTools.Method(ScreenType, "SetSelectedCharacterVisuals", [typeof(CharacterModel)]);

    private static MethodBase? TargetMethod() => SetVisuals;

    private static void Postfix(Control __instance, CharacterModel __0, Control ____bgContainer, Control ____backButton,
        CharacterModel? ____rotatingDisplayCharacterOverride, CharacterModel? ____rotatingCharacter)
    {
        // During a rotation, the button represents the character currently shown in the preview.
        var displayed = __0.GetType() == RotatingCharacter
            ? ____rotatingDisplayCharacterOverride ?? ____rotatingCharacter ?? __0
            : __0;
        var showsHeir = displayed is HeirCharacter;
        ManorUi.AttachMode(__instance, ____backButton, showsHeir);
        if (showsHeir)
            HeirSelectionBackground.Apply(____bgContainer);
    }
}

// Native characters tune the Dread screen's name color and grayscaled background (#228). These
// members exist only on branches with Dread mode, so the getters are patched rather than overridden.
[HarmonyPatch]
internal static class HeirDreadColors
{
    private static readonly string[] Members = ["DreadNameColor", "DreadBgBrightness", "DreadBgContrast"];
    internal static MethodBase[] Getters => Members.Select(m => AccessTools.PropertyGetter(typeof(CharacterModel), m)).OfType<MethodBase>().ToArray();
    private static IEnumerable<MethodBase> TargetMethods() => Getters;
    // The Heir's gold title color at the native names' C0 alpha. The Heir scene is lighter than
    // the native paintings, so it is dimmed a little more than the 0.7 default.
    private static void Postfix(CharacterModel __instance, MethodBase __originalMethod, ref object __result)
    {
        if (__instance is not HeirCharacter) return;
        __result = __originalMethod.Name switch {
            "get_DreadNameColor" => new Color("C4A464C0"),
            "get_DreadBgBrightness" => 0.6f,
            _ => 1.15f };
    }
}
