using Espanso.UI.Core.Search;
using WinRT;

// NativeAOT needs to know which collections from other assemblies are bound to XAML controls.
// Without this, setting ItemsSource fails at run time, and only in NativeAOT builds.
[assembly: GeneratedWinRTExposedExternalType(typeof(List<SearchItem>))]
