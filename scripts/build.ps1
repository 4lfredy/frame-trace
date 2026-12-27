#Requires -Version 7.0
<#
.SYNOPSIS
    Builds, tests, publishes and packages FRAME TRACE.
.DESCRIPTION
    1. dotnet build (Release)
    2. dotnet test  (Release)
    3. dotnet publish self-contained single-file win-x64 -> dist/
    4. Inno Setup compile (if ISCC.exe is available) -> installer/Output/FrameTrace-Setup-1.0.0.exe
#>
param(
    [switch]$SkipTests,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host '==> Building solution (Release)' -ForegroundColor Cyan
dotnet build FRAME-TRACE.slnx -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

if (-not $SkipTests) {
    Write-Host '==> Running tests' -ForegroundColor Cyan
    dotnet test FRAME-TRACE.slnx -c Release --nologo --no-build
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}

& "$PSScriptRoot/publish.ps1"
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

if (-not $SkipInstaller) {
    $iscc = @(
        'C:\Program Files\Inno Setup 7\ISCC.exe',
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe'
    ) | Where-Object { Test-Path $_ } | Select-Object -First 1

    if ($iscc) {
        Write-Host "==> Compiling installer with $iscc" -ForegroundColor Cyan
        & $iscc 'installer\FrameTrace.iss'
        if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
    } else {
        Write-Warning 'ISCC.exe not found; skipping installer. Install Inno Setup 7 to build the installer.'
    }
}

Write-Host '==> Done.' -ForegroundColor Green
