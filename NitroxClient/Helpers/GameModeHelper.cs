using Nitrox.Model.DataStructures.GameLogic;

namespace NitroxClient.Helpers;

public static class GameModeHelper
{
    /// <summary>
    ///     Applies the game mode to the local game. Subnautica uses <c>GameModeOption</c> flags while Below Zero uses game mode presets.
    /// </summary>
    public static void SetLocalGameMode(SubnauticaGameMode gameMode)
    {
#if BELOWZERO
        GameModePresetId presetId = gameMode switch
        {
            SubnauticaGameMode.FREEDOM => GameModePresetId.Freedom,
            SubnauticaGameMode.HARDCORE => GameModePresetId.Hardcore,
            SubnauticaGameMode.CREATIVE => GameModePresetId.Creative,
            _ => GameModePresetId.Survival
        };
        // Passing no options makes the game use the default options of the preset
        GameModeManager.SetGameOptions(presetId, null);
#else
        GameModeUtils.SetGameMode((GameModeOption)(int)gameMode, GameModeOption.None);
#endif
    }
}
