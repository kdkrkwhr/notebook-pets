[Setup]
AppId={{ABE51E26-31CF-4587-ADE3-6F776B47EDA4}
AppName=NoteBuddy Atelier
AppVersion=0.4.0
AppPublisher=NotebookPets
DefaultDirName={localappdata}\Programs\NoteBuddy Atelier
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultGroupName=NoteBuddy Atelier
DisableProgramGroupPage=yes
OutputDir=..\Artifacts
OutputBaseFilename=NoteBuddy-Atelier-Setup
UninstallDisplayIcon={app}\NoteBuddy.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Files]
Source: "..\Builds\Windows\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*_BurstDebugInformation_DoNotShip*,*_BackUpThisFolder_ButDontShipItWithYourGame*"

[Icons]
Name: "{group}\NoteBuddy Atelier"; Filename: "{app}\NoteBuddy.exe"
Name: "{group}\NoteBuddy - 성장·던전 실험실"; Filename: "{app}\NoteBuddy.exe"; Parameters: "-notebuddy-lab"

[Run]
Filename: "{app}\NoteBuddy.exe"; Description: "Play NoteBuddy Atelier"; Flags: postinstall nowait skipifsilent
