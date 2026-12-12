#if BELOWZERO
using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Below Zero's drop pod (LifepodDrop) is an interior the player enters through its hatch (EnterExitHelper) without being a SubRoot,
///     so <see cref="Player_SetCurrentSub_Patch" /> doesn't see it. The server keeps the pod as the player's sub root so that the player is put
///     back inside it when rejoining (see PlayerPositionInitialSyncProcessor) and hears the sounds of the other players inside.
/// </summary>
public sealed partial class Player_currentInterior_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((Player t) => t.currentInterior).GetSetMethod();

    public static void Prefix(Player __instance, IInteriorSpace value)
    {
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || value == __instance.currentInterior)
        {
            return;
        }

        if (value is LifepodDrop lifepodDrop)
        {
            Resolve<LocalPlayer>().BroadcastSubrootChange(lifepodDrop.GetId());
        }
        // Leaving the pod for the water. Entering a SubRoot is broadcast by Player_SetCurrentSub_Patch
        else if (value == null && __instance.currentInterior is LifepodDrop)
        {
            Resolve<LocalPlayer>().BroadcastSubrootChange(Optional.Empty);
        }
    }
}
#endif
