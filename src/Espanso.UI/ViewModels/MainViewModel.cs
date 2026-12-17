using CommunityToolkit.Mvvm.ComponentModel;

namespace Espanso.UI.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    public partial string Title { get; set; } = "espanso";
}
