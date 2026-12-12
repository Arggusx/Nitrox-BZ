using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace Nitrox.Model;

public sealed record GameInfo
{
    public static readonly GameInfo Subnautica;

    public static readonly GameInfo SubnauticaBelowZero;

    /// <summary>
    ///     All games Nitrox knows about, in the order they should be presented to the user.
    /// </summary>
    public static readonly IReadOnlyList<GameInfo> All;

    /// <summary>
    ///     Short identifier of the game, also used as folder name by most game stores.
    /// </summary>
    public required string Name { get; init; }

    public required string FullName { get; init; }

    public required string DataFolder { get; init; }

    public required string ExeName { get; init; }

    public required int SteamAppId { get; init; }

    public required string MsStoreStartUrl { get; init; }

    public required string EgsNamespace { get; init; }

    /// <summary>
    ///     Name of the assembly metadata entry holding the minimum game version supported by this Nitrox build.
    /// </summary>
    public required string MinimumVersionMetadataKey { get; init; }

    /// <summary>
    ///     Folder in StreamingAssets/SNUnmanagedData holding the baked world (batch cells), e.g. "Build18".
    /// </summary>
    public required string WorldDataFolder { get; init; }

    /// <summary>
    ///     True if multiplayer support for this game is still experimental.
    /// </summary>
    public bool IsExperimental { get; init; }

    static GameInfo()
    {
        Subnautica = new GameInfo
        {
            Name = "Subnautica",
            FullName = "Subnautica",
            DataFolder = "Subnautica_Data",
            ExeName = "Subnautica.exe",
            SteamAppId = 264710,
            MsStoreStartUrl = @"ms-xbl-38616e6e:\\",
            EgsNamespace = "Jaguar",
            MinimumVersionMetadataKey = "SubnauticaMinimumVersion",
            WorldDataFolder = "Build18"
        };

        SubnauticaBelowZero = new GameInfo
        {
            Name = "SubnauticaZero",
            FullName = "Subnautica: Below Zero",
            DataFolder = "SubnauticaZero_Data",
            ExeName = "SubnauticaZero.exe",
            SteamAppId = 848450,
            MsStoreStartUrl = @"ms-xbl-6e27970f:\\",
            EgsNamespace = "Foxglove",
            MinimumVersionMetadataKey = "BelowZeroMinimumVersion",
            WorldDataFolder = "Expansion",
            IsExperimental = true
        };

        // Fixup for OSX
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            Subnautica = Subnautica with
            {
                ExeName = "Subnautica",
                DataFolder = Path.Combine("Resources", "Data")
            };
            SubnauticaBelowZero = SubnauticaBelowZero with
            {
                ExeName = "SubnauticaZero",
                DataFolder = Path.Combine("Resources", "Data")
            };
        }

        All = [Subnautica, SubnauticaBelowZero];
    }

    private GameInfo()
    {
    }

    /// <summary>
    ///     Gets a known game by its <see cref="Name" />, case-insensitive.
    /// </summary>
    public static GameInfo? FromName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }
        foreach (GameInfo game in All)
        {
            if (string.Equals(game.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return game;
            }
        }
        return null;
    }

    /// <summary>
    ///     Gets the known game that is installed at the given game root directory, by looking for its data folder.
    /// </summary>
    public static GameInfo? FromGameDirectory(string? gameRootPath)
    {
        if (string.IsNullOrWhiteSpace(gameRootPath) || !Directory.Exists(gameRootPath))
        {
            return null;
        }
        foreach (GameInfo game in All)
        {
            if (Directory.Exists(Path.Combine(gameRootPath, game.DataFolder)) && Platforms.Discovery.GameInstallationHelper.HasGameExecutable(gameRootPath, game))
            {
                return game;
            }
        }
        foreach (GameInfo game in All)
        {
            if (Directory.Exists(Path.Combine(gameRootPath, game.DataFolder)))
            {
                return game;
            }
        }
        return null;
    }

    /// <summary>
    ///     The game the running Nitrox build targets. In-game code (client/patcher) is compiled per game, see GameTarget in Directory.Build.props.
    ///     Programs that serve every game (launcher, server) must not rely on this and should pass the game explicitly.
    /// </summary>
    public static GameInfo CompiledTarget =>
#if BELOWZERO
        SubnauticaBelowZero;
#else
        Subnautica;
#endif

    public override string ToString() => FullName;
}
