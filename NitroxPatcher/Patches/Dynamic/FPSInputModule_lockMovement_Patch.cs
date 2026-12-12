#if BELOWZERO
using System.Reflection;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Below Zero doesn't lock the player's movement when the PDA (inventory, storage lockers) or a crafting menu (fabricator) is open:
///     in single player the game is paused instead (<see cref="MiscSettings.pdaPause" />). The pause is prevented in multiplayer
///     (see <see cref="FreezeTime_Set_Patch" />), so the player would keep walking with the menu open and walk out of its range.
///     This locks the movement instead, like the pause would.
/// </summary>
public sealed partial class FPSInputModule_lockMovement_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((FPSInputModule t) => t.lockMovement).GetGetMethod();

    public static void Postfix(ref bool __result)
    {
        if (__result || !Multiplayer.Active)
        {
            return;
        }

        // Respects the "pause with the PDA open" option: players who turned it off expect to move with the PDA open
        if (MiscSettings.pdaPause && Player.main && Player.main.GetPDA() is { isInUse: true })
        {
            __result = true;
            return;
        }

        if (uGUI.main && uGUI.main.craftingMenu && uGUI.main.craftingMenu.selected)
        {
            __result = true;
        }
    }
}
#endif
