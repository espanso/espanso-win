<#
.SYNOPSIS
Checks the built espanso-ui.exe from the outside: bad arguments fail with an
error on stderr, no arguments opens the main window, search and form answer on stdout,
and the other windows open and close without writing anything.
#>
param(
    [string]$Configuration = 'Debug',
    [string]$Platform = 'x64'
)

$ErrorActionPreference = 'Stop'

$bin = Join-Path $PSScriptRoot "../src/Espanso.UI/bin/$Platform/$Configuration"
$exe = @(Get-ChildItem $bin -Recurse -Filter espanso-ui.exe)
if ($exe.Count -ne 1) { throw "expected one espanso-ui.exe under $bin, found $($exe.Count)" }

function Start-Ui([string[]]$Arguments, [string]$Stdin = '', [switch]$KeepStdinOpen) {
    $info = [System.Diagnostics.ProcessStartInfo]::new($exe[0].FullName)
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.UseShellExecute = $false
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $process = [System.Diagnostics.Process]::Start($info)
    $process.StandardInput.Write($Stdin)
    if ($KeepStdinOpen) { $process.StandardInput.Flush() } else { $process.StandardInput.Close() }
    $process
}

# Waits for the window, closes it, and checks that the process ends well.
function Close-Ui([string]$Name, [System.Diagnostics.Process]$Process, [string]$Title = 'espanso') {
    try {
        $deadline = (Get-Date).AddSeconds(60)
        do {
            Start-Sleep -Milliseconds 250
            $Process.Refresh()
            if ($Process.HasExited) {
                throw "${Name}: exited with $($Process.ExitCode): $($Process.StandardError.ReadToEnd())"
            }
            if ((Get-Date) -gt $deadline) { throw "${Name}: no window appeared" }
        } until ($Process.MainWindowHandle -ne 0 -and $Process.MainWindowTitle -eq $Title)

        $null = $Process.CloseMainWindow()
        if (-not $Process.WaitForExit(30000)) { throw "${Name}: did not exit after closing the window" }
        if ($Process.ExitCode -ne 0) { throw "${Name}: exited with $($Process.ExitCode) after closing the window" }
    }
    finally {
        if (-not $Process.HasExited) { $Process.Kill() }
    }
}

$process = Start-Ui @('nope')
if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'unknown subcommand: did not exit' }
$stderr = $process.StandardError.ReadToEnd()
if ($process.ExitCode -eq 0) { throw 'unknown subcommand: expected a non-zero exit code' }
if ($stderr -notmatch "unknown subcommand 'nope'") { throw "unknown subcommand: unexpected stderr '$stderr'" }
"ok: unknown subcommand exits with $($process.ExitCode) and: $($stderr.Trim())"

$process = Start-Ui @()
Close-Ui 'app mode' $process
$output = $process.StandardOutput.ReadToEnd() + $process.StandardError.ReadToEnd()
if ($output) { throw "app mode: unexpected output '$output'" }
'ok: app mode opens a window and exits with 0 when it is closed'

$search = @('search', '-j', '-i', '-')
$process = Start-Ui $search '{"title": "espanso", "items": [{"id": "1", "label": "Test"}]}'
Close-Ui 'search' $process
$stdout = $process.StandardOutput.ReadToEnd()
if ($stdout -ne '{"selected":null}') { throw "search: unexpected answer '$stdout'" }
"ok: closing the search window answers $stdout"

$process = Start-Ui @('form', '-j', '-i', '-') '{"title": "espanso", "layout": "Hi [[name]], welcome"}'
Close-Ui 'form' $process
$stdout = $process.StandardOutput.ReadToEnd()
if ($stdout -ne '{}') { throw "form: unexpected answer '$stdout'" }
"ok: closing the form answers $stdout"

$json = @('-j', '-i', '-')
$windows = @(
    @{ Name = 'textview'; Arguments = 'textview', '--title', 'Some text', '-i', '-'; Stdin = "one`ntwo"; Title = 'Some text' }
    @{ Name = 'troubleshoot'; Arguments = @('troubleshoot') + $json; Title = 'espanso'
        Stdin = '{"is_fatal_error": false, "error_sets": [{"file": "base.yml", "errors": [{"level": "warning", "message": "odd"}]}]}' }
    @{ Name = 'welcome'; Arguments = @('welcome') + $json; Stdin = '{"is_already_running": true}'; Title = 'espanso' }
)
foreach ($window in $windows) {
    $process = Start-Ui $window.Arguments $window.Stdin
    Close-Ui $window.Name $process $window.Title
    $output = $process.StandardOutput.ReadToEnd() + $process.StandardError.ReadToEnd()
    if ($output) { throw "$($window.Name): unexpected output '$output'" }
    "ok: $($window.Name) opens, and exits with 0 when it is closed"
}

# The wizard must not wait for the end of stdin. Closing it isn't completing it.
$process = Start-Ui (@('wizard') + $json) "{`"version`": `"1.0`", `"pages`": [`"welcome`", `"auto_start`"]}`n" -KeepStdinOpen
Close-Ui 'wizard' $process
$output = $process.StandardOutput.ReadToEnd() + $process.StandardError.ReadToEnd()
if ($output) { throw "wizard: unexpected output '$output'" }
'ok: wizard opens with stdin open, and closing it exits with 0 and sends no actions'

$process = Start-Ui (@('tray') + $json) '{"protocol_version": 1, "version": "2.4.1", "enabled": true}'
Close-Ui 'tray' $process
$output = $process.StandardOutput.ReadToEnd() + $process.StandardError.ReadToEnd()
if ($output) { throw "tray: unexpected output '$output'" }
'ok: tray opens, and closing it exits with 0 and sends no actions'

$process = Start-Ui $search 'not json'
if (-not $process.WaitForExit(30000)) { $process.Kill(); throw 'invalid request: did not exit' }
$stdout = $process.StandardOutput.ReadToEnd()
if ($process.ExitCode -eq 0 -or $stdout) { throw "invalid request: exited with $($process.ExitCode) and answered '$stdout'" }
"ok: an invalid request exits with $($process.ExitCode) and no answer"
