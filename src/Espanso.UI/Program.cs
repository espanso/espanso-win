using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Espanso.UI.Core.Cli;
using Espanso.UI.Core.Form;
using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Search;
using Espanso.UI.Form;
using Espanso.UI.Search;
using Espanso.UI.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Espanso.UI;

public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        switch (CommandLine.Parse(args))
        {
            case LaunchMode.App:
                RunApp(() => new MainWindow(new MainViewModel()));
                return ExitCodes.Success;

            case LaunchMode.Provider provider:
                try
                {
                    return RunProvider(provider.Request, args[0]);
                }
                catch (ProviderException e)
                {
                    StandardError.WriteLine($"espanso-ui: {args[0]}: {e.Message}");
                    return ExitCodes.Failure;
                }

            case LaunchMode.Invalid invalid:
                StandardError.WriteLine($"espanso-ui: {invalid.Error}");
                return ExitCodes.InvalidArguments;

            default:
                throw new InvalidOperationException("unhandled launch mode");
        }
    }

    private static int RunProvider(ProviderRequest request, string subcommand)
    {
        switch (request.Kind)
        {
            case ProviderKind.Search:
                RunSearch(request);
                return ExitCodes.Success;

            case ProviderKind.Form:
                RunForm(request);
                return ExitCodes.Success;

            default:
                StandardError.WriteLine($"espanso-ui: '{subcommand}' is not implemented yet");
                return ExitCodes.Failure;
        }
    }

    private static void RunSearch(ProviderRequest request)
    {
        var search = ProviderInput.Parse(ProviderInput.Read(request), SearchJsonContext.Default.SearchRequest);
        var viewModel = new SearchViewModel(search);
        RunApp(() => new SearchWindow(viewModel));
        WriteAnswer(new SearchResponse(viewModel.SelectedId), SearchJsonContext.Default.SearchResponse);
    }

    private static void RunForm(ProviderRequest request)
    {
        var form = ProviderInput.Parse(ProviderInput.Read(request), FormJsonContext.Default.FormRequest);
        var viewModel = new FormViewModel(form);
        RunApp(() => new FormWindow(viewModel));
        WriteAnswer(viewModel.Answer, FormJsonContext.Default.DictionaryStringString);
    }

    private static void WriteAnswer<T>(T answer, JsonTypeInfo<T> type)
    {
        // Written as bytes, because Console.Out could use another encoding.
        using var stdout = Console.OpenStandardOutput();
        JsonSerializer.Serialize(stdout, answer, type);
    }

    /// <summary>Shows a window, and returns when it is closed.</summary>
    private static void RunApp(Func<Window> createWindow)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App(createWindow);
        });
    }
}
