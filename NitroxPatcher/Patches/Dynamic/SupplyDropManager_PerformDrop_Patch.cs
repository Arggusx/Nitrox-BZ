#if BELOWZERO
using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The drop pod (LifepodDrop) is dropped by a story goal (see SupplyDropManager.CheckForDrops). In multiplayer the server creates it for
///     everyone instead (see LifepodDropManager), so the local drop, which would only exist for this player, is cancelled.
/// </summary>
public sealed partial class SupplyDropManager_PerformDrop_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SupplyDropManager t) => t.PerformDrop(default, default(SupplyDropZone)));

    public static bool Prefix(SupplyDropManager __instance, SupplyDropData dropData)
    {
        if (!Multiplayer.Active || !dropData || !dropData.dropPrefab || !dropData.dropPrefab.GetComponent<LifepodDrop>())
        {
            return true;
        }

        // Same as the end of the original method, so the drop is not attempted again
        __instance.completedDropKeys.Add(dropData.GetKey());
        return false;
    }
}
#endif
