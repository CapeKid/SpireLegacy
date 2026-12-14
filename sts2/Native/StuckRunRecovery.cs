using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;

namespace SpireLegacy;

internal static class StuckRunRecovery
{
    internal enum Status { Clearable, LiveRun, Lobby, CurrentSave, CoOpSave, OtherProfile, Unknown }

    // Use the game's own save store so this checks both local and Steam-backed saves.
    private static readonly System.Reflection.FieldInfo? SaveStore = AccessTools.Field(typeof(SaveManager), "_saveStore");
    private const string SoloFile = "current_run.save", CoOpFile = "current_run_mp.save";

    internal static Status Check()
    {
        if (NRun.Instance is not null || RunManager.Instance.IsInProgress) return Status.LiveRun;
        var saves = SaveManager.Instance;
        try
        {
            if (!saves.IsProfileInitialized || saves.CurrentRunSaveTask is { IsCompleted: false })
                return Status.Unknown;
            if (saves.HasRunSave) return Status.CurrentSave;
            // The main menu hides co-op saves; the Multiplayer menu continues or abandons them.
            if (saves.HasMultiplayerRunSave) return Status.CoOpSave;
            if (SaveStore?.GetValue(saves) is not ISaveStore store) return Status.Unknown;

            // The family file is shared across the game's three profile slots.
            // Check modded paths directly, even when a mod mismatch hides Continue.
            for (var profile = 1; profile <= 3; profile++)
            foreach (var file in (string[])[SoloFile, CoOpFile])
            {
                var path = RunSaveManager.GetRunSavePath(profile, file, true);
                if (!store.FileExists(path) && !store.FileExists(path + ".backup")) continue;
                if (profile != saves.CurrentProfileId) return Status.OtherProfile;
                return file == CoOpFile ? Status.CoOpSave : Status.CurrentSave;
            }

            // A lobby may be about to resume the recorded climb.
            if (InLobby) return Status.Lobby;
            // A co-op client keeps no local save of the host's climb. If the host resumes it
            // later, rejoining adopts the record again, so clearing it loses nothing.
            return Status.Clearable;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Status.Unknown;
        }
    }

    internal static bool InLobby => CoopBloodlines.Lobby?.NetService.Type is NetGameType.Host or NetGameType.Client;

    internal static string? Guidance(Status status) => status switch
    {
        Status.LiveRun => "Finish or abandon the current climb before starting another.",
        Status.Lobby => "Leave the co-op lobby before resetting your heir.",
        Status.CurrentSave => "A saved climb still exists. Continue it from the main menu, or use Reset current heir to abandon it here.",
        Status.CoOpSave => "A saved co-op climb still exists. Continue it from Multiplayer, or use Reset current heir to abandon it here.",
        Status.OtherProfile => "Another game profile has a saved climb. Switch profiles to continue or abandon it, or use Reset current heir.",
        Status.Unknown => "The game could not check for saved climbs. Reset current heir still works and keeps your progress.",
        _ => null
    };

    internal static string? LastDiagnostic { get; private set; }

    // One line in godot.log per reset or in-place abandon, for support requests (#223).
    internal static void Log(string action, Status status, FamilyProfile.FamilyRun? run, bool done)
    {
        var saves = SaveManager.Instance;
        bool Safe(Func<bool> read) { try { return read(); } catch (Exception) { return false; } }
        Godot.GD.Print(LastDiagnostic = $"[Spire Legacy] Reset current heir: action={action} done={done} status={status} run={run?.id ?? "none"} " +
            $"coop={run?.coop ?? false} floors={run?.floors ?? 0} generation={Runtime.Profile.generation} crowns={Runtime.Profile.crowns} " +
            $"soloSave={Safe(() => saves.HasRunSave)} coOpSave={Safe(() => saves.HasMultiplayerRunSave)} profile={(Safe(() => saves.IsProfileInitialized) ? saves.CurrentProfileId : 0)} " +
            $"version={CardPlayDiagnostics.Version}");
    }

    // Open the game's own Abandon confirmation for the save on this game profile, so it records
    // run history and progress as the main menu would. Returns once the popup has closed.
    internal static async Task AbandonNative(bool coOp)
    {
        var tree = (Godot.SceneTree)Godot.Engine.GetMainLoop();
        var menu = MegaCrit.Sts2.Core.Nodes.NGame.Instance?.MainMenu ?? throw new InvalidOperationException("The main menu is not open.");
        // A freed popup can leave a stale reference that makes the container refuse new popups.
        if (MegaCrit.Sts2.Core.Nodes.CommonUi.NModalContainer.Instance is { } modals && modals.OpenModal is Godot.GodotObject stale && !Godot.GodotObject.IsInstanceValid(stale))
            AccessTools.Property(modals.GetType(), "OpenModal").SetValue(modals, null);
        if (coOp)
        {
            var stack = menu.SubmenuStack;
            var submenu = AccessTools.Method(stack.GetType(), "GetSubmenuType", [typeof(Type)])
                .Invoke(stack, [typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMultiplayerSubmenu)]);
            await (Task)AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMultiplayerSubmenu), "TryAbandonMultiplayerRun").Invoke(submenu, [])!;
            return;
        }
        AccessTools.Method(menu.GetType(), "RefreshButtons").Invoke(menu, null);
        var press = AccessTools.Method(menu.GetType(), "OnAbandonRunButtonPressed");
        press.Invoke(menu, press.GetParameters().Select(_ => (object?)null).ToArray());
        MegaCrit.Sts2.Core.Nodes.CommonUi.NAbandonRunConfirmPopup? popup = null;
        for (var frame = 0; frame < 30 && popup is null; frame++)
        {
            await tree.ToSignal(tree, Godot.SceneTree.SignalName.ProcessFrame);
            popup = Popup<MegaCrit.Sts2.Core.Nodes.CommonUi.NAbandonRunConfirmPopup>(tree.Root);
        }
        if (popup is null)
        {
            var open = MegaCrit.Sts2.Core.Nodes.CommonUi.NModalContainer.Instance?.OpenModal as Godot.Node;
            throw new InvalidOperationException($"The Abandon confirmation did not open. Open modal: {open?.GetType().Name ?? "none"} " +
                $"valid={open is not null && Godot.GodotObject.IsInstanceValid(open)} inTree={open is not null && Godot.GodotObject.IsInstanceValid(open) && open.IsInsideTree()}");
        }
        await popup.ToSignal(popup, Godot.Node.SignalName.TreeExited);
        await tree.ToSignal(tree, Godot.SceneTree.SignalName.ProcessFrame);
    }

    private static T? Popup<T>(Godot.Node node) where T : Godot.Node
    {
        if (node is T found) return found;
        foreach (var child in node.GetChildren())
            if (Popup<T>(child) is { } match) return match;
        return null;
    }
}
