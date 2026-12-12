#if BELOWZERO
using System;
using System.Reflection;
using HarmonyLib;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells the other players when the local player mounts or leaves a Snowfox (same as Vehicle_OnPilotModeBegin/End_Patch).
/// </summary>
public sealed class Hoverbike_EnterExitVehicle_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD_ENTER = Reflect.Method((Hoverbike t) => t.EnterVehicle());
    private static readonly MethodInfo TARGET_METHOD_EXIT = Reflect.Method((Hoverbike t) => t.ExitVehicle());

    public static void PostfixEnter(Hoverbike __instance)
    {
        if (__instance.isPiloting)
        {
            Resolve<Vehicles>().BroadcastOnPilotModeChanged(__instance.gameObject, true);
        }
    }

    public static void PrefixExit(Hoverbike __instance, out bool __state)
    {
        __state = __instance.isPiloting;
    }

    public static void PostfixExit(Hoverbike __instance, bool __state)
    {
        if (!__state || __instance.isPiloting)
        {
            return;
        }

        Resolve<Vehicles>().BroadcastOnPilotModeChanged(__instance.gameObject, false);
        if (__instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<SimulationOwnership>().RequestSimulationLock(id, SimulationLockType.TRANSIENT);
        }
    }

    public override void Patch(Harmony harmony)
    {
        PatchPostfix(harmony, TARGET_METHOD_ENTER, ((Action<Hoverbike>)PostfixEnter).Method);
        PatchMultiple(harmony, TARGET_METHOD_EXIT, prefix: ((PrefixExitDelegate)PrefixExit).Method, postfix: ((Action<Hoverbike, bool>)PostfixExit).Method);
    }

    private delegate void PrefixExitDelegate(Hoverbike __instance, out bool __state);
}
#endif
