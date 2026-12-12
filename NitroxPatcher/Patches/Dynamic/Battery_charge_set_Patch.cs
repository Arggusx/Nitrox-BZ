using System;
using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.PlayerLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Battery_charge_set_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Property((Battery t) => t.charge).SetMethod;

    public static void Prefix(Battery __instance, float value)
    {
        // Broadcast update only once per integer change.
        // A tool in another player's hand is only a copy of theirs: the holder spends its energy and broadcasts it
        if (Math.Abs(Math.Floor(__instance.charge) - Math.Floor(value)) > 0.0 &&
            !__instance.GetComponentInParent<RemotePlayerIdentifier>(true) &&
            __instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().EntityMetadataChanged(__instance, id);
        }
    }
}
