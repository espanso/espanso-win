# espanso-win

The Windows UI for [espanso](https://github.com/espanso/espanso), built with WinUI 3 and .NET 10.

It is a single executable, `espanso-ui.exe`, with two modes:

- **App mode** (no arguments): opens the management window.
- **Provider mode** (`espanso-ui.exe <search|form|textview|troubleshoot|welcome|wizard|tray> ...`): a short-lived
  process that an espanso built without modulo starts to show a single window, following its
  [UI protocol](https://github.com/espanso/espanso/blob/dev/docs/src/ch04-05-ui-protocol.md).

## Screenshots

| Matches | Packages | Settings |
| --- | --- | --- |
| ![Management window with the match files, the matches, and the YAML of one](docs/images/matches.png) | ![Management window with the installed packages](docs/images/packages.png) | ![Management window with the settings of espanso](docs/images/settings.png) |

| First-run wizard | Wizard options |
| --- | --- |
| ![First page of the wizard](docs/images/wizard.png) | ![Wizard page to start espanso with Windows](docs/images/wizard-auto-start.png) |

| Search | Welcome | Text view |
| --- | --- | --- |
| ![Search window with the triggers, the matches and their files](docs/images/search.png) | ![Welcome window, with a box to try espanso](docs/images/welcome.png) | ![Text view with a log and two selected lines](docs/images/textview.png) |

| Tray flyout |
| --- |
| ![Flyout of the tray icon, with a switch to disable espanso and a list of actions](docs/images/tray.png) |

| Configuration problems | Configuration that can't be loaded |
| --- | --- |
| ![Troubleshoot window with an error and a warning in a file](docs/images/troubleshoot.png) | ![Troubleshoot window with a missing default.yml](docs/images/troubleshoot-fatal.png) |

## Development

You need Windows and the .NET 10 SDK, 10.0.403 or later (earlier ones bundle a runtime with a known vulnerability).

```powershell
dotnet build Espanso.UI.slnx                     # add -p:Platform=ARM64 to build for ARM64
dotnet test --project tests/Espanso.UI.Tests
dotnet run --project src/Espanso.UI
./scripts/smoke-test.ps1                         # checks the built executable (PowerShell 7)
```

### Running against a real espanso

espanso starts the UI only when it is built **without modulo**, and it looks for `espanso-ui.exe` in
its own folder. `scripts/build-espanso.ps1` builds it that way and copies it next to the UI. You also
need:

- the [Rust toolchain](https://rustup.rs) with the Visual Studio C++ build tools. For ARM64, also run
  `rustup target add aarch64-pc-windows-msvc`
- a checkout of [espanso](https://github.com/espanso/espanso) in `../espanso`, or anywhere else with
  `-EspansoPath`

```powershell
dotnet build Espanso.UI.slnx
./scripts/build-espanso.ps1                      # also takes -Configuration and -Platform
```

Use a separate configuration, so that you don't touch your personal one. These variables only affect
the current terminal, and espanso requires the folders to exist:

```powershell
$env:ESPANSO_CONFIG_DIR = "$PWD/.dev/config"
$env:ESPANSO_RUNTIME_DIR = "$PWD/.dev/runtime"
mkdir -Force .dev/config/config, .dev/config/match, .dev/runtime
if (-not (Test-Path .dev/config/config/default.yml)) { ni .dev/config/config/default.yml }
```

Then, in the same terminal, stop your personal espanso if it is running (otherwise both expand what
you type) and start this one:

```powershell
$espanso = (Get-ChildItem src/Espanso.UI/bin/x64/Debug -Recurse -Filter espanso.exe).FullName
Start-Process $espanso daemon -WindowStyle Hidden
& $espanso cmd search                            # opens the search window
& $espanso log | Out-Host                        # includes what the UI writes to stderr
& $espanso stop                                  # needed before building again
```

`& $espanso launcher` starts it like the first time, with the wizard. Its choices are real: they change
what starts with Windows and the `PATH`, also with a separate configuration. The wizard needs an espanso
with [espanso#2923](https://github.com/espanso/espanso/pull/2923).

`scripts/e2e-test.ps1` checks search and forms with that espanso, up to the text that it inserts. It
uses its own configuration, and you don't need to stop your personal espanso. It takes the focus and
sends keys, so don't use the computer while it runs:

```powershell
./scripts/e2e-test.ps1                           # -Repeat 20 helps to find focus problems
```

### Tray flyout

The tray icon belongs to espanso, which starts `espanso-ui.exe tray` each time the user clicks it. So there is
only one icon, and the UI doesn't run in the background. If the flyout fails, espanso shows its native menu
instead. It needs an espanso with [espanso#2928](https://github.com/espanso/espanso/issues/2928).

### Management window

It uses the `espanso.exe` or `espansod.exe` in its own folder, or else the one in the `PATH`, and the same
configuration variables as above. The matches are read-only: to change one, it opens the file. Packages
are installed and uninstalled by espanso.

The settings are saved in `config/default.yml`. Only the value that changes is written, so the comments
and the format stay. If the rest of the file would change, nothing is saved, and the window says so.

`espanso match list --json` says which matches espanso uses, but not their files, so the window also
reads the YAML files and joins both. The package list and the status don't come from espanso's commands,
because those write to its log each time.

### Updates

Once a day, when the user opens the management window or the flyout, the UI looks for a newer release in this
repository. `espanso-ui.exe check-updates` does it for the flyout, without a window. The user decides when to
install it, and can turn off the checks in the settings.

Only a copy that was installed can update itself, and only with a signed installer: it checks the SHA-256 that
GitHub has, and that the signature is from the publisher of espanso. For the rest, like the releases that aren't
signed, whose files end in `-unsigned.exe`, it opens the page of the release.

The state is in `espanso-ui-updates.json`, in the runtime folder of espanso.

### Startup time

espanso starts one process per window, so the time it takes to open matters. NativeAOT halves it, and
needs the Visual Studio C++ build tools, with `vswhere.exe` in the `PATH`:

```powershell
dotnet publish src/Espanso.UI -c Release -p:PublishAot=true -o artifacts/aot
```

This removes `espanso-ui.exe` from the regular Release output: build again to get it back.

### Installer

It installs the UI and an espanso without modulo in the folder of the official installer, which it
uninstalls first. The configuration is never changed. You need [Inno Setup](https://jrsoftware.org/isinfo.php)
(`winget install JRSoftware.InnoSetup`), and everything that is needed to build espanso and for NativeAOT:

```powershell
./scripts/build-installer.ps1                    # leaves it in artifacts/installer
```

The espanso that it includes is pinned in `Directory.Build.props`, and `../espanso` has to be in that commit.
In the installation it is `espansod.exe`, and `espanso` is a `.cmd` file, like in the official one: a terminal
doesn't wait for the output of `espanso.exe`.

On the first start, the wizard of espanso asks whether to start it with Windows. If an espanso that was
replaced already did, the installer keeps it.

`scripts/installer-test.ps1` installs, updates and uninstalls it for real. It refuses to run where espanso is
already used, so it's meant for CI.

To release, push a tag with the version of `Espanso.UI.csproj`, like `v0.1.0`. This creates a draft with the
installers. They are signed only if the repository has the secret `SIGNPATH_API_TOKEN` and the variables
`SIGNPATH_ORGANIZATION_ID` and `SIGNPATH_PROJECT_SLUG`. The SignPath project needs the policy `release-signing`
and two artifact configurations: `app`, for the two executables, and `installer`.
### Projects

| Project | Contents |
| --- | --- |
| `src/Espanso.UI` | The WinUI 3 app |
| `src/Espanso.UI.Core` | Everything that doesn't depend on WinUI: arguments, protocol, view models, and the backend that reads the files of espanso and runs its commands |
| `tests/Espanso.UI.Tests` | Unit tests for `Espanso.UI.Core` |

Use only `ThemeResource` brushes in XAML, never hardcoded colors, so that Light, Dark and High
Contrast all work.
