using Godot;

namespace SpireLegacy;

/// <summary>Colorblind (gray) and Nostalgic (sepia) recolor the whole screen while the local heir's run screen is open.</summary>
public static class ScreenFilter
{
    // Above the game's own UI layers, so tooltips, the top bar and the map are filtered too.
    private const int LayerIndex = 128;
    private const string Code = "shader_type canvas_item; uniform sampler2D screen : hint_screen_texture, filter_linear; uniform int mode = 1; "
        + "void fragment() { vec3 c = texture(screen, SCREEN_UV).rgb; float g = dot(c, vec3(0.299,0.587,0.114)); "
        + "COLOR = vec4(mode == 2 ? min(vec3(dot(c,vec3(0.393,0.769,0.189)), dot(c,vec3(0.349,0.686,0.168)), dot(c,vec3(0.272,0.534,0.131))), vec3(1.0)) : vec3(g), 1.0); }";
    private static CanvasLayer? layer;
    private static ShaderMaterial? material;
    /// <summary>"none", "gray" or "sepia". Sepia wins when an heir has both traits.</summary>
    public static string Mode { get; private set; } = "none";

    public static void Update()
    {
        // The run state outlives an abandoned run, so the run screen decides whether a filter belongs.
        var player = MegaCrit.Sts2.Core.Nodes.NRun.Instance == null ? null : PlayerBloodlines.LocalPlayer;
        var traits = player == null ? null : PlayerBloodlines.Traits(player);
        var mode = traits == null ? "none" : traits.Has("sepia") ? "sepia" : traits.Has("gray") ? "gray" : "none";
        if (layer != null && !GodotObject.IsInstanceValid(layer)) layer = null;
        if (mode == Mode && (mode == "none") == (layer == null)) return;
        Mode = mode;
        if (mode == "none") { layer?.QueueFree(); layer = null; return; }
        if (layer == null)
        {
            material = new ShaderMaterial { Shader = new Shader { Code = Code } };
            var rect = new ColorRect { Name = "SpireLegacyScreenFilterRect", Material = material, MouseFilter = Control.MouseFilterEnum.Ignore };
            rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            layer = new CanvasLayer { Name = "SpireLegacyScreenFilter", Layer = LayerIndex };
            layer.AddChild(rect);
            ((SceneTree)Engine.GetMainLoop()).Root.CallDeferred(Node.MethodName.AddChild, layer);
        }
        material!.SetShaderParameter("mode", mode == "sepia" ? 2 : 1);
    }

    /// <summary>Samples the rendered frame: gray needs equal channels, sepia needs r ≥ g ≥ b.</summary>
    public static object Diagnostic()
    {
        var attached = layer != null && GodotObject.IsInstanceValid(layer) && layer.IsInsideTree();
        float maxChroma = 0; var sepiaOrdered = true; var samples = 0;
        var image = ((SceneTree)Engine.GetMainLoop()).Root.GetTexture()?.GetImage();
        if (image != null)
            for (var x = 8; x < image.GetWidth(); x += image.GetWidth() / 24)
            for (var y = 8; y < image.GetHeight(); y += image.GetHeight() / 16)
            {
                var c = image.GetPixel(x, y); samples++;
                maxChroma = Math.Max(maxChroma, Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)));
                if (c.R + .02f < c.G || c.G + .02f < c.B) sepiaOrdered = false;
            }
        return new { mode = Mode, attached, layer = attached ? layer!.Layer : 0, samples, maxChroma, sepiaOrdered };
    }
}
