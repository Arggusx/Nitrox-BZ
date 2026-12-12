using System.Linq;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
#if BELOWZERO
// Below Zero names and colors vehicles and bases through the ICustomizeable interface (ColorNameControl, BaseName)
using CustomizableName = ICustomizeable;
#else
using CustomizableName = SubName;
#endif

namespace NitroxClient.GameLogic.Spawning.Metadata.Extractor;

public class SubNameInputMetadataExtractor : EntityMetadataExtractor<SubNameInput, SubNameInputMetadata>
{
    public override SubNameInputMetadata Extract(SubNameInput subNameInput)
    {
        CustomizableName subName = subNameInput.target;
        return new(subNameInput.selectedColorIndex, GetName(subName), GetColors(subName));
    }

#if BELOWZERO
    public static string GetName(CustomizableName subName)
    {
        return IsAlive(subName) ? subName.GetName() : null;
    }

    public static NitroxVector3[] GetColors(CustomizableName subName)
    {
        return IsAlive(subName) ? subName.GetColors()?.Select(color => color.ToDto()).ToArray() : null;
    }

    private static bool IsAlive(CustomizableName subName) => subName is UnityEngine.Object unityObject ? unityObject : subName != null;
#else
    public static string GetName(CustomizableName subName)
    {
        return subName.AliveOrNull()?.hullName.AliveOrNull()?.text;
    }

    public static NitroxVector3[] GetColors(CustomizableName subName)
    {
        return subName.AliveOrNull()?.GetColors().Select(color => color.ToDto()).ToArray();
    }
#endif
}
