; HW Dash installer (Inno Setup)
#define AppName "HW Dash"
#define AppVersion "1.0.0"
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

[Icons]
Name: "{autoprograms}\HW Dash"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\HW Dash"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "Launch HW Dash"; Flags: nowait postinstall skipifsilent runasoriginaluser



