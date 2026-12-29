namespace Espanso.UI.Core.Cli;

/// <summary>What the process was asked to do, decided only by its arguments.</summary>
public abstract record LaunchMode
{
    /// <summary>No arguments: open the management window.</summary>
    public sealed record App : LaunchMode;

    /// <summary>Started by espanso core in place of modulo, to show a single window.</summary>
    public sealed record Provider(ProviderRequest Request) : LaunchMode;

    /// <summary>Started by the flyout of the tray, to check for updates without a window.</summary>
    public sealed record CheckUpdates : LaunchMode;

    /// <summary>The arguments could not be understood.</summary>
    public sealed record Invalid(string Error) : LaunchMode;
}

public enum ProviderKind
{
    Search,
    Form,
    TextView,
    Troubleshoot,
    Welcome,
    Wizard,
    Tray,
    Suggest,
}

public sealed record ProviderRequest(ProviderKind Kind)
{
    /// <summary>Value of <see cref="Input"/> that means "read from stdin".</summary>
    public const string Stdin = "-";

    /// <summary>A file path, <see cref="Stdin"/>, or null if no input was given.</summary>
    public string? Input { get; init; }

    /// <summary>Whether the input is JSON (<c>-j</c>).</summary>
    public bool IsJson { get; init; }

    /// <summary>Window title. Only used by <see cref="ProviderKind.TextView"/>.</summary>
    public string? Title { get; init; }
}
