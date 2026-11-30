using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace AncientUnlimitedReroll;

// Empty request from a client, or an authoritative snapshot from the host.
internal struct AncientRerollLimitsMessage : INetMessage
{
    public RerollLimits? Limits;
    public Dictionary<ulong, RerollUsage>? Usage;

    public bool ShouldBroadcast => false;
    public NetTransferMode Mode => NetTransferMode.Reliable;
    public LogLevel LogLevel => LogLevel.VeryDebug;
    public bool ShouldBuffer => true;

    public void Serialize(PacketWriter writer)
    {
        writer.WriteBool(Limits != null);
        if (Limits == null)
        {
            return;
        }

        writer.WriteInt(Limits.PerRun);
        writer.WriteInt(Limits.PerAncient);
        writer.WriteInt(Usage!.Count);
        foreach (var (id, usage) in Usage)
        {
            writer.WriteULong(id);
            writer.WriteString(usage.Encounter);
            writer.WriteLong(usage.RunCount);
            writer.WriteLong(usage.EncounterCount);
        }
    }

    public void Deserialize(PacketReader reader)
    {
        if (!reader.ReadBool())
        {
            return;
        }

        Limits = new RerollLimits(reader.ReadInt(), reader.ReadInt());
        var count = reader.ReadInt();
        if (count is < 0 or > 255)
        {
            throw new InvalidDataException($"Invalid number of reroll counters: {count}");
        }

        Usage = new Dictionary<ulong, RerollUsage>(count);
        for (var i = 0; i < count; i++)
        {
            var id = reader.ReadULong();
            Usage.Add(id, new RerollUsage(reader.ReadString(), reader.ReadLong(), reader.ReadLong()));
        }
    }
}
