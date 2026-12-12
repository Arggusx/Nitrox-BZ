using System;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic
{
    public class NitroxConsole
    {
        public static bool DisableConsole { get; set; } = true;

        private readonly IPacketSender packetSender;
        private readonly Items items;

        public NitroxConsole(IPacketSender packetSender, Items items)
        {
            this.packetSender = packetSender;
            this.items = items;
        }

        //List of things that can be spawned : https://subnauticacommands.com/items
        public void Spawn(GameObject gameObject)
        {
            TechType techType = GetObjectTechType(gameObject);

            try
            {
                if (IsVehicle(techType))
                {
                    SpawnVehicle(gameObject, techType);
                }
                else
                {
                    DefaultSpawn(gameObject);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"Error while trying to spawn {techType} from devconsole");
            }
        }

        /// <summary>
        /// Spawns Seamoth, Exosuit or Cyclops
        /// </summary>
        private void SpawnVehicle(GameObject gameObject, TechType techType)
        {
            NitroxId id = NitroxEntity.GetIdOrGenerateNew(gameObject);

            VehicleEntity vehicleEntity = Vehicles.BuildVehicleEntity(gameObject, id, techType);
            
            packetSender.Send(new EntitySpawnedByClient(vehicleEntity));

            Log.Debug($"Spawning vehicle {techType} with id {id} at {gameObject.transform.position}");
        }

        private void DefaultSpawn(GameObject gameObject)
        {
            items.Dropped(gameObject);
        }

        private static bool IsVehicle(TechType techType)
        {
#if BELOWZERO
            // Spawned like the other vehicles so that they get their power cell/battery: Nitrox disables the default ones (see EnergyMixin_SpawnDefaultAsync_Patch).
            // As dropped items, the SeaTruck had no power: no oxygen inside and no engine
            if (techType is TechType.SeaTruck or TechType.Hoverbike)
            {
                return true;
            }
#endif
            return VehicleHelper.IsVehicle(techType);
        }

        private static TechType GetObjectTechType(GameObject gameObject)
        {
            TechType techType = CraftData.GetTechType(gameObject);
            if (techType != TechType.None)
            {
                return techType;
            }

            // Cyclops' GameObject doesn't have a way to give its a TechType so we detect it differently
            if (gameObject.TryGetComponent(out SubRoot subRoot) && subRoot.isCyclops)
            {
                return TechType.Cyclops;
            }

            return TechType.None;
        }
    }
}
