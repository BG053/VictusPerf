; Instalador do VictusPerf (Inno Setup 6).
; Compilar:  ISCC.exe /DAppVersion=1.2.0 installer\VictusPerf.iss   (o GitHub Actions faz isso sozinho)

#ifndef AppVersion
  #define AppVersion "1.2.0"
#endif

[Setup]
AppId={{8D1F0C64-5B7A-4E0F-9B37-2F1C7A0E5B11}
AppName=VictusPerf
AppVersion={#AppVersion}
AppVerName=VictusPerf {#AppVersion}
AppPublisher=BG053
AppPublisherURL=https://github.com/BG053/VictusPerf
AppSupportURL=https://github.com/BG053/VictusPerf/issues
AppUpdatesURL=https://github.com/BG053/VictusPerf/releases
AppCopyright=© 2026 BG053
VersionInfoVersion={#AppVersion}
DefaultDirName={autopf}\VictusPerf
DisableProgramGroupPage=yes
DisableDirPage=auto
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=Output
OutputBaseFilename=VictusPerf-Setup-{#AppVersion}
SetupIconFile=..\icon.ico
UninstallDisplayIcon={app}\VictusPerf.exe
UninstallDisplayName=VictusPerf
LicenseFile=..\LICENSE
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"
Name: "autostart"; Description: "Iniciar com o Windows (fica na bandeja, perto do relógio)"; GroupDescription: "Inicialização:"

[Files]
Source: "..\VictusPerf.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\VictusPerf.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; Os atalhos rodam a tarefa agendada elevada: o app abre sem o aviso do UAC
Name: "{autoprograms}\VictusPerf"; Filename: "{sys}\schtasks.exe"; Parameters: "/run /tn VictusPerf-Abrir"; IconFilename: "{app}\VictusPerf.exe"; Comment: "Controle de desempenho"; Flags: runminimized
Name: "{autodesktop}\VictusPerf"; Filename: "{sys}\schtasks.exe"; Parameters: "/run /tn VictusPerf-Abrir"; IconFilename: "{app}\VictusPerf.exe"; Comment: "Controle de desempenho"; Flags: runminimized; Tasks: desktopicon

[Run]
Filename: "{app}\VictusPerf.exe"; Parameters: "--install"; Flags: runhidden waituntilterminated
Filename: "{app}\VictusPerf.exe"; Parameters: "--autostart on"; Flags: runhidden waituntilterminated; Tasks: autostart
; abre o app no fim (tambem na atualizacao silenciosa feita pelo proprio app)
Filename: "{sys}\schtasks.exe"; Parameters: "/run /tn VictusPerf-Abrir"; Description: "Abrir o VictusPerf agora"; Flags: postinstall nowait runhidden

[UninstallRun]
Filename: "{sys}\taskkill.exe"; Parameters: "/F /IM VictusPerf.exe"; Flags: runhidden waituntilterminated; RunOnceId: "Fechar"
Filename: "{app}\VictusPerf.exe"; Parameters: "--cleanup"; Flags: runhidden waituntilterminated; RunOnceId: "Limpar"

[UninstallDelete]
Type: filesandordirs; Name: "{userappdata}\VictusPerf"

[Code]
// Fecha o app aberto antes de substituir os arquivos (instalacao por cima / atualizacao)
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM VictusPerf.exe', '', SW_HIDE, ewWaitUntilTerminated, Code);
  Sleep(500);
  Result := '';
end;
