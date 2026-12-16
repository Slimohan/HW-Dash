; HW Dash installer (Inno Setup)
#define AppName "HW Dash"
#define AppVersion "1.0.2"
#define AppExe "HWDash.exe"

[Setup]
AppId={{6F2B8A44-3C1E-4B7D-9A55-HWDASH000001}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=HW Dash
DefaultDirName={autopf}\HW Dash
DefaultGroupName=HW Dash
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\HWDash\app.ico
LicenseFile=LICENSE.txt
OutputDir=output
OutputBaseFilename=HWDash-Setup-{#AppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
PrivilegesRequired=admin
WizardStyle=modern
DisableProgramGroupPage=yes
CloseApplications=yes

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Shortcuts:"

[Files]
Source: "..\publish-sc\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"

Source: "LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
; PawnIO sensor driver setup (run get-pawnio.ps1 before building). Kept in {app}\redist so the app can
; offer to install or update the driver later from its banner.
Source: "redist\PawnIO_setup.exe"; DestDir: "{app}\redist"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\HW Dash"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\HW Dash"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Install the PawnIO driver silently if it's missing or older than 2.0 (needed for CPU temperatures).
Filename: "{app}\redist\PawnIO_setup.exe"; Parameters: "-install -silent"; StatusMsg: "Installing the PawnIO sensor driver..."; Flags: waituntilterminated; Check: PawnIONeeded
Filename: "{app}\{#AppExe}"; Description: "Launch HW Dash"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
// True when PawnIO is missing or older than 2.0.0 (LibreHardwareMonitor 0.9.6 needs 2.x).
function PawnIONeeded(): Boolean;
var
  Ver: String;
  Major: Integer;
begin
  Result := True;
  if RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO', 'DisplayVersion', Ver) then
  begin
    Major := StrToIntDef(Copy(Ver, 1, Pos('.', Ver + '.') - 1), 0);
    Result := Major < 2;
  end;
end;


