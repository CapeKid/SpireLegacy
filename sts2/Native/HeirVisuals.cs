using L = SpireLegacy.HeirLocalization;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Entities.Creatures;
using System.Reflection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace SpireLegacy;

public static class HeirVisuals
{
    private sealed class Actor(NCreature creature, HeirSprite sprite, Node2D standard, Polygon2D banner, Sprite2D emblemArt, Label symbol, TraitAppearance appearance)
    {
        public readonly NCreature creature = creature; public readonly HeirSprite sprite = sprite; public readonly Node2D standard = standard;
        public readonly Polygon2D banner = banner; public readonly Sprite2D emblemArt = emblemArt; public readonly Label symbol = symbol;
        public readonly TraitAppearance appearance = appearance; public int reactions, shownEmblem = -1; public Tween? wave;
        public bool HealthHidden { get; } = HiddenHeirHealth.Applies(creature.Entity.Player);
    }
    private static readonly List<Actor> actors = new();
    private const float EmblemSize = 44f;
    /// <summary>Original emblem art when icon_art has it; otherwise the emblem's glyph.</summary>
    private static Texture2D? EmblemTexture(int emblem)
    {
        var id = FamilyHeraldry.Emblem(emblem).Text("id");
        return Design.Rows("icon_art").FirstOrDefault(r => r.Text("id") == id) is { } art ? Runtime.Texture(art.Text("path")) : null;
    }
    private static void ShowEmblem(Actor actor, int emblem)
    {
        if (actor.shownEmblem == emblem) return;
        actor.shownEmblem = emblem;
        var texture = EmblemTexture(emblem);
        actor.emblemArt.Texture = texture; actor.emblemArt.Visible = texture != null;
        if (texture != null) actor.emblemArt.Scale = Vector2.One * (EmblemSize / Math.Max(texture.GetWidth(), texture.GetHeight()));
        actor.symbol.Text = FamilyHeraldry.Emblem(emblem).Text("value"); actor.symbol.Visible = texture == null;
    }
    private static readonly Vector2[] BannerShape = [new(-27,0),new(28,0),new(28,55),new(0,75),new(-27,55)];
    /// <summary>A standalone copy of the in-combat family standard, used by the manor's banner preview.</summary>
    public static Node2D BannerPreview(int banner,int emblem)
    {
        var root = new Node2D { Name = "FamilyBannerPreview" };
        var flag = new Polygon2D { Name = "FamilyBanner", Polygon = BannerShape, Color = ManorUi.BannerColorFor(banner) };
        root.AddChild(flag);
        flag.AddChild(new Line2D { Points = [..BannerShape, BannerShape[0]], Width = 2, DefaultColor = new(0,0,0,.6f) });
        root.AddChild(new Line2D { Name = "BannerRod", Points = [new(-34,0),new(34,0)], Width = 5, DefaultColor = new("6B4A2B") });
        if (EmblemTexture(emblem) is { } texture)
            flag.AddChild(new Sprite2D { Name = "FamilyEmblem", Texture = texture, Position = new(0,30), Scale = Vector2.One * (EmblemSize / Math.Max(texture.GetWidth(), texture.GetHeight())) });
        else
        {
            var symbol = new Label { Text = FamilyHeraldry.Emblem(emblem).Text("value"), Position = new(-21,9), MouseFilter = Control.MouseFilterEnum.Ignore };
            symbol.AddThemeFontSizeOverride("font_size",32); flag.AddChild(symbol);
        }
        return root;
    }
    public static void Initialize() => ((SceneTree)Engine.GetMainLoop()).ProcessFrame += Update;
    public static void Shutdown()=>((SceneTree)Engine.GetMainLoop()).ProcessFrame-=Update;
    public static void AttachRoomPortrait(Node2D visual,MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        foreach(var child in visual.GetChildren().OfType<Node2D>().Where(n=>n.GetClass()=="SpineSprite"))child.Visible=false;
        if (visual.GetNodeOrNull<Node>("SpireLegacyRoomHeir") != null) return;
        // Native rest-site roots shrink large Spine art; compensate for our smaller atlas.
        var factor = PlayerBloodlines.Traits(player).Traits.Aggregate(1f,(value,row)=>value * row.Json.GetProperty("scale").GetSingle());
        var roomSize = (visual is MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteCharacter ? 3.6f : 1.4f) * factor;
        var portrait = HeirSprite.Create(PlayerBloodlines.Heir(player).classId, roomSize);
        portrait.Name = "SpireLegacyRoomHeir"; portrait.Modulate = Colors.White;
        portrait.SetMeta("spirelegacy_owner",player.NetId);
        visual.AddChild(portrait);
        HeirRoomMotion.Attach(visual,portrait,visual is MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteCharacter);
        TraitAppearance.Attach(visual,portrait,roomSize,PlayerBloodlines.Heir(player));
    }
    public static void Attach(NCreature creature)
    {
        if (creature.Entity.Player?.Character is not HeirCharacter) return;
        var player=creature.Entity.Player!;
        var visuals = creature.Visuals;
        HideNativeBody(visuals);
        if (visuals.GetNodeOrNull<Node>("SpireLegacyHeir") != null) return;
        var factor = PlayerBloodlines.Traits(player).Traits.Aggregate(1f,(value,row)=>value * row.Json.GetProperty("scale").GetSingle());
        var sprite = HeirSprite.Create(PlayerBloodlines.Heir(player).classId, factor);
        sprite.Name = "SpireLegacyHeir";
        visuals.AddChild(sprite);
        if (factor != 1) ScaleBounds(creature, factor);
        // Pivot at the top of the pole so reactions swing the standard like cloth.
        // Keep the default ZIndex: a raised one draws over the native fade-out transition.
        var standard = new Node2D { Name = "FamilyStandard", Position = new(-163,-210) };
        visuals.AddChild(standard);
        var banner = new Polygon2D { Name = "FamilyBanner", Polygon = BannerShape, Color = ManorUi.BannerColorFor(Banner(player)) };
        standard.AddChild(banner);
        var emblemArt = new Sprite2D { Name = "FamilyEmblem", Position = new(0,30) };
        banner.AddChild(emblemArt);
        var symbol = new Label { Position = new(-21,9), MouseFilter = Control.MouseFilterEnum.Ignore };
        symbol.AddThemeFontSizeOverride("font_size",32); banner.AddChild(symbol);
        var actor = new Actor(creature,sprite,standard,banner,emblemArt,symbol,TraitAppearance.Attach(visuals,sprite,factor,PlayerBloodlines.Heir(player)));
        visuals.MoveChild(standard,-1); // Tree order keeps the standard above the heir and trait effects.
        ShowEmblem(actor,Emblem(player)); actors.Add(actor);
    }

    internal static void HideNativeBody(NCreatureVisuals visuals)
    {
        visuals.Body.Hide();
        visuals.GetNodeOrNull<Node2D>("%PhobiaModeVisuals")?.Hide();
    }
    internal static int Banner(MegaCrit.Sts2.Core.Entities.Players.Player player)=>PlayerBloodlines.State(player) is {coop:true} run?run.banner:Runtime.Profile.banner;
    internal static int Emblem(MegaCrit.Sts2.Core.Entities.Players.Player player)=>PlayerBloodlines.State(player) is {coop:true} run?run.emblem:Runtime.Profile.emblem;
    /// <summary>Banner cards wave and brighten their owner's standard.</summary>
    public static void BannerReaction(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        foreach (var actor in actors.Where(a => GodotObject.IsInstanceValid(a.standard) && a.creature.Entity == creature))
        {
            actor.reactions++; actor.wave?.Kill();
            var standard = actor.standard; standard.Rotation = 0; standard.Scale = Vector2.One; standard.Modulate = Colors.White;
            var wave = actor.wave = standard.CreateTween();
            wave.TweenProperty(standard,"scale",Vector2.One*1.3f,.12f);
            wave.Parallel().TweenProperty(standard,"modulate",new Color(1.8f,1.8f,1.8f),.12f);
            wave.TweenProperty(standard,"rotation",.22f,.12f);
            wave.TweenProperty(standard,"rotation",-.16f,.16f);
            wave.TweenProperty(standard,"rotation",0f,.14f);
            wave.Parallel().TweenProperty(standard,"scale",Vector2.One,.3f);
            wave.Parallel().TweenProperty(standard,"modulate",Colors.White,.3f);
        }
    }
    private static void SyncFacing(Actor actor, Creature? target = null)
    {
        if (actor.creature.Entity.GetPower<SurroundedPower>() is { } surrounded)
        {
            // The card hook can start the lunge before the native turn toward its target.
            var left = target?.HasPower<BackAttackLeftPower>() == true ||
                (target?.HasPower<BackAttackRightPower>() != true && surrounded.Facing == SurroundedPower.Direction.Left);
            actor.sprite.SetFacingLeft(left);
            return;
        }
        // The transform basis still contains the reflection if Godot decomposes
        // a negative X scale into a rotation and a negative Y scale.
        actor.sprite.SetFacingLeft(actor.creature.Body.Transform.X.X < 0);
    }

    public static void Animate(Creature creature, string pose, Creature? target = null)
    {
        var targetVisuals = target is null ? null : NCombatRoom.Instance?.GetCreatureNode(target)?.Visuals;
        foreach (var actor in actors.Where(a => GodotObject.IsInstanceValid(a.sprite) && a.creature.Entity == creature))
        {
            SyncFacing(actor, target);
            actor.sprite.PlayPose(pose, targetVisuals?.VfxSpawnPosition?.GlobalPosition);
        }
    }
    /// <summary>Plays a pose and samples the #212 tween every frame: peak travel, squash, glow and the resting transform afterwards.</summary>
    public static async Task<object> MotionProbe(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature, string pose, bool capture = false)
    {
        var actor = actors.Single(a => GodotObject.IsInstanceValid(a.sprite) && a.creature.Entity == creature);
        var sprite = actor.sprite; var tree = (SceneTree)Engine.GetMainLoop();
        sprite.PlayPose("idle"); await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        var rest = sprite.Scale; var restPosition = sprite.Position;
        Animate(creature, pose);
        var renderedWithRig = sprite.ShowsRig;
        var sampledFrames = new HashSet<int>();
        string? screenshot = null;
        float forward = 0, back = 0, rise = 0, minY = 1, maxY = 1, glow = 1, jointTravel = 0; var start = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - start < 900)
        {
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            var dx = (sprite.Position.X - restPosition.X) * Math.Sign(rest.X);
            forward = Math.Max(forward, dx); back = Math.Min(back, dx); rise = Math.Max(rise, restPosition.Y - sprite.Position.Y);
            var ratio = sprite.Scale.Y / rest.Y; minY = Math.Min(minY, ratio); maxY = Math.Max(maxY, ratio);
            glow = Math.Max(glow, sprite.SelfModulate.R);
            if (sprite.Animation == pose) sampledFrames.Add(sprite.Frame);
            if (capture && screenshot is null && pose == "attack" && sprite.Animation == pose && sprite.Frame == sprite.AttackContactFrame)
            {
                await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = tree.Root.GetTexture().GetImage();
                screenshot = Path.Combine(Runtime.DataDirectory, $"{sprite.ClassId}-attack-impact.png");
                if (image.SavePng(screenshot) != Error.Ok) throw new IOException("Could not capture the Heir attack.");
            }
            jointTravel = Math.Max(jointTravel, Math.Abs(sprite.RigGestureAngle));
        }
        sprite.PlayPose("idle"); await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        return new { pose, renderedWithRig, sampledFrames = sampledFrames.Count, screenshot, forward, back, rise, minY, maxY, glow, jointTravel, restScale = rest.ToString(), endScale = sprite.Scale.ToString(), restPosition = restPosition.ToString(), endPosition = sprite.Position.ToString(), endSelfModulate = sprite.SelfModulate.ToString(), tint = sprite.Modulate.ToString() };
    }
    /// <summary>Size traits scale the drawn heir, so scale the native hitbox, VFX and intent anchors about the feet to match (#217).</summary>
    private static readonly System.Reflection.MethodInfo UpdateBounds = AccessTools.Method(typeof(NCreature), "UpdateBounds", [typeof(Node)]) ?? throw new MissingMethodException("NCreature.UpdateBounds(Node)");
    private static void ScaleBounds(NCreature creature, float factor)
    {
        var visuals = creature.Visuals; var bounds = visuals.Bounds;
        var feet = new Vector2(bounds.Position.X + bounds.Size.X / 2, bounds.Position.Y + bounds.Size.Y);
        var size = bounds.Size * factor;
        bounds.Size = size; bounds.Position = feet - new Vector2(size.X / 2, size.Y);
        foreach (var marker in new Node2D[] { visuals.VfxSpawnPosition, visuals.IntentPosition })
            if (marker != null) marker.Position = feet + (marker.Position - feet) * factor;
        UpdateBounds.Invoke(creature, [visuals]);
    }
    /// <summary>#217: global rects of the drawn heir against the native hitbox, bounds, health bar and VFX anchor.</summary>
    public static object Layout() => actors.Where(a => GodotObject.IsInstanceValid(a.sprite)).Select(a => {
        static object R(Rect2 r) => new { x = r.Position.X, y = r.Position.Y, w = r.Size.X, h = r.Size.Y };
        static object P(Vector2 v) => new { x = v.X, y = v.Y };
        var s = a.sprite; var c = a.creature;
        var drawn = s.GetGlobalTransform() * new Rect2(s.Offset, s.SpriteFrames.GetFrameTexture(s.Animation, s.Frame).GetSize());
        var display = HarmonyLib.AccessTools.Field(typeof(NCreature), "_stateDisplay").GetValue(c) as Control;
        return (object)new { classId = s.ClassId, pose = s.Animation.ToString(), scale = s.Scale.ToString(), sprite = R(drawn), hitbox = R(c.Hitbox.GetGlobalRect()), bounds = R(c.Visuals.Bounds.GetGlobalRect()),
            stateDisplay = display == null ? null : R(display.GetGlobalRect()), vfx = P(c.Visuals.VfxSpawnPosition.GlobalPosition), powerVfx = P(c.PowerAppliedVfxSpawnPosition), intent = P(c.Visuals.IntentPosition.GlobalPosition),
            top = P(c.GetTopOfHitbox()), bottom = P(c.GetBottomOfHitbox()) };
    }).ToArray();
    public static void DamageFlash(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        foreach(var actor in actors.Where(a=>GodotObject.IsInstanceValid(a.sprite) && a.creature.Entity==creature))actor.appearance.DamageFlash();
    }
    public static object Diagnostic() => actors.Where(a => GodotObject.IsInstanceValid(a.sprite)).Select(a => new {
        owner=a.creature.Entity.Player!.NetId,bannerIndex=Banner(a.creature.Entity.Player!),emblemIndex=Emblem(a.creature.Entity.Player!),emblemArt=a.emblemArt.Visible,emblemText=a.symbol.Visible?a.symbol.Text:"",reactions=a.reactions,motto=PlayerBloodlines.Motto(a.creature.Entity.Player!),mottoLabel=a.banner.GetNodeOrNull("FamilyMotto")!=null,
        classId = a.sprite.ClassId, pose = a.sprite.Animation.ToString(), frame = a.sprite.Frame, hasPowerStrip = a.sprite.HasPowerStrip,
        rigBones = a.sprite.RigBoneCount, showsRig = a.sprite.ShowsRig,
        poseFrames = a.sprite.SpriteFrames.GetAnimationNames().ToDictionary(pose => pose.ToString(), pose => a.sprite.SpriteFrames.GetFrameCount(pose)),
        frames = a.sprite.SpriteFrames.GetFrameCount(a.sprite.Animation), deathFrames = a.sprite.DeathFrames.ToArray(), visible = a.sprite.IsVisibleInTree(), tint = a.sprite.Modulate.ToString(), events = a.sprite.Events.ToArray(), motion = a.sprite.LastMotion, motions = a.sprite.Motions.ToArray(), localPosition = a.sprite.Position.ToString(), selfModulate = a.sprite.SelfModulate.ToString(),
        position = a.sprite.GlobalPosition.ToString(), scale = a.sprite.Scale.ToString(), offset = a.sprite.Offset.ToString(), hp = a.creature.Entity.CurrentHp,
        bannerVisible = a.banner.IsVisibleInTree(), bannerZ = a.standard.ZIndex, standardLast = a.standard.GetIndex() == a.standard.GetParent().GetChildCount() - 1,
        bannerOpacity = a.banner.Modulate.A, symbolOpacity = a.symbol.Modulate.A
    }).ToArray();
    private static void Update()
    {
        TraitAppearance.Update();
        ScreenFilter.Update();
        actors.RemoveAll(actor => !GodotObject.IsInstanceValid(actor.creature) || !GodotObject.IsInstanceValid(actor.sprite));
        foreach (var actor in actors)
        {
            var player=actor.creature.Entity.Player!;
            HideNativeBody(actor.creature.Visuals);
            SyncFacing(actor);
            actor.sprite.Wounded = !actor.HealthHidden && actor.creature.Entity.CurrentHp <= actor.creature.Entity.MaxHp / 4m;
            if (actor.creature.Entity.IsDead) actor.sprite.PlayPose("dead");
            // Automatic death prevention can heal without sending a Revive trigger.
            // Reconcile only the stale death pose so other living animations finish.
            else if (actor.sprite.Animation == "dead") actor.sprite.PlayPose("idle");
            actor.banner.Color = ManorUi.BannerColorFor(Banner(player));
            ShowEmblem(actor,Emblem(player));
        }
    }
}

[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteCharacter),"_Ready")]
public static class HeirRestPortrait
{
    public static void Postfix(MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteCharacter __instance) {
        if(__instance.Player.Character is HeirCharacter)HeirVisuals.AttachRoomPortrait(__instance,__instance.Player);
    }
}

[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Rooms.NMerchantRoom),"_Ready")]
public static class HeirMerchantPortrait
{
    public static void Postfix(MegaCrit.Sts2.Core.Nodes.Rooms.NMerchantRoom __instance) {
        var players=(List<MegaCrit.Sts2.Core.Entities.Players.Player>)AccessTools.Field(__instance.GetType(),"_players").GetValue(__instance)!;
        for(var index=0;index<Math.Min(players.Count,__instance.PlayerVisuals.Count);index++)if(players[index].Character is HeirCharacter)HeirVisuals.AttachRoomPortrait(__instance.PlayerVisuals[index],players[index]);
    }
}

[HarmonyPatch(typeof(CharacterModel),"get_IconTexture")]
public static class HeirHistoryPortrait
{
    public static void Postfix(CharacterModel __instance,ref Texture2D __result) {
        if(__instance is HeirCharacter heir)__result=Runtime.ClassIcon(heir.ClassId);
    }
}

// Run History stores only the shared Heir character ID, so the icon getter above would show the
// family's current class. Use the completed run's own Bloodline snapshot, then its deck (#231).
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon),"LoadRun")]
public static class HeirRunHistoryIcon
{
    private static readonly AccessTools.FieldRef<MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon,TextureRect> Icon=
        AccessTools.FieldRefAccess<MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon,TextureRect>("_icon");
    public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon __instance,MegaCrit.Sts2.Core.Runs.RunHistoryPlayer player) {
        if(ClassOf(player) is not {} cls)return;
        Icon(__instance).Texture=Runtime.ClassIcon(cls);
        // The native tooltip names the shared Heir character; name the saved class instead (#241).
        var generic=ModelDb.Character<HeirCharacter>().Title.GetFormattedText();var named=ClassName(cls);
        var tips=Tips(__instance);
        for(var i=0;i<tips.Count;i++)if(tips[i] is HoverTip tip)tips[i]=Rename(tip,generic,named);
    }
    private static readonly AccessTools.FieldRef<MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon,List<IHoverTip>> Tips=
        AccessTools.FieldRefAccess<MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon,List<IHoverTip>>("_hoverTips");
    internal static string ClassName(string cls)=>Design.Get("classes",cls).Localized("name");
    internal static HoverTip Rename(HoverTip tip,string generic,string named)
    {
        object boxed=tip;
        foreach(var name in new[]{nameof(HoverTip.Title),nameof(HoverTip.Description)})
            if(AccessTools.Property(typeof(HoverTip),name) is {} prop&&prop.GetValue(boxed) is string text&&text.Contains(generic))prop.SetValue(boxed,text.Replace(generic,named));
        return (HoverTip)boxed;
    }
    internal static string? ClassOf(MegaCrit.Sts2.Core.Runs.RunHistoryPlayer player) {
        if(ModelDb.GetByIdOrNull<CharacterModel>(player.Character) is not HeirCharacter)return null;
        foreach(var relic in player.Relics){
            if(relic.Id is not {} id||ModelDb.GetByIdOrNull<RelicModel>(id) is not BloodlineRelic)continue;
            var json=relic.Props?.strings?.FirstOrDefault(p=>p.name==nameof(BloodlineRelic.FamilyRunSnapshot)).value;
            if(string.IsNullOrEmpty(json))continue;
            try{var cls=FamilySnapshot.Read(json).heir.classId;if(Known(cls))return cls;}catch(Exception){}
        }
        // Older entries without a readable snapshot: the most common class among the deck's class cards.
        return player.Deck.Select(c=>c.Id is {} id?ModelDb.GetByIdOrNull<CardModel>(id) as LegacyCard:null).OfType<LegacyCard>()
            .Select(c=>Design.Get("cards",c.Key).Text("classId")).Where(Known)
            .GroupBy(c=>c).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
    }
    private static bool Known(string cls)=>cls is "knight" or "mage" or "ranger";
}

// Run History deck list: color Heir card icons by the selected run's saved class (#241). The
// screen builds a fresh Player for the deck, whose pool follows the family's current class.
[HarmonyPatch]
public static class HeirRunHistoryDeckColor
{
    private static readonly Type Screen=typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistory);
    private static readonly Type Entry=typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NDeckHistoryEntry);
    private static readonly FieldInfo? CardImage=AccessTools.Field(Entry,"_cardImage");
    private static readonly FieldInfo? CardBack=AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.Cards.NTinyCard),"_cardBack");
    private static readonly MethodInfo? Select=AccessTools.Method(Screen,"SelectPlayer");
    private static readonly MethodInfo? Reload=AccessTools.Method(Entry,"Reload");
    internal static string? SelectedClass;
    public static bool Prepare()=>CardImage!=null&&CardBack!=null&&Select!=null&&Reload!=null;
    public static IEnumerable<MethodBase> TargetMethods()=>new MethodBase[]{Select!,Reload!};
    public static void Prefix(object __instance,MethodBase __originalMethod,object[] __args)
    {
        if(__originalMethod.Name=="SelectPlayer"&&__args.Length>0&&__args[0] is MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NRunHistoryPlayerIcon icon)
            SelectedClass=HeirRunHistoryIcon.ClassOf(icon.Player);
    }
    public static void Postfix(object __instance,MethodBase __originalMethod)
    {
        if(__originalMethod.Name!="Reload"||__instance is not MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NDeckHistoryEntry entry)return;
        if(entry.Card is not {Owner.Character: HeirCharacter} card||card.Pool is not FamilyCardPool)return;
        if(CardImage!.GetValue(entry) is Node image&&CardBack!.GetValue(image) is TextureRect back)back.Modulate=Tint(SelectedClass);
    }
    // Unknown class: the generic Heir gold.
    internal static Color Tint(string? cls)=>cls is null?new("C4A464"):HeirPresentation.Accent(cls);
}

// Co-op teammate card count: the tiny card takes its pool's DeckEntryCardColor, which is the same
// gold for every family pool. Tint it with that teammate's own class accent instead (#247).
[HarmonyPatch]
public static class HeirTeammateCardCount
{
    private static readonly Type State=typeof(MegaCrit.Sts2.Core.Nodes.Multiplayer.NMultiplayerPlayerState);
    private static readonly FieldInfo? CardImage=AccessTools.Field(State,"_cardImage");
    private static readonly FieldInfo? CardBack=AccessTools.Field(typeof(MegaCrit.Sts2.Core.Nodes.Cards.NTinyCard),"_cardBack");
    public static bool Prepare()=>CardImage!=null&&CardBack!=null;
    public static MethodBase TargetMethod()=>AccessTools.Method(State,"_Ready");
    public static void Postfix(MegaCrit.Sts2.Core.Nodes.Multiplayer.NMultiplayerPlayerState __instance)
    {
        if(Back(__instance) is {} back&&__instance.Player is {Character: HeirCharacter} player)back.Modulate=HeirPresentation.Accent(HeirPresentation.ClassFor(player));
    }
    internal static TextureRect? Back(MegaCrit.Sts2.Core.Nodes.Multiplayer.NMultiplayerPlayerState state)=>
        CardImage?.GetValue(state) is Node image&&CardBack?.GetValue(image) is TextureRect back?back:null;
    // Test oracle: every teammate panel in the tree with its player's class and the tiny card's tint.
    public static object Snapshot()=>((SceneTree)Engine.GetMainLoop()).Root.FindChildren("*","",true,false).OfType<MegaCrit.Sts2.Core.Nodes.Multiplayer.NMultiplayerPlayerState>()
        .Select(state=>new{
            owner=state.Player.NetId, character=state.Player.Character.Id.Entry,
            classId=state.Player.Character is HeirCharacter?HeirPresentation.ClassFor(state.Player):null,
            tint=Back(state)?.Modulate.ToHtml(false), expected=state.Player.Character is HeirCharacter?HeirPresentation.Accent(HeirPresentation.ClassFor(state.Player)).ToHtml(false):state.Player.Character.CardPool.DeckEntryCardColor.ToHtml(false),
        }).ToArray();
}

// Run History map combat nodes play per-character hit sounds; the native helpers return an empty
// list for any character outside the base roster (#238). Use the saved run's class hit sounds.
[HarmonyPatch]
public static class HeirRunHistoryHitSfx
{
    private static readonly Type Entry=typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NMapPointHistoryEntry);
    private static readonly FieldInfo? PlayerField=AccessTools.Field(Entry,"_player");
    public static bool Prepare()=>PlayerField!=null&&TargetMethods().Count()==2;
    public static IEnumerable<MethodBase> TargetMethods()=>new[]{"GetSmallHitSfx","GetBigHitSfx"}
        .Select(name=>AccessTools.Method(Entry,name,new[]{typeof(CharacterModel)})).Where(m=>m!=null&&m.ReturnType==typeof(List<string>))!;
    public static void Postfix(object __instance,CharacterModel character,MethodBase __originalMethod,ref List<string> __result)
    {
        if(character is not HeirCharacter||__result is {Count:>0})return;
        var cls=PlayerField!.GetValue(__instance) is MegaCrit.Sts2.Core.Runs.RunHistoryPlayer player?HeirRunHistoryIcon.ClassOf(player):null;
        __result=new List<string>{Sound(cls,__originalMethod.Name=="GetBigHitSfx")};
    }
    // Light Knight hits have no native hit sound, so Run History uses the heavy slash like Ironclad and Regent.
    internal static string Sound(string? cls,bool big)=>HeirPresentation.HitFx(cls??"knight",big?15:1).sfx??"slash_attack.mp3";
}

[HarmonyPatch(typeof(MegaCrit.sts2.Core.Nodes.TopBar.NTopBarPortrait),"Initialize")]
public static class HeirTopBarPortrait
{
    public static void Postfix(MegaCrit.sts2.Core.Nodes.TopBar.NTopBarPortrait __instance,MegaCrit.Sts2.Core.Entities.Players.Player player) {
        if(player.Character is not HeirCharacter heir)return;
        foreach(var child in __instance.GetChildren().OfType<CanvasItem>())child.Visible=false;
        __instance.AddChild(heir.CustomIcon);
    }
}

[HarmonyPatch(typeof(NCreature),nameof(NCreature._Ready))]
public static class HeirCombatPortrait
{
    public static void Postfix(NCreature __instance) => HeirVisuals.Attach(__instance);
}

[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectButton),"Init")]
public static class HeirSelectIcon
{
    public static void Postfix(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectButton __instance) => Apply(__instance);
    internal static void Apply(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectButton button)
    {
        if(button.Character is not HeirCharacter)return;
        // Native model getters require CompressedTexture2D; external PNGs are ImageTexture.
        // TextureRect accepts either, so replace the actual picker textures instead.
        foreach(var field in new[]{"_icon","_iconAdd"})
            if(AccessTools.Field(button.GetType(),field).GetValue(button) is TextureRect icon) {
                icon.Texture=Runtime.Texture("heir/ui/heir-portrait.png");
                icon.ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize;
                // Picker portraits fill a tall tile; a square cutout creates empty bands.
                icon.StretchMode=TextureRect.StretchModeEnum.Scale;
            }
    }
}

[HarmonyPatch(typeof(NRun),nameof(NRun._Ready))]
public static class HeirRunDetailsButton
{
    internal const string ButtonName = "SpireLegacyRunDetails";

    public static void Postfix(NRun __instance)
    {
        var state = (MegaCrit.Sts2.Core.Runs.RunState)AccessTools.Field(typeof(NRun), "_state").GetValue(__instance)!;
        var player = MegaCrit.Sts2.Core.Context.LocalContext.GetMe(state);
        if (player?.Character is not HeirCharacter) return;

        var topBar = __instance.GlobalUi.TopBar;
        var heir = PlayerBloodlines.Heir(player);
        var bloodline = PlayerBloodlines.State(player);
        var profile = Runtime.Profile;
        var family = bloodline is { coop: true } ? bloodline.family : profile.family;
        var title = L.Format($"{heir.name} {family} · Family / Traits");
        var traits = Inheritance.Rows(heir).Select(row =>
            L.Format($"{row.Localized("name")}: {row.Localized("summary")}\nCrown bonus: {row.Number("goldBonus")}%"));
        var button = ManorUi.MakeButton("", ManorUi.Open, ButtonName);
        button.CustomMinimumSize = Vector2.Zero;
        button.Flat = true;
        button.TooltipText = string.Join("\n\n", traits.Prepend(title));
        topBar.Portrait.AddChild(button);
        button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        // Follows the combat standard, including a banner changed in the Manor mid-climb.
        Node2D? crest = null;
        var shown = (Banner: -1, Emblem: -1);
        void SyncCrest()
        {
            var current = (Banner: HeirVisuals.Banner(player), Emblem: HeirVisuals.Emblem(player));
            if (crest is not null && current == shown) return;
            crest?.Free();
            shown = current;
            crest = HeirVisuals.BannerPreview(current.Banner, current.Emblem);
            crest.Position = new(49, 34);
            crest.Scale = Vector2.One * .25f;
            button.AddChild(crest);
        }
        SyncCrest();
        Callable.From(() => HeirTopBarNavigation.Refresh(topBar)).CallDeferred();

        var tree = __instance.GetTree();
        void Sync()
        {
            SyncCrest();
            var visible = !CompendiumHidesRunDetails.Showing;
            if (button.Visible == visible) return;
            button.Visible = visible;
            HeirTopBarNavigation.Refresh(topBar);
        }
        tree.ProcessFrame += Sync;
        button.TreeExiting += () => tree.ProcessFrame -= Sync;
    }
}

[HarmonyPatch(typeof(NTopBar), "UpdateNavigation")]
internal static class HeirTopBarNavigation
{
    private static readonly System.Reflection.MethodInfo UpdateNavigation = AccessTools.Method(typeof(NTopBar), "UpdateNavigation");

    internal static void Refresh(NTopBar topBar) => UpdateNavigation.Invoke(topBar, null);

    private static void Postfix(NTopBar __instance)
    {
        var portrait = __instance.Portrait;
        if (portrait?.GetNodeOrNull<Button>(HeirRunDetailsButton.ButtonName) is not { } button || !button.IsVisibleInTree()) return;
        var hp = __instance.Hp;
        var previous = hp.FocusNeighborLeft;
        button.FocusNeighborLeft = previous.IsEmpty || previous == hp.GetPath() ? button.GetPath() : previous;
        button.FocusNeighborRight = hp.GetPath();
        button.FocusNeighborTop = button.GetPath();
        button.FocusNeighborBottom = hp.FocusNeighborBottom;
        if (!previous.IsEmpty && hp.GetNodeOrNull<Control>(previous) is { } left && left != hp && left != button)
            left.FocusNeighborRight = button.GetPath();
        hp.FocusNeighborLeft = button.GetPath();
    }
}

[HarmonyPatch]
internal static class CompendiumHidesRunDetails
{
    private static readonly List<WeakReference<CanvasItem>> opened=new();
    private static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>
        new[]{typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NCompendiumSubmenu),typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardLibrary.NCardLibrary),
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.RelicCollection.NRelicCollection),typeof(MegaCrit.Sts2.Core.Nodes.Screens.PotionLab.NPotionLab),
            typeof(MegaCrit.Sts2.Core.Nodes.Screens.Bestiary.NBestiary)}
        .Select(type=>AccessTools.DeclaredMethod(type,"OnSubmenuOpened")).Where(method=>method!=null)!;
    private static void Postfix(CanvasItem __instance)
    {
        opened.RemoveAll(entry=>!entry.TryGetTarget(out var item)||!GodotObject.IsInstanceValid(item)||item==__instance);
        opened.Add(new(__instance));
    }
    internal static bool Showing=>opened.Any(entry=>entry.TryGetTarget(out var item)&&GodotObject.IsInstanceValid(item)&&item.IsVisibleInTree());
}

[HarmonyPatch(typeof(PowerModel),"get_Icon")]
public static class HeirClassPowerIcon
{
    public static bool Prefix(PowerModel __instance,ref Texture2D __result) {
        if(__instance is not P_class) return true;
        __result=Runtime.ClassIcon(PlayerBloodlines.Heir(__instance.IsMutable?__instance.Owner.Player:null).classId);return false;
    }
}

[HarmonyPatch(typeof(RelicModel),"get_Icon")]
public static class HeirBloodlineIcon
{
    public static bool Prefix(RelicModel __instance,ref Texture2D __result) {
        if(__instance is not BloodlineRelic) return true;
        __result=Runtime.Texture("heir/ui/select-icon.png");return false;
    }
}

[HarmonyPatch(typeof(NCreature),nameof(NCreature.SetAnimationTrigger))]
public static class HeirAnimationTrigger
{
    public static void Postfix(NCreature __instance, string trigger)
    {
        if (__instance.Entity.Player?.Character is not HeirCharacter) return;
        var pose = trigger switch { "Attack" => "attack", "Cast" => "skill", "PowerUp" => "power", "Hit" => "hurt", "Dead" => "dead", "Revive" => "idle", _ => null };
        if (pose != null) HeirVisuals.Animate(__instance.Entity,pose);
    }
}
