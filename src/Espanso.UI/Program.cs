using Espanso.UI.Core.Cli;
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
                RunApp();
                return ExitCodes.Success;

            case LaunchMode.Provider:
                StandardError.WriteLine($"espanso-ui: '{args[0]}' is not implemented yet");
                return ExitCodes.Failure;

            case LaunchMode.Invalid invalid:
                StandardError.WriteLine($"espanso-ui: {invalid.Error}");
                return ExitCodes.InvalidArguments;

            default:
                throw new InvalidOperationException("unhandled launch mode");
        }
    }

    private static void RunApp()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App();
        });
    }
}
