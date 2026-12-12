using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nitrox.Launcher.Models.Design;
using Nitrox.Launcher.Models.Services;
using Nitrox.Launcher.Models.Utils;
using Nitrox.Launcher.ViewModels.Abstract;
using Nitrox.Model.Constants;
using Nitrox.Model.Core;
using Nitrox.Model.Helper;
using Nitrox.Model.Logger;
using Nitrox.Model.Platforms.Discovery;
using Nitrox.Model.Platforms.Discovery.Models;
using Nitrox.Model.Platforms.OS.Shared;
using Nitrox.Model.Platforms.Store;
using Nitrox.Model.Platforms.Store.Interfaces;

namespace Nitrox.Launcher.ViewModels;

internal partial class LaunchGameViewModel(DialogService dialogService, ServerService serverService, OptionsViewModel optionsViewModel, IKeyValueStore keyValueStore)
    : RoutableViewModelBase
{
    private static bool hasInstantLaunched;
    private readonly DialogService dialogService = dialogService;
    private readonly IKeyValueStore keyValueStore = keyValueStore;

    private readonly ServerService serverService = serverService;

    [ObservableProperty]
    public partial Platform GamePlatform { get; set; }

    [ObservableProperty]
    public partial string? PlatformToolTip { get; set; }

    /// <summary>
    ///     Games the user can pick from to play multiplayer.
    /// </summary>
    public IReadOnlyList<GameInfo> Games => GameInfo.All;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBelowZeroSelected))]
    [NotifyPropertyChangedFor(nameof(GameDescription))]
    [NotifyPropertyChangedFor(nameof(MultiplayerToolTip))]
    [NotifyPropertyChangedFor(nameof(SingleplayerToolTip))]
    public partial GameInfo SelectedGame { get; set; } = NitroxUser.CurrentGame;

    public bool IsBelowZeroSelected => SelectedGame == GameInfo.SubnauticaBelowZero;

    public string GameDescription => IsBelowZeroSelected
        ? "Dive into Subnautica: Below Zero together with your friends, powered by the Nitrox mod. Below Zero support is experimental: expect missing features and desyncs, and keep backups of your worlds."
        : "Start your Subnautica adventure in multiplayer mode together with your friends, powered by the Nitrox mod: An open-source modification for the game Subnautica. The project is maintained by the community with regular support and updates from its contributors.";

    public string MultiplayerToolTip => $"Launch {SelectedGame.FullName} with multiplayer enabled";

    public string SingleplayerToolTip => $"Launch {SelectedGame.FullName}";

    public Bitmap[] GalleryImageSources { get; } =
    [
        AssetHelper.GetAssetFromStream("/Assets/Images/gallery/image-1.png", static stream => new Bitmap(stream)),
        AssetHelper.GetAssetFromStream("/Assets/Images/gallery/image-2.png", static stream => new Bitmap(stream)),
        AssetHelper.GetAssetFromStream("/Assets/Images/gallery/image-3.png", static stream => new Bitmap(stream)),
        AssetHelper.GetAssetFromStream("/Assets/Images/gallery/image-4.png", static stream => new Bitmap(stream))
    ];

    public string Version => $"{NitroxEnvironment.ReleasePhase} {NitroxEnvironment.Version}";

    internal override async Task ViewContentLoadAsync(CancellationToken cancellationToken = default)
    {
        SelectedGame = NitroxUser.CurrentGame;
        await Task.Run(() =>
        {
            RefreshGamePlatform();
            HandleInstantLaunchForDevelopment();
        }, cancellationToken);
    }

    internal override Task ViewContentUnloadAsync()
    {
        return Task.CompletedTask;
    }

    partial void OnSelectedGameChanged(GameInfo value)
    {
        if (value == null || value == NitroxUser.CurrentGame)
        {
            return;
        }

        NitroxUser.CurrentGame = value;
        keyValueStore.SetSelectedGame(value);
        Log.Info($"Selected game changed to {value.FullName}");
        Task.Run(() =>
        {
            GameInstallationFinder.FindGameCached(value);
            RefreshGamePlatform();
        }).ContinueWithHandleError(ex => LauncherNotifier.Error(ex.Message));
    }

    private void RefreshGamePlatform()
    {
        GamePlatform = NitroxUser.GamePlatform?.Platform ?? Platform.NONE;
        PlatformToolTip = GamePlatform.GetAttribute<DescriptionAttribute>()?.Description ?? "";
    }

    [RelayCommand]
    private async Task StartSingleplayerAsync()
    {
        GameInfo game = NitroxUser.CurrentGame;
        if (GameInspect.WarnIfGameProcessExists(game) && !keyValueStore.GetIsMultipleGameInstancesAllowed())
        {
            return;
        }

        Log.Info($"Launching {game.FullName} in singleplayer mode");
        try
        {
            if (string.IsNullOrWhiteSpace(NitroxUser.GamePath) || !Directory.Exists(NitroxUser.GamePath))
            {
                ChangeView(optionsViewModel);
                LauncherNotifier.Warning($"Location of {game.FullName} is unknown. Set the path to it in settings");
                return;
            }

            NitroxEntryPatch.Remove(NitroxUser.GamePath, game);
            await StartGameAsync(game);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error while starting game in singleplayer mode:");
            await dialogService.ShowErrorAsync(ex, "Error while starting game in singleplayer mode");
        }
    }

    /// <summary>
    ///     Prepares the selected game to load Nitrox, then starts it.
    /// </summary>
    [RelayCommand]
    private async Task StartMultiplayerAsync(string[]? args = null)
    {
        GameInfo game = NitroxUser.CurrentGame;
        Log.Info($"Launching {game.FullName} in multiplayer mode");
        try
        {
            bool setupResult = await Task.Run(async () =>
            {
                if (string.IsNullOrWhiteSpace(NitroxUser.GamePath) || !Directory.Exists(NitroxUser.GamePath))
                {
                    ChangeView(optionsViewModel);
                    LauncherNotifier.Warning($"Location of {game.FullName} is unknown. Set the path to it in settings");
                    return false;
                }
                if (PirateDetection.HasTriggered)
                {
                    LauncherNotifier.Error("Aarrr! Nitrox has walked the plank :(");
                    return false;
                }
                if (GameInspect.WarnIfGameProcessExists(game) && !keyValueStore.GetIsMultipleGameInstancesAllowed())
                {
                    return false;
                }
                if (await GameInspect.IsOutdatedGameAndNotify(NitroxUser.GamePath, game, dialogService))
                {
                    return false;
                }

                // TODO: The launcher should override FileRead win32 API for the game process to give it the modified Assembly-CSharp from memory
                try
                {
                    const string PATCHER_DLL_NAME = "NitroxPatcher.dll";

                    // Each game has its own Nitrox build since the game code differs (see GameTarget in Directory.Build.props).
                    string patcherDllPath = Path.Combine(NitroxUser.ExecutableRootPath, NitroxUser.GetGameLibraryRelativePath(game), PATCHER_DLL_NAME);
                    if (!File.Exists(patcherDllPath))
                    {
                        if (game.IsExperimental)
                        {
                            Log.Error($"Nitrox for {game.FullName} was not found at '{patcherDllPath}'");
                            LauncherNotifier.Error($"This Nitrox build does not include {game.FullName} support. It is only built when the game is installed on the build machine.");
                        }
                        else
                        {
                            LauncherNotifier.Error("Launcher files seems corrupted, please contact us");
                        }
                        return false;
                    }

                    string patcherTargetPath = Path.Combine(NitroxUser.GamePath, game.DataFolder, "Managed", PATCHER_DLL_NAME);
                    File.Copy(patcherDllPath, patcherTargetPath, true);
                    CopyDebugSymbols(patcherDllPath, patcherTargetPath);
                }
                catch (IOException ex)
                {
                    Log.Error(ex, "Unable to move initialization dll to Managed folder. Still attempting to launch because it might exist from previous runs");
                }

                // Try inject Nitrox into the game code.
                await NitroxEntryPatch.Apply(NitroxUser.GamePath, game);

                if (QModHelper.IsQModInstalled(NitroxUser.GamePath))
                {
                    Log.Warn("Seems like QModManager is installed");
                    LauncherNotifier.Warning("QModManager Detected in the game folder");
                }
                GameInspect.WarnIfBepInExMods(NitroxUser.GamePath);

                return true;
            });

            if (!setupResult)
            {
                return;
            }

            await StartGameAsync(game, args);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error while starting game in multiplayer mode:");
            await dialogService.ShowErrorAsync(ex, "Error while starting game in multiplayer mode");
        }
    }

    [RelayCommand]
    private void OpenContributionsOfYear()
    {
        string fromValue = HttpUtility.UrlEncode($"{DateTime.UtcNow.AddYears(-1):M/d/yyyy}");
        string toValue = HttpUtility.UrlEncode($"{DateTime.UtcNow:M/d/yyyy}");
        OpenUri($"github.com/SubnauticaNitrox/Nitrox/graphs/contributors?from={fromValue}&to={toValue}");
    }

    /// <summary>
    ///     Keeps the .pdb symbols (read by the game's Mono debugger) next to the copied dll so breakpoints bind.
    ///     A missing source pdb removes a stale one, as a pdb from another build is silently ignored by Mono.
    /// </summary>
    [Conditional("DEBUG")]
    private static void CopyDebugSymbols(string sourceDllPath, string targetDllPath)
    {
        try
        {
            string sourcePdb = Path.ChangeExtension(sourceDllPath, ".pdb");
            string targetPdb = Path.ChangeExtension(targetDllPath, ".pdb");
            if (File.Exists(sourcePdb))
            {
                File.Copy(sourcePdb, targetPdb, true);
            }
            else if (File.Exists(targetPdb))
            {
                File.Delete(targetPdb);
            }
        }
        catch (IOException ex)
        {
            Log.Error(ex, "Unable to copy debug symbols next to the patcher dll");
        }
    }

    /// <summary>
    ///     Launches the server and the selected game immediately if instant launch is active.
    /// </summary>
    [Conditional("DEBUG")]
    private void HandleInstantLaunchForDevelopment()
    {
        if (hasInstantLaunched)
        {
            return;
        }
        hasInstantLaunched = true;
        if (App.InstantLaunch == null)
        {
            return;
        }
        Task.Run(async () =>
        {
            // Start the server
            ServerEntry? server = await serverService.GetOrCreateServerAsync(App.InstantLaunch.SaveName);
            if (server == null)
            {
                throw new Exception("Failed to create new server save files");
            }
            server.Name = App.InstantLaunch.SaveName;
            Task serverStartTask = Dispatcher.UIThread.InvokeAsync(async () => await serverService.StartServerAsync(server)).ContinueWithHandleError();

            // Start a game in multiplayer for each player
            foreach (string playerName in App.InstantLaunch.PlayerNames)
            {
                await StartMultiplayerAsync(["--instantlaunch", playerName]).ContinueWithHandleError();
            }

            await serverStartTask;
        }).ContinueWithHandleError();
    }

    private async Task StartGameAsync(GameInfo gameInfo, string[]? args = null)
    {
        LauncherNotifier.Info($"Starting {gameInfo.FullName}");

        string gameExePathSuffix = RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "MacOS" : string.Empty;
        string gamePath = NitroxUser.GetGamePath(gameInfo);
        string gameExePath = Path.Combine(gamePath, gameExePathSuffix, gameInfo.ExeName);
        if (!File.Exists(gameExePath))
        {
            throw new FileNotFoundException($"Unable to find {gameInfo.ExeName}");
        }

        // Start game & gaming platform if needed.
        string launchArguments = $"{keyValueStore.GetLaunchArguments(gameInfo)} {string.Join(" ", args ?? NitroxEnvironment.CommandLineArgs)}";

        if (keyValueStore.GetIsDiscordEnabled() && !launchArguments.Contains(DiscordConstants.ENABLE_ARG, StringComparison.OrdinalIgnoreCase))
        {
            launchArguments = $"{launchArguments} {DiscordConstants.ENABLE_ARG}";
        }

        IGamePlatform? gamePlatform = NitroxUser.GetGamePlatform(gameInfo);
        ProcessEx game = gamePlatform switch
        {
            // TODO: Pass ILogger instead of "onWarning" Action<string>.
            Steam => await Steam.StartGameAsync(gameExePath, launchArguments, gameInfo.SteamAppId, ShouldSkipSteam(launchArguments), keyValueStore.GetUseBigPictureMode(), message =>
            {
                Log.Warn(message);
                LauncherNotifier.Warning(message);
            }),
            EpicGames => await EpicGames.StartGameAsync(gameExePath, launchArguments),
            HeroicGames => await HeroicGames.StartGameAsync(gameInfo.EgsNamespace, launchArguments),
            MSStore => await MSStore.StartGameAsync(gameExePath, launchArguments),
            Discord => await Discord.StartGameAsync(gameExePath, launchArguments),
            _ => await Standalone.StartGameAsync(gameExePath, launchArguments),
        };

        if (game is null)
        {
            throw new Exception($"{gameInfo.FullName} failed to start through {gamePlatform?.Name ?? "Standalone"}");
        }
    }

    private bool ShouldSkipSteam(string args)
    {
        // Check if Steam overlay is enabled by user setting
        if (keyValueStore.GetUseBigPictureMode())
        {
            return false; // Use Steam if overlay is enabled
        }

        if (App.InstantLaunch != null)
        {
            // Running through Steam is fine if single instance.
            return App.InstantLaunch is { PlayerNames.Length: > 1 };
        }
        if (args.Contains("-vrmode none", StringComparison.OrdinalIgnoreCase))
        {
            if (keyValueStore.GetIsMultipleGameInstancesAllowed())
            {
                return true;
            }
        }
        else if (args.Contains("-vrmode", StringComparison.OrdinalIgnoreCase))
        {
            // VR Mode. Can only work if NOT going through Steam as it will always add '-vrmode none' due to hard coded default Steam "launch option" args. See: https://steamdb.info/app/264710/config/
            return true;
        }

        return false; // Default: use Steam unless explicitly disabled for special cases
    }
}
