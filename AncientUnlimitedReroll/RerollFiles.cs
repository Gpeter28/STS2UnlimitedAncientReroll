using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Logging;

namespace AncientUnlimitedReroll;

internal sealed record RerollLimits(int PerRun, int PerAncient)
{
    public static readonly RerollLimits Unlimited = new(0, 0);

    public bool IsUnlimited => PerRun == 0 && PerAncient == 0;
}

internal sealed record RerollUsage(string Encounter, long RunCount, long EncounterCount)
{
    public static readonly RerollUsage Empty = new("", 0, 0);

    public long At(string encounter) => Encounter == encounter ? EncounterCount : 0;
}

internal sealed record RerollRunSave(ulong Seed, long StartTime, RerollLimits Limits, Dictionary<ulong, RerollUsage> Usage);

internal static class RerollFiles
{
    private static string PathFor(string name) =>
        ProjectSettings.GlobalizePath($"user://AncientUnlimitedReroll/{name}.json");

    public static T? Read<T>(string name) where T : class
    {
        var path = PathFor(name);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Log.Warn($"AncientUnlimitedReroll could not read {name}: {ex.Message}");
            return null;
        }
    }

    public static void Write<T>(string name, T data)
    {
        var path = PathFor(name);
        var temporaryPath = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(data));
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"AncientUnlimitedReroll could not save {name}: {ex.Message}");
        }
    }
}
