using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Ensures vehicle charging from moonpool only occurs on the simulating player.
/// </summary>
public sealed partial class Vehicle_UpdateEnergyRecharge_Patch : NitroxPatch, IDynamicPatch
{
#if BELOWZERO
    // Below Zero recharges docked vehicles (and SeaTruck segments) through Dockable.Recharge
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Dockable t) => t.Recharge(default, default, out Reflect.Ref<float>.Field));

    public static bool Prefix(Dockable __instance, ref float powerTaken)
    {
        if (__instance.TryGetNitroxId(out NitroxId dockableId) && Resolve<SimulationOwnership>().HasAnyLockType(dockableId))
        {
            return true;
        }
        powerTaken = 0f;
        return false;
    }
#else
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Vehicle t) => t.UpdateEnergyRecharge());

    public static bool Prefix(Vehicle __instance)
    {
        return __instance.TryGetNitroxId(out NitroxId vehicleId) && Resolve<SimulationOwnership>().HasAnyLockType(vehicleId);
    }
#endif
}
