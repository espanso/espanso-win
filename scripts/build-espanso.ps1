<#
.SYNOPSIS
Builds espanso without modulo and copies espanso.exe next to espanso-ui.exe,
which is where espanso looks for the UI. Build the UI first.

.PARAMETER EspansoPath
Checkout of https://github.com/espanso/espanso. Defaults to ../espanso.

.PARAMETER Configuration
Configuration of the UI build to copy espanso.exe into. espanso itself is always
built in release mode.

.PARAMETER Platform
x64 or ARM64. Defaults to the architecture of this machine.

.PARAMETER Destination
File to copy espanso.exe to, instead of next to the UI. The UI doesn't have to be built.
#>
param(
    [string]$EspansoPath = (Join-Path $PSScriptRoot '../../espanso'),
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64' ? 'ARM64' : 'x64'),
    [string]$Destination
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path (Join-Path $EspansoPath 'Cargo.toml'))) {
    throw "no espanso checkout at '$EspansoPath': clone https://github.com/espanso/espanso there, or pass -EspansoPath"
}
$EspansoPath = (Resolve-Path $EspansoPath).Path

if (-not $Destination) {
    $project = Join-Path $PSScriptRoot '../src/Espanso.UI/Espanso.UI.csproj'
    $uiDir = dotnet msbuild $project -getProperty:TargetDir "-p:Configuration=$Configuration" "-p:Platform=$Platform"
    if ($LASTEXITCODE -ne 0) { throw "could not get the UI output folder: $uiDir" }
    if (-not (Test-Path (Join-Path $uiDir 'espanso-ui.exe'))) {
        throw "the UI is not built: run 'dotnet build Espanso.UI.slnx -c $Configuration -p:Platform=$Platform' first"
    }

    # Windows locks running executables. Find out now instead of after a long build.
    $Destination = Join-Path $uiDir 'espanso.exe'
    if (Get-Process espanso -ErrorAction Ignore | Where-Object Path -eq $Destination) {
        throw "espanso is running from '$Destination': stop it first"
    }
}

$target = $Platform -eq 'ARM64' ? 'aarch64-pc-windows-msvc' : 'x86_64-pc-windows-msvc'
# A separate target folder, so that builds with and without modulo don't invalidate each other.
$targetDir = Join-Path $EspansoPath 'target/no-modulo'

# Run from the checkout, so that its toolchain and cargo config apply.
Push-Location $EspansoPath
try {
    cargo build -p espanso --release --no-default-features --features native-tls --target $target --target-dir $targetDir
    if ($LASTEXITCODE -ne 0) { throw "cargo build failed with exit code $LASTEXITCODE" }
}
finally {
    Pop-Location
}

Copy-Item (Join-Path $targetDir "$target/release/espanso.exe") $Destination
"Copied espanso.exe to $Destination"
