#Requires -Version 7.0
<#
.SYNOPSIS
    Runs the xUnit test suite and the in-app self-test.
#>
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host '==> dotnet test' -ForegroundColor Cyan
dotnet test FRAME-TRACE.slnx -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

Write-Host '==> Building app for self-test' -ForegroundColor Cyan
dotnet build src/FrameTrace.App/FrameTrace.App.csproj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'App build failed.' }

$exe = Join-Path $root 'src/FrameTrace.App/bin/Release/net10.0-windows/FrameTrace.exe'
$out = Join-Path ([System.IO.Path]::GetTempPath()) ("frametrace-selftest-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $out | Out-Null

Write-Host "==> Self-test -> $out" -ForegroundColor Cyan
& $exe --selftest $out | Out-Null
$code = $LASTEXITCODE
$json = Get-Content (Join-Path $out 'selftest.json') -Raw | ConvertFrom-Json
Write-Host ("Self-test: {0}/{1} passed, {2} failed" -f $json.passed, $json.total, $json.failed)
if ($code -ne 0 -or $json.failed -ne 0) { throw 'Self-test failed.' }
