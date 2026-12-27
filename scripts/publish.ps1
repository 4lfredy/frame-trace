#Requires -Version 7.0
<#
.SYNOPSIS
    Publishes a self-contained single-file win-x64 build to dist/.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$dist = Join-Path $root 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }

Write-Host '==> Publishing self-contained single-file win-x64 build' -ForegroundColor Cyan
dotnet publish src/FrameTrace.App/FrameTrace.App.csproj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $dist --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

Get-ChildItem $dist -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force

$exe = Join-Path $dist 'FrameTrace.exe'
$presentMon = Join-Path $dist 'tools/PresentMon/PresentMon.exe'
if (-not (Test-Path $exe)) { throw 'FrameTrace.exe was not produced.' }
if (-not (Test-Path $presentMon)) { throw 'Bundled PresentMon.exe is missing from dist/tools/PresentMon.' }

$size = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "==> dist/FrameTrace.exe ($size MB) + tools/PresentMon/PresentMon.exe" -ForegroundColor Green
