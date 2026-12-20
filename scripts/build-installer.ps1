<#
.SYNOPSIS
Builds the installer, with the UI and the espanso pinned in Directory.Build.props.

.PARAMETER Platform
x64 or ARM64. Defaults to the architecture of this machine.

.PARAMETER EspansoPath
Checkout of https://github.com/espanso/espanso, in the pinned commit. Defaults to ../espanso.

.PARAMETER EspansoExe
An espanso.exe built without modulo, to use it instead of building the checkout.

.PARAMETER Step
App leaves the files to install in artifacts/installer/<platform>, and Installer makes the installer with
them. They are separate to sign the executables in between.
#>
param(
    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64' ? 'ARM64' : 'x64'),
    [string]$EspansoPath = (Join-Path $PSScriptRoot '../../espanso'),
    [string]$EspansoExe,
    [ValidateSet('All', 'App', 'Installer')]
    [string]$Step = 'All'
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src/Espanso.UI/Espanso.UI.csproj'
$output = Join-Path $root 'artifacts/installer'
$app = Join-Path $output $Platform

$json = dotnet msbuild $project -getProperty:Version -getProperty:BundledEspansoVersion -getProperty:BundledEspansoCommit
if ($LASTEXITCODE -ne 0) { throw "could not read the versions: $json" }
$versions = ($json | ConvertFrom-Json).Properties

function Build-App {
    $vsInstaller = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer'
    $vs = & (Join-Path $vsInstaller 'vswhere.exe') -latest -products * -property installationPath
    if (-not $vs) { throw 'the Visual Studio C++ build tools are not installed' }

    # espanso needs them, and Windows doesn't include them.
    $crt = Get-ChildItem "$vs/VC/Redist/MSVC/*/$($Platform.ToLower())/Microsoft.VC*.CRT" -Directory |
        Sort-Object { [version]$_.Parent.Parent.Name } | Select-Object -Last 1
    if (-not $crt) { throw "no Visual C++ redistributable files for $Platform in '$vs'" }

    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    $null = New-Item $app -ItemType Directory

    if ($EspansoExe) {
        Copy-Item $EspansoExe (Join-Path $app 'espansod.exe')
    }
    else {
        $commit = git -C $EspansoPath rev-parse HEAD
        if ($LASTEXITCODE -ne 0) { throw "no espanso checkout at '$EspansoPath'" }
        # Compared by content, because a branch can have the same files in another commit.
        git -C $EspansoPath diff --quiet $versions.BundledEspansoCommit
        if ($LASTEXITCODE -ne 0) {
            throw "'$EspansoPath' is at $commit, or has changes. Check out $($versions.BundledEspansoCommit), which is the pinned commit, or change it in Directory.Build.props"
        }
        & (Join-Path $PSScriptRoot 'build-espanso.ps1') -EspansoPath $EspansoPath -Platform $Platform -Destination (Join-Path $app 'espansod.exe')
    }

    $oldPath = $env:PATH
    $env:PATH = "$vsInstaller;$env:PATH" # NativeAOT looks for vswhere.exe there.
    try {
        dotnet publish $project -c Release "-p:Platform=$Platform" -p:PublishAot=true -o $app | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
    }
    finally {
        $env:PATH = $oldPath
    }
    Remove-Item (Join-Path $app '*.pdb')

    Copy-Item (Join-Path $crt 'msvcp140.dll'), (Join-Path $crt 'vcruntime140.dll') $app
    if ($Platform -eq 'x64') { Copy-Item (Join-Path $crt 'vcruntime140_1.dll') $app }

    # espanso isn't a console program, so a terminal only waits for its output if it is started like this.
    Set-Content (Join-Path $app 'espanso.cmd') '@"%~dp0espansod.exe" %*' -Encoding ascii
}

function Build-Installer {
    foreach ($name in 'espansod.exe', 'espanso-ui.exe') {
        if (-not (Test-Path (Join-Path $app $name))) { throw "no $name in '$app': run this script with -Step App first" }
    }

    $iscc = (Get-Command iscc -ErrorAction Ignore).Source
    if (-not $iscc) {
        $iscc = $env:ProgramFiles, ${env:ProgramFiles(x86)}, "$env:LOCALAPPDATA/Programs" |
            ForEach-Object { Join-Path $_ 'Inno Setup 7/ISCC.exe'; Join-Path $_ 'Inno Setup 6/ISCC.exe' } |
            Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (-not $iscc) { throw "Inno Setup is not installed: run 'winget install JRSoftware.InnoSetup'" }

    $architectures = $Platform -eq 'ARM64' ? 'arm64' : 'x64compatible'
    & $iscc /Qp "/DAppVersion=$($versions.Version)" "/DEspansoVersion=$($versions.BundledEspansoVersion)" `
        "/DPlatform=$Platform" "/DArchitectures=$architectures" "/DSourceDir=$app" "/DOutputDir=$output" `
        (Join-Path $root 'installer/espanso.iss') | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE" }
    "Created $(Join-Path $output "Espanso-Win-UI-Installer-$Platform.exe")"
}

if ($Step -ne 'Installer') { Build-App }
if ($Step -ne 'App') { Build-Installer }
