
namespace NitroxClient.MonoBehaviours.Gui.Input.KeyBindings.Actions;

internal sealed class PingKeyBindingAction : KeyBinding
{
    public PingKeyBindingAction() : base("Nitrox_Settings_Keybind_Ping", "<Mouse>/middleButton") { }

    public override void Execute()
    {
        PlayerPingManager.RequestPing();
    }
}
