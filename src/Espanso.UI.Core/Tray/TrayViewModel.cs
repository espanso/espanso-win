using CommunityToolkit.Mvvm.ComponentModel;

namespace Espanso.UI.Core.Tray;

/// <param name="request">The state of espanso.</param>
/// <param name="send">Sends an action while the flyout is open.</param>
public sealed partial class TrayViewModel(TrayRequest request, Action<TrayAction> send) : ObservableObject
{
    private bool _isEnabled = request.Enabled;

    /// <summary>Raised when the window has to close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// What to send when the window is closed, or null. Not before, because the search has to open
    /// over the app that the user was working in.
    /// </summary>
    public TrayAction? FinalAction { get; private set; }

    public string Version { get; } = request.Version.Length > 0 ? $"Version {request.Version}" : "";

    public bool HasVersion => Version.Length > 0;

    /// <summary>Changing it doesn't close the flyout.</summary>
    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                OnPropertyChanged(nameof(Status));
                send(value ? TrayAction.Enable : TrayAction.Disable);
            }
        }
    }

    public string Status => IsEnabled ? "Espanso is enabled" : "Espanso is disabled";

    public void OpenSearch() => CloseWith(TrayAction.OpenSearch);

    public void OpenConfigFolder() => CloseWith(TrayAction.OpenConfigFolder);

    public void ShowLogs() => CloseWith(TrayAction.ShowLogs);

    public void Restart() => CloseWith(TrayAction.Restart);

    public void Exit() => CloseWith(TrayAction.Exit);

    private void CloseWith(TrayAction action)
    {
        FinalAction ??= action;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }
}
