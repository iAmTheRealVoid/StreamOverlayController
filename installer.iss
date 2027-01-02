#define MyAppVersion "1.0.6"

[Setup]
AppId={{8E4F2A1B-9C3D-4E5F-A1B2-C3D4E5F60718}
AppName=Stream Overlay Controller
AppVersion={#MyAppVersion}
AppVerName=Stream Overlay Controller v{#MyAppVersion}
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
OutputBaseFilename=StreamOverlayController-Setup-v{#MyAppVersion}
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

[CustomMessages]
hungarian.RemoveUserDataPrompt=Szeretnéd törölni a mentett beállításokat, az elrendezést és a TikTok bejelentkezési adatokat is (%AppData%\StreamOverlayController)?
english.RemoveUserDataPrompt=Do you also want to delete saved settings, layout, and TikTok login data (%AppData%\StreamOverlayController)?
german.RemoveUserDataPrompt=Möchtest du auch gespeicherte Einstellungen, das Layout und TikTok-Anmeldedaten (%AppData%\StreamOverlayController) löschen?

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "StreamOverlayController\bin\Release\net10.0-windows\publish\win-x64\*"; DestDir: "{app}"; Excludes: "*.log,settings.json,layout.json,game-actions.json,logs\*,WebView2_TikTokLogin\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\Stream Overlay Controller"; Filename: "{app}\StreamOverlayController.exe"
Name: "{autodesktop}\Stream Overlay Controller"; Filename: "{app}\StreamOverlayController.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\StreamOverlayController.exe"; Description: "{cm:LaunchProgram,Stream Overlay Controller}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  UserDataDir: string;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    UserDataDir := ExpandConstant('{userappdata}\StreamOverlayController');
    if DirExists(UserDataDir) then
    begin
      if MsgBox(CustomMessage('RemoveUserDataPrompt'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      begin
        DelTree(UserDataDir, True, True, True);
      end;
    end;
  end;
end;