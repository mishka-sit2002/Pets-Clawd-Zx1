#ifndef MyAppVersion
  #define MyAppVersion "0.2.5"
#endif
#ifndef MyArch
  #define MyArch "x64"
#endif
#define MyAppName "Clawd"
#define MyAppExe "Clawd.exe"

[Setup]
AppId={{B2B96600-ABA8-4745-825D-CE1E1B0D650A}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=Zx1
DefaultDirName={autopf}\{#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\dist
#if MyArch == "x86"
OutputBaseFilename=Clawd-Setup-{#MyAppVersion}-x86
#else
OutputBaseFilename=Clawd-Setup-{#MyAppVersion}
#endif
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\src\Clawd\Assets\clawd.ico
UninstallDisplayIcon={app}\{#MyAppExe}
AppMutex=Clawd.SingleInstance
#if MyArch != "x86"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif

[Languages]
#if FileExists(CompilerPath + "Languages\Russian.isl")
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
#endif
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
english.AutostartDesc=Start Clawd when Windows starts
english.GroupExtra=Additional options:
english.RunClawdDesc=Launch Clawd
russian.AutostartDesc=Запускать вместе с Windows
russian.GroupExtra=Дополнительно:
russian.RunClawdDesc=Запустить Clawd

[Tasks]
Name: "autostart"; Description: "{cm:AutostartDesc}"; GroupDescription: "{cm:GroupExtra}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExe}"

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Clawd"; ValueData: """{app}\{#MyAppExe}"""; Tasks: autostart; Flags: uninsdeletevalue

[Run]
Filename: "{app}\{#MyAppExe}"; Description: "{cm:RunClawdDesc}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /F /IM {#MyAppExe}"; Flags: runhidden; RunOnceId: "KillClawd"
