; Built by installer\build.ps1, which supplies AppVersion, PublishDir and OutputDir.

#define AppName "ScreenChick"
#define AppExe "ScreenChick.exe"

[Setup]
; Upgrades find the existing install through this id, so it must never change.
AppId={{CFC88BFF-BFF3-4B95-9C85-95751FA85EC1}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=EvgLans
AppPublisherURL=https://github.com/EvgLans/ScreenChick
AppSupportURL=https://github.com/EvgLans/ScreenChick/issues
VersionInfoVersion={#AppVersion}
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\{#AppExe}
OutputDir={#OutputDir}
OutputBaseFilename=ScreenChick-Setup-{#AppVersion}
SetupIconFile=..\src\ScreenChick\app.ico
; Per-user: no admin rights, and it installs under %LOCALAPPDATA%\Programs.
PrivilegesRequired=lowest
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
Compression=lzma2/ultra64
SolidCompression=yes
ShowLanguageDialog=no
WizardStyle=modern
WizardImageFile=wizard-large.bmp
WizardSmallImageFile=wizard-small.bmp
; The running app holds this mutex. Setup asks to quit it from the tray rather than
; killing it, because shots in the strip live only in its memory.
AppMutex=Local\ScreenChick.SingleInstance

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[CustomMessages]
english.TaskAutostart=Start ScreenChick when I sign in to Windows
russian.TaskAutostart=Запускать ScreenChick при входе в Windows
english.TaskDesktop=Create a desktop icon
russian.TaskDesktop=Создать значок на рабочем столе

[Tasks]
Name: "autostart"; Description: "{cm:TaskAutostart}"
Name: "desktopicon"; Description: "{cm:TaskDesktop}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; The same value the app's own autostart setting reads and writes. An update leaves it as the user has it.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ScreenChick"; ValueData: """{app}\{#AppExe}"""; Tasks: autostart; Check: not IsUpdate

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; An update from the app's settings is silent, so nobody can tick that box. The app was running, so it starts again.
Filename: "{app}\{#AppExe}"; Flags: nowait; Check: IsUpdate

[Code]
// The app passes /UPDATE=1 when it updates itself.
function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

// The app passes its process id along with /UPDATE=1 and then closes. Setup looks for files in use within
// a tenth of a second of starting, so without this wait it would meet the app on its way out and give up.
function OpenProcess(Access: Cardinal; InheritHandle: BOOL; ProcessId: Cardinal): THandle;
  external 'OpenProcess@kernel32.dll stdcall';
function WaitForSingleObject(Handle: THandle; Milliseconds: Cardinal): Cardinal;
  external 'WaitForSingleObject@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): BOOL;
  external 'CloseHandle@kernel32.dll stdcall';

// An app running as administrator can't be waited for by process id from here, but its file tells the same:
// Windows doesn't let anyone open a running program for writing.
procedure WaitForFile(const Path: String);
var
  Attempt: Integer;
  Stream: TFileStream;
begin
  for Attempt := 1 to 150 do
  begin
    if not FileExists(Path) then Exit;
    try
      Stream := TFileStream.Create(Path, fmOpenReadWrite or fmShareExclusive);
      Stream.Free;
      Exit;
    except
      Sleep(200);
    end;
  end;
end;

function InitializeSetup: Boolean;
var
  App: THandle;
begin
  if IsUpdate then
  begin
    App := OpenProcess($100000 { SYNCHRONIZE }, False, StrToIntDef(ExpandConstant('{param:WAITPID|0}'), 0));
    if App <> 0 then
    begin
      WaitForSingleObject(App, 30000);
      CloseHandle(App);
    end;
    WaitForFile(ExpandConstant('{param:WAITEXE|}'));
  end;
  Result := True;
end;
// Autostart may have been turned on in the app's settings, so this can't depend on the install task.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\Microsoft\Windows\CurrentVersion\Run', 'ScreenChick');
end;
