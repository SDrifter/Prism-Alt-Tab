[Setup]
AppId=PrismAltTab
AppName=Prism Alt+Tab
AppVersion={#AppVersion}
AppPublisher=SDrifter
AppPublisherURL=https://github.com/SDrifter/Prism-Alt-Tab
AppSupportURL=https://github.com/SDrifter/Prism-Alt-Tab/issues
AppUpdatesURL=https://github.com/SDrifter/Prism-Alt-Tab/releases/latest
VersionInfoVersion={#AppVersion}
VersionInfoDescription=Prism Alt+Tab Setup
VersionInfoCompany=SDrifter
VersionInfoProductName=Prism Alt+Tab
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.22000
DefaultDirName={localappdata}\PrismAltTab
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=yes
DisableReadyPage=yes
WizardStyle=modern
SetupMutex=Local\Prism.AltTab.Install
CloseApplications=no
RestartApplications=no
UsePreviousTasks=yes
UninstallDisplayIcon={app}\PrismAltTab.exe
UninstallDisplayName=Prism Alt+Tab
OutputBaseFilename=Prism-Alt-Tab-Setup-x64
Compression=lzma2
SolidCompression=yes
#ifdef AppIcon
SetupIconFile={#AppIcon}
#endif

[Messages]
WizardSelectTasks=Install Prism Alt+Tab
SelectTasksDesc=Choose when Prism starts.
SelectTasksLabel2=Prism will be available from your Start menu. While it runs, Alt+Tab opens your custom window switcher.
FinishedLabel=Prism Alt+Tab is ready. Hold Alt and press Tab to try it. Use the tray menu to pause the switcher or exit.

[Tasks]
Name: "startup"; Description: "Start Prism Alt+Tab when I sign in"

[Files]
Source: "{#Payload}\PrismAltTab.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; DestName: "NOTICE.txt"; Flags: ignoreversion

[InstallDelete]
; Remove our previous startup shortcut when opting out on an update.
Type: files; Name: "{userstartup}\Prism Alt+Tab.lnk"; Tasks: not startup

[Icons]
Name: "{userprograms}\Prism Alt+Tab"; Filename: "{app}\PrismAltTab.exe"; WorkingDir: "{app}"; Parameters: "--settings"
Name: "{userstartup}\Prism Alt+Tab"; Filename: "{app}\PrismAltTab.exe"; WorkingDir: "{app}"; Parameters: "--startup"; Tasks: startup

[Run]
Filename: "{app}\PrismAltTab.exe"; WorkingDir: "{app}"; Parameters: "--settings"; Description: "Open Prism Alt+Tab settings"; Flags: postinstall nowait skipifsilent

[Code]
function OpenEvent(Access: Cardinal; Inherit: Boolean; Name: String): THandle;
  external 'OpenEventW@kernel32.dll stdcall';
function SignalEvent(EventHandle: THandle): Boolean;
  external 'SetEvent@kernel32.dll stdcall';
function CloseHandle(Handle: THandle): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function CanUpdateLink(Path: String): Boolean;
var
  Shell, Link: Variant;
begin
  Result := True;
  if not FileExists(Path) then Exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Link := Shell.CreateShortcut(Path);
    Result := CompareText(Link.TargetPath, ExpandConstant('{app}\PrismAltTab.exe')) = 0;
  except
    Result := False;
  end;
end;

function ClosePrism: Boolean;
var
  Signal: THandle;
  Attempt: Integer;
begin
  { The tray app listens to a per-session exit event. Wait until it releases
    the keyboard hook and its instance mutex before replacing its executable. }
  Result := not CheckForMutexes('Local\Prism.AltTab.Owner');
  if Result then Exit;
  Signal := OpenEvent(2, False, 'Local\Prism.AltTab.Exit');
  if Signal = 0 then Exit;
  try
    if not SignalEvent(Signal) then Exit;
  finally
    CloseHandle(Signal);
  end;
  for Attempt := 1 to 100 do
  begin
    Sleep(50);
    if not CheckForMutexes('Local\Prism.AltTab.Owner') then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CanUpdateLink(ExpandConstant('{userprograms}\Prism Alt+Tab.lnk')) or
     not CanUpdateLink(ExpandConstant('{userstartup}\Prism Alt+Tab.lnk')) then
    Result := 'A shortcut named Prism Alt+Tab belongs to another program. Rename it and try again.'
  else if not ClosePrism then
    Result := 'Choose Exit in the Prism Alt+Tab tray menu and try again.';
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
begin
  if Step = usUninstall then
    if not ClosePrism then
      RaiseException('Choose Exit in the Prism Alt+Tab tray menu and try again.');
end;
