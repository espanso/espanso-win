using CommunityToolkit.Mvvm.ComponentModel;
using Espanso.UI.Core.Providers;

namespace Espanso.UI.Core.Wizard;

/// <summary>The pages that espanso can ask for on Windows.</summary>
public enum WizardPage
{
    Welcome,
    AutoStart,
    AddToPath,
}

public sealed partial class WizardViewModel : ObservableObject
{
    private readonly List<WizardPage> _pages;
    private readonly Func<WizardAction, Task<WizardReply>> _run;
    private int _index;

    /// <param name="request">The request of espanso.</param>
    /// <param name="run">Asks espanso to do an action, and returns its reply.</param>
    public WizardViewModel(WizardRequest request, Func<WizardAction, Task<WizardReply>> run)
    {
        _run = run;
        _pages = [.. request.Pages.Select(ParsePage).OfType<WizardPage>()];
        if (_pages.Count == 0)
        {
            // espanso starts anyway when the wizard fails.
            throw new ProviderException($"no known pages in '{string.Join(", ", request.Pages)}'");
        }

        Version = request.Version.Length > 0 ? $"(version {request.Version})" : "";
    }

    /// <summary>Raised when the window has to close, after setting <see cref="IsCompleted"/>.</summary>
    public event EventHandler? CloseRequested;

    public string Version { get; }

    /// <summary>False if the user closed the window before the end. Then, espanso doesn't start.</summary>
    public bool IsCompleted { get; private set; }

    public WizardPage Page => _pages[_index];

    public bool IsWelcome => Page == WizardPage.Welcome;

    public bool IsAutoStart => Page == WizardPage.AutoStart;

    public bool IsAddToPath => Page == WizardPage.AddToPath;

    /// <summary>The choice in the auto start page.</summary>
    [ObservableProperty]
    public partial bool AutoStart { get; set; } = true;

    /// <summary>The choice in the PATH page.</summary>
    [ObservableProperty]
    public partial bool AddToPath { get; set; } = true;

    /// <summary>Whether espanso is doing an action.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    /// <summary>Why the action of this page failed, or an empty string.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError), nameof(ContinueText))]
    public partial string Error { get; private set; } = "";

    public bool HasError => Error.Length > 0;

    public string ContinueText =>
        HasError ? "Try again"
        : _index == _pages.Count - 1 ? "Finish"
        : IsWelcome ? "Get started"
        : "Continue";

    /// <summary>Does the action of the page, and goes to the next one if it works.</summary>
    public async Task ContinueAsync()
    {
        if (IsBusy || IsCompleted)
        {
            return;
        }

        WizardAction? action = Page switch
        {
            WizardPage.AutoStart => WizardAction.SetAutoStart(AutoStart),
            WizardPage.AddToPath when AddToPath => WizardAction.AddToPath,
            _ => null,
        };

        if (action is not null)
        {
            Error = "";
            IsBusy = true;
            var reply = await _run(action);
            IsBusy = false;

            if (!reply.Ok)
            {
                Error = string.IsNullOrWhiteSpace(reply.Error) ? "Unknown error" : reply.Error;
                return;
            }
        }

        GoToNextPage();
    }

    /// <summary>Goes to the next page although the action failed.</summary>
    public void Skip()
    {
        if (!IsBusy && HasError)
        {
            GoToNextPage();
        }
    }

    // With another choice, it isn't trying the same again.
    partial void OnAutoStartChanged(bool value) => Error = "";

    partial void OnAddToPathChanged(bool value) => Error = "";

    private void GoToNextPage()
    {
        Error = "";
        if (_index == _pages.Count - 1)
        {
            IsCompleted = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        _index++;
        OnPropertyChanged(nameof(Page));
        OnPropertyChanged(nameof(IsWelcome));
        OnPropertyChanged(nameof(IsAutoStart));
        OnPropertyChanged(nameof(IsAddToPath));
        OnPropertyChanged(nameof(ContinueText));
    }

    private static WizardPage? ParsePage(string page) => page switch
    {
        "welcome" => WizardPage.Welcome,
        "auto_start" => WizardPage.AutoStart,
        "add_to_path" => WizardPage.AddToPath,
        _ => null, // The other pages are for macOS and Linux.
    };
}
