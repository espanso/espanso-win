# espanso-win

The Windows UI for [espanso](https://github.com/espanso/espanso), built with WinUI 3 and .NET 10.

It is a single executable, `espanso-ui.exe`, with two modes:

- **App mode** (no arguments): opens the management window.
- **Provider mode** (`espanso-ui.exe <search|form|textview|troubleshoot|welcome> ...`): a short-lived
  process that an espanso built without modulo starts to show a single window. Not implemented yet.

## Development

You need Windows and the .NET 10 SDK.

```powershell
dotnet build Espanso.UI.slnx                     # add -p:Platform=ARM64 to build for ARM64
dotnet test --project tests/Espanso.UI.Tests
dotnet run --project src/Espanso.UI
./scripts/smoke-test.ps1                         # checks the built executable (PowerShell 7)
```

| Project | Contents |
| --- | --- |
| `src/Espanso.UI` | The WinUI 3 app |
| `src/Espanso.UI.Core` | Argument parsing, and the backend interfaces with their mocks. No WinUI dependency |
| `tests/Espanso.UI.Tests` | Unit tests for `Espanso.UI.Core` |

Use only `ThemeResource` brushes in XAML, never hardcoded colors, so that Light, Dark and High
Contrast all work.
