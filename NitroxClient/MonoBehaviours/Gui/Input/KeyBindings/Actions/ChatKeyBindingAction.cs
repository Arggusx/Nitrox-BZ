using NitroxClient.GameLogic.ChatUI;

namespace NitroxClient.MonoBehaviours.Gui.Input.KeyBindings.Actions;

public class ChatKeyBindingAction : KeyBinding
{
    public ChatKeyBindingAction() : base("Nitrox_Settings_Keybind_OpenChat", "y") { }

    public override void Execute()
    {
        // If no other UWE input field is currently active then allow chat to open.
        if (FPSInputModule.current.lastGroup == null && Multiplayer.Joined)
        {
            PlayerChatManager.Instance.SelectChat();
        }
    }
}
