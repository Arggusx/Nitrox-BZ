using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nitrox.Launcher.Models.Design;
using Nitrox.Launcher.Models.Validators;
using Nitrox.Launcher.ViewModels.Abstract;
using Nitrox.Model.DataStructures.GameLogic;
using Nitrox.Model.Helper;

namespace Nitrox.Launcher.ViewModels;

public partial class CreateServerViewModel : ModalViewModelBase
{
    private readonly IKeyValueStore? keyValueStore;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateCommand))]
    [NotifyDataErrorInfo]
    [Required]
    [FileName]
    [NotEndsWith(".")]
    [NitroxUniqueSaveName(nameof(SavesFolderDir))]
    public partial string Name { get; set; } = "";

    [ObservableProperty]
    public partial SubnauticaGameMode SelectedGameMode { get; set; } = SubnauticaGameMode.SURVIVAL;

    /// <summary>
    ///     Game the new world is for. Defaults to the game selected on the play screen.
    /// </summary>
    [ObservableProperty]
    public partial GameInfo SelectedGame { get; set; } = NitroxUser.CurrentGame;

    public IReadOnlyList<GameInfo> Games => GameInfo.All;

    private string SavesFolderDir => keyValueStore.GetSavesPath();

    public CreateServerViewModel()
    {

    }

    public CreateServerViewModel(IKeyValueStore keyValueStore)
    {
        this.keyValueStore = keyValueStore;
    }

    public async Task CreateEmptySave(string saveName, SubnauticaGameMode saveGameMode, GameInfo game)
    {
        string saveDir = Path.Combine(SavesFolderDir, saveName);
        await ServerEntry.CreateNew(saveDir, saveGameMode, game);
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateAsync()
    {
        GameInfo game = SelectedGame ?? GameInfo.Subnautica;
        await Task.Run(async () => await CreateEmptySave(Name, SelectedGameMode, game));
        Close(ButtonOptions.Ok);
    }

    private bool CanCreate() => !HasErrors;
}
