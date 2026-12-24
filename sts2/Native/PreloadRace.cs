using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;

namespace SpireLegacy;

// The game preloads scenes on Godot's worker threads while the main thread collects finished ones. Collecting a
// resource creates its C# wrapper, and a worker that references the same resource at that moment (a scene that
// uses a shared texture or material) reads the half-made wrapper and crashes the game in native code.
// Collect only once no load in the batch is still running.
[HarmonyPatch(typeof(AssetLoadingSession), "FinalizeLoading")]
public static class PreloadRace
{
    // The lab turns this off to reproduce the crash.
    internal static bool Enabled = true;
    private static readonly AccessTools.FieldRef<AssetLoadingSession, Queue<string>> Loading = AccessTools.FieldRefAccess<AssetLoadingSession, Queue<string>>("_loading");
    private static readonly AccessTools.FieldRef<AssetLoadingSession, Queue<string>> ToLoad = AccessTools.FieldRefAccess<AssetLoadingSession, Queue<string>>("_toLoad");
    public static bool Prefix(AssetLoadingSession __instance) => !Enabled || Loading(__instance).Count == 0 && ToLoad(__instance).Count == 0;
}
