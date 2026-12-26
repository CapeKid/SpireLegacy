using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpireLegacy;

// Reached only through the isolated, opt-in native test bridge.
public static class ManorAuditOracle
{
    private static SceneTree Tree=>(SceneTree)Engine.GetMainLoop();
    private static (ISaveStore Store, string Path) SoloSave()
    {
        var saves = SaveManager.Instance;
        var store = (ISaveStore)AccessTools.Field(typeof(SaveManager), "_saveStore").GetValue(saves)!;
        return (store, RunSaveManager.GetRunSavePath(saves.CurrentProfileId, "current_run.save", true));
    }
    public static string CaptureRecoverySave()
    {
        var (store, path) = SoloSave();
        return store.ReadFile(path) ?? throw new InvalidDataException("Missing native recovery fixture save.");
    }
    private static Button? Find(string name) => NativeTestBridge.Descendants(Tree.Root).OfType<Button>()
        .SingleOrDefault(button => button.IsVisibleInTree() && button.Name == name);
    private static void Press(string name) => (Find(name) ?? throw new InvalidDataException("Missing button " + name))
        .EmitSignal(Button.SignalName.Pressed);
    private static bool Says(string text) => NativeTestBridge.Descendants(Tree.Root).OfType<Label>()
        .Any(label => label.IsVisibleInTree() && label.Text.Contains(text));
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
    private static void OpenManor()
    {
        ManorUi.Close();
        ManorUi.Notice = null;
        ManorUi.Open();
    }
    // family.json apart from the run fields, which Reset current heir may change.
    private static JsonObject Progress()
    {
        var node = JsonSerializer.SerializeToNode(FamilyProfile.Load(Runtime.FamilyPath), FamilyProfile.JsonOptions)!.AsObject();
        node.Remove("active"); node.Remove("selected");
        return node;
    }
    private static string Diff(JsonObject a, JsonObject b) => string.Join(", ", a.Select(p => p.Key).Union(b.Select(p => p.Key))
        .Where(k => !JsonNode.DeepEquals(a[k], b[k])).Select(k => $"{k}: {a[k]?.ToJsonString()} -> {b[k]?.ToJsonString()}"));
    private const string Reset = "ManorResetHeir", Confirm = "ManorConfirmResetHeir", Cancel = "ManorCancelResetHeir";

    // #223: Reset current heir is always offered, keeps progress byte-identical, and leaves native saves alone.
    public static object StuckRun(string fixture)
    {
        var profile = Runtime.Profile;
        Require(profile.active is null, "Expected a fresh isolated family.");
        profile.crowns = 250;
        profile.manor[Design.Rows("manor").First().Text("id")] = 1;
        var run = profile.Begin(178);
        profile.Save(Runtime.FamilyPath);
        var original = Progress();
        var saves = SaveManager.Instance;
        var (store, solo) = SoloSave();
        var otherProfile = saves.CurrentProfileId == 1 ? 2 : 1;
        var backup = RunSaveManager.GetRunSavePath(otherProfile, "current_run_mp.save", true) + ".backup";
        var coOp = RunSaveManager.GetRunSavePath(saves.CurrentProfileId, "current_run_mp.save", true);
        void WithSave(string path, Action check)
        {
            Require(!store.FileExists(path), "Fixture attempted to overwrite a save.");
            store.CreateDirectory(path[..path.LastIndexOf('/')]);
            store.WriteFile(path, fixture);
            try
            {
                check();
                Require(store.ReadFile(path) == fixture, "Reset changed the native save.");
            }
            finally { store.DeleteFile(path); }
        }
        void ResetWith(string path, StuckRunRecovery.Status expected, string? abandon, string message) => WithSave(path, () =>
        {
            if (profile.active is null) { run = profile.Begin(178); profile.Save(Runtime.FamilyPath); }
            original = Progress();
            OpenManor();
            var status = StuckRunRecovery.Check();
            Require(status == expected && Find(Reset) is not null, $"{message} Status={status}.");
            Press(Reset);
            foreach (var name in (string[])["ManorAbandonSoloSave", "ManorAbandonCoOpSave"])
                Require((Find(name) is not null) == (name == abandon), message + " Wrong abandon offer: " + name);
            Require(Says("Kept: 250 crowns, Manor upgrades"), message + " Missing the kept-progress summary.");
            Press(Confirm);
            Require(profile.active is null && profile.selected is null && JsonNode.DeepEquals(original, Progress()),
                message + " Reset changed more than the run fields: " + Diff(original, Progress()));
            Require(StuckRunRecovery.LastDiagnostic?.Contains("action=reset done=True status=" + expected) == true,
                message + " Missing diagnostic: " + StuckRunRecovery.LastDiagnostic);
        });
        ResetWith(solo, StuckRunRecovery.Status.CurrentSave, "ManorAbandonSoloSave", "Solo save.");
        ResetWith(coOp, StuckRunRecovery.Status.CoOpSave, "ManorAbandonCoOpSave", "Co-op save.");
        ResetWith(backup, StuckRunRecovery.Status.OtherProfile, null, "Other profile backup.");

        // A co-op record without a local save (a client after the host stopped).
        run = profile.Begin(178);
        run.coop = true;
        profile.Save(Runtime.FamilyPath);
        OpenManor();
        Require(Says("Use Reset current heir below."), "Missing the stuck-run pointer.");
        Press(Reset);
        Require(Says("If the co-op host resumes that climb later, rejoining restores it."), "Missing the co-op rejoin note.");
        Press(Cancel);
        Require(profile.active?.id == run.id && Find(Reset) is not null, "Cancelling changed the active record.");

        // A dead heir from an old save, and a record that changes while the page is open.
        run.coop = false;
        run.floors = 9;
        Press(Reset);
        var stale = run.id;
        profile.active = null;
        run = profile.Begin(179);
        profile.Save(Runtime.FamilyPath);
        original = Progress();
        Press(Confirm);
        Require(profile.active?.id == run.id && Says("The active run changed."), "Confirmation did not recheck the record.");
        Press(Reset);
        Press(Confirm);
        Require(profile.active is null && JsonNode.DeepEquals(original, Progress()), "Dead heir reset changed progress.");
        Require(stale != run.id, "Fixture reused a run id.");

        // Nothing recorded: still offered, and harmless.
        OpenManor();
        Press(Reset);
        Require(Says("nothing to clear"), "Missing the empty-state text.");
        Press(Confirm);
        Require(JsonNode.DeepEquals(original, Progress()), "Empty reset changed progress.");
        ManorUi.Close();
        return new { soloSaveKept = true, coOpSaveKept = true, otherProfileBackupKept = true, coOpRecordCleared = true,
            cancelPreservedRecord = true, recheckedAtConfirmation = true, deadHeirCleared = true, emptyReset = true, progressPreserved = true, diagnostic = true };
    }

    // #223: abandon a native save in place through the game's own confirmation.
    public static async Task<object> AbandonInPlace(string fixture, bool coOp, bool confirm, string? paidRunId = null)
    {
        var profile = Runtime.Profile;
        Require(profile.active is null, "Expected no active record.");
        var saves = SaveManager.Instance;
        var (store, solo) = SoloSave();
        var path = coOp ? RunSaveManager.GetRunSavePath(saves.CurrentProfileId, "current_run_mp.save", true) : solo;
        Require(!store.FileExists(path), "Fixture attempted to overwrite a save.");
        store.CreateDirectory(path[..path.LastIndexOf('/')]);
        store.WriteFile(path, fixture);
        var run = profile.Begin(180);
        if (coOp) run.coop = true;
        // Match the record to the saved climb, as if it was never settled, so abandoning it pays its crowns.
        if (paidRunId is not null) { run.id = paidRunId; run.ownerNetId = 1; profile.settledId = ""; profile.chronicle.settledRuns.Remove(paidRunId); }
        profile.Save(Runtime.FamilyPath);
        var before = Progress();
        try
        {
            OpenManor();
            Press(Reset);
            Press(coOp ? "ManorAbandonCoOpSave" : "ManorAbandonSoloSave");
            Node? popup = null;
            for (var frame = 0; frame < 60 && popup is null; frame++)
            {
                await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
                popup = NativeTestBridge.Descendants(Tree.Root).FirstOrDefault(node => node.IsInsideTree() &&
                    (coOp ? node is MegaCrit.Sts2.Core.Nodes.Multiplayer.NGenericPopup : node is MegaCrit.Sts2.Core.Nodes.CommonUi.NAbandonRunConfirmPopup));
            }
            Require(popup is not null && !ManorUi.IsOpen, "The native Abandon confirmation did not open over a closed Manor.");
            var answer = AccessTools.Method(popup!.GetType(), confirm ? "OnYesButtonPressed" : "OnNoButtonPressed");
            answer.Invoke(popup, answer.GetParameters().Select(_ => (object?)null).ToArray());
            for (var frame = 0; frame < 120 && !ManorUi.IsOpen; frame++)
                await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            Require(ManorUi.IsOpen && Find(Reset) is not null, "The Manor did not reopen after the native popup.");
            var exists = store.FileExists(path);
            if (confirm)
            {
                Require(!exists && profile.active is null && Says("Saved climb abandoned and heir reset."), "Abandon in place did not clear the save and record.");
                var after = Progress();
                foreach (var key in new[] { "manor", "family", "motto", "banner", "emblem", "familyId" })
                    Require(JsonNode.DeepEquals(before[key], after[key]), "Abandon in place changed " + key);
                var gained = after["crowns"]!.GetValue<int>() - before["crowns"]!.GetValue<int>();
                Require(paidRunId is null ? gained >= 0 : gained > 0, $"Abandon in place changed crowns by {gained}.");
                Require(Says("Your crowns and Manor upgrades are unchanged.") == (gained == 0) && Says("The crowns it earned were added to your family.") == (gained > 0),
                    $"The abandon notice does not match a crown change of {gained}.");
            }
            else
                Require(exists && profile.active?.id == run.id && Says("The saved climb was kept.") && JsonNode.DeepEquals(before, Progress()),
                    "Declining the native popup changed the save or record.");
            Require(StuckRunRecovery.LastDiagnostic?.Contains("action=abandon-" + (coOp ? "coop" : "solo") + " done=" + confirm) == true,
                "Missing abandon diagnostic: " + StuckRunRecovery.LastDiagnostic);
            ManorUi.Close();
            return new { coOp, confirm, saveRemains = exists, active = profile.active is not null, profile.crowns };
        }
        finally
        {
            if (store.FileExists(path)) store.DeleteFile(path);
            if (store.FileExists(path + ".backup")) store.DeleteFile(path + ".backup");
            if (profile.active is { } left) { profile.CommitResetHeir(left.id, Runtime.FamilyPath); }
        }
    }

    // A banner changed mid-climb reaches the top-bar crest, and a failed save changes nothing and says so.
    public static async Task<object> BannerMidClimb()
    {
        var profile = Runtime.Profile;
        var crest = MegaCrit.Sts2.Core.Nodes.NRun.Instance!.GlobalUi.TopBar.Portrait.GetNode<Button>(HeirRunDetailsButton.ButtonName);
        Color Shown() => NativeTestBridge.Descendants(crest).OfType<Polygon2D>().Single(node => node.Name == "FamilyBanner" && !node.IsQueuedForDeletion()).Color;
        const string failed = "The family file could not be saved.";
        var (color, symbol) = (profile.banner, profile.emblem);
        try
        {
            OpenManor();
            var before = Progress();
            foreach (var name in new[] { "ManorBannerColor", "ManorBannerEmblem" })
            {
                FamilyStore.Fault.Value = step => { if (step == "before-commit") throw new IOException("Injected"); };
                try { Press(name); } finally { FamilyStore.Fault.Value = null; }
                Require(Says(failed) && (profile.banner, profile.emblem) == (color, symbol) && JsonNode.DeepEquals(before, Progress()),
                    name + " did not report a failed save, or changed the family.");
            }
            Press("ManorBannerColor");
            Require(!Says(failed) && profile.banner != color && FamilyProfile.Load(Runtime.FamilyPath).banner == profile.banner, "The banner color was not saved.");
            var expected = ManorUi.BannerColorFor(profile.banner);
            for (var frame = 0; frame < 5; frame++) await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            var shown = Shown();
            Require(shown == expected && expected != ManorUi.BannerColorFor(color), $"The top-bar crest shows {shown}, expected {expected}.");
            return new { from = color, to = profile.banner, crest = shown.ToHtml() };
        }
        finally
        {
            profile.CommitBanner(color, symbol, Runtime.FamilyPath);
            ManorUi.Notice = null; ManorUi.Close();
        }
    }

    // Library and Healing Garden bonuses: what this turn drew, and what the relic shows.
    public static object Fights(MegaCrit.Sts2.Core.Runs.RunState run, int hp, bool oldRules)
    {
        var player = run.Players.Single(); var relic = player.Relics.OfType<BloodlineRelic>().Single();
        // A climb begun before the change: a finished Library and Garden with flat bonuses.
        if (oldRules && PlayerBloodlines.State(player) is { } state) { state.manorRules = 0; state.bonuses["draw"] = 1; state.bonuses["heal"] = 2; }
        if (hp > 0) player.Creature.SetCurrentHpInternal(hp);
        return new { turn = player.PlayerCombatState?.TurnNumber, hand = player.PlayerCombatState?.Hand.Cards.Count, hp = player.Creature.CurrentHp, relic.FightsWon, relic.ShowCounter,
            counter = relic.DisplayAmount, status = relic.Status.ToString(),
            tips = relic.HoverTips.OfType<MegaCrit.Sts2.Core.HoverTips.HoverTip>().Select(tip => tip.Title + ": " + tip.Description).ToArray() };
    }
    public static object LaunchRun()
    {
        var bar = MegaCrit.Sts2.Core.Nodes.NRun.Instance!.GlobalUi.TopBar;
        var button = bar.Portrait.GetNode<Button>(HeirRunDetailsButton.ButtonName);
        Require(button.IsVisibleInTree() && !string.IsNullOrWhiteSpace(button.TooltipText), "The Family / Traits crest has no visible entry or tooltip.");
        Require(bar.Hp.FindValidFocusNeighbor(Side.Left) == button && button.FindValidFocusNeighbor(Side.Right) == bar.Hp,
            "The Family / Traits crest is missing from controller navigation.");
        button.GrabFocus();
        Require(button.HasFocus(), "The Family / Traits crest could not receive focus.");
        button.EmitSignal(Button.SignalName.Pressed);return Inspect();
    }
    public static object Duplicate(string text)
    {
        var button=NativeTestBridge.Descendants(Tree.Root).OfType<Button>().First(b=>b.IsVisibleInTree()&&!b.Disabled&&b.Text==text);
        button.GrabFocus();button.EmitSignal(Button.SignalName.Pressed);button.EmitSignal(Button.SignalName.Pressed);
        return new {removed=!button.IsInsideTree(),state=Inspect()};
    }
    public static object Traits(int offset)
    {
        if(Runtime.Profile.active!=null)throw new InvalidOperationException("End the private run before replacing offers.");
        var rows=Design.Rows("traits").OrderByDescending(r=>r.Text("summary").Length).Skip(offset).Take(3).ToArray();
        if(rows.Length==0)throw new ArgumentOutOfRangeException(nameof(offset));
        Runtime.Profile.offers=rows.Select((r,i)=>new FamilyProfile.Heir{name="ABCDEFGHIJKLMNOPQRSTUVWX",classId=new[]{"knight","mage","ranger"}[i%3],traits=[r.Text("id")]}).ToList();
        Runtime.Profile.Save(Runtime.FamilyPath);
        ManorUi.Close();
        OpenEmbarkPicker();
        return new {total=Design.Rows("traits").Count(),traits=rows.Select(r=>new{id=r.Text("id"),name=r.Text("name"),summary=r.Text("summary")}).ToArray()};
    }
    public static void OpenEmbarkPicker()
    {
        var type = typeof(NCharacterSelectScreen);
        var screen = NativeTestBridge.Descendants(Tree.Root).OfType<NCharacterSelectScreen>().Single(node => node.IsVisibleInTree());
        var button = AccessTools.Field(type, "_embarkButton").GetValue(screen);
        AccessTools.Method(type, "OnEmbarkPressed").Invoke(screen, [button]);
    }
    public static object Inspect()
    {
        var root=NativeTestBridge.Descendants(Tree.Root).OfType<ManorInput>().SingleOrDefault();
        var focus=Tree.Root.GuiGetFocusOwner();
        object Rect(Control c)=>new {x=c.GetGlobalRect().Position.X,y=c.GetGlobalRect().Position.Y,width=c.Size.X,height=c.Size.Y};
        return new {open=ManorUi.IsOpen,paused=Tree.Paused,window=DisplayServer.WindowGetSize().ToString(),viewport=Tree.Root.GetVisibleRect().Size.ToString(),
            focus=focus?.Name.ToString(),focusType=focus?.GetType().Name,focusText=focus is Button b?b.Text:focus is LineEdit e?e.Text:null,
            controls=root==null?[]:NativeTestBridge.Descendants(root).OfType<Control>().Where(c=>c.IsVisibleInTree()).Select(c=>new {name=c.Name.ToString(),type=c.GetType().Name,focusable=c.FocusMode==Control.FocusModeEnum.All,disabled=c is Button b&&b.Disabled,text=c is Button button?button.Text:c is Label label?label.Text:c is LineEdit edit?edit.Text:null,rect=Rect(c)}).ToArray()};
    }
    public static async Task<object> Resize(int width,int height)
    {
        if(width is <800 or >2560||height is <600 or >1600)throw new ArgumentOutOfRangeException();
        var settings=MegaCrit.Sts2.Core.Saves.SaveManager.Instance.SettingsSave;
        settings.Fullscreen=false;settings.WindowSize=new(width,height);settings.WindowPosition=new(-2000,-2000);
        settings.AspectRatioSetting=width*10==height*16?MegaCrit.Sts2.Core.Settings.AspectRatioSetting.SixteenByTen:
            width*3==height*4?MegaCrit.Sts2.Core.Settings.AspectRatioSetting.FourByThree:MegaCrit.Sts2.Core.Settings.AspectRatioSetting.SixteenByNine;
        MegaCrit.Sts2.Core.Nodes.NGame.Instance!.ApplyDisplaySettings();
        for(var i=0;i<4;i++)await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
        return Inspect();
    }
}
