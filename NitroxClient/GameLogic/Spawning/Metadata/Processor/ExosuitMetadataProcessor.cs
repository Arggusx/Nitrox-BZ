using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class ExosuitMetadataProcessor : VehicleMetadataProcessor<ExosuitMetadata>
{
    public ExosuitMetadataProcessor(LiveMixinManager liveMixinManager) : base(liveMixinManager) { }

    public override void ProcessMetadata(GameObject gameObject, ExosuitMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out Exosuit exosuit))
        {
            Log.ErrorOnce($"[{nameof(ExosuitMetadataProcessor)}] Could not find {nameof(Exosuit)} on {gameObject}");
            return;
        }
#if BELOWZERO
        ICustomizeable subName = exosuit.colorNameControl;
        if (!exosuit.colorNameControl)
        {
            Log.ErrorOnce($"[{nameof(ExosuitMetadataProcessor)}] Could not find {nameof(ColorNameControl)} on {gameObject}");
            return;
        }
#else
        if (!gameObject.TryGetComponent(out SubName subName))
        {
            Log.ErrorOnce($"[{nameof(ExosuitMetadataProcessor)}] Could not find {nameof(SubName)} on {gameObject}");
            return;
        }
#endif

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            SetHealth(gameObject, metadata.Health);
            SetInPrecursor(exosuit, metadata.InPrecursor);
            SetNameAndColors(subName, metadata.Name, metadata.Colors);
        }
    }
}
