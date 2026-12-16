[Setup]
AppId={{8E4F2A1B-9C3D-4E5F-A1B2-C3D4E5F60718}
AppName=Stream Overlay Controller
AppVersion=1.0.0
AppVerName=Stream Overlay Controller v1.0.0
AppPublisher=Void
AppPublisherURL=https://github.com/iAmTheRealVoid/StreamOverlayController
AppSupportURL=https://github.com/iAmTheRealVoid/StreamOverlayController
AppUpdatesURL=https://github.com/iAmTheRealVoid/StreamOverlayController
DefaultDirName={autopf}\Stream Overlay Controller
DefaultGroupName=Stream Overlay Controller
AllowNoIcons=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=InstallerOutput
OutputBaseFilename=StreamOverlayController-Setup-v1.0.0
Compression=lzma2/ultra64
SolidCompression=yes

; Modern Windows 10/11 + Dark Mode kinézet
WizardStyle=modern dark
WizardResizable=no
DisableWelcomePage=no
DisableProgramGroupPage=yes

; Frissítéskor és eltávolításkor futó példányok kezelése
CloseApplications=yes
CloseApplicationsFilter=*.exe
RestartApplications=yes

; Saját ikon a telepítőhöz és az eltávolítóhoz
SetupIconFile=StreamOverlayController\app.ico
UninstallDisplayIcon={app}\StreamOverlayController.exe

[Languages]
Name: "hungarian"; MessagesFile: "compiler:Languages\Hungarian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "StreamOverlayController\bin\Release\net10.0-windows\publish\win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Stream Overlay Controller"; Filename: "{app}\StreamOverlayController.exe"
Name: "{autodesktop}\Stream Overlay Controller"; Filename: "{app}\StreamOverlayController.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\StreamOverlayController.exe"; Description: "{cm:LaunchProgram,Stream Overlay Controller}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"