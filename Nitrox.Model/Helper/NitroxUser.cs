using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Nitrox.Model.Constants;
using Nitrox.Model.Core;
using Nitrox.Model.Platforms.OS.Shared;
using Nitrox.Model.Platforms.Store;
using Nitrox.Model.Platforms.Store.Interfaces;

namespace Nitrox.Model.Helper;

public static class NitroxUser
{
    public const string LAUNCHER_PATH_ENV_KEY = "NITROX_LAUNCHER_PATH";
    private const string PREFERRED_GAMEPATH_KEY = "PreferredGamePath";

    /// <summary>
    ///     Known game installations, by <see cref="GameInfo.Name" />.
    /// </summary>
    private static readonly Dictionary<string, (string Path, IGamePlatform? Platform)> gameInstallations = new(StringComparer.OrdinalIgnoreCase);

    private static readonly IEnumerable<Func<string>> launcherPathDataSources = new List<Func<string>>
    {
        () => Environment.GetEnvironmentVariable(LAUNCHER_PATH_ENV_KEY),
        () =>
        {
            Assembly currentAsm = Assembly.GetEntryAssembly();
            if (currentAsm?.GetName().Name?.Equals(NitroxConstants.LAUNCHER_APP_NAME) ?? false)
            {
                return Path.GetDirectoryName(currentAsm.Location);
            }

            Assembly execAsm = Assembly.GetExecutingAssembly();
            string execDir = string.IsNullOrEmpty(execAsm.Location) ? Directory.GetCurrentDirectory() : execAsm.Location;
            DirectoryInfo execParentDir = Directory.GetParent(execDir);

            // When running tests LanguageFiles is in same directory
            if (execParentDir != null && Directory.Exists(Path.Combine(execParentDir.FullName, "LanguageFiles")))
            {
                return execParentDir.FullName;
            }

            // Nitrox.Model and other assemblies are stored in Nitrox.Launcher/lib
            if (execParentDir?.Parent != null && Directory.Exists(Path.Combine(execParentDir.Parent.FullName, "Resources", "LanguageFiles")))
            {
                return execParentDir.Parent.FullName;
            }

            return null;
        },
        () =>
        {
            using ProcessEx proc = ProcessEx.GetFirstProcess(NitroxConstants.LAUNCHER_APP_NAME);
            string executable = proc?.MainModule.FileName;
            return !string.IsNullOrWhiteSpace(executable) ? Path.GetDirectoryName(executable) : null;
        }
    };

    /// <summary>
    ///     Tries to get the launcher path that was previously saved by other Nitrox code.
    /// </summary>
    public static string? LauncherPath
    {
        get
        {
            if (field != null)
            {
                return field;
            }

            foreach (Func<string> retriever in launcherPathDataSources)
            {
                string path = retriever();
                if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                {
                    return field = path;
                }
            }

            return null;
        }
    }

    /// <summary>
    ///     Folder, relative to the launcher, holding the in-game Nitrox assemblies built for the given game.
    ///     Keep in sync with Nitrox.Launcher.csproj and NitroxPatcher.Main.
    /// </summary>
    public static string GetGameLibraryRelativePath(GameInfo game) => game.Name == GameInfo.SubnauticaBelowZero.Name ? Path.Combine("lib", "BelowZero", "net472") : Path.Combine("lib", "net472");

    public static string AssetBundlePath => Path.Combine(LauncherPath ?? throw new Exception("Unable to find launcher path"), "Resources", "AssetBundles");
    public static string LanguageFilesPath => Path.Combine(LauncherPath ?? throw new Exception("Unable to find launcher path"), "Resources", "LanguageFiles");

    /// <summary>
    ///     Game that <see cref="GamePath" />, <see cref="GamePlatform" /> and <see cref="PreferredGamePath" /> refer to.
    ///     Defaults to the game this Nitrox build targets. The launcher changes it when the user picks another game.
    /// </summary>
    public static GameInfo CurrentGame
    {
        get => field ??= GameInfo.CompiledTarget;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    ///     Preferred installation path of <see cref="CurrentGame" />.
    /// </summary>
    public static string PreferredGamePath
    {
        get => GetPreferredGamePath(CurrentGame);
        set => SetPreferredGamePath(CurrentGame, value);
    }

    /// <summary>
    ///     Platform (store) of the <see cref="CurrentGame" /> installation, if known.
    /// </summary>
    public static IGamePlatform? GamePlatform => GetGamePlatform(CurrentGame);

    /// <summary>
    ///     Installation path of <see cref="CurrentGame" />, or empty if unknown.
    /// </summary>
    public static string GamePath => GetGamePath(CurrentGame);

    public static string GetPreferredGamePath(GameInfo game) => KeyValueStore.Instance.GetValue<string>(GetPreferredGamePathKey(game));

    public static void SetPreferredGamePath(GameInfo game, string value) => KeyValueStore.Instance.SetValue(GetPreferredGamePathKey(game), value);

    public static string GetGamePath(GameInfo game)
    {
        lock (gameInstallations)
        {
            return gameInstallations.TryGetValue(game.Name, out (string Path, IGamePlatform? Platform) install) && !string.IsNullOrEmpty(install.Path) ? install.Path : string.Empty;
        }
    }

    public static IGamePlatform? GetGamePlatform(GameInfo game)
    {
        lock (gameInstallations)
        {
            return gameInstallations.TryGetValue(game.Name, out (string Path, IGamePlatform? Platform) install) ? install.Platform : null;
        }
    }

    /// <summary>
    ///     Subnautica keeps the original key so existing launcher configs stay valid.
    /// </summary>
    private static string GetPreferredGamePathKey(GameInfo game) => game.Name == GameInfo.Subnautica.Name ? PREFERRED_GAMEPATH_KEY : $"{PREFERRED_GAMEPATH_KEY}_{game.Name}";

    public static string ExecutableRootPath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(field))
            {
                return field;
            }
            string exePath = ExecutableFilePath;
            if (exePath == null)
            {
                throw new Exception("Executable root path is unavailable");
            }

            return field = Path.GetDirectoryName(exePath) ?? throw new Exception("Executable root path is unavailable");
        }
    }

    public static string? ExecutableFilePath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(field))
            {
                return field;
            }

            Assembly entryAssembly = Assembly.GetEntryAssembly();
            if (entryAssembly == null)
            {
                return null;
            }
            string path = entryAssembly.Location;
            // File URI works different on Linux/OSX, so only do uri parsing on Windows.
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                path = new Uri(path).LocalPath;
            }
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                path = Path.Combine(Path.GetDirectoryName(path) ?? throw new InvalidOperationException($"Failed to get directory from path: '{path}'"), Path.GetFileNameWithoutExtension(path));
            }
            return field = path;
        }
    }

    public static string? AssetsPath
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(field))
            {
                return field;
            }

            string nitroxAssets;
            if (NitroxEnvironment.IsTesting)
            {
                nitroxAssets = Directory.GetCurrentDirectory();
                while (nitroxAssets != null && Path.GetFileName(nitroxAssets) != "Nitrox.Test")
                {
                    nitroxAssets = Directory.GetParent(nitroxAssets)?.FullName;
                }
                if (nitroxAssets != null)
                {
                    nitroxAssets = Path.Combine(Directory.GetParent(nitroxAssets)?.FullName ?? throw new Exception("Failed to get Nitrox assets during tests"), "Nitrox.Assets.Subnautica");
                }
            }
            else
            {
                nitroxAssets = LauncherPath ?? ExecutableRootPath;
            }
            return field = nitroxAssets;
        }
    }

    /// <summary>
    ///     Sets installation path and platform of <see cref="CurrentGame" />.
    /// </summary>
    public static void SetGamePathAndPlatform(string path, IGamePlatform? platform) => SetGamePathAndPlatform(CurrentGame, path, platform);

    public static void SetGamePathAndPlatform(GameInfo game, string path, IGamePlatform? platform)
    {
        string fullPath = Path.GetFullPath(path);
        IGamePlatform? resolvedPlatform = platform ?? GamePlatforms.GetPlatformByGameDir(fullPath);
        lock (gameInstallations)
        {
            gameInstallations[game.Name] = (fullPath, resolvedPlatform);
        }
    }
}
