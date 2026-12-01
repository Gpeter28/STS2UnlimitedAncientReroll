using System.Text.Json;
using MegaCrit.Sts2.Core.Localization;

namespace AncientUnlimitedReroll;

internal static class ModLocalization
{
    internal sealed record Strings(
        string OptionTitle, string OptionDescription,
        string LimitReached, string PerRun, string PerAncient, string SettingsHint,
        string SettingsTitle, string SaveSettings);

    private static readonly Strings English = Load("eng");
    private static readonly Strings SimplifiedChinese = Load("zhs");
    private static readonly Strings TraditionalChinese = Load("zht");

    internal static Strings Current => ForLanguage(LocManager.Instance?.Language);

    internal static string OptionText(bool title, bool locked)
    {
        var strings = Current;
        return title ? strings.OptionTitle : locked ? strings.LimitReached : strings.OptionDescription;
    }

    private static Strings ForLanguage(string? language) => language switch
    {
        "zhs" => SimplifiedChinese,
        "zht" => TraditionalChinese,
        _ => English
    };

    private static Strings Load(string language)
    {
        var resource = $"AncientUnlimitedReroll.localization.{language}.json";
        using var stream = typeof(ModLocalization).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded localization: {resource}");
        return JsonSerializer.Deserialize<Strings>(stream)
            ?? throw new InvalidOperationException($"Empty embedded localization: {resource}");
    }

}
