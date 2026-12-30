#Requires -Version 5.1
<#
.SYNOPSIS
  Builds, tests, versions, packs, and optionally signs the Garmin Stats MSIX.

.DESCRIPTION
  Used by GitHub Actions. Does not install the package. Signing requires
  MSIX_CERTIFICATE_PFX (base64) and MSIX_CERTIFICATE_PASSWORD. The Garmin
  API key is never written into the package.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$PackageVersion = "",
    [switch]$SkipTests,
    [switch]$SkipSign
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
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
    throw "The .NET 8 SDK is not installed."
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

function Get-PackageVersion {
    if ($PackageVersion) { return $PackageVersion }
    if ($env:PACKAGE_VERSION) { return $env:PACKAGE_VERSION }
    $run = 0
    if ($env:GITHUB_RUN_NUMBER) {
        $run = [int]$env:GITHUB_RUN_NUMBER
    }
    if ($run -lt 1) { $run = 1 }
    if ($run -gt 65535) {
        throw "GITHUB_RUN_NUMBER $run is too large for an MSIX version field."
    }
    return "1.0.0.$run"
}

function Set-ManifestVersion([string]$Version) {
    $manifestPath = Join-Path $RepoRoot "src\GarminStats.Widget\Package.appxmanifest"
    $xml = Get-Content -Path $manifestPath -Raw
    $updated = [regex]::Replace(
        $xml,
        '(Name="Nick\.GarminStats"\s+Publisher="CN=Nick Garmin Stats"\s+Version=")[^"]+(")',
        "`${1}$Version`${2}"
    )
    if ($updated -eq $xml -and $xml -notmatch [regex]::Escape("Version=`"$Version`"")) {
        throw "Could not update the package version in Package.appxmanifest."
    }
    $utf8 = New-Object System.Text.UTF8Encoding $false
    [IO.File]::WriteAllText($manifestPath, $updated, $utf8)
}

function Assert-SigningSecrets {
    $missing = @()
    if ([string]::IsNullOrWhiteSpace($env:MSIX_CERTIFICATE_PFX)) {
        $missing += "MSIX_CERTIFICATE_PFX"
    }
    if ([string]::IsNullOrWhiteSpace($env:MSIX_CERTIFICATE_PASSWORD)) {
        $missing += "MSIX_CERTIFICATE_PASSWORD"
    }
    if ($missing.Count -gt 0) {
        $list = $missing -join ", "
        throw @"
Missing GitHub Actions secrets: $list

Set these repository secrets, then re-run the workflow:
  MSIX_CERTIFICATE_PFX       Base64-encoded GarminStatsWidget.pfx
  MSIX_CERTIFICATE_PASSWORD  Password for that PFX

The PFX and password are not in this repository. They were generated once and stored outside git for Nick to copy into GitHub secrets.
"@
    }
}

$version = Get-PackageVersion
Write-Step "Package version $version"
Set-ManifestVersion $version

$dotnet = Find-DotNet
Write-Step "Using $dotnet"
& $dotnet --version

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
$appInstallerPath = Join-Path $RepoRoot "artifacts\GarminStatsWidget.appinstaller"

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

foreach ($folder in @("Assets", "ProviderAssets")) {
    $dest = Join-Path $layoutDir $folder
    $src = Join-Path $RepoRoot "src\GarminStats.Widget\$folder"
    if (-not (Test-Path $dest)) {
        Copy-Item $src $dest -Recurse -Force
    }
}
New-Item -ItemType Directory -Path (Join-Path $layoutDir "Public") -Force | Out-Null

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

if (-not $SkipSign) {
    Write-Step "Checking signing secrets"
    Assert-SigningSecrets
    Write-Step "Signing the MSIX with the stable release certificate"

    $tempRoot = $env:RUNNER_TEMP
    if ([string]::IsNullOrWhiteSpace($tempRoot)) { $tempRoot = $env:TEMP }
    $pfxPath = Join-Path $tempRoot "GarminStatsWidget-release.pfx"
    $pfxBytes = [Convert]::FromBase64String($env:MSIX_CERTIFICATE_PFX.Trim())
    [IO.File]::WriteAllBytes($pfxPath, $pfxBytes)

    $signtool = Find-SdkTool "signtool.exe"
    & $signtool sign /fd SHA256 /f $pfxPath /p $env:MSIX_CERTIFICATE_PASSWORD $msixPath
    $signExit = $LASTEXITCODE
    Remove-Item $pfxPath -Force -ErrorAction SilentlyContinue
    if ($signExit -ne 0) { throw "signtool failed." }

    $publicCer = Join-Path $RepoRoot "certs\GarminStatsWidget.cer"
    if (-not (Test-Path $publicCer)) {
        throw "Public certificate certs\GarminStatsWidget.cer is missing."
    }
}

$appInstallerUri = "https://github.com/nicholaspalmer908-bot/garmin-stats-widget/releases/download/latest/GarminStatsWidget.appinstaller"
$msixUri = "https://github.com/nicholaspalmer908-bot/garmin-stats-widget/releases/download/latest/GarminStatsWidget.msix"

Write-Step "Writing the App Installer file"
$appInstallerXml = @"
<?xml version="1.0" encoding="utf-8"?>
<AppInstaller
    xmlns="http://schemas.microsoft.com/appx/appinstaller/2021"
    Version="$version"
    Uri="$appInstallerUri">
  <MainPackage
      Name="Nick.GarminStats"
      Publisher="CN=Nick Garmin Stats"
      Version="$version"
      ProcessorArchitecture="x64"
      Uri="$msixUri" />
  <UpdateSettings>
    <OnLaunch HoursBetweenUpdateChecks="4" ShowPrompt="false" UpdateBlocksActivation="false" />
    <AutomaticBackgroundTask />
    <ForceUpdateFromAnyVersion>true</ForceUpdateFromAnyVersion>
  </UpdateSettings>
</AppInstaller>
"@
$utf8 = New-Object System.Text.UTF8Encoding $false
[IO.File]::WriteAllText($appInstallerPath, $appInstallerXml, $utf8)

Write-Host ""
Write-Host "Built $msixPath" -ForegroundColor Green
Write-Host "Wrote $appInstallerPath" -ForegroundColor Green
Write-Host "PACKAGE_VERSION=$version"
