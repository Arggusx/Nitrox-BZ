using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class ExosuitMetadataExtractor : EntityMetadataExtractor<Exosuit, ExosuitMetadata>
{
    public override ExosuitMetadata Extract(Exosuit exosuit)
    {
        LiveMixin liveMixin = exosuit.liveMixin;
#if BELOWZERO
        ICustomizeable subName = exosuit.colorNameControl;
        // Below Zero vehicles do not track whether they are inside a precursor building
        const bool inPrecursor = false;
#else
        SubName subName = exosuit.subName;
        bool inPrecursor = exosuit.precursorOutOfWater;
#endif

        return new(liveMixin.health, inPrecursor, SubNameInputMetadataExtractor.GetName(subName), SubNameInputMetadataExtractor.GetColors(subName));
    }
}
