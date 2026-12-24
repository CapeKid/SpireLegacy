using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;

namespace SpireLegacy;

/// <summary>Lab only: repeats the game's run and main menu preloads to provoke the native loader race.</summary>
public static class PreloadStressOracle
{
    private static bool excludeMod;
    internal static bool ExcludeMod { get => excludeMod; set { PreloadStressFilter.Install(); excludeMod = value; } }
    private static readonly HashSet<string> modPaths = new();
    private static int excluded;
    internal static bool IsMod(string path) => path.Contains("SpireLegacy", StringComparison.OrdinalIgnoreCase);
    internal static IEnumerable<string> Filter(IEnumerable<string> paths)
    {
        var all = paths.ToArray();
        foreach (var path in all.Where(IsMod)) modPaths.Add(path);
        if (!ExcludeMod) return all;
        excluded += all.Count(IsMod);
        return all.Where(p => !IsMod(p)).ToArray();
    }
    public static async Task<object> Run(CharacterModel character, int rounds, bool fix, bool excludeMod)
    {
        PreloadRace.Enabled = fix; ExcludeMod = excludeMod; modPaths.Clear(); excluded = 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            for (var i = 0; i < rounds; i++)
            {
                await PreloadManager.LoadRunAssets([character]);
                await PreloadManager.LoadCommonAndMainMenuAssets();
                await Idle();
            }
        }
        finally { PreloadRace.Enabled = true; ExcludeMod = false; }
        return new { rounds, fix, excludeMod, excluded, ms = watch.ElapsedMilliseconds, modPaths = modPaths.Order().ToArray() };
    }
    private static async Task Idle()
    {
        var loader = NAssetLoader.Instance;
        do await loader.ToSignal(loader.GetTree(), Godot.SceneTree.SignalName.ProcessFrame);
        while (Traverse.Create(loader).Field("_currentSession").GetValue<AssetLoadingSession>() is { IsCompleted: false }
            || Traverse.Create(loader).Field("_sessions").Property<int>("Count").Value > 0);
    }
}

// Installed only by the lab commands. It must not carry [HarmonyPatch]: startup installs every such class and
// treats one that patches nothing as a broken game API, which unloads the mod (3.0.8).
public static class PreloadStressFilter
{
    private static bool installed;
    public static void Install()
    {
        if (installed) return;
        new Harmony(NativeStartup.Owner + ".PreloadStress").Patch(AccessTools.Method(typeof(AssetCache), nameof(AssetCache.CreateSession)), prefix: new HarmonyMethod(typeof(PreloadStressFilter), nameof(Prefix)));
        installed = true;
    }
    public static void Prefix(ref IEnumerable<string> paths) => paths = PreloadStressOracle.Filter(paths);
}
