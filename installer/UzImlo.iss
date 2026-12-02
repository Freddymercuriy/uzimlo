; UzImlo — per-user installer (F-13, F-21). No administrator rights: installs under
; %LOCALAPPDATA%\Programs\UzImlo, Start menu entry, optional desktop icon, uninstaller.
; Build: iscc /DAppVersion=1.0.0 /DSourceDir=<publish folder> installer\UzImlo.iss
; The user's files in %APPDATA%\UzImlo (personal dictionary, settings) are kept on uninstall.

#define AppName "UzImlo"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\artifacts\stage\win-x64\UzImlo"
#endif
#ifndef OutputDir
  #define OutputDir "..\artifacts\dist"
#endif

[Setup]
AppId={{4B1F2E3A-9C5D-4E7F-8A21-6D3C0B9E1F52}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppName}
AppComments=Spell checker for Uzbek (Cyrillic, Latin 1995, Latin 2026). Works offline.
VersionInfoVersion={#AppVersion}
VersionInfoDescription={#AppName} Setup
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir={#OutputDir}
OutputBaseFilename=UzImlo-Setup-{#AppVersion}
SetupIconFile=..\src\UzImlo.App\Assets\uzimlo.ico
WizardSmallImageFile=wizard-small-55.bmp,wizard-small-110.bmp
UninstallDisplayIcon={app}\UzImlo.exe
UninstallDisplayName={#AppName} {#AppVersion}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "portable.txt,UserData\*"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\UzImlo.exe"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\UzImlo.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\UzImlo.exe"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
