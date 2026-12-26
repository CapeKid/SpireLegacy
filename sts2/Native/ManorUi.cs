using L = SpireLegacy.HeirLocalization;
using Godot;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireLegacy;

public static partial class ManorUi
{
    private static CanvasLayer? modal;
    private static VBoxContainer? content;
    private static ScrollContainer? scroll;
    private static Button? closeButton;
    private static Button? embarkConfirm;
    private static ManorInput? input;
    private static Action back = RequestClose;
    private static readonly Dictionary<Node,Node.ProcessModeEnum> inputModes=new();
    private static int navigationGeneration;
    private static string page="";
    private static readonly Dictionary<string,(string? Focus,int Scroll)> locations=new();
    private static bool wasPaused;
    private static Input.MouseModeEnum mouseMode;
    private static Control? selectionScreen;
    private static Node? ownerRun;
    private static Control? ownerSelection;
    private static Control? ownerFocus;
    private static readonly List<string> cart = new();
    private static readonly Dictionary<ulong,Button> launchers = new();
    private static SceneTree Tree => (SceneTree)Engine.GetMainLoop();
    public static bool IsOpen => modal != null && GodotObject.IsInstanceValid(modal);
    internal static bool ValidateContext()
    {
        if(!IsOpen)return false;
        if(!ReferenceEquals(ownerRun,MegaCrit.Sts2.Core.Nodes.NRun.Instance)
            || ownerSelection is {} screen && (!GodotObject.IsInstanceValid(screen)||!screen.IsVisibleInTree())) {
            Close();return false;
        }
        return true;
    }
    public static string? Notice {get;set;}
    public static readonly IScreenContext ScreenContext = new ManorContext();
    private sealed class ManorContext : IScreenContext
    {
        public Control? DefaultFocusedControl => content == null ? null : NavigationControls().FirstOrDefault(c=>c is Button);
    }
    private static IEnumerable<Node> Descendants(Node root)
    {
        yield return root;
        foreach(var child in root.GetChildren()) foreach(var node in Descendants(child)) yield return node;
    }
    private static List<Control> NavigationControls() => content == null ? [] :
        Descendants(content).OfType<Control>().Concat(new[] { embarkConfirm, closeButton }.OfType<Control>())
            .Where(c=>c.FocusMode==Control.FocusModeEnum.All && c.IsVisibleInTree() && (c is not Button b || !b.Disabled)).ToList();
    internal static void Navigate(int direction)
    {
        var controls=NavigationControls(); if(controls.Count==0)return;
        var index=controls.IndexOf(Tree.Root.GuiGetFocusOwner());
        controls[Math.Clamp(index+direction,0,controls.Count-1)].GrabFocus();
    }
    internal static void Page(int direction)
    {
        if(scroll is null)return;
        var bar=scroll.GetVScrollBar();
        scroll.ScrollVertical=(int)Math.Clamp(scroll.ScrollVertical+direction*scroll.Size.Y*.8f,0,Math.Max(0,bar.MaxValue-bar.Page));
    }
    internal static void GoBack() => back();
    internal static void Activate()
    {
        if(Tree.Root.GuiGetFocusOwner() is Button {Disabled:false} button) button.EmitSignal(Button.SignalName.Pressed);
    }
    private static void ConfigureNavigation(string? restore=null,int? position=null)
    {
        if(locations.TryGetValue(page,out var location)) {restore ??= location.Focus;position ??= location.Scroll;}
        var savedPosition=position ?? 0;
        var controls=NavigationControls();
        for(var i=0;i<controls.Count;i++)
        {
            var item=controls[i];
            // The frame callback handles directions once; disable simultaneous native GUI movement.
            var path=item.GetPath();
            item.FocusNeighborTop=path;item.FocusNeighborBottom=path;item.FocusNeighborLeft=path;item.FocusNeighborRight=path;
            if(item!=closeButton) {
                var captured=item;
                item.FocusEntered += () => { if(scroll is not null && content!.IsAncestorOf(captured)) scroll.EnsureControlVisible(captured); };
            }
        }
        var target=controls.FirstOrDefault(c=>c.Name.ToString()==restore) ?? ScreenContext.DefaultFocusedControl;
        target?.GrabFocus(); RestoreAfterLayout(target,savedPosition,++navigationGeneration);
    }
    private static async void RestoreAfterLayout(Control? target,int position,int generation)
    {
        // Newly rebuilt container children have no layout yet; wait before scrolling to them.
        await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        if(generation!=navigationGeneration || !IsOpen || target is null || !GodotObject.IsInstanceValid(target))return;
        scroll!.ScrollVertical=position;target.GrabFocus();
        if(content!.IsAncestorOf(target))scroll.EnsureControlVisible(target);
    }
    private const string LauncherText = "Family Manor & Heir Lab (Y)";
    public static Color BannerColorFor(int banner)=>new(FamilyHeraldry.Color(banner).Text("value"));
    public static Color BannerColor => BannerColorFor(Runtime.Profile.banner);
    private static string BannerName(FamilyProfile profile) => L.Text(FamilyHeraldry.Color(profile.banner).Text("name")) + " / " + L.Text(FamilyHeraldry.Emblem(profile.emblem).Text("name"));
    public static void Attach(NCharacterSelectScreen screen, CharacterModel character)
    {
        if (AttachLauncher(screen, character is HeirCharacter, launcher =>
        {
            var heir=Descendants(screen).OfType<NCharacterSelectButton>().FirstOrDefault(b=>b.Character is HeirCharacter);
            if(heir is null)return;
            HeirSelectIcon.Apply(heir);
            var rect=heir.GetGlobalRect();
            var info=(Control)AccessTools.Field(typeof(NCharacterSelectScreen),"_infoPanel").GetValue(screen)!;
            // Ascension occupies the band above the portraits. Reserve its right
            // side and put the Manor under the character information on the left.
            var ascension=(Control)AccessTools.Field(typeof(NCharacterSelectScreen),"_ascensionPanel").GetValue(screen)!;
            var x=info.GetGlobalRect().Position.X;
            // The native panel includes the Ascension icon to the left of its text.
            if(ascension.Visible)x=Math.Min(x,ascension.GetGlobalRect().Position.X-launcher.Size.X-40);
            launcher.GlobalPosition=new(x,rect.Position.Y-launcher.Size.Y-24);
            heir.FocusNeighborBottom=launcher.GetPath();launcher.FocusNeighborTop=heir.GetPath();
        }).Visible)
        {
            var background = (Control)AccessTools.Field(typeof(NCharacterSelectScreen), "_bgContainer").GetValue(screen)!;
            HeirSelectionBackground.Apply(background);
        }
    }

    internal static void AttachMode(Control screen, Control backButton, bool showsHeir)
    {
        AttachLauncher(screen, showsHeir, launcher =>
        {
            var backRect = backButton.GetGlobalRect();
            launcher.GlobalPosition = new(backRect.End.X + 24, backRect.GetCenter().Y - launcher.Size.Y / 2);
            launcher.FocusNeighborLeft = backButton.GetPath();
            var heir = Descendants(screen).OfType<NCharacterSelectButton>().FirstOrDefault(button => button.Character is HeirCharacter);
            if (heir != null) HeirSelectIcon.Apply(heir);
        });
    }

    private static Button AttachLauncher(Control screen, bool visible, Action<Button> update)
    {
        selectionScreen = screen;
        var id = screen.GetInstanceId();
        if (!launchers.TryGetValue(id,out var button) || !GodotObject.IsInstanceValid(button))
        {
            button = MakeButton(LauncherText,Open);
            button.Name = "SpireLegacyManor"; button.Size = new(420,60);
            button.AddThemeFontSizeOverride("font_size",22);
            screen.AddChild(button); launchers[id] = button;
            var captured=button;
            var shortcutWasHeld=false;
            void Poll() {
                // Steam Input emits action events during the controller node's _Process,
                // after SceneTree.ProcessFrame. Track held-state edges across frames.
                var shortcutHeld=Input.IsActionPressed("ui_accept") || Input.IsActionPressed("controller_face_button_north");
                var shortcutPressed=shortcutHeld && !shortcutWasHeld;shortcutWasHeld=shortcutHeld;
                if(!GodotObject.IsInstanceValid(screen) || !screen.IsVisibleInTree() || !captured.Visible || IsOpen)return;
                update(captured);
                if(shortcutPressed && ActiveScreenContext.Instance.GetCurrentScreen()==screen)Open();
            }
            Tree.ProcessFrame+=Poll;
            screen.TreeExiting+=()=>{Tree.ProcessFrame-=Poll;launchers.Remove(id);};
        }
        button.Text = L.Text(LauncherText);
        L.ApplyFont(button);
        button.Visible = visible;
        return button;
    }
    public static Button MakeButton(string text, Action action, string? key=null)
    {
        // Node identity survives rebuilding and must not depend on enabled siblings.
        var button = new Button { Name=key ?? "Manor_"+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16], Text = L.Text(text), CustomMinimumSize = new(0,54), FocusMode = Control.FocusModeEnum.All };
        var normal=new StyleBoxFlat {BgColor=new("28344D"),BorderColor=new("526581"),BorderWidthLeft=1,BorderWidthRight=1,BorderWidthTop=1,BorderWidthBottom=1,CornerRadiusTopLeft=8,CornerRadiusTopRight=8,CornerRadiusBottomLeft=8,CornerRadiusBottomRight=8,ContentMarginLeft=18,ContentMarginRight=18,ContentMarginTop=10,ContentMarginBottom=10};
        button.AddThemeStyleboxOverride("normal",normal);
        var focus=new StyleBoxFlat {BgColor=Colors.Transparent,BorderColor=new("FFE0A0"),BorderWidthLeft=4,BorderWidthRight=4,BorderWidthTop=4,BorderWidthBottom=4,CornerRadiusTopLeft=8,CornerRadiusTopRight=8,CornerRadiusBottomLeft=8,CornerRadiusBottomRight=8};
        button.AddThemeStyleboxOverride("focus",focus);
        var hover=(StyleBoxFlat)normal.Duplicate(); hover.BgColor=new("3C4F70"); button.AddThemeStyleboxOverride("hover",hover);
        button.AddThemeColorOverride("font_color",new("F5F3EC"));
        button.AddThemeFontSizeOverride("font_size",24);
        L.ApplyFont(button);
        CanvasLayer? owner=null;
        // A run launcher can be created while an old lobby modal is closing.
        // Capture actual ancestry after attachment, rather than creation time.
        button.TreeEntered += () => owner=modal is {} layer && layer.IsAncestorOf(button)?layer:null;
        button.Pressed += () => {
            // Queued input can still refer to a button from the previous page.
            if(!GodotObject.IsInstanceValid(button)||!button.IsInsideTree()||button.IsQueuedForDeletion()||button.Disabled)return;
            if(owner is not null && (!ReferenceEquals(owner,modal)||!IsOpen))return;
            action();
        };
        return button;
    }
    private static Label Text(string value, int size = 23)
    {
        var label = new Label { Text = L.Text(value), AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode=Control.FocusModeEnum.None };
        label.AddThemeFontSizeOverride("font_size",size);
        L.ApplyFont(label);
        return label;
    }
    public static void Open() => OpenModal(Render);

    private static void OpenModal(Action render, Control? pickerScreen = null, Button? confirm = null)
    {
        if (IsOpen) return;
        cart.Clear(); locations.Clear();page=""; wasPaused = Tree.Paused;
        ownerRun=MegaCrit.Sts2.Core.Nodes.NRun.Instance;
        var origin = pickerScreen ?? selectionScreen;
        ownerSelection=ownerRun is null && origin != null && GodotObject.IsInstanceValid(origin) && origin.IsVisibleInTree()?origin:null;
        ownerFocus=ownerSelection == null ? null : Tree.Root.GuiGetFocusOwner();
        foreach(var node in new Node?[]{NInputManager.Instance,NControllerManager.Instance})
            if(node is not null) {inputModes[node]=node.ProcessMode;node.ProcessMode=Node.ProcessModeEnum.Always;}
        mouseMode = Input.MouseMode; Input.MouseMode = Input.MouseModeEnum.Visible;
        modal = new CanvasLayer { Name = "SpireLegacyManorModal", Layer = 110, ProcessMode = Node.ProcessModeEnum.Always };
        Tree.Root.AddChild(modal);
        var shade = input = new ManorInput();
        modal.AddChild(shade); shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var backdrop=new ColorRect {Color=new(0.025f,.035f,.07f,confirm == null ? .97f : .70f),MouseFilter=Control.MouseFilterEnum.Ignore};
        shade.AddChild(backdrop); backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margins = new MarginContainer();
        var compactPicker = confirm != null && CompactPickerViewport;
        if (confirm == null)
        {
            shade.AddChild(margins);
            margins.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        }
        else
        {
            var panel = new PanelContainer();
            panel.AddThemeStyleboxOverride("panel", PickerSurface(new("211C29"), new("AA895F"), 2));
            shade.AddChild(panel);
            var inset = compactPicker ? new Vector2(.035f, .045f) : new Vector2(.09f, .13f);
            panel.SetAnchorAndOffset(Side.Right, 1 - inset.X, 0);
            panel.SetAnchorAndOffset(Side.Bottom, 1 - inset.Y, 0);
            panel.SetAnchorAndOffset(Side.Left, inset.X, 0);
            panel.SetAnchorAndOffset(Side.Top, inset.Y, 0);
            panel.AddChild(margins);
        }
        var margin = confirm == null ? 35 : compactPicker ? 16 : 24;
        foreach (var name in new[] {"margin_left","margin_right","margin_top","margin_bottom"}) margins.AddThemeConstantOverride(name,margin);
        var frame=new VBoxContainer(); margins.AddChild(frame);
        scroll = new ScrollContainer { Name="ManorScroll", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, FollowFocus = false, HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled };
        scroll.GetVScrollBar().CustomMinimumSize=new(28,0);
        frame.AddChild(scroll);
        content = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation",confirm == null ? 16 : 10); scroll.AddChild(content);
        var footer=new HBoxContainer(); frame.AddChild(footer);
        closeButton=MakeButton(confirm == null ? "Close / Back (B)" : "Back (B)",GoBack);
        closeButton.CustomMinimumSize=new(confirm == null ? 245 : 145,60);
        if (confirm == null)
        {
            footer.AddChild(Text("D-pad / left stick: move · A: select · B: back / close · LB / RB: scroll",18));
            footer.AddChild(closeButton);
        }
        else
        {
            footer.AddChild(closeButton);
            footer.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
            footer.AddChild(confirm);
        }
        embarkConfirm = confirm;
        var closeStyle=(StyleBoxFlat)closeButton.GetThemeStylebox("normal").Duplicate(); closeStyle.BgColor=new("674D21"); closeStyle.BorderColor=new("E4BB69"); closeButton.AddThemeStyleboxOverride("normal",closeStyle);
        var multiplayer=CoopBloodlines.Lobby?.NetService.Type is MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Host or MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Client
            || PlayerBloodlines.State(PlayerBloodlines.LocalPlayer)?.coop==true;
        Tree.Paused = multiplayer?wasPaused:true; render(); ActiveScreenContext.Instance.Update(); Tree.ProcessFrame+=input.Poll;
    }
    private static void BeginPage(string next)
    {
        if(page.Length>0)locations[page]=(Tree.Root.GuiGetFocusOwner()?.Name.ToString(),scroll?.ScrollVertical ?? 0);
        page=next;Clear();
    }
    private static void Clear()
    {
        foreach (var child in content!.GetChildren()) { content.RemoveChild(child); child.QueueFree(); }
        if(scroll is not null)scroll.ScrollVertical=0;
    }
    private static void AddButton(string text, Action action) => content!.AddChild(MakeButton(text,action));
    private static void AddText(string text, int size = 23) => content!.AddChild(Text(text,size));
    private static bool CanConfigure() => (PlayerBloodlines.State(PlayerBloodlines.LocalPlayer)??Runtime.Profile.active) is null
        && !(CoopBloodlines.Lobby is {} lobby && CoopBloodlines.IsReady(CoopBloodlines.Local(lobby)));
    private static Control BannerPreview(FamilyProfile profile)
    {
        var holder = new Control { Name = "ManorBannerPreview", CustomMinimumSize = new(190,170), MouseFilter = Control.MouseFilterEnum.Ignore };
        // The right 40px keeps the standard clear of the overlaid scroll bar.
        var standard = HeirVisuals.BannerPreview(profile.banner,profile.emblem);
        standard.Scale = Vector2.One * 2f; standard.Position = new(75,10);
        holder.AddChild(standard);
        return holder;
    }
    private const string SaveFailed = "The family file could not be saved. Restart the game before trying again.";
    // Runs a family transaction. A failed write leaves the family unchanged and raises SaveFailed in the Notice.
    private static bool TrySave(Func<bool> commit)
    {
        try
        {
            var done = commit();
            if (Notice == SaveFailed) Notice = null;
            return done;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            GD.PrintErr("Spire Legacy could not save the family file: ", error.Message);
            Notice = SaveFailed;
            return false;
        }
    }
    private const string ManorChanged = "The Library and Healing Garden changed. Each now has 4 levels. The Library draws its extra card every few turns instead of every turn, and the Healing Garden heals every few fights instead of after every fight. If one of yours was finished, it is still finished. If you had one Healing Garden level, you keep it and got 5 crowns back. A climb already in progress keeps its old bonuses.";
    private static bool manorNoticeShown;
    // Explains converted Library and Healing Garden levels once; closing the page it was shown on dismisses it.
    private static void ShowManorNotice(int size)
    {
        if (!Runtime.Profile.manorNotice) return;
        AddText(ManorChanged, size); manorNoticeShown = true;
    }
    private static void Render()
    {
        back=RequestClose;
        BeginPage("manor"); var profile = Runtime.Profile;
        // Header text on the left, a live preview of the family banner on the right.
        var header = new HBoxContainer(); content!.AddChild(header);
        var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; header.AddChild(info);
        var heading = Text(L.Format($"{profile.family} Family Manor — generation {profile.generation + 1}"),32); heading.Modulate = BannerColor; info.AddChild(heading);
        info.AddChild(Text(L.Format($"Crowns: {profile.crowns} · Banner: {BannerName(profile)} · Last heir earned {profile.lastEarned}")));
        info.AddChild(Text($"Spire Legacy {CardPlayDiagnostics.Version} · StS2 {MegaCrit.Sts2.Core.Debug.ReleaseInfoManager.Instance.ReleaseInfo?.Version}",20));
        header.AddChild(BannerPreview(profile));
        if(Notice is {} notice) AddText(notice,26);
        ShowManorNotice(26);
        var recovery = profile.active is not null && ownerRun is null ? StuckRunRecovery.Check() : (StuckRunRecovery.Status?)null;
        if (recovery is { } status)
        {
            if (status == StuckRunRecovery.Status.Clearable)
                AddText("An old run record is blocking your heir. No saved climb was found. Use Reset current heir below.");
            else if (StuckRunRecovery.Guidance(status) is { } guidance)
                AddText(guidance);
        }
        var options = new VBoxContainer(); content.AddChild(options);
        options.AddChild(MakeButton("Name your family",EditFamilyName));
        options.AddChild(MakeButton("Write family motto",EditFamilyMotto,"ManorMotto"));
        var unread=Design.Rows("family_chronicle").Count(r=>profile.chronicle.unlocked.Contains(r.Text("id"))&&!profile.chronicle.read.Contains(r.Text("id")));
        options.AddChild(MakeButton(L.Format($"Family Chronicle · {unread} unread"),ShowChronicle,"ManorChronicle"));
        options.AddChild(MakeButton("Change banner color",() => { TrySave(() => profile.CommitBanner(FamilyHeraldry.Next(profile,"color",profile.banner),profile.emblem,Runtime.FamilyPath)); Render(); },"ManorBannerColor"));
        options.AddChild(MakeButton("Change banner emblem",() => { TrySave(() => profile.CommitBanner(profile.banner,FamilyHeraldry.Next(profile,"emblem",profile.emblem),Runtime.FamilyPath)); Render(); },"ManorBannerEmblem"));
        // Always offered outside a climb, whether or not a stuck state is detected (#223).
        if (ownerRun is null) options.AddChild(MakeButton("Reset current heir",ConfirmResetHeir,"ManorResetHeir"));
        options.AddChild(MakeButton("Close",RequestClose));
        var playing=PlayerBloodlines.State(PlayerBloodlines.LocalPlayer)??profile.active;
        var ready=CoopBloodlines.Lobby is {} lobby&&CoopBloodlines.IsReady(CoopBloodlines.Local(lobby));
        if (playing is {} active)
        {
            if (recovery is null) AddText("A climb is in progress. Manor purchases are available after it ends.");
            ShowActiveHeir(active.heir);
        }
        else if (ready) AddText("Unready in the lobby before buying manor upgrades.");
        AddText("Manor upgrades — select upgrades, then review and confirm to spend crowns",28);
        var trial = profile.PreviewPurchases(cart) ?? profile;
        foreach (var row in Design.Rows("manor"))
        {
            var id = row.Text("id");
            AddText(L.Format($"{row.Localized("name")} · level {trial.Level(id)}/{row.Number("maxLevel")} · {row.Localized("summary")}"));
            var button = MakeButton(L.Format($"Select upgrade — {trial.Cost(row)} crowns"),() => { if (CanConfigure() && profile.PreviewPurchases(cart.Append(id)) is not null) { cart.Add(id); Render(); } },"ManorUpgrade_"+id);
            button.Disabled = playing != null || ready || profile.PreviewPurchases(cart.Append(id)) is null;
            content.AddChild(button);
        }
        if (cart.Count > 0)
        {
            AddText(L.Format($"Selected {cart.Count} upgrades · total {profile.crowns - trial.crowns} crowns · remaining {trial.crowns}"));
            AddButton("Review purchases",Review);
            AddButton("Clear selected upgrades",() => { cart.Clear(); Render(); });
        }
        ConfigureNavigation();
    }
    private static void ShowActiveHeir(FamilyProfile.Heir heir)
    {
        var cls = Design.Get("classes",heir.classId);
        var blitz = PlayerBloodlines.LocalPlayer?.RunState is { } run && BlitzTraits.IsBlitz(run.GameMode);
        AddText(L.Format($"{heir.name} {Runtime.Profile.family} — {cls.Localized("name")}"),27);
        AddText(cls.Localized("summary"));
        foreach (var trait in Inheritance.Rows(heir))
        {
            var detail = new HBoxContainer(); content!.AddChild(detail);
            detail.AddChild(new TextureRect { Texture = Runtime.TraitIcon(trait.Text("id")), CustomMinimumSize = new(48,48), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            detail.AddChild(Text(L.Format($"{trait.Localized("name")}: {BlitzTraits.Summary(trait, blitz)}\nCrown bonus: {trait.Number("goldBonus")}%")));
        }
    }
    public static void ShowChronicle()
    {
        back=Render;BeginPage("chronicle");var profile=Runtime.Profile;
        AddText(L.Format($"{profile.family} · Family Chronicle"),32);
        AddText("Family history and class lessons. Finish a climb to record its milestones; new relics enter future climbs. Existing cards, relics and potions remain available.");
        AddText("D-pad / stick: choose an entry · A: read · LB / RB: scroll · B: return",20);
        foreach(var row in Design.Rows("family_chronicle")) {
            var id=row.Text("id");var unlocked=profile.chronicle.unlocked.Contains(id);
            AddText(row.Localized("requirement"));
            if(!unlocked)AddText(FamilyChronicle.Progress(profile,row,L.Text),20);
            AddText(FamilyChronicle.Reward(row,L.Text),20);
            var button=MakeButton(string.Format(L.Text(unlocked?profile.chronicle.read.Contains(id)?"Read: {0}":"NEW · Read: {0}":"Locked: {0}"), row.Localized("title")),()=>ReadChronicle(id),"ManorStory_"+id);
            button.Disabled=!unlocked;content!.AddChild(button);
        }
        AddButton("Back to Family Manor",Render);ConfigureNavigation();
    }
    public static void ReadChronicle(string id)
    {
        var profile=Runtime.Profile;if(!profile.chronicle.unlocked.Contains(id))return;
        var row=Design.Get("family_chronicle",id);
        // Persist before rendering, so a failed write cannot silently mark a story read.
        if(!TrySave(()=>profile.CommitChronicleRead(id,Runtime.FamilyPath))){Render();return;}
        back=ShowChronicle;BeginPage("story_"+id);AddText(row.Localized("title"),32);
        AddText(row.Localized("story").Replace("{Family}",profile.family),25);
        AddText(FamilyChronicle.Reward(row,L.Text),23);
        if(row.Text("rewardKind")=="relic")AddText(Design.Get("heir_relics",row.Text("rewardId")).Localized("description"));
        AddButton("Back to Chronicle",ShowChronicle);ConfigureNavigation();
    }
    private static void Review()
    {
        back=Render;
        BeginPage("review"); var profile = Runtime.Profile; var trial = profile.PreviewPurchases(cart);
        if (trial == null) { cart.Clear(); Render(); return; }
        AddText("Confirm manor purchases",32);
        foreach (var group in cart.GroupBy(x => x)) AddText(L.Format($"{Design.Get("manor",group.Key).Localized("name")} × {group.Count()}"));
        AddText(L.Format($"Spend {profile.crowns - trial.crowns} crowns? You will have {trial.crowns} left."));
        AddButton("Confirm and save",() => { if (CanConfigure() && TrySave(() => profile.CommitPurchases(cart,Runtime.FamilyPath))) cart.Clear(); Render(); });
        AddButton("Back to selection",Render); ConfigureNavigation();
    }
    private static void EditFamilyName()
    {
        back=Render;
        BeginPage("name"); AddText("Name your family",32);
        var entry = new LineEdit { Name="ManorEditor", Text = Runtime.Profile.family, MaxLength = 24, VirtualKeyboardEnabled = true, CustomMinimumSize = new(0,60) };
        L.ApplyFont(entry);
        entry.AddThemeFontSizeOverride("font_size",28); content!.AddChild(entry);
        var error = Text(""); content.AddChild(error);
        AddButton("Save",() =>
        {
            var name = entry.Text.Trim(); if (name.Length == 0) { error.Text = L.Text("Enter a family name."); return; }
            if (!TrySave(() => Runtime.Profile.CommitFamilyName(name,Runtime.FamilyPath))) { error.Text = L.Text(SaveFailed); return; }
            Render();
        });
        AddButton("Cancel",Render);
        AddKeyboard(entry,"ABCDEFGHIJKLM","NOPQRSTUVWXYZ","abcdefghijklm","nopqrstuvwxyz");
    }
    private static void EditFamilyMotto()
    {
        back=Render;var profile=Runtime.Profile;
        BeginPage("motto"); AddText("Family motto",32);
        AddText(L.Format($"Shown as flavor text on your Family Motto card. Letters, numbers and simple punctuation, up to {FamilyChronicle.MottoMaxLength} characters. Leave it empty for none."));
        var entry = new LineEdit { Name="ManorEditor", Text = profile.chronicle.motto, MaxLength = FamilyChronicle.MottoMaxLength, VirtualKeyboardEnabled = true, CustomMinimumSize = new(0,60) };
        L.ApplyFont(entry);
        entry.AddThemeFontSizeOverride("font_size",28); content!.AddChild(entry);
        var error = Text(""); content.AddChild(error);
        AddButton("Save",() =>
        {
            var motto = string.Join(' ', entry.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            if (!TrySave(() => profile.CommitMotto(motto,Runtime.FamilyPath))) { error.Text = L.Text(Notice == SaveFailed ? SaveFailed : "Use letters, numbers and simple punctuation."); return; }
            Render();
        });
        AddButton("Cancel",Render);
        AddKeyboard(entry,"ABCDEFGHIJKLM","NOPQRSTUVWXYZ","abcdefghijklm","nopqrstuvwxyz",".,'!?-&:;");
    }
    private static void AddKeyboard(LineEdit entry,params string[] rows)
    {
        AddText("Keyboard / Steam Deck: type normally or use these on-screen keys.");
        foreach (var letters in rows)
        {
            var keys = new HFlowContainer(); content!.AddChild(keys);
            foreach (var letter in letters) { var captured = letter; keys.AddChild(MakeButton(letter.ToString(),() => { if (entry.Text.Length < entry.MaxLength) entry.Text += captured; })); }
        }
        AddButton("Backspace",() => { if (entry.Text.Length > 0) entry.Text = entry.Text[..^1]; });
        AddButton("Space",() => { if (entry.Text.Length < entry.MaxLength) entry.Text += " "; });
        AddButton("Clear text",() => entry.Text = ""); ConfigureNavigation(entry.Name);
    }
    private static void RequestClose()
    {
        if (cart.Count == 0) { Close(); return; }
        back=Render;
        BeginPage("discard"); AddText("Discard the selected upgrades? Your crowns have not been spent.",30);
        AddButton("Keep selecting",Render); AddButton("Discard and close",Close); ConfigureNavigation();
    }

    private static void ConfirmResetHeir()
    {
        back = Render;
        BeginPage("reset-heir");
        var profile = Runtime.Profile;
        var expected = profile.active;
        var status = StuckRunRecovery.Check();
        AddText("Reset current heir?", 32);
        if (status is StuckRunRecovery.Status.LiveRun || StuckRunRecovery.InLobby)
        {
            AddText(StuckRunRecovery.Guidance(StuckRunRecovery.InLobby ? StuckRunRecovery.Status.Lobby : status)!);
            content!.AddChild(MakeButton("Back", Render, "ManorCancelResetHeir"));
            ConfigureNavigation("ManorCancelResetHeir");
            return;
        }
        AddText(expected is { } run ? L.Format($"This clears {run.heir.name}'s run record and your heir selection.")
            : profile.selected is { } chosen ? L.Format($"No climb is recorded. This clears your selection of {chosen.name}.")
            : "No heir or climb is recorded, so there is nothing to clear.");
        AddText(L.Format($"Kept: {profile.crowns} crowns, Manor upgrades, the {profile.family} family name, motto, banner, Chronicle and generation {profile.generation + 1}."));
        if (expected is { coop: true })
            AddText("If the co-op host resumes that climb later, rejoining restores it.");
        switch (status)
        {
            case StuckRunRecovery.Status.CurrentSave:
                AddText("A saved solo climb exists on this game profile. Abandon it here to record it as abandoned and settle its crowns. Resetting only the heir leaves the save to continue later.");
                content!.AddChild(MakeButton("Abandon saved solo climb", () => AbandonSave(false, expected?.id), "ManorAbandonSoloSave"));
                break;
            case StuckRunRecovery.Status.CoOpSave:
                AddText("A saved co-op climb exists on this game profile. Abandon it here to end it on this device. Resetting only the heir leaves the save to continue later.");
                content!.AddChild(MakeButton("Abandon saved co-op climb", () => AbandonSave(true, expected?.id), "ManorAbandonCoOpSave"));
                break;
            case StuckRunRecovery.Status.OtherProfile or StuckRunRecovery.Status.Unknown:
                AddText(StuckRunRecovery.Guidance(status)!);
                break;
        }
        content!.AddChild(MakeButton("Cancel", Render, "ManorCancelResetHeir"));
        content.AddChild(MakeButton("Reset heir", () =>
        {
            var profile = Runtime.Profile;
            var now = StuckRunRecovery.Check();
            if (now is StuckRunRecovery.Status.LiveRun || StuckRunRecovery.InLobby)
                Notice = StuckRunRecovery.Guidance(StuckRunRecovery.InLobby ? StuckRunRecovery.Status.Lobby : now);
            else if (profile.active?.id != expected?.id)
                Notice = "The active run changed. Review its status before trying again.";
            else
            {
                try
                {
                    var done = profile.CommitResetHeir(expected?.id, Runtime.FamilyPath);
                    StuckRunRecovery.Log("reset", now, expected, done);
                    Notice = now is StuckRunRecovery.Status.CurrentSave or StuckRunRecovery.Status.CoOpSave
                        ? "Heir reset. Your crowns and Manor upgrades are unchanged. The saved climb remains; continuing it restores that heir."
                        : "Heir reset. Your crowns and Manor upgrades are unchanged. Close the Manor and embark again.";
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    Notice = SaveFailed;
                }
            }
            Render();
        }, "ManorConfirmResetHeir"));
        ConfigureNavigation("ManorCancelResetHeir");
    }

    // Abandon the native save through the game's own confirmation, then reset whatever heir
    // record is left and reopen the Manor. A solo abandon settles crowns first (SettleMainMenuAbandon).
    private static async void AbandonSave(bool coOp, string? expectedRunId)
    {
        var expected = Runtime.Profile.active;
        var crowns = Runtime.Profile.crowns;
        Close();
        var status = coOp ? StuckRunRecovery.Status.CoOpSave : StuckRunRecovery.Status.CurrentSave;
        try
        {
            await StuckRunRecovery.AbandonNative(coOp);
            var saves = MegaCrit.Sts2.Core.Saves.SaveManager.Instance;
            var gone = coOp ? !saves.HasMultiplayerRunSave : !saves.HasRunSave;
            var profile = Runtime.Profile;
            if (gone && (profile.active is null || profile.active.id == expectedRunId))
                profile.CommitResetHeir(profile.active?.id, Runtime.FamilyPath);
            StuckRunRecovery.Log(coOp ? "abandon-coop" : "abandon-solo", status, expected, gone);
            Notice = !gone ? "The saved climb was kept."
                : profile.crowns > crowns ? "Saved climb abandoned and heir reset. The crowns it earned were added to your family. Your Manor upgrades are unchanged."
                : "Saved climb abandoned and heir reset. Your crowns and Manor upgrades are unchanged.";
        }
        catch (Exception error)
        {
            GD.PrintErr("Spire Legacy could not abandon the saved climb: ", error);
            StuckRunRecovery.Log(coOp ? "abandon-coop" : "abandon-solo", status, expected, false);
            Notice = coOp ? "The game's Abandon could not open here. Open Multiplayer on the main menu to abandon the climb."
                : "The game's Abandon could not open here. Use Abandon on the main menu instead.";
        }
        Open();
    }
    public static void Close()
    {
        if (!IsOpen) return;
        if (manorNoticeShown) { manorNoticeShown = false; TrySave(() => Runtime.Profile.DismissManorNotice(Runtime.FamilyPath)); }
        navigationGeneration++;
        if(input is not null)Tree.ProcessFrame-=input.Poll;
        var wasPicker = embarkConfirm != null;
        input=null;cart.Clear(); modal?.Hide(); modal?.QueueFree(); modal = null; content=null;scroll=null;closeButton=null; embarkConfirm=null; Tree.Paused = wasPaused; Input.MouseMode = mouseMode;
        foreach(var pair in inputModes)if(GodotObject.IsInstanceValid(pair.Key))pair.Key.ProcessMode=pair.Value;
        inputModes.Clear();
        var origin = ownerSelection;
        var focus = ownerFocus;
        ownerSelection = null;
        ownerFocus = null;
        ActiveScreenContext.Instance.Update();
        if (origin == null || !GodotObject.IsInstanceValid(origin) || !origin.IsVisibleInTree()) return;
        if (!wasPicker && origin is NCharacterSelectScreen screen)
        {
            var button = (NCharacterSelectButton?)AccessTools.Field(typeof(NCharacterSelectScreen),"_selectedButton").GetValue(screen);
            if (button?.Character is HeirCharacter && !CoopBloodlines.IsReady(CoopBloodlines.Local(screen.Lobby))) {ManorCharacterMenu.Select(screen,button);button.GrabFocus();}
        }
        else if (focus != null && GodotObject.IsInstanceValid(focus) && focus.IsVisibleInTree()) focus.GrabFocus();
    }
}

// A normally triggers Embark globally. Let it activate a focused Manor button instead.
[HarmonyPatch]
public static class ManorSelectAction
{
    private static Control? confirmedScreen;

    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var screen in new[] { typeof(NCharacterSelectScreen), HeirBlitzBackground.ScreenType, HeirDreadBackground.ScreenType }.OfType<Type>())
            if (AccessTools.Method(screen, "OnEmbarkPressed") is { } embark) yield return embark;
    }

    public static bool Prefix(Control __instance, MethodBase __originalMethod, object[] __args)
    {
        if (ReferenceEquals(confirmedScreen, __instance)) return true;
        if(ManorUi.IsOpen)return false;
        if(__instance.GetViewport().GuiGetFocusOwner() is Button {Name:var name} && name=="SpireLegacyManor") {ManorUi.Open();return false;}
        // The native tutorial confirmation resumes a launch here with a null sender.
        if (__instance is NCharacterSelectScreen && __args[0] == null) return true;
        var lobby = (__instance as NCharacterSelectScreen)?.Lobby ?? CoopBloodlines.Lobby;
        if (lobby == null) return true;
        var player = CoopBloodlines.Local(lobby);
        var character = CoopBloodlines.Character(player);
        var multiplayer = lobby.NetService.Type != MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Singleplayer;
        var random = character is RandomCharacter;
        var roll = random && !multiplayer ? RandomHeirEmbark.Preview(lobby) : null;
        var needsHeir = character is HeirCharacter || roll?.IsHeir == true || random && multiplayer;
        if (Runtime.Profile.active != null && needsHeir)
        {
            ManorUi.Notice = null;
            ManorUi.Open();
            return false;
        }
        if (!needsHeir || Runtime.Profile.offers.Count == 0) return true;
        if (CoopBloodlines.IsReady(player)) return false;

        var screen = __instance;
        var embark = (MethodInfo)__originalMethod;
        var arguments = __args;
        bool CanEmbark() => ReferenceEquals(CoopBloodlines.Lobby, lobby) && lobby.NetService.IsConnected
            && ReferenceEquals(CoopBloodlines.Character(CoopBloodlines.Local(lobby)), character)
            && (roll is null || roll.IsCurrent(lobby))
            && !CoopBloodlines.IsReady(CoopBloodlines.Local(lobby));
        ManorUi.OpenEmbarkPicker(screen, multiplayer, BlitzTraits.IsBlitz(lobby.GameMode), CanEmbark, () =>
        {
            if (!CanEmbark()) return;
            confirmedScreen = screen;
            try { ApiContract.Invoke(embark, screen, arguments); }
            finally { confirmedScreen = null; }
        }, random && multiplayer);
        return false;
    }
}

[HarmonyPatch(typeof(ActiveScreenContext),nameof(ActiveScreenContext.GetCurrentScreen))]
public static class ManorControllerContext
{
    public static bool Prefix(ref IScreenContext? __result)
    {
        if (!ManorUi.IsOpen) return true;
        __result = ManorUi.ScreenContext; return false;
    }
}

[HarmonyPatch]
public static class ManorCharacterMenu
{
    private static readonly MethodInfo Selection = ApiContract.Require(
        typeof(NCharacterSelectScreen), nameof(NCharacterSelectScreen.SelectCharacter), typeof(void),
        [typeof(NCharacterSelectButton)], [typeof(NCharacterSelectButton), typeof(CharacterModel)]);

    public static MethodBase TargetMethod() => Selection;

    internal static void Select(NCharacterSelectScreen screen, NCharacterSelectButton button) =>
        ApiContract.Invoke(Selection, screen, Selection.GetParameters().Length == 1 ? [button] : [button, button.Character]);

    public static void Postfix(NCharacterSelectScreen __instance, NCharacterSelectButton __0) =>
        ManorUi.Attach(__instance, __0.Character);
}

[HarmonyPatch(typeof(NCharacterSelectScreen),"get_InitialFocusedControl")]
public static class PreserveHeirControllerFocus
{
    public static void Postfix(NCharacterSelectScreen __instance,ref Control __result)
    {
        // Switching from touch/mouse to controller otherwise focuses the first
        // portrait, selects Ironclad, and hides the Heir's shortcut before it runs.
        var selected=(NCharacterSelectButton?)AccessTools.Field(typeof(NCharacterSelectScreen),"_selectedButton").GetValue(__instance);
        if(selected?.Character is HeirCharacter)__result=selected;
    }
}
