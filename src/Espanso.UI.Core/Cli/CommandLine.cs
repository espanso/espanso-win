namespace Espanso.UI.Core.Cli;

/// <summary>
/// Parses the arguments espanso core passes to the UI. They are the same ones as
/// <c>espanso modulo</c> takes; see <c>espanso/src/gui/modulo</c> in the espanso repo.
/// </summary>
public static class CommandLine
{
    /// <summary>Not from espanso: the UI starts itself with it.</summary>
    public const string CheckUpdates = "check-updates";

    public static LaunchMode Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return new LaunchMode.App();
        }

        if (args is [CheckUpdates])
        {
            return new LaunchMode.CheckUpdates();
        }

        ProviderKind? kind = args[0] switch
        {
            "search" => ProviderKind.Search,
            "form" => ProviderKind.Form,
            "textview" => ProviderKind.TextView,
            "troubleshoot" => ProviderKind.Troubleshoot,
            "welcome" => ProviderKind.Welcome,
            "wizard" => ProviderKind.Wizard,
            "tray" => ProviderKind.Tray,
            "suggest" => ProviderKind.Suggest,
            _ => null,
        };

        return kind is { } known
            ? ParseOptions(known, args)
            : new LaunchMode.Invalid($"unknown subcommand '{args[0]}'");
    }

    private static LaunchMode ParseOptions(ProviderKind kind, IReadOnlyList<string> args)
    {
        var request = new ProviderRequest(kind);

        for (var i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-j":
                    request = request with { IsJson = true };
                    break;

                // Option values are taken verbatim: "-" is stdin, and a title may start with a dash.
                case "-i" when i + 1 < args.Count:
                    request = request with { Input = args[++i] };
                    break;

                case "--title" when kind == ProviderKind.TextView && i + 1 < args.Count:
                    request = request with { Title = args[++i] };
                    break;

                case "-i":
                case "--title" when kind == ProviderKind.TextView:
                    return new LaunchMode.Invalid($"missing value for '{args[i]}'");

                default:
                    return new LaunchMode.Invalid($"unexpected argument '{args[i]}' for '{args[0]}'");
            }
        }

        if (request.Input is null)
        {
            return new LaunchMode.Invalid($"'{args[0]}' requires '-i <file|->'");
        }

        if (kind == ProviderKind.TextView && request.Title is null)
        {
            return new LaunchMode.Invalid($"'{args[0]}' requires '--title <title>'");
        }

        if (kind is ProviderKind.Wizard or ProviderKind.Suggest && request.Input != ProviderRequest.Stdin)
        {
            return new LaunchMode.Invalid($"'{args[0]}' is a conversation, so it requires '-i -'");
        }

        return new LaunchMode.Provider(request);
    }
}
