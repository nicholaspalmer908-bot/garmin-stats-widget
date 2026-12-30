#Requires -Version 5.1
<#
.SYNOPSIS
  Builds the Garmin Stats widget, creates a sideload MSIX, and installs it.

.DESCRIPTION
  Run this from the repo folder in PowerShell. The script restores NuGet
  packages, runs unit tests, publishes a self-contained x64 build, packs an
  MSIX, signs it with a local development certificate, and installs the
  package for the current user.

  The Garmin API key is never written into the package. Set the
  GARMIN_PERSONAL_API_KEY user environment variable before opening the widget.
#>
[CmdletBinding()]
param(
    [switch]$SkipTests,
    [switch]$SkipInstall,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RepoRoot

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Find-DotNet {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallback = "C:\Program Files\dotnet\dotnet.exe"
    if (Test-Path $fallback) { return $fallback }
    throw "The .NET 8 SDK is not installed. Install it from https://dotnet.microsoft.com/download/dotnet/8.0 and run this script again."
}

function Find-SdkTool([string]$Name) {
    $nuget = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.windows.sdk.buildtools"
    if (Test-Path $nuget) {
        $match = Get-ChildItem $nuget -Recurse -Filter $Name -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "\\x64\\" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($match) { return $match.FullName }
    }

    $kits = "C:\Program Files (x86)\Windows Kits\10\bin"
    if (Test-Path $kits) {
        $match = Get-ChildItem $kits -Recurse -Filter $Name -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "\\x64\\" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1
        if ($match) { return $match.FullName }
    }

    throw "Could not find $Name. Restore NuGet packages or install the Windows SDK, then try again."
}

function Test-DeveloperMode {
    $paths = @(
        "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock",
        "HKLM:\SOFTWARE\Policies\Microsoft\Windows\Appx"
    )
    foreach ($path in $paths) {
        if (Test-Path $path) {
            $props = Get-ItemProperty $path -ErrorAction SilentlyContinue
            if ($props.AllowDevelopmentWithoutDevLicense -eq 1 -or $props.AllowAllTrustedApps -eq 1) {
                return $true
            }
        }
    }
    return $false
}

function Get-OrCreateDevCertificate {
    $subject = "CN=Nick Garmin Stats"
    $existing = Get-ChildItem Cert:\CurrentUser\My |
        Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date) } |
        Select-Object -First 1
    if ($existing) { return $existing }

    Write-Step "Creating a local development certificate"
    return New-SelfSignedCertificate `
        -Type Custom `
        -Subject $subject `
        -KeyUsage DigitalSignature `
        -FriendlyName "Garmin Stats Widget Dev" `
        -CertStoreLocation "Cert:\CurrentUser\My" `
        -NotAfter (Get-Date).AddYears(5) `
        -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
}

function Trust-DevCertificate([System.Security.Cryptography.X509Certificates.X509Certificate2]$Certificate) {
    $cerPath = Join-Path $env:TEMP "GarminStatsWidget-dev.cer"
    Export-Certificate -Cert $Certificate -FilePath $cerPath | Out-Null

    $trustedPeople = Get-ChildItem Cert:\CurrentUser\TrustedPeople -ErrorAction SilentlyContinue |
        Where-Object { $_.Thumbprint -eq $Certificate.Thumbprint }
    if (-not $trustedPeople) {
        Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\CurrentUser\TrustedPeople | Out-Null
    }

    foreach ($store in @("Cert:\LocalMachine\TrustedPeople", "Cert:\LocalMachine\Root")) {
        try {
            $already = Get-ChildItem $store -ErrorAction Stop |
                Where-Object { $_.Thumbprint -eq $Certificate.Thumbprint }
            if (-not $already) {
                Import-Certificate -FilePath $cerPath -CertStoreLocation $store | Out-Null
            }
        } catch {
            Write-Host "Need administrator rights to trust the development certificate in $store." -ForegroundColor Yellow
            $script:NeedsElevatedTrust = $true
        }
    }
}

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

$dotnet = Find-DotNet
Write-Step "Using $dotnet"
& $dotnet --version

Write-Step "Generating package images if needed"
$python = Get-Command python -ErrorAction SilentlyContinue
$icon = Join-Path $RepoRoot "src\GarminStats.Widget\ProviderAssets\Garmin_Icon.png"
if (-not (Test-Path $icon)) {
    if (-not $python) {
        throw "Widget images are missing and Python is not installed to generate them."
    }
    & $python.Source (Join-Path $RepoRoot "tools\generate-assets.py")
    if ($LASTEXITCODE -ne 0) { throw "Asset generation failed." }
}

Write-Step "Restoring packages"
& $dotnet restore (Join-Path $RepoRoot "GarminStatsWidget.sln")
if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed." }

if (-not $SkipTests) {
    Write-Step "Running unit tests"
    & $dotnet test (Join-Path $RepoRoot "tests\GarminStats.Tests\GarminStats.Tests.csproj") -c $Configuration --nologo
    if ($LASTEXITCODE -ne 0) { throw "Unit tests failed." }
}

$publishDir = Join-Path $RepoRoot "artifacts\publish\win-x64"
$layoutDir = Join-Path $RepoRoot "artifacts\msix-layout"
$msixPath = Join-Path $RepoRoot "artifacts\GarminStatsWidget.msix"

Write-Step "Publishing the widget"
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
& $dotnet publish (Join-Path $RepoRoot "src\GarminStats.Widget\GarminStats.Widget.csproj") `
    -c $Configuration `
    -r win-x64 `
    --self-contained true `
    -o $publishDir `
    --nologo
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

Write-Step "Creating the MSIX layout"
if (Test-Path $layoutDir) { Remove-Item $layoutDir -Recurse -Force }
New-Item -ItemType Directory -Path $layoutDir | Out-Null
Copy-Item (Join-Path $publishDir "*") $layoutDir -Recurse -Force
Copy-Item (Join-Path $RepoRoot "src\GarminStats.Widget\Package.appxmanifest") (Join-Path $layoutDir "AppxManifest.xml") -Force

# Publish already copies Assets and ProviderAssets. Recopy only when a folder is missing,
# and never nest Assets\Assets by copying a folder onto itself.
foreach ($folder in @("Assets", "ProviderAssets")) {
    $dest = Join-Path $layoutDir $folder
    $src = Join-Path $RepoRoot "src\GarminStats.Widget\$folder"
    if (-not (Test-Path $dest)) {
        Copy-Item $src $dest -Recurse -Force
    }
}
New-Item -ItemType Directory -Path (Join-Path $layoutDir "Public") -Force | Out-Null

# Publish output can contain files that should not go into the package.
@(
    "GarminStatsWidget.pdb",
    "GarminStats.Core.pdb"
) | ForEach-Object {
    $pdb = Join-Path $layoutDir $_
    if (Test-Path $pdb) { Remove-Item $pdb -Force }
}

Write-Step "Packing the MSIX"
$makeappx = Find-SdkTool "makeappx.exe"
if (Test-Path $msixPath) { Remove-Item $msixPath -Force }
New-Item -ItemType Directory -Path (Split-Path $msixPath) -Force | Out-Null
& $makeappx pack /d $layoutDir /p $msixPath /o
if ($LASTEXITCODE -ne 0) { throw "makeappx failed." }

Write-Step "Signing the MSIX"
$certificate = Get-OrCreateDevCertificate
$pfxPath = Join-Path $env:LOCALAPPDATA "GarminStatsWidget\devcert.pfx"
New-Item -ItemType Directory -Path (Split-Path $pfxPath) -Force | Out-Null
$pfxPassword = -join ((48..57) + (65..90) + (97..122) | Get-Random -Count 24 | ForEach-Object { [char]$_ })
$secure = ConvertTo-SecureString $pfxPassword -AsPlainText -Force
Export-PfxCertificate -Cert $certificate -FilePath $pfxPath -Password $secure | Out-Null
$signtool = Find-SdkTool "signtool.exe"
& $signtool sign /fd SHA256 /f $pfxPath /p $pfxPassword $msixPath
if ($LASTEXITCODE -ne 0) { throw "signtool failed." }

Write-Host ""
Write-Host "Built $msixPath" -ForegroundColor Green

if ($SkipInstall) {
    Write-Host "Skipped install because -SkipInstall was set."
    exit 0
}

if (-not (Test-DeveloperMode)) {
    Write-Host ""
    Write-Host "Developer Mode looks turned off." -ForegroundColor Yellow
    Write-Host "Open Settings > Privacy & security > For developers (or Settings > System > For developers),"
    Write-Host "turn Developer Mode on, then run this script again."
}

Write-Step "Trusting the development certificate"
$script:NeedsElevatedTrust = $false
Trust-DevCertificate $certificate

if ($script:NeedsElevatedTrust -and -not (Test-IsAdministrator)) {
    Write-Host "Windows needs administrator rights to trust a local MSIX certificate." -ForegroundColor Yellow
    Write-Host "A prompt may appear. Approve it so the package can be installed."
    $trustScript = Join-Path $env:TEMP "GarminStatsWidget-trust-cert.ps1"
    $cerPath = Join-Path $env:TEMP "GarminStatsWidget-dev.cer"
    @"
`$ErrorActionPreference = 'Stop'
Import-Certificate -FilePath '$cerPath' -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
Import-Certificate -FilePath '$cerPath' -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
"@ | Set-Content -Path $trustScript -Encoding ASCII
    $elevated = Start-Process -FilePath powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList "-ExecutionPolicy Bypass -File `"$trustScript`""
    if ($elevated.ExitCode -ne 0) {
        throw "Could not trust the development certificate. Right-click PowerShell, choose Run as administrator, and run this script again."
    }
}

Write-Step "Installing the widget package"
$existing = Get-AppxPackage -Name "Nick.GarminStats" -ErrorAction SilentlyContinue
if ($existing) {
    Remove-AppxPackage -Package $existing.PackageFullName
}
Add-AppxPackage -Path $msixPath

Write-Host ""
Write-Host "Garmin Stats is installed." -ForegroundColor Green
Write-Host "1. Set your Garmin key (see README.md) if you have not already."
Write-Host "2. Press Win+W to open Widgets."
Write-Host "3. Click + and add Garmin Stats."
