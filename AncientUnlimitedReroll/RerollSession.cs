using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Runs;

namespace AncientUnlimitedReroll;

internal sealed class RerollSession
{
    private static RerollSession? _current;

    private readonly INetGameService _network;
    private readonly string _saveName;
    private readonly ulong _seed;
    private readonly long _startTime;
    private readonly bool _shouldSave;
    private readonly TaskCompletionSource _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<ulong, RerollUsage> _startingUsage;

    private RerollLimits _limits = RerollLimits.Unlimited;
    private Dictionary<ulong, RerollUsage> _usage = [];

    private RerollSession(INetGameService network, ulong seed, long startTime, bool shouldSave, bool isReload)
    {
        _network = network;
        _seed = seed;
        _startTime = startTime;
        _shouldSave = shouldSave;
        _saveName = $"run-{network.Platform}-{network.NetId}-{SaveManager.Instance.CurrentProfileId}-{network.Type}";

        if (network.Type != NetGameType.Client)
        {
            var saved = shouldSave && isReload ? RerollFiles.Read<RerollRunSave>(_saveName) : null;
            if (saved?.Seed == seed && saved.StartTime == startTime)
            {
                _limits = saved.Limits;
                _usage = saved.Usage;
            }
            else
            {
                _limits = isReload ? RerollLimits.Unlimited : RerollSettingsUi.Read();
                Save();
            }
            _ready.SetResult();
        }

        // Peers start from the same saved counters and apply live choices in order.
        _startingUsage = new Dictionary<ulong, RerollUsage>(_usage);
        if (network.Type.IsMultiplayer())
        {
            network.RegisterMessageHandler<AncientRerollLimitsMessage>(Receive);
        }
    }

    internal static bool CanReroll(AncientEventModel ancient)
    {
        var (run, encounter) = GetRemaining(ancient);
        return run != 0 && encounter != 0;
    }

    internal static (int? Run, int? Encounter) GetRemaining(AncientEventModel ancient)
    {
        if (_current is not { } session || session._limits.IsUnlimited)
        {
            return (null, null);
        }

        var usage = session._usage.GetValueOrDefault(ancient.Owner!.NetId, RerollUsage.Empty);
        return (
            Remaining(session._limits.PerRun, usage.RunCount),
            Remaining(session._limits.PerAncient, usage.At(Encounter(ancient))));
    }

    internal static long UsedInEncounter(AncientEventModel ancient) =>
        _current?._usage.GetValueOrDefault(ancient.Owner!.NetId, RerollUsage.Empty).At(Encounter(ancient)) ?? 0;

    internal static void Use(AncientEventModel ancient)
    {
        if (_current is not { } session || session._limits.IsUnlimited)
        {
            return;
        }

        var id = ancient.Owner!.NetId;
        var encounter = Encounter(ancient);
        var usage = session._usage.GetValueOrDefault(id, RerollUsage.Empty);
        session._usage[id] = new RerollUsage(encounter, usage.RunCount + 1, usage.At(encounter) + 1);
        session.Save();
    }

    private static int? Remaining(int limit, long used) =>
        limit == 0 ? null : (int)Math.Max(0, limit - used);

    private static string Encounter(AncientEventModel ancient) =>
        $"{ancient.Owner!.RunState.RunLocation}:{ancient.Id.Entry}";

    private void Save()
    {
        if (_shouldSave && _network.Type is NetGameType.Singleplayer or NetGameType.Host)
        {
            RerollFiles.Write(_saveName, new RerollRunSave(_seed, _startTime, _limits, _usage));
        }
    }

    private void Receive(AncientRerollLimitsMessage message, ulong sender)
    {
        if (_network.Type == NetGameType.Host && message.Limits == null)
        {
            _network.SendMessage(new AncientRerollLimitsMessage { Limits = _limits, Usage = _startingUsage }, sender);
        }

        if (_network is NetClientGameService client && sender == client.HostNetId &&
            !_ready.Task.IsCompleted && message.Limits != null && message.Usage != null)
        {
            _limits = message.Limits;
            _usage = message.Usage;
            _ready.SetResult();
        }
    }

    [HarmonyPatch(typeof(RunManager), "InitializeShared")]
    private static class InitializePatch
    {
        private static void Postfix(RunManager __instance, INetGameService netService, long startTime, bool shouldSave, int numReloads)
        {
            _current?._network.UnregisterMessageHandler<AncientRerollLimitsMessage>(_current.Receive);
            _current = new RerollSession(netService, __instance.DebugOnlyGetState()!.Rng.Seed, startTime, shouldSave, numReloads > 0);
        }
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.Launch))]
    private static class LaunchPatch
    {
        private static void Postfix()
        {
            if (_current?._network.Type == NetGameType.Client)
            {
                _current._network.SendMessage(new AncientRerollLimitsMessage());
            }
        }
    }

    [HarmonyPatch(typeof(EventRoom), nameof(EventRoom.EnterInternal))]
    private static class WaitForLimitsPatch
    {
        private static bool Prefix(EventRoom __instance, IRunState? runState, bool isRestoringRoomStackBase, ref Task __result)
        {
            if (__instance.CanonicalEvent is not AncientEventModel || _current is not { } session || session._ready.Task.IsCompleted)
            {
                return true;
            }

            __result = WaitAndEnter(__instance, runState, isRestoringRoomStackBase, session._ready.Task);
            return false;
        }

        private static async Task WaitAndEnter(EventRoom room, IRunState? state, bool restoring, Task ready)
        {
            await ready.WaitAsync(TimeSpan.FromSeconds(15));
            await room.EnterInternal(state, restoring);
        }
    }
}
