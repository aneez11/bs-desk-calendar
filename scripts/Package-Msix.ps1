<#
.SYNOPSIS
  Builds the BSCalendar MSIX manually (the supported headless packaging route).

.DESCRIPTION
  The BSCalendar.Package wapproj needs Visual Studio DesktopBridge targets,
  which are not available on every dev machine. This script is the working
  alternative (see README "Packaging (MSIX sideload)"):

  1. Publishes BSCalendar.DesktopWidget in PACKAGED mode
     (-p:BSCalendarPackaged=true -r win-x64 --self-contained): .NET runtime
     is bundled, Windows App SDK binaries are NOT (they come from the
     Microsoft.WindowsAppRuntime.1.8 framework package declared in
     Package.appxmanifest - AUDIT-2 §2.1).
  2. Publishes BSCalendar.WidgetProvider (framework-dependent COM host -
     EnableComHosting does not support self-contained, NETSDK1128) and
     overlays its COM host files (comhost.dll + runtimeconfig/deps) onto
     the stage, plus a local shared-framework layout
     (shared\Microsoft.NETCore.App\<ver>) so the Widgets host can start the
     provider's runtime from the package directory on machines without a
     machine-wide .NET 10 runtime (AUDIT-2 §2.2).
  3. Stages Package.appxmanifest as AppxManifest.xml + the logo PNGs,
     generates resources.pri with makepri, packs with makeappx, and signs
     with signtool using a self-signed CN=BSCalendar certificate.
  4. With -Install: removes any existing BSCalendar.DesktopWidget package
     and installs the new MSIX (Developer Mode + cert trust required).

.PARAMETER StageDir
  Staging layout directory. Default: %TEMP%\kilo\BSPackage

.PARAMETER OutMsix
  Output .msix path. Default: <repo root>\BSCalendar.msix

.PARAMETER CertPfx
  Signing certificate (PFX). Default: %TEMP%\kilo\BSCalendar.pfx
  Create once with:
    $c = New-SelfSignedCertificate -Type Custom -Subject "CN=BSCalendar" `
      -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My `
      -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3","2.5.29.19={text}")
    Export-PfxCertificate -Cert $c -FilePath BSCalendar.pfx -Password (ConvertTo-SecureString BSCalendarDev -AsPlainText -Force)
    Export-Certificate -Cert $c -FilePath BSCalendar.cer
    Import-Certificate -FilePath BSCalendar.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople  # admin

.PARAMETER CertPassword
  PFX password. Default: BSCalendarDev (local dev cert only).

.PARAMETER SdkBinDir
  Windows SDK x64 bin dir containing makeappx/makepri/signtool.
  Default: C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64
  (falls back to the newest installed SDK bin dir).

.PARAMETER Install
  Remove the previous BSCalendar.DesktopWidget package and install this MSIX.

.EXAMPLE
  .\scripts\Package-Msix.ps1 -Install
#>
[CmdletBinding()]
param(
    [string]$StageDir = (Join-Path $env:TEMP "kilo\BSPackage"),
    [string]$OutMsix,
    [string]$CertPfx = (Join-Path $env:TEMP "kilo\BSCalendar.pfx"),
    [string]$CertPassword = "BSCalendarDev",
    [string]$SdkBinDir = "C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutMsix) { $OutMsix = Join-Path $repoRoot "BSCalendar.msix" }

function Resolve-SdkBin([string]$preferred) {
    if ((Test-Path (Join-Path $preferred "makeappx.exe"))) { return $preferred }
    $base = "C:\Program Files (x86)\Windows Kits\10\bin"
    $candidate = Get-ChildItem $base -Directory -ErrorAction SilentlyContinue |
        Where-Object { Test-Path (Join-Path $_.FullName "x64\makeappx.exe") } |
        Sort-Object Name -Descending | Select-Object -First 1
    if (-not $candidate) { throw "makeappx.exe not found under $base - install the Windows SDK." }
    return (Join-Path $candidate.FullName "x64")
}

function Invoke-Step([string]$what, [string]$exe, [string[]]$arguments) {
    Write-Host "==> $what"
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit $LASTEXITCODE): $exe $($arguments -join ' ')" }
}

$SdkBinDir = Resolve-SdkBin $SdkBinDir
$makeappx = Join-Path $SdkBinDir "makeappx.exe"
$makepri = Join-Path $SdkBinDir "makepri.exe"
$signtool = Join-Path $SdkBinDir "signtool.exe"
foreach ($tool in @($makeappx, $makepri, $signtool)) {
    if (-not (Test-Path $tool)) { throw "Required SDK tool missing: $tool" }
}
if (-not (Test-Path $CertPfx)) { throw "Signing cert not found: $CertPfx (see script help to create it)" }

Push-Location $repoRoot
try {
    # 1. App publish (packaged mode) straight into the stage.
    if (Test-Path $StageDir) { Remove-Item $StageDir -Recurse -Force }
    New-Item -ItemType Directory -Path $StageDir -Force | Out-Null
    Invoke-Step "Publish DesktopWidget (packaged, self-contained .NET)" "dotnet" @(
        "publish", "BSCalendar.DesktopWidget\BSCalendar.DesktopWidget.csproj",
        "-c", "Release", "-r", "win-x64", "--self-contained", "true",
        "-p:Platform=x64", "-p:BSCalendarPackaged=true", "-o", $StageDir)

    # 2. Provider publish (framework-dependent: EnableComHosting rejects
    #    self-contained, NETSDK1128); overlay ONLY its COM-host files. The
    #    provider runtimeconfig therefore names Microsoft.NETCore.App, so
    #    stage a local shared-framework layout too (see below) - a machine
    #    with no .NET 10 runtime would otherwise fail to activate the
    #    provider in the Widgets host (proof: AUDIT-2 §2.2, empty-root probe).
    $providerOut = Join-Path (Split-Path $StageDir -Parent) "BSPackage-provider"
    if (Test-Path $providerOut) { Remove-Item $providerOut -Recurse -Force }
    Invoke-Step "Publish WidgetProvider (COM host)" "dotnet" @(
        "publish", "BSCalendar.WidgetProvider\BSCalendar.WidgetProvider.csproj",
        "-c", "Release", "-r", "win-x64", "--self-contained", "false",
        "-p:Platform=x64", "-o", $providerOut)
    foreach ($f in @("BSCalendar.WidgetProvider.dll", "BSCalendar.WidgetProvider.comhost.dll",
                     "BSCalendar.WidgetProvider.runtimeconfig.json", "BSCalendar.WidgetProvider.deps.json")) {
        Copy-Item (Join-Path $providerOut $f) (Join-Path $StageDir $f) -Force
    }
    Remove-Item $providerOut -Recurse -Force

    # 2a. Local dotnet-root layout for the provider runtime: the stage
    #     already carries a flat hostfxr.dll (from step 1); add the canonical
    #     host\fxr\<ver> copy and shared\Microsoft.NETCore.App\<ver> from the
    #     machine's installed runtime so hostpolicy can resolve the framework
    #     from the package directory when no machine runtime exists.
    $runtimeLine = (dotnet --list-runtimes | Select-String "Microsoft.NETCore.App").Line
    if (-not $runtimeLine) { throw "No Microsoft.NETCore.App runtime found via 'dotnet --list-runtimes'." }
    $runtimeVersion = ($runtimeLine -split '\s+')[1]
    $sharedRoot = ($runtimeLine -replace '.*\[(.*)\].*', '$1')
    $sharedSrc = Join-Path $sharedRoot $runtimeVersion
    $sharedDst = Join-Path (Join-Path (Join-Path $StageDir "shared") "Microsoft.NETCore.App") $runtimeVersion
    New-Item -ItemType Directory $sharedDst -Force | Out-Null
    Copy-Item (Join-Path $sharedSrc "*") $sharedDst -Recurse -Force
    $dotnetRoot = Split-Path (Split-Path $sharedRoot -Parent) -Parent
    $fxrDst = Join-Path (Join-Path (Join-Path $StageDir "host") "fxr") $runtimeVersion
    New-Item -ItemType Directory $fxrDst -Force | Out-Null
    Copy-Item (Join-Path (Join-Path (Join-Path $dotnetRoot "host") "fxr") "$runtimeVersion\hostfxr.dll") $fxrDst -Force

    # 2b. Compiled XAML payloads. `dotnet publish` in MSIX mode does NOT copy
    #     the .xbf/.pri files to the publish dir (the wapproj normally collects
    #     them from the build output instead). Without them the packaged app
    #     failfasts in Microsoft.UI.Xaml.dll on launch (0xc000027b) - they are
    #     in the RID build output, so stage them from there, before makepri.
    $ridBin = Get-ChildItem (Join-Path $repoRoot "BSCalendar.DesktopWidget\bin\x64\Release") -Directory |
        ForEach-Object { Join-Path $_.FullName "win-x64" } |
        Where-Object { Test-Path (Join-Path $_ "App.xbf") } | Select-Object -First 1
    if (-not $ridBin) { throw "RID build output with .xbf files not found under BSCalendar.DesktopWidget\bin\x64\Release" }
    Copy-Item (Join-Path $ridBin "*.xbf") $StageDir -Force
    # NOTE: BSCalendar.DesktopWidget.pri is deliberately NOT staged loose -
    # makepri indexes the .xbf files into the package resources.pri, and a
    # loose app .pri makes makepri fail with PRI175 "Duplicate Entry".

    # 3. Manifest + logo assets (PNGs only - no README junk in the package).
    Copy-Item "BSCalendar.Package\Package.appxmanifest" (Join-Path $StageDir "AppxManifest.xml") -Force
    New-Item -ItemType Directory -Path (Join-Path $StageDir "Images") -Force | Out-Null
    Copy-Item "BSCalendar.Package\Images\*.png" (Join-Path $StageDir "Images") -Force

    # Drop build debris that publish leaves behind.
    Get-ChildItem $StageDir -Recurse -Include *.pdb | Remove-Item -Force
    $coreXml = Join-Path $StageDir "BSCalendar.Core.xml"
    if (Test-Path $coreXml) { Remove-Item $coreXml -Force }

    # 4. resources.pri for the package layout. /dq is the single default
    #    qualifier; the app ships no localized string resources, so en-us
    #    (the manifest's first Resource) is the correct default.
    $priConfig = Join-Path ([System.IO.Path]::GetTempPath()) "BSCalendar-priconfig.xml"
    Invoke-Step "makepri createconfig" $makepri @(
        "createconfig", "/cf", $priConfig, "/dq", "Language-en-us", "/o")
    Invoke-Step "makepri new (resources.pri)" $makepri @(
        "new", "/pr", $StageDir, "/cf", $priConfig, "/of",
        (Join-Path $StageDir "resources.pri"), "/o")
    Remove-Item $priConfig -Force -ErrorAction SilentlyContinue

    # 5. Pack + sign.
    Invoke-Step "makeappx pack" $makeappx @("pack", "/d", $StageDir, "/p", $OutMsix, "/o")
    Invoke-Step "signtool sign" $signtool @(
        "sign", "/fd", "SHA256", "/f", $CertPfx, "/p", $CertPassword, $OutMsix)
    Write-Host "MSIX ready: $OutMsix"

    # 6. Optional reinstall.
    if ($Install) {
        Get-AppxPackage -Name "BSCalendar.DesktopWidget" -ErrorAction SilentlyContinue |
            ForEach-Object { Write-Host "Removing $($_.PackageFullName)"; Remove-AppxPackage -Package $_.PackageFullName }
        Add-AppxPackage -Path $OutMsix
        Write-Host "Installed. Launch with: shell:AppsFolder\BSCalendar.DesktopWidget_9evjfdj42vzga!App (publisher id varies)"
    }
}
finally {
    Pop-Location
}
