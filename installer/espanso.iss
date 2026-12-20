; Installer of espanso with the Windows UI. Built by scripts/build-installer.ps1, which defines:
; AppVersion, EspansoVersion, Platform, Architectures, SourceDir and OutputDir.

#define AppExe "espansod.exe"

[Setup]
; Not the AppId of the official installer, which is uninstalled in PrepareToInstall.
AppId={{8C0F5B6E-3D52-4B0B-9A57-6E1D0C7B42F9}
AppName=Espanso
AppVersion={#AppVersion}
AppVerName=Espanso {#EspansoVersion} (Windows UI {#AppVersion})
AppPublisher=The espanso developers
AppPublisherURL=https://espanso.org/
AppSupportURL=https://github.com/espanso/espanso-win/issues
AppUpdatesURL=https://github.com/espanso/espanso-win/releases
VersionInfoVersion={#AppVersion}
; The same folder as the official installer. In lowercase because espanso looks for "espanso" in the
; PATH, with that case, to know if its wizard has to offer adding it.
DefaultDirName={autopf}\espanso
DisableProgramGroupPage=yes
LicenseFile=..\LICENSE
PrivilegesRequired=lowest
MinVersion=10.0.17763
ArchitecturesAllowed={#Architectures}
ArchitecturesInstallIn64BitMode={#Architectures}
ChangesEnvironment=yes
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\Espanso.UI\Assets\logo.ico
UninstallDisplayIcon={app}\{#AppExe}
OutputDir={#OutputDir}
OutputBaseFilename=Espanso-Win-UI-Installer-{#Platform}

[Tasks]
Name: path; Description: "Add the espanso command to the PATH"

[Files]
Source: "{#SourceDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
; The id is the one that espanso uses in its notifications.
Name: "{autoprograms}\Espanso"; Filename: "{app}\{#AppExe}"; Parameters: "launcher"; AppUserModelID: "{{5E3B6C0F-1A4D-45C4-8872-D8174702101A}"
Name: "{autoprograms}\Espanso Settings"; Filename: "{app}\espanso-ui.exe"

[Run]
; The first time, the wizard of espanso offers to start it with Windows. After that, the choice is kept.
Filename: "{app}\{#AppExe}"; Parameters: "service register"; Flags: runhidden; Check: IsAutoStartBroken
Filename: "{app}\{#AppExe}"; Parameters: "launcher"; Description: "{cm:LaunchProgram,Espanso}"; Flags: nowait postinstall skipifsilent
Filename: "{app}\{#AppExe}"; Parameters: "launcher"; Flags: nowait skipifnotsilent; Check: WasRunning
; The updater of the UI closes it, and asks to open it again.
Filename: "{app}\espanso-ui.exe"; Flags: nowait skipifnotsilent; Check: HasToOpenUi

[Code]
const
  OfficialKey = 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{0E3D83CE-A644-4E0E-8487-657C7ECF6BF9}_is1';

var
  EspansoWasRunning: Boolean;
  OfficialDir: String;

function WasRunning: Boolean;
begin
  Result := EspansoWasRunning;
end;

function HasToOpenUi: Boolean;
begin
  Result := ExpandConstant('{param:OPENUI|0}') = '1';
end;

function IsSameDir(A, B: String): Boolean;
begin
  Result := (A <> '') and (CompareText(RemoveBackslashUnlessRoot(A), RemoveBackslashUnlessRoot(B)) = 0);
end;

{ Windows locks running executables. Only the ones in the folder are ended, because there can be other
  copies of espanso, like a portable one. Returns false if some are still running. }
function StopEspanso(Dir: String): Boolean;
var
  Locator, Service, Processes, Process, Path: Variant;
  Attempt, I: Integer;
begin
  Result := False;
  Locator := CreateOleObject('WbemScripting.SWbemLocator');
  Service := Locator.ConnectServer('.', 'root\CIMV2');
  for Attempt := 1 to 40 do
  begin
    Result := True;
    Processes := Service.ExecQuery('SELECT * FROM Win32_Process WHERE Name = "espansod.exe" OR Name = "espanso.exe" OR Name = "espanso-ui.exe"');
    for I := 0 to Processes.Count - 1 do
    begin
      try
        Process := Processes.ItemIndex(I);
        Path := Process.ExecutablePath;
        if not VarIsNull(Path) and IsSameDir(ExtractFileDir(Path), Dir) then
        begin
          Result := False;
          if CompareText(ExtractFileName(Path), 'espanso-ui.exe') <> 0 then
            EspansoWasRunning := True;
          Log('Ending ' + Path);
          Process.Terminate();
        end;
      except
        Log('Unable to end a process, it probably ended by itself: ' + GetExceptionMessage);
      end;
    end;
    if Result then
      Exit;
    { Check again, because the daemon and the worker can restart each other. }
    Sleep(250);
  end;
end;

{ Its uninstaller doesn't touch the configuration, what starts with Windows, or the PATH.
  Returns an error message, or an empty string. }
function UninstallOfficial: String;
var
  Uninstaller: String;
  ExitCode, Attempt: Integer;
begin
  Result := '';
  if not RegQueryStringValue(HKCU, OfficialKey, 'UninstallString', Uninstaller) then
    Exit;

  Uninstaller := RemoveQuotes(Uninstaller);
  OfficialDir := ExtractFileDir(Uninstaller);
  if not FileExists(Uninstaller) then
  begin
    Log('The uninstaller of the official espanso is missing: ' + Uninstaller);
    RegDeleteKeyIncludingSubkeys(HKCU, OfficialKey);
    Exit;
  end;

  if not StopEspanso(OfficialDir) then
  begin
    Result := 'Espanso is running and can''t be stopped. Exit it from its tray icon, and try again.';
    Exit;
  end;

  Log('Uninstalling the official espanso: ' + Uninstaller);
  if not Exec(Uninstaller, '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
    Result := SysErrorMessage(ExitCode)
  else if ExitCode <> 0 then
    Result := Format('exit code %d', [ExitCode]);

  { It deletes itself after it returns, and the new one has the same name. }
  for Attempt := 1 to 40 do
  begin
    if (Result <> '') or not FileExists(Uninstaller) then
      Break;
    Sleep(250);
  end;

  if (Result = '') and RegKeyExists(HKCU, OfficialKey) then
    Result := 'it is still installed';
  if Result <> '' then
    Result := 'The installed espanso couldn''t be uninstalled (' + Result + '). Uninstall it from the settings of Windows, and try again. Your configuration is kept.';
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if StopEspanso(ExpandConstant('{app}')) then
    Result := UninstallOfficial
  else
    Result := 'Espanso is running and can''t be stopped. Exit it from its tray icon, and try again.';
end;

{ Not done with "espanso env-path", which changes the type of the value, so that other entries with
  variables like %USERPROFILE% stop working. }
procedure UpdatePath(DirToRemove, DirToAdd: String);
var
  OldPath, NewPath, Rest, Entry: String;
  Separator: Integer;
  IsAdded, IsFirst, IsChanged: Boolean;
begin
  OldPath := '';
  if not RegQueryStringValue(HKCU, 'Environment', 'Path', OldPath) and RegValueExists(HKCU, 'Environment', 'Path') then
  begin
    Log('Unable to read the PATH, so it is not changed');
    Exit;
  end;

  NewPath := '';
  Rest := OldPath;
  IsAdded := DirToAdd = '';
  IsFirst := True;
  IsChanged := False;
  while Rest <> '' do
  begin
    Separator := Pos(';', Rest);
    if Separator = 0 then
      Separator := Length(Rest) + 1;
    Entry := Copy(Rest, 1, Separator - 1);
    Delete(Rest, 1, Separator);

    if IsSameDir(Entry, DirToAdd) then
      IsAdded := True
    else if IsSameDir(Entry, DirToRemove) then
    begin
      IsChanged := True;
      Continue;
    end;

    if not IsFirst then
      NewPath := NewPath + ';';
    NewPath := NewPath + Entry;
    IsFirst := False;
  end;

  if not IsAdded then
  begin
    if NewPath <> '' then
      NewPath := NewPath + ';';
    NewPath := NewPath + DirToAdd;
    IsChanged := True;
  end;

  if IsChanged and not RegWriteExpandStringValue(HKCU, 'Environment', 'Path', NewPath) then
    Log('Unable to write the PATH');
end;

function GetAutoStartTarget: String;
var
  Shortcut: String;
  Shell, Link: Variant;
begin
  Result := '';
  Shortcut := ExpandConstant('{userstartup}\espanso.lnk');
  if FileExists(Shortcut) then
  begin
    try
      Shell := CreateOleObject('WScript.Shell');
      Link := Shell.CreateShortcut(Shortcut);
      Result := Link.TargetPath;
    except
      Log('Unable to read ' + Shortcut + ': ' + GetExceptionMessage);
    end;
  end;
end;

{ True if what starts with Windows was an espanso that isn't there anymore. }
function IsAutoStartBroken: Boolean;
var
  Target: String;
begin
  Target := GetAutoStartTarget;
  Result := (Target <> '') and not FileExists(Target);
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Dir, OldDir: String;
begin
  if CurStep = ssPostInstall then
  begin
    Dir := '';
    if WizardIsTaskSelected('path') then
      Dir := ExpandConstant('{app}');
    OldDir := OfficialDir;
    if IsSameDir(OldDir, ExpandConstant('{app}')) then
      OldDir := '';
    UpdatePath(OldDir, Dir);
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Dir: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    Dir := ExpandConstant('{app}');
    if not StopEspanso(Dir) then
      Log('Some processes are still running');
    if IsSameDir(ExtractFileDir(GetAutoStartTarget), Dir) then
      DeleteFile(ExpandConstant('{userstartup}\espanso.lnk'));
    UpdatePath(Dir, '');
  end;
end;
