$ErrorActionPreference = 'Stop'

$csc = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dist = Join-Path (Split-Path -Parent $root) "dist"
New-Item -ItemType Directory -Force -Path $dist | Out-Null

$appSrc = Join-Path $root "RixorTill.cs"
$appExe = Join-Path $env:TEMP "RixorTill.exe"
$setupSrc = Join-Path $root "RixorTillSetup.cs"
$setupExe = Join-Path $dist "RixorTill-Setup.exe"
$iconPath = Join-Path $root "rixortill.ico"

if (-not (Test-Path $iconPath)) {
    throw "Icon not found at $iconPath"
}

Write-Host "Compiling RixorTill payload..."
& $csc /nologo /target:winexe /optimize+ `
    "/win32icon:$iconPath" `
    /out:$appExe `
    /r:System.dll `
    /r:System.Core.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    /r:System.Web.Extensions.dll `
    $appSrc

if ($LASTEXITCODE -ne 0) {
    throw "Failed to compile RixorTill payload (exit $LASTEXITCODE)"
}

Write-Host "Compiling RixorTill-Setup.exe..."
& $csc /nologo /target:winexe /optimize+ `
    "/win32icon:$iconPath" `
    /out:$setupExe `
    /r:System.dll `
    /r:System.Drawing.dll `
    /r:System.Windows.Forms.dll `
    "/resource:$appExe,RixorTill.exe" `
    $setupSrc

if ($LASTEXITCODE -ne 0) {
    throw "Failed to compile RixorTill-Setup.exe (exit $LASTEXITCODE)"
}

Remove-Item -Path $appExe -Force -ErrorAction SilentlyContinue
Get-Item $setupExe | Select-Object Name, Length, FullName
