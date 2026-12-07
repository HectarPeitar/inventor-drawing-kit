# Build and side-load the add-in into the current user's Inventor 2026 add-in folder,
# the way the HelloInventor check was deployed. No installer and no admin.
#
#   .\deploy.ps1          install or update
#   .\deploy.ps1 -Undo    remove it (settings and logs are untouched)
param([switch]$Undo)

$ErrorActionPreference = 'Stop'
# Works when run as .\deploy.ps1, and when pasted, where $PSScriptRoot is empty.
$proj   = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }
$out    = Join-Path $proj 'src\DrawingKit.AddIn\bin\Debug\net8.0-windows'
$addins = Join-Path $env:APPDATA 'Autodesk\Inventor 2026\Addins'
$dll    = Join-Path $addins 'DrawingKit.AddIn.dll'
$manifest = Join-Path $addins 'RCG.DrawingKit.Inventor.addin'

if ($Undo) {
    @(
        'DrawingKit.AddIn.dll',
        'DrawingKit.Core.dll',
        'Autodesk.Inventor.Interop.dll',
        'stdole.dll',
        'DrawingKit.AddIn.X.manifest',
        'DrawingKit.AddIn.deps.json',
        'DrawingKit.AddIn.pdb',
        'DrawingKit.Core.pdb',
        'RCG.DrawingKit.Inventor.addin'
    ) | ForEach-Object { Remove-Item (Join-Path $addins $_) -Force -ErrorAction SilentlyContinue }
    Write-Host "`nside-load removed; settings and logs are untouched" -ForegroundColor Green
    return
}

dotnet build (Join-Path $proj 'src\DrawingKit.AddIn\DrawingKit.AddIn.csproj') -c Debug
if ($LASTEXITCODE -ne 0) { throw 'build failed' }

New-Item -ItemType Directory -Force $addins | Out-Null

# Flat, beside the other add-ins, because that is the folder Inventor scans. The interop's
# XML documentation is not needed.
Copy-Item (Join-Path $out '*') $addins -Force -Exclude '*.xml'
Copy-Item (Join-Path $proj 'src\DrawingKit.AddIn\DrawingKit.AddIn.X.manifest') $addins -Force

# HelloInventor's build copied stdole from Inventor's Bin; the NuGet interop does not carry it.
$stdole = Join-Path $env:ProgramFiles 'Autodesk\Inventor 2026\Bin\stdole.dll'
if (Test-Path $stdole) {
    Copy-Item $stdole $addins -Force
} else {
    Write-Warning "stdole.dll not found at $stdole"
}

# The manifest carries the full assembly path, the same thing the installer writes.
$template = Get-Content (Join-Path $proj 'installer\RCG.DrawingKit.Inventor.addin') -Raw
[System.IO.File]::WriteAllText($manifest, $template.Replace('%ASSEMBLY%', $dll))

Write-Host "`ninstalled $dll" -ForegroundColor Green
Write-Host 'close Inventor completely, then start it again' -ForegroundColor Yellow
