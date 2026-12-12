#if BELOWZERO
using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells the other players when the local player starts or stops driving a SeaTruck (same as Vehicle_OnPilotModeBegin/End_Patch).
/// </summary>
public sealed partial class SeaTruckMotor_set_piloting_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((SeaTruckMotor t) => t.piloting).SetMethod;

    public static void Prefix(SeaTruckMotor __instance, out bool __state)
    {
        __state = __instance._piloting;
    }

    public static void Postfix(SeaTruckMotor __instance, bool __state)
    {
        bool piloting = __instance._piloting;
        // Remote players driving are shown with RemotePlayer.SetPilotedObject which never changes "piloting", so this is always the local player
        if (piloting == __state)
        {
            return;
        }

        Resolve<Vehicles>().BroadcastOnPilotModeChanged(__instance.gameObject, piloting);
        if (!piloting && __instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<SimulationOwnership>().RequestSimulationLock(id, SimulationLockType.TRANSIENT);
        }
    }
}
#endif
