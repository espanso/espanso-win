<#
.SYNOPSIS
Checks the built espanso-ui.exe from the outside: bad arguments fail with an
error on stderr, and no arguments opens the main window.
#>
param(
    [string]$Configuration = 'Debug',
    [string]$Platform = 'x64'
)

$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot "../src/Espanso.UI/bin/$Platform/$Configuration"
$exe = @(Get-ChildItem $bin -Recurse -Filter espanso-ui.exe)
if ($exe.Count -ne 1) { throw "expected one espanso-ui.exe under $bin, found $($exe.Count)" }

function Start-Ui([string[]]$Arguments) {
    $info = [System.Diagnostics.ProcessStartInfo]::new($exe[0].FullName)
    $info.RedirectStandardError = $true
    $info.UseShellExecute = $false
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    [System.Diagnostics.Process]::Start($info)
}

$process = Start-Ui @('nope')
if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'unknown subcommand: did not exit' }
$stderr = $process.StandardError.ReadToEnd()
if ($process.ExitCode -eq 0) { throw 'unknown subcommand: expected a non-zero exit code' }
if ($stderr -notmatch "unknown subcommand 'nope'") { throw "unknown subcommand: unexpected stderr '$stderr'" }
"ok: unknown subcommand exits with $($process.ExitCode) and: $($stderr.Trim())"

$process = Start-Ui @()
try {
    $deadline = (Get-Date).AddSeconds(60)
    do {
        Start-Sleep -Milliseconds 250
        $process.Refresh()
        if ($process.HasExited) {
            throw "app mode: exited with $($process.ExitCode): $($process.StandardError.ReadToEnd())"
        }
        if ((Get-Date) -gt $deadline) { throw 'app mode: no window appeared' }
    } until ($process.MainWindowHandle -ne 0 -and $process.MainWindowTitle -eq 'espanso')
    "ok: app mode opened the window '$($process.MainWindowTitle)'"

    $null = $process.CloseMainWindow()
    if (-not $process.WaitForExit(30000)) { throw 'app mode: did not exit after closing the window' }
    if ($process.ExitCode -ne 0) { throw "app mode: exited with $($process.ExitCode) after closing the window" }
    'ok: closing the window exits with 0'
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
