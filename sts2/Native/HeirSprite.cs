using Godot;
using System.Text.Json;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;

namespace SpireLegacy;

/// <summary>Skinned ambient motion and authored frame strips for gameplay actions.</summary>
public partial class HeirSprite : AnimatedSprite2D
{
    public string ClassId { get; private set; } = "knight";
    public List<string> Events { get; } = new();
    private static readonly Dictionary<string,int[]> Poses = new()
    {
        ["idle"] = [0,1,2,3], ["attack"] = [4,5,6,7],
        ["skill"] = [8], ["power"] = [8], ["hurt"] = [9], ["dead"] = [10], ["victory"] = [11]
    };
    /// <summary>True when the class has its own authored power-up strip (#240); otherwise "power" reuses the cast frames.</summary>
    public bool HasPowerStrip { get; private set; }
    private int cell;
    private int[] feet = [], insets = [], deathFeet = [];
    private readonly Dictionary<string, Vector2[]> authoredOffsets = new(StringComparer.Ordinal);
    private int deathCell;
    private float deathScale = 1;
    private Vector2 normalScale;
    private bool facingLeft;
    // Tween motion (#212) layered over the frames: Position plus a scale multiplier, so trait size and facing stay intact.
    private Vector2 motionScale = Vector2.One;
    private Tween? motion;
    private HeirRig? rig;
    private HeirRig? victoryRig;
    private readonly ulong breathStart = Time.GetTicksMsec();
    private ulong idleStart;
    private ulong victoryStart;
    private Vector2? attackTarget;
    private bool attackFacingLeft;
    private Node2D? projectile;
    private float attackSpeed = 1f;
    internal bool Wounded { get; set; }
    internal float WoundedWeight { get; private set; }
    internal int RigBoneCount => rig?.BoneCount ?? 0;
    internal float RigGestureAngle => rig?.GestureAngle ?? 0;
    internal bool ShowsRig => rig?.Visible == true || victoryRig?.Visible == true;
    internal float VictoryClothAngle => victoryRig?.Visible == true ? victoryRig.ClothAngle : 0;
    public string LastMotion { get; private set; } = "";
    public List<string> Motions { get; } = new();
    public List<int> DeathFrames { get; } = new();
    internal bool HasAuthoredIdle => authoredOffsets.ContainsKey("idle");
    internal int AttackContactFrame => ClassId == "knight" && authoredOffsets.ContainsKey("attack") ? 3 : 2;
    private const string AppearanceShader = """
        shader_type canvas_item;
        uniform bool hidden_strip = false;
        uniform bool gray = false;
        uniform float damage_flash = 0.0;
        uniform float wounded = 0.0;
        uniform float foot_line = 0.0;
        void vertex() {
            float rise = max(0.0, foot_line - VERTEX.y);
            // The whole drawing leans together. The soles and weapon contours stay intact.
            VERTEX += vec2(rise * 0.08, rise * 0.025) * wounded;
        }
        void fragment() {
            vec4 color = COLOR;
            if (hidden_strip || color.a < 0.06) { discard; }
            if (gray) { color.rgb = vec3(dot(color.rgb, vec3(0.299, 0.587, 0.114))); }
            color.rgb = mix(color.rgb, vec3(1.0, 0.2, 0.2), damage_flash * 0.7);
            COLOR = color;
        }
        """;
    private static readonly Lazy<Shader> SharedShader = new(() => new Shader { Code = AppearanceShader });
    private readonly ShaderMaterial material = new() { Shader = SharedShader.Value };
    private ShaderMaterial? rigMaterial;
    private ShaderMaterial? victoryMaterial;
    private bool gray;
    private float damageFlash;

    public static HeirSprite Create(string classId, float size) => Create(classId, size, true);

    internal static HeirSprite Create(string classId, float size, bool useAuthoredFrames, bool useRig = true)
    {
        var art = Design.Get("character_art",classId);
        var sprite = new HeirSprite { ClassId = classId, Centered = false, TextureFilter = TextureFilterEnum.Linear };
        sprite.Material = sprite.material;
        sprite.cell = art.Number("cell");
        sprite.feet = art.Json.GetProperty("feet").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        sprite.insets = art.Json.GetProperty("insets").EnumerateArray().Select(v => v.GetInt32()).ToArray();
        sprite.normalScale = Vector2.One * (230f / art.Number("height") * size);
        sprite.Scale = sprite.normalScale;
        var atlas = Runtime.Texture(art.Text("path"));
        var regions = art.Json.GetProperty("regions").EnumerateArray().Select(row => row.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToArray();
        Texture2D? deathAtlas = null; int[][] deathRegions = [];
        if (art.Json.TryGetProperty("death",out var death) && death.ValueKind == JsonValueKind.Object)
        {
            deathAtlas = Runtime.Texture(death.GetProperty("path").GetString()!);
            deathRegions = death.GetProperty("regions").EnumerateArray().Select(row => row.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToArray();
            sprite.deathFeet = death.GetProperty("feet").EnumerateArray().Select(v => v.GetInt32()).ToArray();
            sprite.deathCell = death.GetProperty("cell").GetInt32();
            sprite.deathScale = (float)art.Number("height") / death.GetProperty("height").GetInt32();
        }
        var frames = new SpriteFrames(); frames.RemoveAnimation("default");
        var sequences = Design.Rows("character_anim").Where(row => useAuthoredFrames && row.Text("classId") == classId)
            .ToDictionary(row => row.Text("state"));
        if (useRig && sequences.TryGetValue("idle", out var idle))
        {
            var skinMaterial = new ShaderMaterial { Shader = SharedShader.Value };
            var foot = idle.Json.GetProperty("feet")[0].GetInt32();
            sprite.rig = HeirRig.Create(classId, Runtime.Texture(idle.Text("path")), foot, skinMaterial);
            if (sprite.rig is { } skin)
            {
                sprite.rigMaterial = skinMaterial;
                skinMaterial.SetShaderParameter("foot_line", (float)foot);
                sprite.AddChild(skin);
            }
            else skinMaterial.Dispose();
        }
        foreach (var (pose,indices) in Poses)
        {
            frames.AddAnimation(pose);
            var state = pose switch { "skill" => "cast", "dead" => "die", _ => pose };
            frames.SetAnimationLoop(pose,pose == "idle");
            if (pose == "power") { sprite.HasPowerStrip = sequences.ContainsKey("power"); if (!sprite.HasPowerStrip) state = "cast"; }
            if (sequences.TryGetValue(state, out var sequence))
            {
                var strip = Runtime.Texture(sequence.Text("path"));
                frames.SetAnimationSpeed(pose, sequence.Number("fps"));
                var offsets = sequence.Json.GetProperty("feet").EnumerateArray()
                    .Select(foot => new Vector2(-sprite.cell / 2f, -foot.GetInt32())).ToArray();
                sprite.authoredOffsets.Add(pose, offsets);
                for (var index = 0; index < offsets.Length; index++)
                {
                    var hold = pose == "victory" && sprite.rig is null && index >= offsets.Length - 2;
                    frames.AddFrame(pose, new AtlasTexture { Atlas = strip, Region = new Rect2(index * sprite.cell, 0, sprite.cell, sprite.cell) }, hold ? 4f : 1f);
                }
                continue;
            }
            frames.SetAnimationSpeed(pose,pose switch { "idle" => 4, "attack" => 10, "skill" or "power" => 2.5, "hurt" => 4, "dead" when deathAtlas != null => 5, _ => 1 });
            var customDeath = pose == "dead" && deathAtlas != null;
            foreach (var index in customDeath ? Enumerable.Range(0,deathRegions.Length) : indices)
            {
                var rect = customDeath ? deathRegions[index] : regions[index];
                frames.AddFrame(pose,new AtlasTexture { Atlas = customDeath ? deathAtlas : atlas, Region = new Rect2(rect[0],rect[1],rect[2],rect[3]) });
            }
        }
        sprite.SpriteFrames = frames;
        sprite.FrameChanged += sprite.AlignFeet;
        sprite.FrameChanged += sprite.ReleaseProjectile;
        sprite.AnimationChanged += sprite.AlignFeet;
        sprite.AnimationFinished += sprite.FinishPose;
        // Mod-created nodes connect explicitly because they have no attached Godot script.
        sprite.TreeEntered += () => sprite.GetTree().ProcessFrame += sprite.UpdatePresentation;
        sprite.TreeExiting += () => sprite.GetTree().ProcessFrame -= sprite.UpdatePresentation;
        sprite.PlayPose("idle");
        return sprite;
    }
    private void FinishPose()
    {
        if (Animation == "dead") return;
        if (Animation != "victory")
        {
            PlayPose("idle");
            return;
        }
        if (!authoredOffsets.TryGetValue("victory", out var victory)) return;
        if (rig is not null && SpriteFrames.GetFrameTexture("victory", Frame) is AtlasTexture atlas)
        {
            if (victoryRig is null)
            {
                var foot = -(int)victory[Frame].Y;
                var skinMaterial = new ShaderMaterial { Shader = SharedShader.Value };
                skinMaterial.SetShaderParameter("gray", gray);
                skinMaterial.SetShaderParameter("damage_flash", damageFlash);
                victoryRig = HeirRig.Create(ClassId, atlas.Atlas, foot, skinMaterial, Frame);
                if (victoryRig is { } skin)
                {
                    victoryMaterial = skinMaterial;
                    AddChild(skin);
                }
                else skinMaterial.Dispose();
            }
            if (victoryRig is not null)
            {
                victoryStart = Time.GetTicksMsec();
                victoryRig.Visible = true;
                material.SetShaderParameter("hidden_strip", true);
                return;
            }
        }
        Play("victory");
        SetFrameAndProgress(victory.Length - 2, 0);
    }

    private void UpdatePresentation()
    {
        if (!IsVisibleInTree()) return;
        var target = Wounded && Animation == "idle" ? 1f : 0f;
        var weight = Mathf.MoveToward(WoundedWeight, target, (float)GetProcessDeltaTime() * 7f);
        if (weight != WoundedWeight)
        {
            WoundedWeight = weight;
            material.SetShaderParameter("wounded", weight);
            rigMaterial?.SetShaderParameter("wounded", weight);
        }
        var now = Time.GetTicksMsec();
        if (victoryRig?.IsVisibleInTree() == true)
        {
            var elapsed = now - victoryStart;
            var blend = Mathf.SmoothStep(0f, 1f, Math.Min(1f, elapsed / 240f));
            victoryRig.AnimateVictory(elapsed / 1260f, blend);
            return;
        }
        if (rig is null || !rig.IsVisibleInTree()) return;
        var phase = (now - breathStart) / 1650f;
        var idleWeight = Mathf.SmoothStep(0f, 1f, Math.Min(1f, (now - idleStart) / 125f));
        rig.Animate(phase, idleWeight);
    }

    public void SetGray(bool gray)
    {
        this.gray = gray;
        material.SetShaderParameter("gray", gray);
        rigMaterial?.SetShaderParameter("gray", gray);
        victoryMaterial?.SetShaderParameter("gray", gray);
    }
    public void SetFacingLeft(bool left)
    {
        if (left == facingLeft) return;
        facingLeft = left;
        AlignFeet();
    }
    public void SetDamageFlash(float amount)
    {
        damageFlash = amount;
        material.SetShaderParameter("damage_flash", amount);
        rigMaterial?.SetShaderParameter("damage_flash", amount);
        victoryMaterial?.SetShaderParameter("damage_flash", amount);
    }
    public void PlayPose(string pose, Vector2? target = null)
    {
        // A card aimed at the opposite arm can start while the previous
        // attack is still recovering. The native trigger has no target.
        var redirectAttack = pose == "attack" && Animation == pose && target.HasValue &&
            facingLeft != attackFacingLeft;
        if (!Poses.ContainsKey(pose) || (Animation == "dead" && pose != "idle") ||
            (Animation == pose && (IsPlaying() || pose == "victory") && !redirectAttack)) return;
        // A Power's own play starts the power-up; a Cast trigger during it must not mask it (#240).
        if (pose == "skill" && Animation == "power" && IsPlaying()) return;
        Events.Add(pose);
        if (Events.Count > 24) Events.RemoveAt(0);
        attackTarget = target;
        if (pose == "attack") attackFacingLeft = facingLeft;
        if (pose == "dead" && IsInstanceValid(projectile)) projectile!.QueueFree();
        victoryRig?.Hide();
        if (rig is not null)
        {
            // Keep the windup, impact silhouette and collapse from the hand-sequenced
            // strips. A bent idle drawing cannot reproduce their changes in silhouette.
            rig.Visible = pose == "idle";
            if (rig.Visible) idleStart = Time.GetTicksMsec();
            material.SetShaderParameter("hidden_strip", rig.Visible);
        }
        attackSpeed = pose == "attack" && SaveManager.Instance.PrefsSave.FastMode == FastModeType.Fast ? 2f : 1f;
        Play(pose, attackSpeed);
        if (redirectAttack) SetFrameAndProgress(0, 0);
        AlignFeet();
        Move(pose);
        UpdatePresentation();
    }

    private void ReleaseProjectile()
    {
        if (Animation != "attack" || Frame != 2 || !authoredOffsets.ContainsKey("attack") ||
            ClassId == "knight" || !IsInsideTree()) return;

        var ranger = ClassId == "ranger";
        var forward = facingLeft ? -1f : 1f;
        var origin = ToGlobal(ranger ? new(98, -111) : new(148, -132));
        var target = attackTarget ?? (origin + new Vector2(forward * 180, 0));
        var travel = target - origin;
        if (travel.LengthSquared() < 100) return;

        var shot = new Node2D { Name = "HeirAttackProjectile", ZIndex = 50 };
        // A sibling keeps its flight independent of the actor's recoil and the strip's facing.
        GetParent().AddChild(shot);
        shot.GlobalPosition = origin;
        shot.GlobalRotation = travel.Angle();
        projectile = shot;
        void Shape(string color, Vector2[] outline)
            => shot.AddChild(new Polygon2D { Color = new(color), Polygon = outline, Antialiased = true });
        if (ranger)
        {
            Shape("FFD99388", [new(-112,0),new(-36,-5),new(-14,0),new(-36,5)]);
            Shape("302020", [new(-74,-10),new(-55,-4),new(-10,-4),new(-12,-12),new(13,0),new(-12,12),new(-10,4),new(-55,4),new(-74,10),new(-69,0)]);
            Shape("E4A660", [new(-68,-2),new(0,-2),new(0,2),new(-68,2)]);
            Shape("E4DDC9", [new(-71,-7),new(-57,-2),new(-57,2),new(-71,7),new(-66,0)]);
            Shape("9FA1B0", [new(-8,-8),new(8,0),new(-8,8),new(-5,0)]);
            Shape("FFF0D5", [new(-8,-8),new(8,0),new(-5,0)]);
        }
        else
        {
            Shape("52D9FF98", [new(-107,0),new(-48,-11),new(-12,-7),new(1,0),new(-12,7),new(-48,11)]);
            Shape("26305A", [new(-62,0),new(-22,-7),new(-8,-16),new(8,-13),new(19,0),new(8,13),new(-8,16),new(-22,7)]);
            Shape("52E0FF", [new(-55,0),new(-20,-5),new(-7,-12),new(6,-10),new(15,0),new(6,10),new(-7,12),new(-20,5)]);
            Shape("E9FFFF", [new(-32,0),new(-6,-8),new(6,-6),new(11,0),new(3,6),new(-7,8)]);
        }

        var flight = shot.CreateTween().SetSpeedScale(attackSpeed);
        flight.TweenProperty(shot, "global_position", origin + travel, HeirCharacter.ProjectileFlightTime);
        flight.Parallel().TweenProperty(shot, "modulate:a", .55f, .04f).SetDelay(HeirCharacter.ProjectileFlightTime - .04f);
        flight.TweenCallback(Callable.From(shot.QueueFree));
    }
    private void SetMotion(Vector2 offset, Vector2 scale) { Position = offset; motionScale = scale; AlignFeet(); }
    private void Move(string pose)
    {
        motion?.Kill(); motion = null; SelfModulate = Colors.White;
        if (pose == "dead")
        {
            LastMotion = "";
            var fromPosition = Position;
            var fromScale = motionScale;
            motion = CreateTween();
            motion.TweenMethod(Callable.From<float>(t => SetMotion(fromPosition.Lerp(Vector2.Zero, t), fromScale.Lerp(Vector2.One, t))), 0f, 1f, .1f);
            return;
        }
        SetMotion(Vector2.Zero, Vector2.One);
        LastMotion = pose is "attack" or "hurt" or "skill" or "power" ? pose : "";
        if (LastMotion == "") return;
        Motions.Add(pose); if (Motions.Count > 24) Motions.RemoveAt(0);
        var forward = facingLeft ? -1f : 1f;
        var tween = motion = CreateTween().SetSpeedScale(attackSpeed);
        (Vector2 offset, Vector2 scale) at = (Vector2.Zero, Vector2.One);
        MethodTweener Step(Vector2 offset, Vector2 scale, float seconds, Tween.TransitionType transition)
        {
            var from = at; at = (offset, scale);
            return tween.TweenMethod(Callable.From<float>(t => SetMotion(from.offset.Lerp(offset, t), from.scale.Lerp(scale, t))), 0f, 1f, seconds).SetTrans(transition).SetEase(Tween.EaseType.Out);
        }
        switch (pose)
        {
            case "attack": // Knight reaches full extension on frame 3. Ranged classes release on frame 2.
                Step(new(-8 * forward, 0), new(.97f, 1.03f), .08f, Tween.TransitionType.Sine);
                var knight = ClassId == "knight";
                Step(new((knight ? 38 : 27) * forward, 0), new(1.04f, .97f),
                    knight ? HeirCharacter.KnightImpactTime - .08f : .12f, Tween.TransitionType.Cubic);
                tween.TweenInterval(.04f);
                Step(Vector2.Zero, Vector2.One, .22f, Tween.TransitionType.Quad);
                break;
            case "hurt": // knocked back away from the enemy, then settle
                Step(new(-22 * forward, 0), new(1.05f, .95f), .06f, Tween.TransitionType.Expo);
                Step(Vector2.Zero, Vector2.One, .28f, Tween.TransitionType.Back);
                break;
            case "power": // power-up: crouch, rise with a strong glow, hold, settle
                Step(new(0, 6), new(1.1f, .9f), .1f, Tween.TransitionType.Sine);
                tween.Parallel().TweenProperty(this, "self_modulate", new Color(1.7f, 1.6f, 1.35f), .14f);
                Step(Vector2.Zero, new(.97f, 1.025f), .14f, Tween.TransitionType.Expo);
                tween.TweenInterval(.12f);
                Step(Vector2.Zero, Vector2.One, .24f, Tween.TransitionType.Back);
                tween.Parallel().TweenProperty(this, "self_modulate", Colors.White, .4f);
                break;
            default: // cast: squash with a glow, stretch, settle
                Step(Vector2.Zero, new(1.08f, .92f), .08f, Tween.TransitionType.Sine);
                tween.Parallel().TweenProperty(this, "self_modulate", new Color(1.45f, 1.4f, 1.25f), .1f);
                Step(Vector2.Zero, new(.95f, 1.07f), .1f, Tween.TransitionType.Sine);
                Step(Vector2.Zero, Vector2.One, .16f, Tween.TransitionType.Back);
                tween.Parallel().TweenProperty(this, "self_modulate", Colors.White, .3f);
                break;
        }
    }
    private void AlignFeet()
    {
        if (Animation == "dead" && !DeathFrames.Contains(Frame)) DeathFrames.Add(Frame);
        if (authoredOffsets.TryGetValue(Animation.ToString(), out var offsets))
        {
            Scale = normalScale * motionScale * new Vector2(facingLeft ? -1 : 1, 1);
            Offset = offsets[Math.Clamp(Frame, 0, offsets.Length - 1)];
            return;
        }
        if (Animation == "dead")
        {
            if (deathFeet.Length > 0)
            {
                Scale = normalScale * deathScale * motionScale * new Vector2(facingLeft?-1:1,1);
                Offset = new Vector2(-deathCell / 2f,-deathFeet[Math.Clamp(Frame,0,deathFeet.Length-1)]);
                return;
            }
        }
        Scale = normalScale * motionScale * new Vector2(facingLeft?-1:1,1);
        if (!Poses.TryGetValue(Animation.ToString(),out var indices) || feet.Length == 0) return;
        var index = indices[Math.Clamp(Frame,0,indices.Length - 1)];
        Offset = new Vector2(-cell / 2f + insets[index],-feet[index]);
    }
}
