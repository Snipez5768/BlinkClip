# Baut den Installer (ohne Admin, .NET ist enthalten): Installer\BlinkClip-Setup.exe
# und daneben die zwei Dateien, aus denen sich ein installiertes BlinkClip selbst aktualisiert.
# Alle drei gehören in das GitHub-Release, sonst findet niemand das Update.
#   .\scripts\release.ps1 -Version 1.0.0
param([Parameter(Mandatory = $true)][string]$Version)
$ErrorActionPreference = 'Continue' # errors are checked through $LASTEXITCODE
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $root 'obj\setup\app'
$out = Join-Path $root 'obj\setup\out'
$target = Join-Path $root 'Installer'
foreach ($d in $app, $out) { if (Test-Path $d) { Remove-Item $d -Recurse -Force } }

dotnet publish (Join-Path $root 'BlinkClip.csproj') -c Release -r win-x64 --self-contained -p:Version=$Version -p:DebugType=none -o $app -v q -nologo
if ($LASTEXITCODE) { throw 'publish failed' }

vpk pack --packId BlinkClip --packVersion $Version --packDir $app --mainExe BlinkClip.exe --packTitle BlinkClip --packAuthors BlinkClip --icon (Join-Path $root 'blinkclip.ico') --shortcuts StartMenuRoot --runtime win-x64 --delta None --noPortable --outputDir $out
if ($LASTEXITCODE) { throw 'vpk pack failed' }

New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item (Join-Path $out 'BlinkClip-win-Setup.exe') (Join-Path $target 'BlinkClip-Setup.exe') -Force -ErrorAction Stop
Get-ChildItem $target -Filter 'BlinkClip-*-full.nupkg' | Remove-Item -Force
foreach ($f in "BlinkClip-$Version-full.nupkg", 'releases.win.json') { Copy-Item (Join-Path $out $f) $target -Force -ErrorAction Stop }
Write-Host "Ins Release v$Version`: BlinkClip-Setup.exe, BlinkClip-$Version-full.nupkg, releases.win.json"
Write-Host "Fertig: Installer\BlinkClip-Setup.exe ($Version)"
