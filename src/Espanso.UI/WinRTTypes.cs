using Espanso.UI.Core.Management;
using Espanso.UI.Core.Search;
using Espanso.UI.Core.TextView;
using Espanso.UI.Core.Troubleshoot;
using WinRT;

// NativeAOT needs to know which collections from other assemblies are bound to XAML controls.
// Without this, setting ItemsSource fails at run time, and only in NativeAOT builds.
[assembly: GeneratedWinRTExposedExternalType(typeof(List<SearchItem>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<TextLine>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<TroubleshootGroup>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<ConfigError>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<string>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<MatchFileItem>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<MatchItem>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<MatchDetail>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<PackageItem>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<SettingGroup>))]
[assembly: GeneratedWinRTExposedExternalType(typeof(List<SettingItem>))]
