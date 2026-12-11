[Setup]
AppId={{ABE51E26-31CF-4587-ADE3-6F776B47EDA4}
AppName=NoteBuddy Atelier
AppVersion=0.5.0
AppPublisher=NotebookPets
DefaultDirName={localappdata}\Programs\NoteBuddy Atelier
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultGroupName=NoteBuddy Atelier
DisableProgramGroupPage=yes
OutputDir=..\Artifacts
OutputBaseFilename=NoteBuddy-Atelier-Setup
UninstallDisplayIcon={app}\NoteBuddy Atelier.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\Builds\Windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "NoteBuddy.exe,NoteBuddy_Data\*,*_BurstDebugInformation_DoNotShip*,*_BackUpThisFolder_ButDontShipItWithYourGame*"

[InstallDelete]
Type: files; Name: "{app}\NoteBuddy.exe"
#include "..\Artifacts\legacy-player-files.iss"

[Icons]
Name: "{group}\NoteBuddy Atelier"; Filename: "{app}\NoteBuddy Atelier.exe"
Name: "{group}\NoteBuddy - 성장·던전 실험실"; Filename: "{app}\NoteBuddy Atelier.exe"; Parameters: "-notebuddy-lab"

[Run]
Filename: "{app}\NoteBuddy Atelier.exe"; Description: "Play NoteBuddy Atelier"; Flags: postinstall nowait skipifsilent
