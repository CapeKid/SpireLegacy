using System.Text.Json;
using BaseLib.Abstracts;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Models;

namespace SpireLegacy;

internal static class HeirLocalization
{
    // Every language the base game ships besides English. Each file is keyed by the exact English text.
    internal static readonly string[] Languages =
        ["zhs", "zht", "jpn", "kor", "deu", "fra", "ita", "spa", "esp", "ptb", "pol", "rus", "tur", "tha", "ind", "ara"];

    private static readonly Dictionary<string, Dictionary<string, string>?> Translations = new();

    private static Dictionary<string, string>? Table(string? language)
    {
        if (language is null or "eng") return null;
        lock (Translations)
        {
            if (Translations.TryGetValue(language, out var cached)) return cached;
            using var stream = typeof(HeirLocalization).Assembly.GetManifestResourceStream($"SpireLegacy.Localization.{language}.json");
            var table = stream == null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
            Translations[language] = table;
            return table;
        }
    }

    internal static string Text(string english) =>
        Table(LocManager.Instance?.Language) is {} table ? table.GetValueOrDefault(english, english) : english;

    internal static string Format(FormattableString text) => string.Format(Text(text.Format), text.GetArguments());

    internal static string Localized(this Design.Row row, string field) => Text(row.Text(field));

    internal static List<(string, string)> Entries(params (string Key, string English)[] entries) =>
        entries.Select(entry => (entry.Key, Text(entry.English))).ToList();

    internal static void ApplyFont(Control control)
    {
        if (LocManager.Instance?.Language is {} language && language != "eng" && FontManager.GetSubstituteFont(language, FontType.Regular) is {} font)
            control.AddThemeFontOverride("font", font);
        else
            control.RemoveThemeFontOverride("font");
    }

    private static readonly (Type Model, string Table)[] Tables =
    [
        (typeof(LegacyCard), "cards"), (typeof(HeirCharacter), "characters"),
        (typeof(LegacyPower), "powers"), (typeof(FamilyDropRelic), "relics"),
        (typeof(BloodlineRelic), "relics"), (typeof(FamilyPotion), "potions")
    ];

    private static readonly Type[] ModelTypes = typeof(HeirLocalization).Assembly.GetTypes()
        .Where(type => !type.IsAbstract && typeof(ILocalizationProvider).IsAssignableFrom(type)).ToArray();
    private static bool modelsReady;

    private static void RegisterModels()
    {
        foreach (var (model, table) in Tables)
        {
            var translations = new Dictionary<string, string>();
            foreach (var type in ModelTypes.Where(model.IsAssignableFrom))
            {
                var id = ModelDb.GetId(type);
                var content = (ILocalizationProvider)ModelDb.GetById<AbstractModel>(id);
                foreach (var (key, value) in content.Localization ?? [])
                    translations.Add($"{id.Entry}.{key}", value);
            }
            LocManager.Instance.GetTable(table).MergeWith(translations);
        }
    }

    [HarmonyPatch(typeof(ModelDb), nameof(ModelDb.Init))]
    private static class InitialModelLocalization
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            RegisterModels();
            modelsReady = true;
        }
    }

    [HarmonyPatch(typeof(LocManager), "TriggerLocaleChange")]
    private static class ReloadModelLocalization
    {
        // The first locale load can occur before the native model database exists.
        private static void Prefix()
        {
            if (modelsReady) RegisterModels();
        }
    }
}
