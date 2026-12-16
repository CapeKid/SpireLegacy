using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace SpireLegacy;

/// <summary>
/// BaseLib appends the Heir to ModelDb.AllCharacters. The native post-run unlock checks use that list for their
/// "every character" requirements (Dread needs an Ascension 10 win and the Daily and Orobas need a run with each
/// character), so the mod would add Heir runs to those requirements (#245). This keeps them to the native roster.
/// </summary>
[HarmonyPatch(typeof(ProgressSaveManager), "UpdateEpochsPostRun")]
internal static class NativeUnlockRequirements
{
    private static readonly MethodInfo AllCharacters = AccessTools.PropertyGetter(typeof(ModelDb), nameof(ModelDb.AllCharacters));
    internal static readonly MethodInfo Replacement = AccessTools.Method(typeof(NativeUnlockRequirements), nameof(NativeCharacters));

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(AllCharacters))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = Replacement;
            }
            yield return instruction;
        }
    }

    internal static IEnumerable<CharacterModel> NativeCharacters() =>
        ModelDb.AllCharacters.Where(character => character is not HeirCharacter);
}

// Runs the native post-run unlock checks on throwaway progress; entered only via HEIR_TEST_MODE.
public static class NativeUnlockRequirementsOracle
{
    public static object Check()
    {
        var method = AccessTools.Method(typeof(ProgressSaveManager), "UpdateEpochsPostRun")!;
        var manager = (ProgressSaveManager)AccessTools.Field(typeof(SaveManager), "_progressSaveManager")!.GetValue(SaveManager.Instance)!;
        var natives = NativeUnlockRequirements.NativeCharacters().ToList();
        var heir = ModelDb.Character<HeirCharacter>();
        var original = manager.Progress;
        var heirSelectable = manager.GenerateUnlockState().Characters.Contains(heir);

        // Native prerequisites: every native character has an Ascension 10 win. The run itself is an Ironclad A10 win.
        List<string> Unlocked(IEnumerable<CharacterModel> withStats, CharacterModel runCharacter)
        {
            var progress = new ProgressState();
            foreach (var character in withStats)
            {
                var stats = progress.GetOrCreateCharacterStats(character.Id);
                // v0.111 gates on MaxAscension; later versions on HighestAscensionWon.
                foreach (var name in new[] { "MaxAscension", "HighestAscensionWon" }) AccessTools.Property(typeof(CharacterStats), name)?.SetValue(stats, 10);
            }
            manager.Progress = progress;
            var player = new SerializablePlayer { CharacterId = runCharacter.Id, DiscoveredEpochs = new List<string>() };
            var run = new SerializableRun { Ascension = 10, Players = [player] };
            AccessTools.Property(typeof(SerializableRun), "GameMode")?.SetValue(run, Enum.Parse(typeof(GameMode), "Standard"));
            method.Invoke(manager, [player, run, true]);
            return progress.Epochs.Where(e => progress.IsEpochObtained(e.Id)).Select(e => e.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        try
        {
            var ironclad = ModelDb.Character<Ironclad>();
            var allNatives = Unlocked(natives, ironclad);
            var oneMissing = Unlocked(natives.Where(c => c is not MegaCrit.Sts2.Core.Models.Characters.Silent), ironclad);
            var withHeir = Unlocked(natives.Append(heir), ironclad);
            var heirRun = Unlocked(natives.Append(heir), heir);
            var patched = PatchProcessor.GetCurrentInstructions(method);
            return new
            {
                natives = natives.Select(c => c.Id.ToString()).ToArray(),
                heirInAllCharacters = ModelDb.AllCharacters.Contains(heir),
                heirSelectable,
                allNatives, oneMissing, withHeir, heirRun,
                callsAllCharacters = patched.Any(i => i.Calls(AccessTools.PropertyGetter(typeof(ModelDb), nameof(ModelDb.AllCharacters)))),
                callsNativeCharacters = patched.Any(i => i.Calls(NativeUnlockRequirements.Replacement)),
                patchOwned = Harmony.GetPatchInfo(method)?.Owners.Contains(NativeStartup.Owner) == true,
            };
        }
        finally { manager.Progress = original; }
    }
}
