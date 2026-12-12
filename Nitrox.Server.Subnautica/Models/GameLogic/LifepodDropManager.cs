#if BELOWZERO
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Factories;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Resources;
using Nitrox.Server.Subnautica.Models.Resources.Core;
using Nitrox.Server.Subnautica.Models.Resources.Parsers;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Below Zero has no escape pod: the player's drop pod (LifepodDrop) is a supply drop which the game spawns when the intro completes
///     the "SupplyDropForBase" story goal (see SupplyDropManager and the "SupplyDropForBaseBootstrap" SupplyDropData).
///     In multiplayer the drop would only exist for the player who triggered it, so the server creates it once for the whole world,
///     already landed, and every player gets the same pod (same fabricator and locker contents).
/// </summary>
internal sealed class LifepodDropManager(WorldEntityManager worldEntityManager, PrefabPlaceholderGroupsResource placeholderGroupsResource, SubnauticaUweWorldEntityFactory uweWorldEntityFactory,
                                         RandomFactory randomFactory, ILogger<LifepodDropManager> logger)
{
    /// <summary>
    ///     ClassId of WorldEntities/Tools/LifepodDrop.prefab, the prefab dropped by both SupplyDropData of the game.
    /// </summary>
    public const string LIFEPOD_CLASS_ID = "5c6464c0-96e8-45dc-92ba-a68adb32017a";

    /// <summary>
    ///     SupplyDropZone.destination of the "SupplyDropForBaseBootstrap" SupplyDropData. The game picks one of them at random (SupplyDropData.PickDropZone)
    ///     and the drop path ends exactly at this point (SupplyDropManager.CalculateDropPath).
    /// </summary>
    private static readonly NitroxVector3[] dropZones = [new(-275.7f, -14.4f, -22.9f), new(-327f, -13.5f, 25f), new(-136f, -12.8f, 43.6f)];

    private readonly WorldEntityManager worldEntityManager = worldEntityManager;
    private readonly PrefabPlaceholderGroupsResource placeholderGroupsResource = placeholderGroupsResource;
    private readonly SubnauticaUweWorldEntityFactory uweWorldEntityFactory = uweWorldEntityFactory;
    private readonly RandomFactory randomFactory = randomFactory;
    private readonly ILogger<LifepodDropManager> logger = logger;
    private readonly Lock creationLock = new();

    /// <summary>
    ///     Preconditions of the SupplyDropData which drop the LifepodDrop prefab: "SupplyDropForBaseBootstrap" (current intro, ExpansionIntroManagerV2.dropPodAppearGoal)
    ///     and "LifepodDropData" (legacy intro).
    /// </summary>
    public static bool IsLifepodDropGoal(string storyGoalKey) => storyGoalKey is "SupplyDropForBase" or "DropLifepod";

    public GlobalRootEntity? FindLifepod() => worldEntityManager.GetGlobalRootEntities().FirstOrDefault(entity => entity.ClassId == LIFEPOD_CLASS_ID);

    /// <returns>The new drop pod or null if the world already has one.</returns>
    public async Task<GlobalRootEntity?> CreateLifepodIfMissingAsync()
    {
        if (FindLifepod() != null)
        {
            return null;
        }

        Random random = randomFactory.GetDotnetRandom();
        NitroxVector3 position = dropZones[random.Next(dropZones.Length)];
        // SupplyDropData.selectRandomOrientation is set for this drop
        NitroxQuaternion rotation = NitroxQuaternion.FromEuler(0, random.Next(0, 360), 0);
        NitroxTechType lifepodTechType = (await uweWorldEntityFactory.FindAsync(LIFEPOD_CLASS_ID))?.TechType ?? new NitroxTechType("None");

        GlobalRootEntity lifepod = new(new NitroxTransform(position, rotation, NitroxVector3.One), GlobalRootEntity.GLOBAL_ROOT_LEVEL, LIFEPOD_CLASS_ID, true, new NitroxId(), lifepodTechType, null, null, []);
        await AddPlaceholderChildrenAsync(lifepod);
        // The pod's own locker, its id is given to the first StorageContainer of the pod by InventoryEntitySpawner
        lifepod.ChildEntities.Add(new InventoryEntity(0, new NitroxId(), new NitroxTechType("SmallStorage"), null, lifepod.Id, []));

        lock (creationLock)
        {
            if (FindLifepod() != null)
            {
                return null;
            }
            worldEntityManager.AddOrUpdateGlobalRootEntity(lifepod);
        }

        logger.ZLogInformation($"Created the drop pod at {position}");
        return lifepod;
    }

    /// <summary>
    ///     The pod is a PrefabPlaceholdersGroup (its fabricator), its placeholders are spawned by the server like the ones of world entities
    ///     (see BatchEntitySpawner.TryCreatePrefabPlaceholdersGroupWithChildrenAsync) because PrefabPlaceholdersGroup.Spawn is disabled on clients.
    /// </summary>
    private async Task AddPlaceholderChildrenAsync(GlobalRootEntity lifepod)
    {
        if (!placeholderGroupsResource.GroupsByClassId.TryGetValue(LIFEPOD_CLASS_ID, out PrefabPlaceholdersGroupAsset groupAsset))
        {
            logger.ZLogWarning($"No prefab placeholders found for the drop pod, it will spawn without its fabricator");
            return;
        }

        for (int i = 0; i < groupAsset.PrefabAssets.Length; i++)
        {
            IPrefabAsset prefabAsset = groupAsset.PrefabAssets[i];
            // The pod only holds fixed placeholders, there is no EntitySlot or random placeholder to resolve
            if (prefabAsset is not PrefabPlaceholderAsset { EntitySlot: null } placeholderAsset || placeholderAsset.Transform == null)
            {
                logger.ZLogWarning($"Skipping unexpected prefab placeholder {prefabAsset.ClassId} of the drop pod");
                continue;
            }

            UweWorldEntity? uweWorldEntity = await uweWorldEntityFactory.FindAsync(placeholderAsset.ClassId);
            int cellLevel = uweWorldEntity?.CellLevel is { } level and < GlobalRootEntity.GLOBAL_ROOT_LEVEL ? level : 0;
            NitroxTransform transform = new(placeholderAsset.Transform.LocalPosition, placeholderAsset.Transform.LocalRotation, placeholderAsset.Transform.LocalScale);
            transform.SetParent(lifepod.Transform, false);

            lifepod.ChildEntities.Add(new PrefabPlaceholderEntity(transform, cellLevel, placeholderAsset.ClassId, true, new NitroxId(), uweWorldEntity?.TechType ?? new NitroxTechType("None"), null, lifepod.Id, [], i));
        }
    }
}
#endif
