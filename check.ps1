# Read-only diagnosis for "the add-in is not in Tools -> Add-ins".
# Run:  .\check.ps1     Nothing is changed.
$ErrorActionPreference = 'SilentlyContinue'
$appAddins  = Join-Path $env:APPDATA 'Autodesk\Inventor 2026\Addins'
$progAddins = Join-Path $env:ProgramData 'Autodesk\Inventor 2026\Addins'
$manifestName = 'RCG.DrawingKit.Inventor.addin'
$classId = '{0c0bf01a-0649-49bd-881d-f36d44815be1}'

Write-Host "`n=== 0. copies of this add-in (duplicates stop Inventor loading it) ===" -ForegroundColor Cyan
$copies = @()
foreach ($root in @($appAddins, $progAddins)) {
    if (-not (Test-Path $root)) { continue }
    Get-ChildItem $root -Recurse -Filter '*.addin' | ForEach-Object {
        if ((Get-Content $_.FullName -Raw) -match [regex]::Escape($classId)) { $copies += $_.FullName }
    }
}
if ($copies) { $copies } else { 'none found: Inventor cannot see the manifest' }
if ($copies.Count -gt 1) {
    Write-Host 'Two or more copies with the same ClassId: Inventor refuses to load it and hides it from both lists.' -ForegroundColor Yellow
    Write-Host 'Delete all but one (Autodesk: the same add-in in different folders is not loaded).' -ForegroundColor Yellow
}

Write-Host "`n=== 1. what is in the add-in folders ===" -ForegroundColor Cyan
foreach ($dir in @($appAddins, $progAddins)) {
    "--- $dir"
    if (Test-Path $dir) {
        Get-ChildItem $dir -File -Filter '*.addin*' |
            Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
        Get-ChildItem $dir -File |
            Where-Object { $_.Name -like 'RCG*' -or $_.Name -like 'DrawingKit*' } |
            Select-Object Name, Length | Format-Table -AutoSize
    } else {
        'missing'
    }
}

Write-Host "`n=== 2. the manifest and the assembly it names ===" -ForegroundColor Cyan
$manifestPath = Join-Path $appAddins $manifestName
if (Test-Path $manifestPath) {
    try {
        $xml = [xml](Get-Content $manifestPath -Raw)
        "ClassId:     $($xml.Addin.ClassId)"
        "ClientId:    $($xml.Addin.ClientId)"
        "DisplayName: $($xml.Addin.DisplayName)"
        "Assembly:    $($xml.Addin.Assembly)"
        "Assembly exists: $(Test-Path $xml.Addin.Assembly)"
        if ($xml.Addin.Assembly -like '*%ASSEMBLY%*') {
            'This is the unedited template: replace %ASSEMBLY% with the full path to DrawingKit.AddIn.dll.'
        }
        if ($xml.Addin.Assembly -like '"*"') {
            'The path is wrapped in quotes ("Copy as path" adds them): remove the quotes.'
        }
        "ClassId matches the kit: $($xml.Addin.ClassId -eq $classId)"
    } catch {
        "manifest does not parse: $($_.Exception.Message)"
    }
} else {
    "missing: $manifestPath"
}

Write-Host "`n=== 3. what runtime Inventor hosts ===" -ForegroundColor Cyan
$rc = Join-Path $env:ProgramFiles 'Autodesk\Inventor 2026\Bin\ClrAddinLoader.runtimeconfig.json'
if (Test-Path $rc) { Get-Content $rc } else { "missing: $rc" }
if (Get-Command dotnet -ErrorAction SilentlyContinue) { '--- installed .NET runtimes'; dotnet --list-runtimes }

Write-Host "`n=== 4. the kit's state and log ===" -ForegroundColor Cyan
$state = Join-Path $env:LOCALAPPDATA 'RCG\DrawingKit'
if (Test-Path $state) {
    Get-ChildItem $state -Recurse -File | Select-Object FullName, Length, LastWriteTime | Format-Table -AutoSize
    $logs = Join-Path $state 'logs'
    if (Test-Path $logs) {
        Get-ChildItem $logs -File | ForEach-Object { "--- $($_.Name)"; Get-Content $_.FullName -Tail 30 }
    } else {
        'no logs folder: Activate never reached the log'
    }
} else {
    "missing: $state"
}

Write-Host "`n=== 5. CLSID registration (informational) ===" -ForegroundColor Cyan
if (Test-Path "Registry::HKEY_CLASSES_ROOT\CLSID\$classId") {
    'registered in HKCR\CLSID'
} else {
    'not in HKCR\CLSID (normal: the X.manifest makes it registration-free)'
}
