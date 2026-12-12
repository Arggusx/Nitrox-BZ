#if BELOWZERO
using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Skips the Below Zero drop-pod intro cinematic in multiplayer so ExpansionIntroManager does not
/// teleport players into the unloaded intro ship void, override ocean/motor state, or leave the rigged head visible.
/// </summary>
public sealed partial class MainGameController_ShouldPlayIntro_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => MainGameController.ShouldPlayIntro());

    public static bool Prefix(ref bool __result)
    {
        if (Multiplayer.Active)
        {
            __result = false;
            return false;
        }

        return true;
    }
}
#endif
