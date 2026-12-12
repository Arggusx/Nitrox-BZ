using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Nitrox.Server.Subnautica.Extensions;

internal static class ServerStartOptionsExtensions
{
    private static string? subnauticaResourceAssetsPath;

    /// <summary>
    ///     Game the hosted world belongs to.
    /// </summary>
    public static GameInfo GetGame(this ServerStartOptions startOptions) => GameInfo.FromName(startOptions.GameName) ?? GameInfo.Subnautica;

    public static string GetSubnauticaResourcesPath(this ServerStartOptions startOptions)
    {
        if (subnauticaResourceAssetsPath != null)
        {
            return subnauticaResourceAssetsPath;
        }

        return subnauticaResourceAssetsPath = FindAssetsPath(startOptions);

        static string FindAssetsPath(ServerStartOptions startOptions)
        {
            if (string.IsNullOrEmpty(startOptions.GamePath))
            {
                throw new DirectoryNotFoundException($"Could not locate {startOptions.GetGame().FullName} installation directory.");
            }

            if (File.Exists(Path.Combine(startOptions.GamePath, startOptions.GetGame().DataFolder, "resources.assets")))
            {
                return Path.Combine(startOptions.GamePath, startOptions.GetGame().DataFolder);
            }
            if (File.Exists(Path.Combine("..", "resources.assets"))) //  SubServer => Subnautica/Subnautica_Data/SubServer
            {
                return Path.GetFullPath(Path.Combine(".."));
            }
            if (File.Exists(Path.Combine("..", startOptions.GetGame().DataFolder, "resources.assets"))) //  SubServer => Subnautica/SubServer
            {
                return Path.GetFullPath(Path.Combine("..", startOptions.GetGame().DataFolder));
            }
            if (File.Exists("resources.assets")) //  SubServer/* => Subnautica/Subnautica_Data/
            {
                return Directory.GetCurrentDirectory();
            }
            throw new FileNotFoundException("Make sure resources.assets is in current or parent directory and readable.");
        }
    }

    public static string GetSubnauticaAaResourcePath(this ServerStartOptions startOptions) => Path.Combine(startOptions.GetSubnauticaResourcesPath(), "StreamingAssets", "aa");

    public static string GetSubnauticaManagedPath(this ServerStartOptions startOptions) => Path.Combine(startOptions.GetSubnauticaResourcesPath(), "Managed");

    public static string GetSubnauticaStandaloneResourcePath(this ServerStartOptions startOptions)
    {
        string standaloneFolderName = "StandaloneWindows64";
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            standaloneFolderName = "StandaloneOSX";
        }
        return Path.Combine(startOptions.GetSubnauticaAaResourcePath(), standaloneFolderName);
    }

    /// <summary>
    ///     Folder of the baked world (batch cells): "Build18" for Subnautica, "Expansion" for Below Zero.
    /// </summary>
    public static string GetSubnauticaBuild18Path(this ServerStartOptions startOptions) => Path.Combine(startOptions.GetSubnauticaResourcesPath(), "StreamingAssets", "SNUnmanagedData", startOptions.GetGame().WorldDataFolder);

    public static string GetServerConfigFilePath(this ServerStartOptions options) => Path.Combine(options.GetServerSavePath(), typeof(SubnauticaServerOptions).GetCustomAttribute<SerializableFileNameAttribute>()?.FileName ?? throw new InvalidOperationException());

    public static string GetServerSavePath(this ServerStartOptions options) => Path.Combine(NitroxDirectory.SavesPath, options.SaveName);

    public static string GetServerSaveBackupsPath(this ServerStartOptions options) => Path.Combine(options.GetServerSavePath(), "backups");

    /// <summary>
    ///     Cache of data parsed from the game files. Below Zero gets its own folder so that the games don't read each other's cache.
    /// </summary>
    public static string GetServerCachePath(this ServerStartOptions options) =>
        options.GetGame() == GameInfo.Subnautica ? NitroxDirectory.CachePath : Path.Combine(NitroxDirectory.CachePath, options.GetGame().Name);

    public static string GetServerLogsPath(this ServerStartOptions options) => NitroxDirectory.LogsPath;
}
