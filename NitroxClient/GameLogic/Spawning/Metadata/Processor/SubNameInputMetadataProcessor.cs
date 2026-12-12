using System.Linq;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class SubNameInputMetadataProcessor : EntityMetadataProcessor<SubNameInputMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, SubNameInputMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out SubNameInput subNameInput))
        {
            Log.ErrorOnce($"[{nameof(SubNameInputMetadataProcessor)}] Could not find {nameof(SubNameInput)} on {gameObject}");
            return;
        }

#if BELOWZERO
        ICustomizeable subName = subNameInput.target;
        if (subName == null && !subNameInput.TryGetComponent(out subName))
#else
        SubName subName = subNameInput.target;
        if (!subName && !subNameInput.TryGetComponent(out subName))
#endif
        {
            Log.ErrorOnce($"[{nameof(SubNameInputMetadataProcessor)}] {gameObject}'s {nameof(subNameInput)} doesn't have a target.");
            return;
        }

        // Ensure the SubNameInput's object is active so that it receives events from its SubName
        gameObject.SetActive(true);

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            // Name and color applying must be applied before SelectedColorIndex
            SetNameAndColors(subName, metadata.Name, metadata.Colors);
            subNameInput.SetSelected(metadata.SelectedColorIndex);
        }
    }

#if BELOWZERO
    public static void SetNameAndColors(ICustomizeable subName, string text, NitroxVector3[] nitroxColors)
    {
        if (!string.IsNullOrEmpty(text))
        {
            subName.SetName(text);
        }
        if (nitroxColors != null)
        {
            for (int i = 0; i < nitroxColors.Length; i++)
            {
                Vector3 hsb = nitroxColors[i].ToUnity();
                subName.SetColor(i, hsb, uGUI_ColorPicker.HSBToColor(hsb));
            }
        }
    }
#else
    public static void SetNameAndColors(SubName subName, string text, NitroxVector3[] nitroxColors)
    {
        if (!string.IsNullOrEmpty(text))
        {
            subName.DeserializeName(text);
        }
        if (nitroxColors != null)
        {
            Vector3[] colors = nitroxColors.Select(c => c.ToUnity()).ToArray();
            subName.DeserializeColors(colors);
        }
    }
#endif
}
