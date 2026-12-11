#define AppName "Ishida Maps Monitor"
#define AppVersion "2.2.1"
[Setup]
AppId={{65CF9DCC-71FB-49F2-8311-14F671F7494F}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Ishida
VersionInfoVersion=2.2.1.0
VersionInfoDescription=Ishida Maps Monitor — Instalador
VersionInfoCompany=Ishida
DefaultDirName={autopf}\Ishida Maps Monitor
UsePreviousAppDir=no
DefaultGroupName=Ishida Maps Monitor
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=IshidaMapsMonitor_Setup
SetupIconFile=..\assets\IshidaMapsMonitor.ico
UninstallDisplayIcon={app}\IshidaMapsMonitor.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
MinVersion=6.1sp1
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
CloseApplications=yes
AppMutex=Local\IshidaMapsMonitor_v1
[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; Flags: unchecked
Name: "startup"; Description: "Iniciar com Windows"; Flags: unchecked
[Files]
Source: "..\dist\IshidaMapsMonitor.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{autoprograms}\Ishida Maps Monitor"; Filename: "{app}\IshidaMapsMonitor.exe"
Name: "{autodesktop}\Ishida Maps Monitor"; Filename: "{app}\IshidaMapsMonitor.exe"; Tasks: desktopicon
[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "IshidaMapsMonitor"; ValueData: """{app}\IshidaMapsMonitor.exe"" --startup"; Tasks: startup; Flags: uninsdeletevalue
[Run]
Filename: "{app}\IshidaMapsMonitor.exe"; Description: "Abrir Ishida Maps Monitor"; Flags: nowait postinstall skipifsilent
[Code]
function InitializeSetup(): Boolean;
var Release: Cardinal;
begin
  Result := RegQueryDWordValue(HKLM32, 'SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full', 'Release', Release) and (Release >= 528040);
  if not Result then
    MsgBox('Este programa precisa do Microsoft .NET Framework 4.8. Instale-o antes de executar este instalador. No Windows 7, é necessário o SP1 e atualizações TLS 1.2.', mbError, MB_OK);
end;
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run','IshidaMapsMonitor');
end;
