using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
#if BELOWZERO
using Story;
using UnityEngine;
#endif

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcast the escape pod and sub root changes of a player respawning.
/// </summary>
public sealed partial class Player_MovePlayerToRespawnPoint_Patch : NitroxPatch, IDynamicPatch
{
#if BELOWZERO
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.MovePlayerToRespawnPoint(default));
#else
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.MovePlayerToRespawnPoint());
#endif

    public static void Postfix(Player __instance)
    {
#if BELOWZERO
        // In Below Zero multiplayer (where the intro is skipped), a player who hasn't entered a base/lifepod yet
        // has no respawn interior and no completed checkpoint goal, so MovePlayerToRespawnPoint does nothing.
        // Fall back to the shared storyStartLocation so respawn always works reliably.
        IInteriorSpace respawnInterior = __instance.GetRespawnInterior();
        bool hasInteriorRespawn = respawnInterior != null && respawnInterior.GetRespawnPoint() != null && !respawnInterior.GetRespawnPoint().IsInGhostBase();
        bool hasCheckpointRespawn = false;
        if (!hasInteriorRespawn && __instance.checkpointRespawnLocations != null && StoryGoalManager.main)
        {
            for (int i = __instance.checkpointRespawnLocations.Length - 1; i >= 0; i--)
            {
                if (StoryGoalManager.main.IsGoalComplete(__instance.checkpointRespawnLocations[i]))
                {
                    hasCheckpointRespawn = true;
                    break;
                }
            }
        }

        if (!hasInteriorRespawn && !hasCheckpointRespawn)
        {
            GameData gameData = __instance.GetGameData(SaveLoadManager.main.storyVersion);
            __instance.transform.eulerAngles = Vector3.zero;
            __instance.ExitCurrentInterior();
            __instance.SetPosition(gameData.storyStartLocation.position, Quaternion.Euler(gameData.storyStartLocation.rotation));
            __instance.forceWalkMotorMode = false;
            __instance.SetDisplaySurfaceWater(true);
            __instance.UpdateIsUnderwater();
            __instance.UpdateMotorMode();
        }
#endif

        Optional<NitroxId> currentSubId = Optional.Empty;
        if (__instance.currentSub)
        {
            currentSubId = __instance.currentSub.GetId();
        }
#if BELOWZERO
        // The drop pod is the player's sub root for the server although it isn't a SubRoot (see Player_currentInterior_Patch)
        else if (__instance.currentInterior is LifepodDrop lifepodDrop)
        {
            currentSubId = lifepodDrop.GetId();
        }
#endif

        Resolve<LocalPlayer>().BroadcastSubrootChange(currentSubId);
        
        // BroadcastEscapePodChange() is handled by EscapePod_RespawnPlayer_Patch for cross-functionality with the warpme command 
    }
}
