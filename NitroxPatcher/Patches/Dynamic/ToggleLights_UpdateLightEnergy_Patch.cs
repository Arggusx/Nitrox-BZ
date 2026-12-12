#if BELOWZERO
using System.Reflection;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Lights spend energy every frame while their object is active (<see cref="ToggleLights.Update" />), whoever holds it.
///     A tool drawn by another player (seaglide, flashlight) is active in that player's hand here with its light synced on, so
///     its copy would spend energy too and broadcast its own charge, overwriting the holder's. Only the holder spends it.
/// </summary>
public sealed partial class ToggleLights_UpdateLightEnergy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ToggleLights t) => t.UpdateLightEnergy());

    public static bool Prefix(ToggleLights __instance)
    {
        return !Multiplayer.Active || !__instance.GetComponentInParent<RemotePlayerIdentifier>();
    }
}
#endif
