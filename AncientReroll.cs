using HarmonyLib;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace AncientUnlimitedReroll;

[ModInitializer(nameof(Initialize))]
public static class AncientReroll
{
    private const string ModId = "AncientUnlimitedReroll";
    private const string ChoiceKey = ModId + ".REROLL";
    private const string TitleKey = ChoiceKey + ".title";
    private const string DescriptionKey = ChoiceKey + ".description";

    private delegate IReadOnlyList<EventOption> GenerateOptions(EventModel model);
    private delegate void SetState(EventModel model, LocString description, IEnumerable<EventOption> options);
    private delegate void SetRoomOptions(NEventRoom room, EventModel model);

    private static readonly GenerateOptions Generate =
        AccessTools.MethodDelegate<GenerateOptions>(AccessTools.Method(typeof(EventModel), "GenerateInitialOptions"), virtualCall: true);
    private static readonly SetState UpdateState =
        AccessTools.MethodDelegate<SetState>(AccessTools.Method(typeof(EventModel), "SetEventState"), virtualCall: true);
    private static readonly SetRoomOptions UpdateButtons =
        AccessTools.MethodDelegate<SetRoomOptions>(AccessTools.Method(typeof(NEventRoom), "SetOptions"));
    private static readonly AccessTools.FieldRef<AncientEventModel, List<EventOption>?> GeneratedOptions =
        AccessTools.FieldRefAccess<AncientEventModel, List<EventOption>?>("_generatedOptions");

    public static void Initialize() => new Harmony(ModId).PatchAll(typeof(AncientReroll).Assembly);

    [HarmonyPatch(typeof(AncientEventModel), "GenerateInitialOptionsWrapper")]
    private static class InitialOptionsPatch
    {
        private static void Postfix(AncientEventModel __instance, ref IReadOnlyList<EventOption> __result)
        {
            if (__instance.DebugOption == null && __result.Count == 3 && __result.All(IsAncientChoice))
            {
                __result = AddRerollOption(__instance, __result);
            }
        }
    }

    private static bool IsAncientChoice(EventOption? option) =>
        option is { IsProceed: false } && (option.Relic != null || option.IsLocked && option.TextKey != "ERROR");

    private static EventOption[] AddRerollOption(AncientEventModel ancient, IReadOnlyList<EventOption> rewards)
    {
        var reroll = new EventOption(
            ancient, () => Reroll(ancient), new LocString("events", TitleKey),
            new LocString("events", DescriptionKey), ChoiceKey, Array.Empty<IHoverTip>());
        return [rewards[0], rewards[1], rewards[2], reroll.ThatWontSaveToChoiceHistory()];
    }

    private static Task Reroll(AncientEventModel ancient)
    {
        var previous = GeneratedOptions(ancient)!;
        IReadOnlyList<EventOption> rewards = previous;
        var previousKeys = previous.Select(option => option.TextKey).ToHashSet(StringComparer.Ordinal);

        // Use the player's event RNG and vanilla reward pools on every peer.
        // Retry identical sets, including sets that only changed display order.
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var rolled = Generate(ancient);
            if (rolled.Count == 3 && rolled.All(IsAncientChoice) &&
                !previousKeys.SetEquals(rolled.Select(option => option.TextKey)))
            {
                rewards = rolled;
                GeneratedOptions(ancient) = rolled.ToList();
                break;
            }
        }

        UpdateState(ancient, ancient.Description!, AddRerollOption(ancient, rewards));
        return Task.CompletedTask;
    }

    [HarmonyPatch(typeof(NEventRoom), "RefreshEventState")]
    private static class RefreshRoomPatch
    {
        private static bool Prefix(NEventRoom __instance, EventModel eventModel)
        {
            if (eventModel.CurrentOptions.LastOrDefault()?.TextKey != ChoiceKey)
            {
                return true;
            }

            UpdateButtons(__instance, eventModel);
            return false;
        }
    }

    [HarmonyPatch(typeof(NEventRoom), "SetOptions")]
    private static class DisconnectOldOptionsPatch
    {
        private static readonly System.Reflection.MethodInfo BeforeOptionChosen = AccessTools.Method(typeof(NEventRoom), "BeforeOptionChosen");

        private static void Prefix(NEventRoom __instance, List<EventOption> ____connectedOptions)
        {
            if (____connectedOptions.LastOrDefault()?.TextKey != ChoiceKey)
            {
                return;
            }

            var handler = BeforeOptionChosen.CreateDelegate<Func<EventOption, Task>>(__instance);
            foreach (var option in ____connectedOptions)
            {
                option.BeforeChosen -= handler;
            }
            ____connectedOptions.Clear();
        }
    }

    [HarmonyPatch(typeof(LocString), nameof(LocString.GetRawText))]
    private static class LocalizationPatch
    {
        private static bool Prefix(LocString __instance, ref string __result)
        {
            if (__instance.LocTable != "events" || __instance.LocEntryKey is not (TitleKey or DescriptionKey))
            {
                return true;
            }

            var isTitle = __instance.LocEntryKey == TitleKey;
            __result = LocManager.Instance.Language switch
            {
                "zhs" => isTitle ? "刷新选项" : "免费重掷这三项奖励。可重复刷新。",
                "zht" => isTitle ? "刷新選項" : "免費重擲這三項獎勵。可重複刷新。",
                _ => isTitle ? "Reroll Options" : "Reroll these three rewards for free. Repeat as often as you like."
            };
            return false;
        }
    }
}
