using UnityEngine;

namespace NitroxClient.Extensions;

/// <summary>
///     Hides the API differences of <see cref="VehicleDockingBay" /> between Subnautica (docks a <see cref="Vehicle" />)
///     and Below Zero (docks a <c>Dockable</c>, which is either a vehicle or a SeaTruck segment).
/// </summary>
public static class VehicleDockingBayExtensions
{
#if BELOWZERO
    extension(VehicleDockingBay bay)
    {
        /// <summary>
        ///     Same as Subnautica's VehicleDockingBay.GetDockedVehicle(). Null when nothing or a SeaTruck segment is docked.
        /// </summary>
        public Vehicle GetDockedVehicle()
        {
            Dockable dockable = bay.GetDockedObject();
            return dockable ? dockable.vehicle : null;
        }

        /// <summary>
        ///     Same as Subnautica's VehicleDockingBay.interpolatingVehicle: the vehicle being moved into the bay.
        /// </summary>
        public Vehicle interpolatingVehicle => bay.interpolatingDockable ? bay.interpolatingDockable.vehicle : null;
    }

#endif
    /// <returns>The GameObject currently docked in the bay or null.</returns>
    public static GameObject GetDockedGameObject(this VehicleDockingBay bay)
    {
#if BELOWZERO
        Dockable dockable = bay.GetDockedObject();
        return dockable ? dockable.gameObject : null;
#else
        Vehicle vehicle = bay.GetDockedVehicle();
        return vehicle ? vehicle.gameObject : null;
#endif
    }

    /// <summary>Forgets the docked object without running the game's undocking logic.</summary>
    public static void ClearDocked(this VehicleDockingBay bay)
    {
#if BELOWZERO
        bay.dockedObject = null;
#else
        bay.dockedVehicle = null;
#endif
    }

    /// <summary>Sets the animator parameter which opens or closes the docking arms.</summary>
    public static void SetDockedAnimationParameter(this VehicleDockingBay bay, bool docked)
    {
#if BELOWZERO
        bay.docked_param = docked;
#else
        bay.vehicle_docked_param = docked;
#endif
    }

    /// <returns>True if the vehicle is docked, being docked or close enough to be docked by this bay.</returns>
    public static bool IsHandlingVehicle(this VehicleDockingBay bay, Vehicle vehicle)
    {
#if BELOWZERO
        return IsVehicle(bay.GetDockedObject(), vehicle) || IsVehicle(bay.interpolatingDockable, vehicle) || IsVehicle(bay.nearbyDockable, vehicle);

        static bool IsVehicle(Dockable dockable, Vehicle vehicle) => dockable && dockable.vehicle == vehicle;
#else
        return bay.GetDockedVehicle() == vehicle || bay.interpolatingVehicle == vehicle || bay.nearbyVehicle == vehicle;
#endif
    }

    /// <summary>Docks the vehicle with the game's own logic, including player centric bits.</summary>
    public static void DockVehicleWithGameLogic(this VehicleDockingBay bay, Vehicle vehicle)
    {
#if BELOWZERO
        if (vehicle.TryGetComponent(out Dockable dockable))
        {
            bay.Dock(dockable);
        }
        else
        {
            Log.Warn($"Vehicle {vehicle.name} has no {nameof(Dockable)} component and can't be docked");
        }
#else
        bay.DockVehicle(vehicle);
#endif
    }

    /// <summary>
    ///     Copy of the game's docking logic without the player centric bits, for vehicles controlled by remote players.
    /// </summary>
    public static void DockRemoteVehicle(this VehicleDockingBay bay, Vehicle vehicle)
    {
#if BELOWZERO
        if (!vehicle.TryGetComponent(out Dockable dockable))
        {
            Log.Warn($"Vehicle {vehicle.name} has no {nameof(Dockable)} component and can't be docked");
            return;
        }
        bay.dockedObject = dockable;
        LargeWorldStreamer.main.cellManager.UnregisterEntity(dockable.gameObject);
        dockable.transform.parent = bay.GetSubRoot().transform;
        // Sets vehicle.docked and makes the rigidbody kinematic (which the caller reverts if needed)
        dockable.SetDocked(bay, bay.dockType);
        if (bay.MoonpoolExpansionEnabled())
        {
            bay.expansionManager.StartDocking();
        }
#else
        bay.dockedVehicle = vehicle;
        LargeWorldStreamer.main.cellManager.UnregisterEntity(vehicle.gameObject);
        vehicle.transform.parent = bay.GetSubRoot().transform;
        vehicle.docked = true;
#endif
        bay.SetDockedAnimationParameter(true);
        SkyEnvironmentChanged.Broadcast(vehicle.gameObject, bay.subRoot);
        bay.GetSubRoot().BroadcastMessage("UnlockDoors", SendMessageOptions.DontRequireReceiver);
    }
}
