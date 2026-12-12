#if BELOWZERO
using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours.Gui.HUD;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Only lets a player drive a SeaTruck once the server gave them the exclusive simulation lock on it (same as Vehicle_OnHandClick_Patch).
/// </summary>
public sealed partial class SeaTruckMotor_OnClickSteeringWheel_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaTruckMotor t) => t.OnClickSteeringWheel(default));

    private static bool skipPrefix;

    public static bool Prefix(SeaTruckMotor __instance, HandTargetEventData eventData)
    {
        if (skipPrefix || !__instance.TryGetIdOrWarn(out NitroxId id))
        {
            return true;
        }

        if (Resolve<SimulationOwnership>().HasExclusiveLock(id))
        {
            return true;
        }

        LockRequest<SteeringWheelClick> lockRequest = new(id, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, new SteeringWheelClick(__instance, eventData));
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);
        return false;
    }

    private static void ReceivedSimulationLockResponse(NitroxId id, bool lockAcquired, SteeringWheelClick context)
    {
        if (!context.Motor)
        {
            return;
        }

        if (lockAcquired)
        {
            skipPrefix = true;
            context.Motor.OnClickSteeringWheel(context.EventData);
            skipPrefix = false;
        }
        else
        {
            context.Motor.gameObject.EnsureComponent<DenyOwnershipHand>();
        }
    }

    private sealed record SteeringWheelClick(SeaTruckMotor Motor, HandTargetEventData EventData) : LockRequestContext;
}
#endif
