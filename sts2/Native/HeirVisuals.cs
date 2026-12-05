using L = SpireLegacy.HeirLocalization;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace SpireLegacy;

public static class HeirVisuals
{
    private sealed class Actor(NCreature creature, HeirSprite sprite, Node2D standard, Polygon2D banner, Sprite2D emblemArt, Label symbol, TraitAppearance appearance)
    {
        public readonly NCreature creature = creature; public readonly HeirSprite sprite = sprite; public readonly Node2D standard = standard;
        public readonly Polygon2D banner = banner; public readonly Sprite2D emblemArt = emblemArt; public readonly Label symbol = symbol;
        public readonly TraitAppearance appearance = appearance; public int reactions, shownEmblem = -1; public Tween? wave;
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
        visuals.GetCurrentBody().Visible = false;
        if (visuals.GetNodeOrNull<Node>("SpireLegacyHeir") != null) return;
        var factor = PlayerBloodlines.Traits(player).Traits.Aggregate(1f,(value,row)=>value * row.Json.GetProperty("scale").GetSingle());
        var sprite = HeirSprite.Create(PlayerBloodlines.Heir(player).classId, factor);
        sprite.Name = "SpireLegacyHeir";
        visuals.AddChild(sprite);
        var badge = new Sprite2D { Texture = Runtime.ClassIcon(PlayerBloodlines.Heir(player).classId), Position = new(0,-230 * factor - 35), Scale = Vector2.One * .3f };
        visuals.AddChild(badge);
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
    private static int Banner(MegaCrit.Sts2.Core.Entities.Players.Player player)=>PlayerBloodlines.State(player) is {coop:true} run?run.banner:Runtime.Profile.banner;
    private static int Emblem(MegaCrit.Sts2.Core.Entities.Players.Player player)=>PlayerBloodlines.State(player) is {coop:true} run?run.emblem:Runtime.Profile.emblem;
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
    public static void Animate(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature, string pose)
    {
        foreach (var actor in actors.Where(a => GodotObject.IsInstanceValid(a.sprite) && a.creature.Entity == creature)) actor.sprite.PlayPose(pose);
    }
    public static void DamageFlash(MegaCrit.Sts2.Core.Entities.Creatures.Creature creature)
    {
        foreach(var actor in actors.Where(a=>GodotObject.IsInstanceValid(a.sprite) && a.creature.Entity==creature))actor.appearance.DamageFlash();
    }
    public static object Diagnostic() => actors.Where(a => GodotObject.IsInstanceValid(a.sprite)).Select(a => new {
        owner=a.creature.Entity.Player!.NetId,bannerIndex=Banner(a.creature.Entity.Player!),emblemIndex=Emblem(a.creature.Entity.Player!),emblemArt=a.emblemArt.Visible,emblemText=a.symbol.Visible?a.symbol.Text:"",reactions=a.reactions,motto=PlayerBloodlines.Motto(a.creature.Entity.Player!),mottoLabel=a.banner.GetNodeOrNull("FamilyMotto")!=null,
        classId = a.sprite.ClassId, pose = a.sprite.Animation.ToString(), frame = a.sprite.Frame,
        frames = a.sprite.SpriteFrames.GetFrameCount(a.sprite.Animation), deathFrames = a.sprite.DeathFrames.ToArray(), visible = a.sprite.IsVisibleInTree(), tint = a.sprite.Modulate.ToString(), events = a.sprite.Events.ToArray(),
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
            actor.creature.Visuals.GetCurrentBody().Visible = false;
            // Surrounded (the crab fight) flips Body, not the visual container.
            // Mirror our sibling sprite without mirroring badges or readable text.
            actor.sprite.SetFacingLeft(actor.creature.Body.Scale.X<0);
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
    public static void Postfix(NRun __instance)
    {
        var state = (MegaCrit.Sts2.Core.Runs.RunState)AccessTools.Field(typeof(NRun),"_state").GetValue(__instance)!;
        if (!state.Players.Any(p=>p.Character is HeirCharacter)) return;
        var player=state.Players.FirstOrDefault(p=>p.NetId==MegaCrit.Sts2.Core.Runs.RunManager.Instance.NetService.NetId);
        if(player?.Character is not HeirCharacter)return;
        var heir = PlayerBloodlines.Heir(player);
        var family=PlayerBloodlines.State(player) is {coop:true} bloodline?bloodline.family:Runtime.Profile.family;
        var button = ManorUi.MakeButton(L.Format($"{heir.name} {family} · Family / Traits"),ManorUi.Open);
        button.Position = new(30,150); button.Size = new(580,54);
        button.Name="SpireLegacyRunDetails";__instance.AddChild(button);
        var traits=new HBoxContainer {Name="SpireLegacyRunTraits",Position=new(30,212)};
        __instance.AddChild(traits);
        foreach(var row in Inheritance.Rows(heir)) {
            var info=L.Format($"{row.Localized("name")}: {row.Localized("summary")}\nCrown bonus: {row.Number("goldBonus")}%");
            traits.AddChild(new TextureRect {Texture=Runtime.TraitIcon(row.Text("id")),CustomMinimumSize=new(48,48),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,TooltipText=info,MouseFilter=Control.MouseFilterEnum.Stop});
            var label = new Label {Text=row.Localized("name"),TooltipText=info,MouseFilter=Control.MouseFilterEnum.Stop};
            L.ApplyFont(label);
            traits.AddChild(label);
        }
        // The run node draws these above the Compendium's screens; hide them while one is showing.
        var tree=(SceneTree)Engine.GetMainLoop();
        void Sync(){if(GodotObject.IsInstanceValid(button)&&GodotObject.IsInstanceValid(traits))button.Visible=traits.Visible=!CompendiumHidesRunDetails.Showing;}
        tree.ProcessFrame+=Sync;__instance.TreeExiting+=()=>tree.ProcessFrame-=Sync;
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
        var pose = trigger switch { "Attack" => "attack", "Cast" or "PowerUp" => "skill", "Hit" => "hurt", "Dead" => "dead", "Revive" => "idle", _ => null };
        if (pose != null) HeirVisuals.Animate(__instance.Entity,pose);
    }
}
