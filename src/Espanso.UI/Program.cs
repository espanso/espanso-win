using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Espanso.UI.Core.Backend;
using Espanso.UI.Core.Cli;
using Espanso.UI.Core.Form;
using Espanso.UI.Core.Management;
using Espanso.UI.Core.Providers;
using Espanso.UI.Core.Search;
using Espanso.UI.Core.Suggest;
using Espanso.UI.Core.Tray;
using Espanso.UI.Core.Troubleshoot;
using Espanso.UI.Core.Updates;
using Espanso.UI.Core.Welcome;
using Espanso.UI.Core.Wizard;
using Espanso.UI.Form;
using Espanso.UI.Search;
using Espanso.UI.Suggest;
using Espanso.UI.TextView;
using Espanso.UI.Tray;
using Espanso.UI.Troubleshoot;
using Espanso.UI.Welcome;
using Espanso.UI.Wizard;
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
                RunManagement();
                return ExitCodes.Success;

            case LaunchMode.Provider provider:
                try
                {
                    return RunProvider(provider.Request);
                }
                catch (ProviderException e)
                {
                    StandardError.WriteLine($"espanso-ui: {args[0]}: {e.Message}");
                    return ExitCodes.Failure;
                }

            case LaunchMode.CheckUpdates:
                try
                {
                    AppUpdates.CreateUpdater(EspansoPaths.Find(AppContext.BaseDirectory)).CheckAsync().GetAwaiter().GetResult();
                    return ExitCodes.Success;
                }
                catch (BackendException e)
                {
                    StandardError.WriteLine($"espanso-ui: {e.Message}");
                    return ExitCodes.Failure;
                }

            case LaunchMode.Invalid invalid:
                StandardError.WriteLine($"espanso-ui: {invalid.Error}");
                return ExitCodes.InvalidArguments;

            default:
                throw new InvalidOperationException("unhandled launch mode");
        }
    }

    private static void RunManagement()
    {
        var version = AppUpdates.InformationalVersion;
        if (version.Split('+') is [var number, { Length: > 8 } commit])
        {
            version = $"{number}+{commit[..8]}"; // It has 64 characters.
        }

        var bundledEspanso = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .First(metadata => metadata.Key == "BundledEspanso").Value!;
        var viewModel = MainViewModel.Create(AppContext.BaseDirectory, version, bundledEspanso, AppUpdates.CreateUpdater, out var paths);
        RunApp(() => new MainWindow(viewModel, paths.Config));
    }

    private static int RunProvider(ProviderRequest request)
    {
        switch (request.Kind)
        {
            case ProviderKind.Search:
                RunSearch(request);
                return ExitCodes.Success;

            case ProviderKind.Form:
                RunForm(request);
                return ExitCodes.Success;

            case ProviderKind.TextView:
                var text = ProviderInput.Read(request);
                RunApp(() => new TextViewWindow(request.Title!, text));
                return ExitCodes.Success;

            case ProviderKind.Troubleshoot:
                RunTroubleshoot(request);
                return ExitCodes.Success;

            case ProviderKind.Welcome:
                var welcome = ProviderInput.Parse(ProviderInput.Read(request), WelcomeJsonContext.Default.WelcomeRequest);
                RunApp(() => new WelcomeWindow(welcome));
                return ExitCodes.Success;

            case ProviderKind.Wizard:
                RunWizard();
                return ExitCodes.Success;

            case ProviderKind.Tray:
                RunTray(request);
                return ExitCodes.Success;

            case ProviderKind.Suggest:
                RunSuggest();
                return ExitCodes.Success;

            default:
                throw new InvalidOperationException("unhandled provider");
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

    private static void RunTroubleshoot(ProviderRequest request)
    {
        var troubleshoot = ProviderInput.Parse(
            ProviderInput.Read(request), TroubleshootJsonContext.Default.TroubleshootRequest);
        var viewModel = new TroubleshootViewModel(troubleshoot, ConfigFolder.Find(), answer =>
        {
            // espanso reads the answers line by line, while the window is open.
            WriteAnswer(answer, TroubleshootJsonContext.Default.TroubleshootAnswer);
            Console.Out.Write('\n');
            Console.Out.Flush();
        });
        RunApp(() => new TroubleshootWindow(viewModel));
    }

    private static void RunWizard()
    {
        // espanso keeps stdin open, and reads UTF-8 without a byte order mark.
        using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        using var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        var connection = new WizardConnection(input, output);
        var viewModel = new WizardViewModel(connection.ReadRequest(), connection.RunAsync);
        RunApp(() => new WizardWindow(viewModel));

        // Without this, espanso understands that the user closed the wizard, and doesn't start.
        if (viewModel.IsCompleted)
        {
            connection.Send(WizardAction.Complete);
        }
    }

    private static void RunTray(ProviderRequest request)
    {
        var cursor = PopupWindow.GetCursor(); // First, because the user can move the mouse after the click.
        var tray = ProviderInput.Parse(ProviderInput.Read(request), TrayJsonContext.Default.TrayRequest);
        // Not disposed: that would fail if espanso closed the connection.
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        var updater = AppUpdates.CreateUpdater(EspansoPaths.Find(AppContext.BaseDirectory));
        var update = updater.State.IsEnabled ? updater.Available : null;
        if (updater.IsCheckDue)
        {
            // In another process, because this one ends when the flyout is closed. The next flyout shows the result.
            _ = Task.Run(() => Shell.Open(Environment.ProcessPath!, CommandLine.CheckUpdates));
        }

        var viewModel = new TrayViewModel(tray, action => action.Write(output), update?.Version);
        RunApp(() => new TrayWindow(viewModel, cursor));
        viewModel.FinalAction?.Write(output);
    }

    private static void RunSuggest()
    {
        // espanso keeps stdin open, and sends one request per line until the worker stops.
        var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        // Not disposed: that would fail if espanso closed the connection.
        var output = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
        RunApp(
            () =>
            {
                var settings = SuggestSettingsStore.For(EspansoPaths.Find(AppContext.BaseDirectory));
                var window = new SuggestWindow(trigger => new SuggestAnswer(trigger).Write(output), settings.Load);
                var queue = window.DispatcherQueue;
                var ready = window.Ready;
                _ = Task.Run(async () =>
                {
                    await ready;
                    try
                    {
                        // Found once per list, here because UI Automation can be slow.
                        var anchor = default(Windows.Graphics.RectInt32);
                        var wasEmpty = true;
                        while (input.ReadLine() is { } line)
                        {
                            var request = ProviderInput.Parse(line, SuggestJsonContext.Default.SuggestRequest);
                            if (wasEmpty && request.Items.Count > 0)
                            {
                                anchor = CaretLocator.Find();
                            }

                            wasEmpty = request.Items.Count == 0;
                            var at = anchor;
                            queue.TryEnqueue(() => window.Update(request, at));
                        }
                    }
                    catch (ProviderException e)
                    {
                        StandardError.WriteLine($"espanso-ui: suggest: {e.Message}");
                        Environment.Exit(ExitCodes.Failure);
                    }

                    queue.TryEnqueue(Application.Current.Exit);
                });
                return window;
            });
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
