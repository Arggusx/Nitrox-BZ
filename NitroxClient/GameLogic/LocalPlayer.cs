using System;
using Nitrox.Model.Core;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.GameLogic.PlayerAnimation;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.MultiplayerSession;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NitroxClient.GameLogic;

public class LocalPlayer : ILocalNitroxPlayer
{
    private readonly IMultiplayerSession multiplayerSession;
    private readonly IPacketSender packetSender;
    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly Lazy<GameObject> body;
    private readonly Lazy<GameObject> playerModel;
    private readonly Lazy<GameObject> bodyPrototype;

    public GameObject Body => body.Value;

    public GameObject PlayerModel => playerModel.Value;

    public GameObject BodyPrototype => bodyPrototype.Value;

    public string PlayerName => multiplayerSession.AuthenticationContext.Username;
    /// <summary>
    ///     Gets the player id. The session is lost on disconnect so this can return null.
    /// </summary>
    public SessionId? SessionId => multiplayerSession.Reservation?.SessionId;
    public PlayerSettings PlayerSettings => multiplayerSession.PlayerSettings;
    public Perms Permissions { get; set; }
    public IntroCinematicMode IntroCinematicMode { get; set; }
    public bool KeepInventoryOnDeath { get; set; }
    public bool MarkDeathPointsWithBeacon { get; set; }

    public LocalPlayer(IMultiplayerSession multiplayerSession, IPacketSender packetSender, ThrottledPacketSender throttledPacketSender)
    {
        this.multiplayerSession = multiplayerSession;
        this.packetSender = packetSender;
        this.throttledPacketSender = throttledPacketSender;
        body = new Lazy<GameObject>(() => Player.main.RequireGameObject("body"));
#if BELOWZERO
        playerModel = new Lazy<GameObject>(() =>
        {
            ArmsController arms = Body.GetComponentInChildren<ArmsController>(true);
            return arms ? arms.gameObject : Body.RequireGameObject("player_view");
        });
#else
        playerModel = new Lazy<GameObject>(() => Body.RequireGameObject("player_view"));
#endif
        bodyPrototype = new Lazy<GameObject>(CreateBodyPrototype);
        Permissions = Perms.PLAYER;
        IntroCinematicMode = IntroCinematicMode.NONE;
        KeepInventoryOnDeath = false;
        MarkDeathPointsWithBeacon = false;
    }

    public void BroadcastLocation(Vector3 location, Vector3 velocity, Quaternion bodyRotation, Quaternion aimingRotation)
    {
        if (!SessionId.HasValue)
        {
            return;
        }

        PlayerMovement playerMovement = new(SessionId.Value, location.ToDto(), velocity.ToDto(), bodyRotation.ToDto(), aimingRotation.ToDto());

        packetSender.Send(playerMovement);
    }

    public void AnimationChange(AnimChangeType type, AnimChangeState state)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new AnimationChangeEvent(SessionId.Value, new(type, state)));
        }
    }

    public void InPrecursorChange(bool inPrecursor)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new UpdateInPrecursor(inPrecursor));
        }
    }

    public void DisplaySurfaceWaterChange(bool displaySurfaceWater)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new UpdateDisplaySurfaceWater(displaySurfaceWater));
        }
    }

    public void BroadcastStats(float oxygen, float maxOxygen, float health, float food, float water, float infectionAmount)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new PlayerStats(SessionId.Value, oxygen, maxOxygen, health, food, water, infectionAmount));
        }
    }

    public void BroadcastDeath(Vector3 deathPosition)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new PlayerDeathEvent(SessionId.Value, deathPosition.ToDto()));
        }
    }

    public void BroadcastSubrootChange(Optional<NitroxId> subrootId)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new SubRootChanged(SessionId.Value, subrootId));
        }
    }

    public void BroadcastEscapePodChange(Optional<NitroxId> escapePodId)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new EscapePodChanged(SessionId.Value, escapePodId));
        }
    }

    public void BroadcastWeld(NitroxId id, float healthAdded) => packetSender.Send(new WeldAction(id, healthAdded));

    public void BroadcastHeldItemChanged(NitroxId itemId, PlayerHeldItemChanged.ChangeType techType, NitroxTechType? isFirstTime)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new PlayerHeldItemChanged(SessionId.Value, itemId, techType, isFirstTime));
        }
    }

    public void BroadcastQuickSlotsBindingChanged(Optional<NitroxId>[] slotItemIds) => throttledPacketSender.SendThrottled(new PlayerQuickSlotsBindingChanged(slotItemIds), (packet) => 1);

    public void BroadcastBenchChanged(NitroxId bench, BenchChanged.BenchChangeState changeState)
    {
        if (SessionId.HasValue)
        {
            packetSender.Send(new BenchChanged(SessionId.Value, bench, changeState));
        }
    }

    private GameObject CreateBodyPrototype()
    {
        GameObject prototype = Body;

#if BELOWZERO
        // Keep the local player's first-person head hidden (staticHead = ShadowsOnly, riggedHead = inactive)
        // and only enable the staticHead mesh on the remote player prototype clone.
        Player player = prototype.GetComponentInParent<Player>();
        if (player)
        {
            player.SetHeadVisible(false, true);
        }
        GameObject clone = Object.Instantiate(prototype, Multiplayer.Main.transform, false);
        if (player && player.staticHead)
        {
            foreach (SkinnedMeshRenderer smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name == player.staticHead.name)
                {
                    smr.gameObject.SetActive(true);
                    smr.shadowCastingMode = ShadowCastingMode.On;
                }
            }
        }
        if (player && player.riggedHead)
        {
            foreach (Transform tf in clone.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name == player.riggedHead.name)
                {
                    tf.gameObject.SetActive(false);
                }
            }
        }
#else
        // Cheap fix for showing head, much easier since male_geo contains many different heads
        prototype.GetComponentInParent<Player>().head.shadowCastingMode = ShadowCastingMode.On;
        GameObject clone = Object.Instantiate(prototype, Multiplayer.Main.transform, false);
        prototype.GetComponentInParent<Player>().head.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
#endif

        clone.SetActive(false);
        clone.name = "RemotePlayerPrototype";

        // Removing items that are held in hand
        if (clone.transform.Find($"player_view/{PlayerEquipmentConstants.ITEM_ATTACH_POINT_GAME_OBJECT_NAME}") is Transform attachPoint)
        {
            foreach (Transform child in attachPoint)
            {
                if (!child.gameObject.name.Contains("attach1_"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        // Below Zero's hand isn't under "player_view", so held items (e.g. the knife's first-person model) are also looked up by component.
        // Otherwise every remote player would hold a copy of what the local player held when this prototype was made
        foreach (Pickupable heldItem in clone.GetComponentsInChildren<Pickupable>(true))
        {
            if (!heldItem)
            {
                continue;
            }
            // The copy took over the item's id when it was created: destroying it must not unregister the id
            foreach (UniqueIdentifier identifier in heldItem.GetComponentsInChildren<UniqueIdentifier>(true))
            {
                identifier.id = null;
            }
            Object.DestroyImmediate(heldItem.gameObject);
        }

        // Gives the ids back to the local player's own items
        foreach (Pickupable heldItem in prototype.GetComponentsInChildren<Pickupable>(true))
        {
            foreach (UniqueIdentifier identifier in heldItem.GetComponentsInChildren<UniqueIdentifier>(true))
            {
                if (!string.IsNullOrEmpty(identifier.id))
                {
                    UniqueIdentifier.identifiers[identifier.id] = identifier;
                }
            }
        }

        return clone;
    }
}
