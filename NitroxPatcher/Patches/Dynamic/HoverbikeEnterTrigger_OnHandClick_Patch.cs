#if BELOWZERO
using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours.Gui.HUD;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only lets a player mount a Snowfox once the server gave them the exclusive simulation lock on it (same as Vehicle_OnHandClick_Patch).
/// </summary>
public sealed partial class HoverbikeEnterTrigger_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((HoverbikeEnterTrigger t) => t.OnHandClick(default(GUIHand)));

    private static bool skipPrefix;

    public static bool Prefix(HoverbikeEnterTrigger __instance, GUIHand hand)
    {
        if (skipPrefix || !__instance.hoverbike || !__instance.hoverbike.TryGetIdOrWarn(out NitroxId id))
        {
            return true;
        }

        if (Resolve<SimulationOwnership>().HasExclusiveLock(id))
        {
            return true;
        }

        HandInteraction<HoverbikeEnterTrigger> context = new(__instance, hand);
        LockRequest<HandInteraction<HoverbikeEnterTrigger>> lockRequest = new(id, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);
        return false;
    }

    private static void ReceivedSimulationLockResponse(NitroxId id, bool lockAcquired, HandInteraction<HoverbikeEnterTrigger> context)
    {
        if (!context.Target)
        {
            return;
        }

        if (lockAcquired)
        {
            skipPrefix = true;
            context.Target.OnHandClick(context.GuiHand);
            skipPrefix = false;
        }
        else
        {
            context.Target.gameObject.EnsureComponent<DenyOwnershipHand>();
        }
    }
}
#endif
