#if BELOWZERO
using System.Reflection;
using NitroxClient.Communication.Abstract;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Broadcasts the light state of held tools (flashlight, seaglide). In Subnautica this is done by patching their
///     onLightsToggled callback, which Below Zero doesn't have.
/// </summary>
public sealed partial class ToggleLights_SetLightsActive_BelowZero_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ToggleLights t) => t.SetLightsActive(default(bool)));

    public static void Prefix(ToggleLights __instance, out bool __state)
    {
        __state = __instance.GetLightsActive();
    }

    public static void Postfix(ToggleLights __instance, bool __state)
    {
        bool active = __instance.GetLightsActive();
        if (active == __state || (!__instance.GetComponent<FlashLight>() && !__instance.GetComponent<Seaglide>()))
        {
            return;
        }

        if (__instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<IPacketSender>().Send(new Nitrox.Model.Subnautica.Packets.ToggleLights(id, active));
        }
    }
}
#endif
