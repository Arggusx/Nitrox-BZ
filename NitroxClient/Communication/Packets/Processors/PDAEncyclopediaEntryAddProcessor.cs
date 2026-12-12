using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PDAEncyclopediaEntryAddProcessor : IClientPacketProcessor<PDAEncyclopediaEntryAdd>
{
    public Task Process(ClientProcessorContext context, PDAEncyclopediaEntryAdd packet)
    {
        using (PacketSuppressor<PDAEncyclopediaEntryAdd>.Suppress())
        {
#if BELOWZERO
            PDAEncyclopedia.Add(packet.Key, packet.Verbose, packet.Verbose);
#else
            PDAEncyclopedia.Add(packet.Key, packet.Verbose);
#endif
        }
        return Task.CompletedTask;
    }
}
