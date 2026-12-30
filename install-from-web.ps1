#Requires -Version 5.1
<#
.SYNOPSIS
  One-time install of the Garmin Stats widget from the published App Installer.

.DESCRIPTION
  Trusts the public release certificate in LocalMachine\TrustedPeople, removes a
  previously sideloaded Nick.GarminStats package when its signer differs, and
  installs from the stable .appinstaller URL. After this, Windows App Installer
  keeps the widget current. Run from an elevated PowerShell window.
#>
[CmdletBinding()]
param(
    [string]$AppInstallerUrl = "https://github.com/nicholaspalmer908-bot/garmin-stats-widget/releases/download/latest/GarminStatsWidget.appinstaller",
    [string]$CertificateUrl = "https://raw.githubusercontent.com/nicholaspalmer908-bot/garmin-stats-widget/main/certs/GarminStatsWidget.cer"
)

$ErrorActionPreference = "Stop"
$PackageName = "Nick.GarminStats"
$ExpectedPublisher = "CN=Nick Garmin Stats"

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Get-PackageSignerThumbprint([string]$InstallLocation) {
    $signaturePath = Join-Path $InstallLocation "AppxSignature.p7x"
    if (-not (Test-Path $signaturePath)) { return $null }

    $bytes = [IO.File]::ReadAllBytes($signaturePath)
    # AppX signatures are PKCS#7 with a 4-byte "PKCX" header.
    if ($bytes.Length -gt 4 -and $bytes[0] -eq 0x50 -and $bytes[1] -eq 0x4B -and $bytes[2] -eq 0x43 -and $bytes[3] -eq 0x58) {
        $bytes = $bytes[4..($bytes.Length - 1)]
    }

    $cms = New-Object System.Security.Cryptography.Pkcs.SignedCms
    $cms.Decode($bytes)
    if ($cms.Certificates.Count -lt 1) { return $null }
    return $cms.Certificates[0].Thumbprint
}

if (-not (Test-IsAdministrator)) {
    Write-Host "Administrator rights are required to trust the widget certificate." -ForegroundColor Yellow
    Write-Host "A prompt may appear. Approve it so the install can continue."
    $argList = "-ExecutionPolicy Bypass -File `"$($MyInvocation.MyCommand.Path)`" -AppInstallerUrl `"$AppInstallerUrl`" -CertificateUrl `"$CertificateUrl`""
    $elevated = Start-Process -FilePath powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList $argList
    exit $elevated.ExitCode
}

$workDir = Join-Path $env:TEMP "GarminStatsWidget-web-install"
New-Item -ItemType Directory -Path $workDir -Force | Out-Null
$cerPath = Join-Path $workDir "GarminStatsWidget.cer"

Write-Host "Downloading the public signing certificate..."
Invoke-WebRequest -Uri $CertificateUrl -OutFile $cerPath -UseBasicParsing

$certificate = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2 $cerPath
if ($certificate.Subject -ne $ExpectedPublisher) {
    throw "The downloaded certificate subject is '$($certificate.Subject)', expected '$ExpectedPublisher'."
}

Write-Host "Trusting $($certificate.Subject) ($($certificate.Thumbprint)) in LocalMachine\TrustedPeople..."
$alreadyTrusted = Get-ChildItem Cert:\LocalMachine\TrustedPeople |
    Where-Object { $_.Thumbprint -eq $certificate.Thumbprint }
if (-not $alreadyTrusted) {
    Import-Certificate -FilePath $cerPath -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
}

$existing = Get-AppxPackage -Name $PackageName -ErrorAction SilentlyContinue
if ($existing) {
    $installedThumbprint = $null
    try {
        $installedThumbprint = Get-PackageSignerThumbprint $existing.InstallLocation
    } catch {
        Write-Host "Could not read the installed package signer. The old package will be removed." -ForegroundColor Yellow
    }

    $signerDiffers = [string]::IsNullOrWhiteSpace($installedThumbprint) -or ($installedThumbprint -ne $certificate.Thumbprint)
    if ($signerDiffers) {
        Write-Host "Removing the previously sideloaded $PackageName package because it was signed with a different certificate."
        Remove-AppxPackage -Package $existing.PackageFullName
    } else {
        Write-Host "The installed package is already signed with the release certificate. App Installer will update it if needed."
    }
}

Write-Host "Installing from $AppInstallerUrl ..."
Add-AppxPackage -AppInstallerFile $AppInstallerUrl

Write-Host ""
Write-Host "Garmin Stats is installed and will update automatically." -ForegroundColor Green
Write-Host "1. Set GARMIN_PERSONAL_API_KEY if you have not already (see README.md)."
Write-Host "2. Press Win+W, click +, and add Garmin Stats."
