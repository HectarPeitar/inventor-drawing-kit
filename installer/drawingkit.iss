; Inno Setup 6 script — per-machine installer for the RCG Drawing Kit.
;
; Build (after `dotnet publish src/DrawingKit.AddIn -c Release -o publish`):
;   iscc /DBuildStamp=<date>.<run> installer\drawingkit.iss
;
; The setup writes the .addin manifest and a folder of assemblies under
; %PROGRAMDATA%\Autodesk\Inventor 2026\Addins\. Inventor scans that folder at startup, so the
; manifest has to carry the full assembly path: the installer fills %ASSEMBLY% in the template.

#ifndef BuildStamp
  #define BuildStamp "dev"
#endif

#define AddinTitle "RCG Drawing Kit"
#define AddinId "RCG.DrawingKit"
#define InventorAddins "{commonappdata}\Autodesk\Inventor 2026\Addins"

[Setup]
AppId={{a97ee0d7-2227-4e18-820e-62fc5c76d870}
AppName={#AddinTitle}
AppVersion={#BuildStamp}
AppPublisher=RCG Solutions
AppPublisherURL=https://rcg-solutions.com/
AppSupportURL=https://github.com/HectarPeitar/inventor-drawing-kit/issues
DefaultDirName={#InventorAddins}\{#AddinId}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=inventor-drawing-kit-setup-{#BuildStamp}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayName={#AddinTitle}
LicenseFile=..\LICENSE

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.xml"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
; Staged only: [Code] fills in %ASSEMBLY% and writes it next to the assembly folder.
Source: "{#AddinId}.Inventor.addin"; DestDir: "{tmp}"; Flags: dontcopy

[UninstallDelete]
Type: files; Name: "{#InventorAddins}\{#AddinId}.Inventor.addin"
Type: filesandordirs; Name: "{app}"

[Code]
function AddinsFolder: String;
begin
  Result := ExpandConstant('{#InventorAddins}');
end;

procedure WriteManifest;
var
  Lines: TStringList;
  Content, Target, AssemblyPath: String;
begin
  ExtractTemporaryFile('{#AddinId}.Inventor.addin');
  Target := AddinsFolder + '\{#AddinId}.Inventor.addin';
  AssemblyPath := ExpandConstant('{app}\DrawingKit.AddIn.dll');

  Lines := TStringList.Create;
  try
    Lines.LoadFromFile(ExpandConstant('{tmp}\{#AddinId}.Inventor.addin'));
    Content := Lines.Text;
    if StringChangeEx(Content, '%ASSEMBLY%', AssemblyPath, True) = 0 then
      RaiseException('The manifest template has no %ASSEMBLY% placeholder.');
    Lines.Text := Content;
    ForceDirectories(AddinsFolder);
    Lines.SaveToFile(Target);
  finally
    Lines.Free;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    WriteManifest;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Logs: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // {localappdata} is the account running the uninstaller; other users keep their own logs.
    Logs := ExpandConstant('{localappdata}\RCG\DrawingKit\logs');
    if DirExists(Logs) and (MsgBox('Delete the drawing kit logs in ' + Logs + '?',
      mbConfirmation, MB_YESNO) = IDYES) then
      DelTree(Logs, True, True, True);
  end;
end;
