namespace Espanso.UI.Core.Troubleshoot;

public sealed class TroubleshootViewModel(
    TroubleshootRequest request, string? configFolder, Action<TroubleshootAnswer> sendAnswer)
{
    private bool _dontShowAgain;

    public string Heading { get; } = request.IsFatalError
        ? "Espanso can't load its configuration"
        : "Some of your configuration has problems";

    // espanso closes the window when the configuration changes.
    public string Description { get; } = request.IsFatalError
        ? "It won't work until you fix this. This window closes when you save the changes."
        : "Espanso works, but it may ignore some of your matches or settings. This window closes when you save the changes.";

    /// <summary>A list, and not an interface, because NativeAOT has to know the type.</summary>
    public List<TroubleshootGroup> Groups { get; } = [.. request.ErrorSets.Select(set => new TroubleshootGroup(set))];

    public string? ConfigFolder { get; } = configFolder;

    public bool HasConfigFolder => ConfigFolder is not null;

    /// <summary>espanso always shows the problems that don't let it work.</summary>
    public bool CanHide { get; } = !request.IsFatalError;

    /// <summary>"Don't show again". espanso saves each change immediately.</summary>
    public bool DontShowAgain
    {
        get => _dontShowAgain;
        set
        {
            if (_dontShowAgain != value)
            {
                _dontShowAgain = value;
                sendAnswer(new TroubleshootAnswer(value));
            }
        }
    }
}

/// <summary>An <see cref="ErrorSet"/>, as the window shows it.</summary>
public sealed class TroubleshootGroup(ErrorSet set)
{
    public string File { get; } = set.File ?? "";

    public bool HasFile { get; } = set.HasFile;

    public bool CanOpen { get; } = set.CanOpen;

    public List<ConfigError> Errors { get; } = [.. set.Errors];
}
