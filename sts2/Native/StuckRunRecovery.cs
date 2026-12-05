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
            if (CoopBloodlines.Lobby?.NetService.Type is NetGameType.Host or NetGameType.Client)
                return Status.Lobby;
            // A co-op client keeps no local save of the host's climb. If the host resumes it
            // later, rejoining adopts the record again, so clearing it loses nothing.
            return Status.Clearable;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            return Status.Unknown;
        }
    }

    internal static string? Guidance(Status status) => status switch
    {
        Status.LiveRun => "Finish or abandon the current climb before starting another.",
        Status.Lobby => "Leave the co-op lobby to clear an old run record.",
        Status.CurrentSave => "A saved climb still exists. Use Continue or Abandon on the main menu. Abandon works even if the climb can no longer be continued.",
        Status.CoOpSave => "A saved co-op climb still exists. Open Multiplayer on the main menu to continue or abandon it.",
        Status.OtherProfile => "Another game profile has a saved climb. Switch profiles to check for Continue or Abandon.",
        Status.Unknown => "The game could not check for saved climbs. Return to the main menu and try again.",
        _ => null
    };
}
