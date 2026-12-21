; Windows installer. Built by scripts\release-pc.ps1, which passes AppVersion and Source.
; Installs for the signed-in user only, so no administrator approval is needed.
; /DTestBuild makes a separate copy that can be installed and removed beside a real one.

#ifndef AppVersion
  #error Pass /DAppVersion=1.2.3
#endif
#ifndef Source
  #define Source "..\release\QuickStarts"
#endif
#ifdef TestBuild
  #define Name "Quick Starts installer test"
  #define Id "{{6E2B0C14-0F5A-4A8E-9D1B-2C7A5E9F0B77}"
#else
  #define Name "Quick Starts"
  #define Id "{{B3A1F6D2-7C4E-4F0A-8E59-1D2C6A9B4E10}"
#endif

[Setup]
; AppId must never change: it is how an update finds the installed copy.
AppId={#Id}
AppName={#Name}
AppVersion={#AppVersion}
AppVerName={#Name} {#AppVersion}
AppPublisher=tmesto
AppCopyright=© tmesto
VersionInfoVersion={#AppVersion}
VersionInfoCompany=tmesto
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\{#Name}
DisableProgramGroupPage=yes
DisableDirPage=auto
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
SetupIconFile=..\pc\app.ico
UninstallDisplayIcon={app}\QuickStarts.exe
OutputDir=..\release
OutputBaseFilename=QuickStarts-{#AppVersion}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
#ifndef TestBuild
; The background program holds this mutex: setup and uninstall ask for it to be closed first.
AppMutex=QuickStarts.Background
#endif

[Tasks]
Name: startup; Description: "Start Quick Starts when I sign in (the phone needs it running)"; Flags: checkedonce

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Excludes: "READ ME FIRST.txt"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\{#Name}"; Filename: "{app}\QuickStarts.Manager.exe"

[Registry]
; The same value the Settings page writes, so the switch there shows the truth.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "QuickStarts"; ValueData: """{app}\QuickStarts.exe"""; Tasks: startup

[Run]
Filename: "{app}\QuickStarts.exe"; Description: "Start Quick Starts now"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Command, Data: String;
begin
  if Step <> usPostUninstall then exit;
  // Remove the sign-in entry only if it starts this copy; it may have been switched on in Settings.
  if RegQueryStringValue(HKCU, RunKey, 'QuickStarts', Command) then
    if Pos(Lowercase(ExpandConstant('{app}\')), Lowercase(Command)) > 0 then
      RegDeleteValue(HKCU, RunKey, 'QuickStarts');
  Data := ExpandConstant('{localappdata}\QuickStarts');
  // Kept unless asked for, so that reinstalling does not mean pairing again. A silent uninstall keeps it.
  if (not UninstallSilent) and DirExists(Data) then
    if MsgBox('Also delete your Quick Starts settings, custom apps, groups and paired phones?', mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
      DelTree(Data, True, True, True);
end;
