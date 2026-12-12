using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class StoryGoalExecutedProcessor(IPacketSender packetSender, StoryManager storyManager, StoryScheduler storyScheduler, PdaManager pdaManager,
#if BELOWZERO
                                                 LifepodDropManager lifepodDropManager,
#endif
                                                 ILogger<StoryGoalExecutedProcessor> logger)
    : IAuthPacketProcessor<StoryGoalExecuted>
{
    private readonly IPacketSender packetSender = packetSender;
    private readonly StoryManager storyManager = storyManager;
    private readonly StoryScheduler storyScheduler = storyScheduler;
    private readonly PdaManager pdaManager = pdaManager;
#if BELOWZERO
    private readonly LifepodDropManager lifepodDropManager = lifepodDropManager;
#endif
    private readonly ILogger<StoryGoalExecutedProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, StoryGoalExecuted packet)
    {
        logger.ZLogDebug($"Processing packet: {packet}");
        // The switch is structure is similar to StoryGoal.Execute()
        bool added = storyManager.AddCompletedStory(packet.Key);
        switch (packet.Type)
        {
            case StoryGoalExecuted.EventType.RADIO:
                if (added)
                {
                    storyManager.QueueRadioStory(packet.Key);
                }
                break;
            case StoryGoalExecuted.EventType.PDA:
                if (packet.Timestamp.HasValue)
                {
                    pdaManager.AddPDALogEntry(new(packet.Key, packet.Timestamp.Value));
                }
                break;
        }
        await storyScheduler.UnscheduleStory(packet.Key);
        await context.SendToOthersAsync(packet);
#if BELOWZERO
        // The drop pod is dropped by a story goal, the server creates it for everyone (the local drop is cancelled, see SupplyDropManager_PerformDrop_Patch)
        if (LifepodDropManager.IsLifepodDropGoal(packet.Key) && await lifepodDropManager.CreateLifepodIfMissingAsync() is { } lifepod)
        {
            await context.SendToAllAsync(new SpawnEntities(lifepod));
        }
#endif
    }
}
