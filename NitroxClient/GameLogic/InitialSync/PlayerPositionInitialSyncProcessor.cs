using System.Collections;
using NitroxClient.Communication;
using NitroxClient.GameLogic.InitialSync.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;
using UWE;
using Math = System.Math;

namespace NitroxClient.GameLogic.InitialSync;

public sealed class PlayerPositionInitialSyncProcessor : InitialSyncProcessor
{
#if SUBNAUTICA
    private static readonly Vector3 spawnRelativeToEscapePod = new(0.9f, 2.1f, 0);
#endif
    private readonly Entities entities;

    public PlayerPositionInitialSyncProcessor(Entities entities)
    {
        this.entities = entities;

        AddDependency<PlayerInitialSyncProcessor>();
        AddDependency<GlobalRootInitialSyncProcessor>();
    }

    public override IEnumerator Process(InitialPlayerSync packet, WaitScreen.ManualWaitItem waitScreenItem)
    {
        // We freeze the player so that he doesn't fall before the cells around him have loaded
        // Is disabled manually or in Terrain.WaitForWorldLoad()
        Player.main.cinematicModeActive = true;

#if SUBNAUTICA
        AttachPlayerToEscapePod(packet.AssignedEscapePodId);
#endif

        Vector3 position = packet.PlayerSpawnData.ToUnity();
        Quaternion rotation = packet.PlayerSpawnRotation.ToUnity();
#if BELOWZERO
        // Players without a position (brand-new ones, or players previously stuck in the void) spawn side-by-side where Below Zero starts a new game.
        // Players saved inside the drop pod without a position spawn in the pod instead
        bool needsDefaultSpawn = (Math.Abs(position.x) < 0.0002 && Math.Abs(position.y) < 0.0002 && Math.Abs(position.z) < 0.0002) || position.y < -1500f;
        if (needsDefaultSpawn && TryGetLifepodSpawn(packet.PlayerSubRootId, out Vector3 lifepodSpawnPosition, out Quaternion lifepodSpawnRotation))
        {
            position = lifepodSpawnPosition;
            rotation = lifepodSpawnRotation;
        }
        else if (needsDefaultSpawn)
        {
            // Same spots as MainGameController.StartGame: the story starts on land, where the intro (skipped in multiplayer, see MainGameController_ShouldPlayIntro_Patch)
            // leaves the player, and the drop pod lies in the sea nearby. Creative has its own spot
            GameData gameData = Player.main.GetGameData(SaveLoadManager.main.storyVersion);
            GameData.SpawnLocation startLocation = GameModeManager.GetOption<bool>(GameOption.Story) ? gameData.storyStartLocation : gameData.creativeStartLocation;
            Vector3 sideOffset = new(1.5f * packet.OtherPlayers.Count, 0.25f, 0f);
            position = startLocation.position + sideOffset;
            rotation = Quaternion.Euler(startLocation.rotation);
        }
#else
        if (Math.Abs(position.x) < 0.0002 && Math.Abs(position.y) < 0.0002 && Math.Abs(position.z) < 0.0002)
        {
            position = Player.mainObject.transform.position;
        }
#endif
        Player.main.SetPosition(position, rotation);
#if BELOWZERO
        Player.main.SetHeadVisible(false, true);
#endif

#if SUBNAUTICA
        // Player.ValidateEscapePod is setting currentEscapePod to null if player is not inside EscapePod
        using (PacketSuppressor<EscapePodChanged>.Suppress())
        {
            Player.main.ValidateEscapePod();
        }
#endif

        Player.main.precursorOutOfWater = packet.InPrecursor;
        Player.main.SetDisplaySurfaceWater(packet.DisplaySurfaceWater);

        Optional<NitroxId> subRootId = packet.PlayerSubRootId;
        if (!subRootId.HasValue)
        {
            yield return Terrain.SafeWaitForWorldLoad();
            Player.main.UpdateIsUnderwater();
#if BELOWZERO
            Player.main.UpdateMotorMode();
            Player.main.SetHeadVisible(false, true);
#endif

            // Check if Player might fall through the map
            if (packet.InPrecursor || !Player.main.IsUnderwaterForSwimming())
            {
                // This coroutine must be started fresh to release the current one
                CoroutineHost.StartCoroutine(FreezePlayerWhileEntitiesSpawn());
            }
            
            yield break;
        }

        Optional<GameObject> sub = NitroxEntity.GetObjectFrom(subRootId.Value);
        if (!sub.HasValue)
        {
            Log.Error($"Could not spawn player into subroot with id: {subRootId.Value}");
            yield return Terrain.SafeWaitForWorldLoad();
            yield break;
        }

        if (sub.Value.TryGetComponent(out SubRoot subRoot))
        {
            Player.main.SetCurrentSub(subRoot, true);
            if (subRoot.TryGetComponent(out Base @base))
            {
                SetupPlayerIfInWaterPark(@base);
            }
        }
#if SUBNAUTICA
        else if (sub.Value.GetComponent<EscapePod>())
        {
            Player.main.escapePod.Update(true);
            Player.main.ApplyEscapePodSkyIfNeeded();
        }
#endif
#if BELOWZERO
        else if (sub.Value.TryGetComponent(out LifepodDrop lifepodDrop))
        {
            // The drop pod is an IInteriorSpace but no SubRoot: entering it gives air and warmth, and makes it the player's respawn point
            Player.main.EnterInterior(lifepodDrop);
            Player.main.UpdateMotorMode();
            Player.main.SetHeadVisible(false, true);
        }
#endif
        else
        {
            Log.Error("SubRootId-GameObject has no SubRoot, EscapePod or LifepodDrop component");
        }

        // If the player's in a base/cyclops we don't need to wait for the world to load
        Player.main.UpdateIsUnderwater();
        Player.main.cinematicModeActive = false;
    }

#if SUBNAUTICA
    private static void AttachPlayerToEscapePod(NitroxId escapePodId)
    {
        GameObject escapePod = NitroxEntity.RequireObjectFrom(escapePodId);

        EscapePod.main.transform.position = escapePod.transform.position;
        EscapePod.main.playerSpawn.position = escapePod.transform.position + spawnRelativeToEscapePod;

        Player.main.transform.position = EscapePod.main.playerSpawn.position;
        Player.main.transform.rotation = EscapePod.main.playerSpawn.rotation;

        Player.main.currentEscapePod = escapePod.GetComponent<EscapePod>();
    }
#endif

#if BELOWZERO
    private static bool TryGetLifepodSpawn(Optional<NitroxId> subRootId, out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;
        if (!subRootId.HasValue)
        {
            return false;
        }

        Optional<GameObject> lifepodObject = NitroxEntity.GetObjectFrom(subRootId.Value);
        if (!lifepodObject.HasValue || !lifepodObject.Value.TryGetComponent(out LifepodDrop lifepodDrop))
        {
            return false;
        }

        // Same spot as the game uses to respawn players in the pod (Player.GetRespawnPosition)
        RespawnPoint respawnPoint = lifepodDrop.GetComponentInChildren<RespawnPoint>();
        if (!respawnPoint)
        {
            Log.Error("The drop pod has no RespawnPoint, spawning the player at its origin");
            position = lifepodDrop.transform.position + Vector3.up;
            rotation = Quaternion.Euler(0, lifepodDrop.transform.eulerAngles.y, 0);
            return true;
        }

        position = respawnPoint.GetSpawnPosition();
        rotation = Quaternion.Euler(0, respawnPoint.transform.eulerAngles.y, 0);
        return true;
    }
#endif

    private static void SetupPlayerIfInWaterPark(Base @base)
    {
        foreach (Transform baseChild in @base.transform)
        {
            if (baseChild.TryGetComponent(out WaterPark waterPark))
            {
                if (waterPark is LargeRoomWaterPark)
                {
                    // LargeRoomWaterPark.VerifyPlayerWaterPark sets Player.main.currentWaterPark to the right value
                    waterPark.VerifyPlayerWaterPark(Player.main);
                }
                else if (waterPark.IsPointInside(Player.main.transform.position))
                {
                    Player.main.currentWaterPark = waterPark;
                }
            }

            if (Player.main.currentWaterPark)
            {
                return;
            }
        }
    }

    private IEnumerator FreezePlayerWhileEntitiesSpawn()
    {
        Player.main.cinematicModeActive = true;

        float timeStartWait = DayNightCycle.main.timePassedAsFloat;

        // Either wait for SpawnEntities packet to arrive or time out this freeze because we don't expect entities to arrive after that
        yield return new WaitUntil(() => entities.SpawningEntities || DayNightCycle.main.timePassedAsFloat - timeStartWait > 5);

        yield return new WaitUntil(() => !entities.SpawningEntities);

        Player.main.cinematicModeActive = false;
    }
}
