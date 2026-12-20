<#
.SYNOPSIS
Checks the installer in a clean Windows: it replaces the official espanso, updates itself while espanso is
running, and is uninstalled, always keeping the configuration and the rest of the PATH.

It changes the espanso, the PATH and the startup folder of the current user, so it only runs if espanso was
never used in this computer, as in CI.
#>
param(
    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64' ? 'ARM64' : 'x64')
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$output = Join-Path $root 'artifacts/installer'
$installer = Join-Path $output "Espanso-Win-UI-Installer-$Platform.exe"
if (-not (Test-Path $installer)) { throw "no installer at '$installer': run build-installer.ps1 first" }

$uninstallKeys = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
$officialKey = "$uninstallKeys\{0E3D83CE-A644-4E0E-8487-657C7ECF6BF9}_is1"
$key = "$uninstallKeys\{8C0F5B6E-3D52-4B0B-9A57-6E1D0C7B42F9}_is1"
$app = Join-Path $env:LOCALAPPDATA 'Programs\espanso'
$config = Join-Path $env:APPDATA 'espanso'
$runtime = Join-Path $env:LOCALAPPDATA 'espanso'
$autoStart = Join-Path ([Environment]::GetFolderPath('Startup')) 'espanso.lnk'

foreach ($path in $officialKey, $key, $app, $config, $runtime, $autoStart) {
    if (Test-Path $path) { throw "espanso is used in this computer ('$path' exists), and this test would change it" }
}
if (Get-Process espanso, espansod -ErrorAction Ignore) { throw 'espanso is running, and this test would stop it' }

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "failed: $Message" }
    "ok: $Message"
}

function Invoke-Setup([string]$Path, [string]$Name, [string[]]$Arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')) {
    $log = Join-Path $output "$Name.log"
    $process = Start-Process $Path ($Arguments + "/LOG=`"$log`"") -PassThru
    if (-not $process.WaitForExit(300000)) { $process.Kill(); throw "${Name}: did not end. See $log" }
    if ($process.ExitCode -ne 0) { throw "${Name}: exited with $($process.ExitCode). $(Get-Content $log -Raw)" }
}

function Wait-Until([scriptblock]$Condition, [string]$Message) {
    $deadline = (Get-Date).AddSeconds(60)
    while (-not (& $Condition)) {
        if ((Get-Date) -gt $deadline) { throw "timed out: $Message" }
        Start-Sleep -Milliseconds 250
    }
    "ok: $Message"
}

function Get-Espanso { Get-Process espansod -ErrorAction Ignore | Where-Object Path -eq (Join-Path $app 'espansod.exe') }

# espanso is ready when its daemon and its worker are running.
function Test-IsRunning { @(Get-Espanso).Count -ge 2 }

function Get-ConfigHash {
    (Get-ChildItem $config -Recurse -File | Sort-Object FullName | Get-FileHash | ForEach-Object { "$($_.Path) $($_.Hash)" }) -join "`n"
}

function Get-UserPath {
    $environment = Get-Item HKCU:\Environment
    [pscustomobject]@{
        Kind = $environment.GetValueNames() -contains 'Path' ? $environment.GetValueKind('Path') : $null
        Entries = @("$($environment.GetValue('Path', '', 'DoNotExpandEnvironmentNames'))" -split ';')
    }
}

function Set-Autostart([string]$Executable) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($autoStart)
    $shortcut.TargetPath = $Executable
    $shortcut.Arguments = 'launcher'
    $shortcut.Save()
}

# A folder with a variable, that has to be kept like this.
$other = '%USERPROFILE%\installer-test'
$oldPath = Get-UserPath
Set-ItemProperty HKCU:\Environment Path ((@($oldPath.Entries | Where-Object { $_ }) + $other) -join ';') -Type ExpandString

# The official espanso, in use.
$official = Join-Path $output 'official.exe'
Invoke-WebRequest 'https://github.com/espanso/espanso/releases/download/v2.4.1/Espanso-Win-Installer-x86_64.exe' -OutFile $official
if ((Get-FileHash $official).Hash -ne '995C9C8AE9DF4B1C464CAA2595E478ED35521E1433F95D0945EED8ECBFC7A1F2') { throw 'the official installer has another hash' }
Invoke-Setup $official 'official'
$null = New-Item "$config\config", "$config\match", "$runtime\kvs" -ItemType Directory
Set-Content "$config\config\default.yml" "# My settings`ntoggle_key: OFF"
Set-Content "$config\match\base.yml" "# My matches`nmatches:`n  - trigger: ':installer-test'`n    replace: 'ok'"
# The wizard was completed, so it isn't shown again.
'has_completed_wizard', 'has_displayed_welcome', 'has_selected_auto_start_option' |
    ForEach-Object { Set-Content "$runtime\kvs\$_" 'true' -NoNewline }
Set-Autostart (Join-Path $app 'espansod.exe')
Start-Process (Join-Path $app 'espansod.exe') 'launcher'
Wait-Until { Test-IsRunning } 'the official espanso is running'
$configHash = Get-ConfigHash

Invoke-Setup $installer 'replace'
Assert (-not (Test-Path $officialKey)) 'the official espanso is uninstalled'
Assert (Test-Path $key) 'the new one is registered'
Assert ((Get-ConfigHash) -eq $configHash) 'the configuration is the same'
Assert (Test-Path $autoStart) 'it still starts with Windows'
Wait-Until { Test-IsRunning } 'espanso is running again'
foreach ($name in 'espansod.exe', 'espanso.cmd', 'espanso-ui.exe') { Assert (Test-Path (Join-Path $app $name)) "$name is installed" }
# Not with espanso.cmd: like in the official one, its output goes to the console and can't be captured.
$version = & (Join-Path $app 'espansod.exe') --version | Out-String
Assert ($version -match '\d+\.\d+\.\d+') "espanso answers: $($version.Trim())"
$process = Start-Process (Join-Path $app 'espanso-ui.exe') 'nope' -PassThru -Wait
Assert ($process.ExitCode -eq 2) 'the UI starts'
$path = Get-UserPath
Assert ($path.Kind -eq 'ExpandString' -and $path.Entries -contains $other) 'the rest of the PATH is the same'
Assert (@($path.Entries | Where-Object { $_ -eq $app }).Count -eq 1) 'espanso is in the PATH'

$ids = (Get-Espanso).Id
# Like the updater of the UI does.
Invoke-Setup $installer 'update' '/SILENT', '/NORESTART', '/OPENUI=1'
Wait-Until { Get-Process espanso-ui -ErrorAction Ignore | Where-Object MainWindowHandle -ne 0 } 'the UI is open after an update'
Wait-Until { Test-IsRunning } 'espanso is running after an update'
Assert (-not (Get-Espanso | Where-Object Id -in $ids)) 'the old processes ended'
Assert (@((Get-UserPath).Entries | Where-Object { $_ -eq $app }).Count -eq 1) 'espanso is only once in the PATH'
Assert ((Get-ConfigHash) -eq $configHash) 'the configuration is the same after an update'

# The configuration of the portable mode is in the folder of the program.
$null = New-Item "$app\.espanso" -ItemType Directory
Set-Content "$app\.espanso\keep.txt" 'mine'
Invoke-Setup (Join-Path $app 'unins000.exe') 'uninstall'
Wait-Until { -not (Test-Path (Join-Path $app 'unins000.exe')) } 'the uninstaller ended'
Assert (-not (Get-Espanso) -and -not (Test-Path (Join-Path $app 'espansod.exe'))) 'espanso is uninstalled'
Assert (-not (Test-Path $key)) 'it is not registered anymore'
Assert (-not (Test-Path $autoStart)) 'it does not start with Windows anymore'
Assert (Test-Path "$app\.espanso\keep.txt") 'the configuration of the portable mode is kept'
Assert ((Get-ConfigHash) -eq $configHash) 'the configuration is kept'
$path = Get-UserPath
Assert ($path.Kind -eq 'ExpandString' -and $path.Entries -contains $other -and $path.Entries -notcontains $app) 'only espanso is removed from the PATH'
Remove-Item "$app\.espanso" -Recurse

# Another copy of espanso that starts with Windows isn't changed. This one only has to exist.
$portable = Join-Path $output 'portable.exe'
Set-Content $portable ''
Set-Autostart $portable
Invoke-Setup $installer 'clean'
Assert (-not (Get-Espanso)) 'a silent installation does not start espanso if it was not running'
Assert ((New-Object -ComObject WScript.Shell).CreateShortcut($autoStart).TargetPath -eq $portable) 'another espanso still starts with Windows'
Remove-Item $portable

# An espanso that isn't there anymore is replaced.
Invoke-Setup $installer 'autostart'
Assert ((New-Object -ComObject WScript.Shell).CreateShortcut($autoStart).TargetPath -eq (Join-Path $app 'espansod.exe')) 'the new espanso starts with Windows instead of one that was deleted'
Invoke-Setup (Join-Path $app 'unins000.exe') 'clean-uninstall'
