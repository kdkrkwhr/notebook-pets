#define RepoRoot AddBackslash(SourcePath) + "..\.."
#define PlayerRoot RepoRoot + "\unity\Builds\Win64"
#if !FileExists(PlayerRoot + "\NoteBuddy Atelier.exe") || !FileExists(PlayerRoot + "\UnityPlayer.dll") || !FileExists(PlayerRoot + "\NoteBuddy Atelier_Data\StreamingAssets\BuddyService.exe") || !FileExists(PlayerRoot + "\NoteBuddy Atelier_Data\StreamingAssets\BuddyRuntime\base_library.zip")
  #error Build a complete Windows x64 player before compiling its installer.
#endif
#ifndef AppVersion
  #define VersionHandle FileOpen(RepoRoot + "\VERSION")
  #if !VersionHandle
    #error Unable to read root VERSION
  #endif
  #define AppVersion Trim(FileRead(VersionHandle))
  #expr FileClose(VersionHandle)
#endif
#define ReleaseExcludes "*.pdb,*.mdb,*.dbg,*.dSYM,*.dSYM\*,*_BurstDebugInformation_DoNotShip*,*_BackUpThisFolder_ButDontShipItWithYourGame*,*.sqlite3*,\NoteBuddy.exe,\NoteBuddy_Data\*"

[Setup]
AppId={{ABE51E26-31CF-4587-ADE3-6F776B47EDA4}
AppName=NoteBuddy Atelier
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
VersionInfoProductVersion={#AppVersion}
VersionInfoTextVersion={#AppVersion}
VersionInfoProductTextVersion={#AppVersion}
AppPublisher=NotebookPets
DefaultDirName={localappdata}\Programs\NoteBuddy Atelier
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
DefaultGroupName=NoteBuddy Atelier
DisableProgramGroupPage=yes
OutputDir={#RepoRoot}\dist
OutputBaseFilename=NoteBuddy-Atelier-Setup
UninstallDisplayIcon={app}\NoteBuddy Atelier.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "korean"; MessagesFile: "compiler:Languages\Korean.isl"

[CustomMessages]
english.LabShortcut=NoteBuddy - Growth and Dungeon Lab
korean.LabShortcut=NoteBuddy - 성장·던전 실험실
english.PlayAtelier=Play NoteBuddy Atelier
korean.PlayAtelier=NoteBuddy Atelier 실행

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PlayerRoot}\*"; DestDir: "{app}"; Excludes: "{#ReleaseExcludes}"; Flags: ignoreversion recursesubdirs createallsubdirs; AfterInstall: RememberLegacyCounterpart

[Icons]
Name: "{group}\NoteBuddy Atelier"; Filename: "{app}\NoteBuddy Atelier.exe"; WorkingDir: "{app}"
Name: "{group}\{cm:LabShortcut}"; Filename: "{app}\NoteBuddy Atelier.exe"; Parameters: "-notebuddy-lab"; WorkingDir: "{app}"
Name: "{userdesktop}\NoteBuddy Atelier"; Filename: "{app}\NoteBuddy Atelier.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[InstallDelete]
Type: files; Name: "{group}\NoteBuddy - 성장·던전 실험실.lnk"; Languages: english
Type: files; Name: "{group}\NoteBuddy - Growth and Dungeon Lab.lnk"; Languages: korean

[Run]
Filename: "{app}\NoteBuddy Atelier.exe"; Description: "{cm:PlayAtelier}"; Flags: postinstall nowait skipifsilent

[Code]
var
  LegacyFiles: TStringList;

{ Only traverse ordinary entries below the selected installation. A junction in the old
  program tree may lead outside the application and must be left alone. }
function OrdinaryInstallEntry(const Path: String): Boolean;
var
  AppDir: String;
  Found: TFindRec;
begin
  Result := False;
  AppDir := ExpandConstant('{app}');
  if not SameText(Path, AppDir) then begin
    if not SameText(Copy(Path, 1, Length(AppDir) + 1), AddBackslash(AppDir)) then Exit;
    if not OrdinaryInstallEntry(ExtractFileDir(Path)) then Exit;
  end;
  if FindFirst(Path, Found) then begin
    Result := (Found.Attributes and $400) = 0;  { FILE_ATTRIBUTE_REPARSE_POINT }
    FindClose(Found);
  end;
end;

function LegacyPlayerInstalled(): Boolean;
var
  Info: String;
  Lines: TArrayOfString;
begin
  Result := False;
  Info := ExpandConstant('{app}\NoteBuddy_Data\app.info');
  if not OrdinaryInstallEntry(Info) then Exit;
  if not LoadStringsFromFile(Info, Lines) then Exit;
  if GetArrayLength(Lines) < 2 then Exit;
  Result := (Trim(Lines[0]) = 'NotebookPets') and (Trim(Lines[1]) = 'NoteBuddy Atelier');
end;

procedure RememberLegacyCounterpart;
var
  NewRoot, RelativeName: String;
begin
  if LegacyFiles = nil then Exit;
  NewRoot := AddBackslash(ExpandConstant('{app}\NoteBuddy Atelier_Data'));
  if not SameText(Copy(CurrentFilename, 1, Length(NewRoot)), NewRoot) then Exit;
  RelativeName := Copy(CurrentFilename, Length(NewRoot) + 1, Length(CurrentFilename));
  if not SameText(RelativeName, 'app.info') then
    LegacyFiles.Add(ExpandConstant('{app}\NoteBuddy_Data\') + RelativeName);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  I: Integer;
  Retired: Boolean;
begin
  if CurStep = ssInstall then begin
    if LegacyPlayerInstalled() then LegacyFiles := TStringList.Create;
  end else if (CurStep = ssPostInstall) and (LegacyFiles <> nil) then begin
    { The replacement has finished installing. Only individual files with a counterpart
      in this exact player may be retired. Preserve the old marker for retry on failure. }
    Retired := True;
    LegacyFiles.Add(ExpandConstant('{app}\NoteBuddy.exe'));
    for I := 0 to LegacyFiles.Count - 1 do begin
      if OrdinaryInstallEntry(LegacyFiles[I]) then
        if not DeleteFile(LegacyFiles[I]) then begin
          Retired := False;
          Log('Could not retire previous player file: ' + LegacyFiles[I]);
        end;
    end;
    if Retired and LegacyPlayerInstalled() then
      DeleteFile(ExpandConstant('{app}\NoteBuddy_Data\app.info'));
    LegacyFiles.Free;
  end;
end;
