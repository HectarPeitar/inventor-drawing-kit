# Build, publish and side-load the add-in into the current user's Inventor 2026 add-in folder.
# No installer and no admin: Inventor reads the .addin manifest written below on the next start.
#
#   .\scripts\deploy.ps1          install or update the side-load
#   .\scripts\deploy.ps1 -Undo    remove it (settings and logs are untouched)
param([switch]$Undo)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$addins = Join-Path $env:APPDATA 'Autodesk\Inventor 2026\Addins'
$folder = Join-Path $addins 'RCG.DrawingKit'
$manifest = Join-Path $addins 'RCG.DrawingKit.Inventor.addin'

if ($Undo) {
    Remove-Item $manifest -ErrorAction SilentlyContinue
    Remove-Item $folder -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "side-load removed; settings and logs are untouched" -ForegroundColor Green
    return
}

$publish = Join-Path $repo 'publish'
dotnet publish (Join-Path $repo 'src\DrawingKit.AddIn') -c Release -o $publish
if ($LASTEXITCODE -ne 0) { throw 'publish failed' }

New-Item -ItemType Directory -Force $folder | Out-Null
Copy-Item (Join-Path $publish '*') $folder -Force

# The manifest carries the full assembly path, the same thing the installer writes.
$assembly = Join-Path $folder 'DrawingKit.AddIn.dll'
$template = Get-Content (Join-Path $repo 'installer\RCG.DrawingKit.Inventor.addin') -Raw
[System.IO.File]::WriteAllText($manifest, $template.Replace('%ASSEMBLY%', $assembly))

Write-Host "`nside-loaded $assembly" -ForegroundColor Green
Write-Host 'close Inventor completely, then start it again' -ForegroundColor Yellow
