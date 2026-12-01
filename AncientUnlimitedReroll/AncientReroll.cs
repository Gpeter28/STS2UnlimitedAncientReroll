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
    internal const string ModId = "AncientUnlimitedReroll";
    internal const string ChoiceKey = ModId + ".REROLL";
    private const string TitleKey = ChoiceKey + ".title";
    private const string DescriptionKey = ChoiceKey + ".description";
    private const string LimitReachedKey = ChoiceKey + ".limitReached";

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

    public static void Initialize()
    {
        new Harmony(ModId).PatchAll(typeof(AncientReroll).Assembly);
    }

    [HarmonyPatch(typeof(AncientEventModel), "GenerateInitialOptionsWrapper")]
    private static class InitialOptionsPatch
    {
        private static void Postfix(AncientEventModel __instance, ref IReadOnlyList<EventOption> __result)
        {
            if (__instance.DebugOption == null && __result.Count == 3 && __result.All(IsAncientChoice))
            {
                var used = RerollSession.UsedInEncounter(__instance);
                if (used > 0 && __instance.Owner?.RunState.CurrentRoom?.IsPreFinished != true)
                {
                    // An unfinished room is saved before its choices, so replay its recorded rerolls.
                    for (long i = 0; i < used; i++)
                    {
                        RollRewards(__instance);
                    }

                    __result = GeneratedOptions(__instance)!;
                }

                __result = AddRerollOption(__instance, __result);
            }
        }
    }

    private static bool IsAncientChoice(EventOption? option) =>
        option is { IsProceed: false } && (option.Relic != null || option.IsLocked && option.TextKey != "ERROR");

    private static EventOption[] AddRerollOption(AncientEventModel ancient, IReadOnlyList<EventOption> rewards)
    {
        var (run, encounter) = RerollSession.GetRemaining(ancient);
        var canReroll = run != 0 && encounter != 0;
        var description = new LocString("events", canReroll ? DescriptionKey : LimitReachedKey);
        if (run is int runRemaining)
        {
            description.Add(ModLocalization.RunRemaining, runRemaining);
        }
        if (encounter is int encounterRemaining)
        {
            description.Add(ModLocalization.EncounterRemaining, encounterRemaining);
        }
        var reroll = new EventOption(
            ancient, canReroll ? () => Reroll(ancient) : null, new LocString("events", TitleKey),
            description, ChoiceKey, Array.Empty<IHoverTip>());
        return [rewards[0], rewards[1], rewards[2], reroll.ThatWontSaveToChoiceHistory()];
    }

    private static Task Reroll(AncientEventModel ancient)
    {
        if (RerollSession.CanReroll(ancient))
        {
            RollRewards(ancient);
            RerollSession.Use(ancient);
            UpdateState(ancient, ancient.Description!, AddRerollOption(ancient, GeneratedOptions(ancient)!));
        }

        return Task.CompletedTask;
    }

    private static void RollRewards(AncientEventModel ancient)
    {
        var previous = GeneratedOptions(ancient)!;
        var previousKeys = previous.Select(option => option.TextKey).ToHashSet(StringComparer.Ordinal);

        // Use the player's event RNG and vanilla reward pools on every peer.
        // Retry identical sets, including sets that only changed display order.
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var rolled = Generate(ancient);
            if (rolled.Count == 3 && rolled.All(IsAncientChoice) &&
                !previousKeys.SetEquals(rolled.Select(option => option.TextKey)))
            {
                GeneratedOptions(ancient) = rolled.ToList();
                return;
            }
        }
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
            if (__instance.LocTable != "events" || __instance.LocEntryKey is not (TitleKey or DescriptionKey or LimitReachedKey))
            {
                return true;
            }

            __result = __instance.LocEntryKey == TitleKey
                ? ModLocalization.Current.OptionTitle
                : ModLocalization.OptionDescription(__instance, __instance.LocEntryKey == LimitReachedKey);
            return false;
        }
    }
}
