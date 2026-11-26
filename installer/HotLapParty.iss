#ifndef Payload
  #define Payload "..\dist\single-file\HotLapParty.exe"
#endif
#ifndef Version
  #define Version "0.1.0"
#endif
[Setup]
AppId={{8D5C6C1D-62C4-4F2A-9F06-9D4B5D9D0A11}
AppName=Hot Lap Party
AppVersion={#Version}
AppPublisher=Focus Sim Racing
AppCopyright=Copyright (c) 2026 WCC Inc. d/b/a Focus Sim Racing
AppPublisherURL=https://focussimracing.com
DefaultDirName={localappdata}\Programs\Hot Lap Party
DefaultGroupName=Hot Lap Party
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist\installer
OutputBaseFilename=HotLapParty-Setup-v{#Version}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\assets\HotLapParty.ico
UninstallDisplayIcon={app}\HotLapParty.ico
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"
[Files]
Source: "{#Payload}"; DestDir: "{app}"; DestName: "HotLapParty.exe"; Flags: ignoreversion
Source: "..\assets\HotLapParty.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\licenses\*.txt"; DestDir: "{app}\licenses"; Flags: ignoreversion
[Icons]
Name: "{userprograms}\Hot Lap Party"; Filename: "{app}\HotLapParty.exe"; WorkingDir: "{app}"; IconFilename: "{app}\HotLapParty.ico"
Name: "{userdesktop}\Hot Lap Party"; Filename: "{app}\HotLapParty.exe"; WorkingDir: "{app}"; IconFilename: "{app}\HotLapParty.ico"; Tasks: desktopicon
[Run]
Filename: "{app}\HotLapParty.exe"; Description: "Launch Hot Lap Party"; Flags: nowait postinstall skipifsilent
