using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nitrox.Launcher.Models.Design;
using Nitrox.Launcher.Models.Services;
using Nitrox.Launcher.Models.Utils;
using Nitrox.Launcher.ViewModels.Abstract;
using Nitrox.Model.Core;
using Nitrox.Model.Helper;
using Nitrox.Model.Platforms.Discovery;
using Nitrox.Model.Platforms.Discovery.Models;
using Nitrox.Model.Platforms.OS.Shared;

namespace Nitrox.Launcher.ViewModels;

internal partial class OptionsViewModel(IKeyValueStore keyValueStore, StorageService storageService) : RoutableViewModelBase
{
    private readonly IKeyValueStore keyValueStore = keyValueStore;
    private readonly StorageService storageService = storageService;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SetArgumentsCommand))]
    public partial string LaunchArgs { get; set; }

    [ObservableProperty]
    public partial string ProgramDataPath { get; set; }

    [ObservableProperty]
    public partial string ScreenshotsPath { get; set; }

    [ObservableProperty]
    public partial string SavesPath { get; set; }

    [ObservableProperty]
    public partial string LogsPath { get; set; }

    [ObservableProperty]
    public partial KnownGame SelectedGame { get; set; }

    [ObservableProperty]
    public partial bool ShowResetArgsBtn { get; set; }

    [ObservableProperty]
    public partial bool IsLightModeEnabled { get; set; }

    [ObservableProperty]
    public partial bool AllowMultipleGameInstances { get; set; }

    [ObservableProperty]
    public partial bool UseBigPictureMode { get; set; }

    [ObservableProperty]
    public partial bool IsDiscordEnabled { get; set; }

    [ObservableProperty]
    public partial bool IsInReleaseMode { get; set; }

    private static string DefaultLaunchArg => "-vrmode none";
    private bool isResettingArgs;

    /// <summary>
    ///     Game selected on the play screen. Installation and launch arguments shown here belong to it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GameInstallationTitle))]
    [NotifyPropertyChangedFor(nameof(GameInstallationDescription))]
    [NotifyPropertyChangedFor(nameof(GameLaunchArgumentsTitle))]
    public partial GameInfo CurrentGame { get; set; } = GameInfo.Subnautica;

    public string GameInstallationTitle => $"{CurrentGame.FullName} Installation";

    public string GameInstallationDescription => $"Choose which {CurrentGame.FullName} instance to use for multiplayer. Switch game on the play screen.";

    public string GameLaunchArgumentsTitle => $"{CurrentGame.FullName} Launch Arguments";

    internal override async Task ViewContentLoadAsync(CancellationToken cancellationToken = default)
    {
        CurrentGame = NitroxUser.CurrentGame;
        SelectedGame = new() { PathToGame = NitroxUser.GamePath, Platform = NitroxUser.GamePlatform?.Platform ?? Platform.NONE };
        LaunchArgs = keyValueStore.GetLaunchArguments(CurrentGame, DefaultLaunchArg);
        ProgramDataPath = NitroxDirectory.ConfigPath;
        ScreenshotsPath = NitroxDirectory.ScreenshotsPath;
        SavesPath = keyValueStore.GetSavesPath();
        LogsPath = Model.Logger.Log.LogDirectory;
        IsLightModeEnabled = keyValueStore.GetIsLightModeEnabled();
        AllowMultipleGameInstances = keyValueStore.GetIsMultipleGameInstancesAllowed();
        UseBigPictureMode = keyValueStore.GetUseBigPictureMode();
        IsDiscordEnabled = keyValueStore.GetIsDiscordEnabled();
        IsInReleaseMode = NitroxEnvironment.IsReleaseMode;
        GameInfo game = CurrentGame;
        await Task.Run(() => SetTargetedGamePath(game, SelectedGame.PathToGame), cancellationToken).ContinueWithHandleError(ex => LauncherNotifier.Error(ex.Message));
    }

    private static void SetTargetedGamePath(GameInfo game, string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        PirateDetection.TriggerOnDirectory(path);

        if (!FileSystem.Instance.IsWritable(path))
        {
            // Targeted game directory needs to be writable (Nitrox patches files into it)
            if (!FileSystem.Instance.SetFullAccessToCurrentUser(path))
            {
                LauncherNotifier.Error(
                    RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                        ? "Restart Nitrox Launcher as admin to allow Nitrox to change permissions as needed. This is only needed once."
                        : $"Unable to set permissions on the directories at '{path}'. Please grant read and write permissions so Nitrox can work properly."
                );

                return;
            }
        }

        // Save game path as preferred for future sessions.
        NitroxUser.SetPreferredGamePath(game, path);
        NitroxUser.SetGamePathAndPlatform(game, path, null);
    }

    [RelayCommand]
    private async Task SetGamePath()
    {
        string selectedDirectory = await storageService.OpenFolderPickerAsync($"Select {CurrentGame.FullName} installation directory", SelectedGame.PathToGame);
        if (selectedDirectory == "")
        {
            return;
        }

        if (!GameInstallationHelper.HasGameExecutable(selectedDirectory, CurrentGame))
        {
            // Help users who picked the folder of the other game.
            if (GameInfo.FromGameDirectory(selectedDirectory) is { } otherGame && otherGame != CurrentGame)
            {
                LauncherNotifier.Error($"This is a {otherGame.FullName} directory. Select {otherGame.FullName} on the play screen to use it, or pick a {CurrentGame.FullName} directory");
            }
            else
            {
                LauncherNotifier.Error($"Invalid {CurrentGame.FullName} directory");
            }
            return;
        }

        if (!selectedDirectory.Equals(SelectedGame.PathToGame, StringComparison.OrdinalIgnoreCase))
        {
            GameInfo game = CurrentGame;
            await Task.Run(() => SetTargetedGamePath(game, selectedDirectory));
            SelectedGame = new() { PathToGame = NitroxUser.GamePath, Platform = NitroxUser.GamePlatform?.Platform ?? Platform.NONE };
            LauncherNotifier.Success("Applied changes");
        }
    }

    [RelayCommand]
    private void ResetArguments(IInputElement? focusTargetAfterReset = null)
    {
        isResettingArgs = true;
        LaunchArgs = DefaultLaunchArg;
        SetArguments();
        isResettingArgs = false;

        focusTargetAfterReset?.Focus();
    }

    [RelayCommand(CanExecute = nameof(CanSetArguments))]
    private void SetArguments()
    {
        keyValueStore.SetLaunchArguments(CurrentGame, LaunchArgs);
        SetArgumentsCommand.NotifyCanExecuteChanged();
    }

    private bool CanSetArguments()
    {
        ShowResetArgsBtn = LaunchArgs != DefaultLaunchArg;

        return LaunchArgs != keyValueStore.GetLaunchArguments(CurrentGame, DefaultLaunchArg) && !isResettingArgs;
    }

    [RelayCommand]
    private void DisplaySteamOverlayNotification()
    {
        if (AllowMultipleGameInstances && SelectedGame.Platform == Platform.STEAM)
        {
            LauncherNotifier.Warning("Note: Enabling this option will disable Steam's in-game overlay. Disable this option to use Steam's overlay");
        }
    }

    [RelayCommand]
    private void OpenFolder(string? dir = null)
    {
        try
        {
            if (!OpenPath(dir))
            {
                LauncherNotifier.Error("Can't open. Directory does not exist.");
            }
        }
        catch (Exception ex)
        {
            LauncherNotifier.Error($"Failed to open folder: {ex.Message}");
        }
    }

    partial void OnIsLightModeEnabledChanged(bool value)
    {
        keyValueStore.SetIsLightModeEnabled(value);
        Dispatcher.UIThread.Invoke(() => Application.Current!.RequestedThemeVariant = value ? ThemeVariant.Light : ThemeVariant.Dark);
    }

    partial void OnAllowMultipleGameInstancesChanged(bool value)
    {
        if (value)
        {
            UseBigPictureMode = false;
        }
        keyValueStore.SetIsMultipleGameInstancesAllowed(value);
    }

    partial void OnUseBigPictureModeChanged(bool value)
    {
        if (value)
        {
            AllowMultipleGameInstances = false;
        }
        keyValueStore.SetBigPictureMode(value);
    }

    partial void OnIsDiscordEnabledChanged(bool value)
    {
        keyValueStore.SetIsDiscordEnabled(value);
    }
}
