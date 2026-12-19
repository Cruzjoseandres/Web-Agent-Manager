; Script de Inno Setup para generar un instalador único de TOTVS WebAgent Manager
; Uso recomendado: .\build-installer.ps1 [-IncludeVersions]

#ifndef AppVersion
  #define AppVersion "1.0.5"
#endif

#ifndef OutputBaseName
  #ifdef IncludeVersions
    #define OutputBaseName "WebAgentManager-Full-Setup"
  #else
    #define OutputBaseName "WebAgentManager-Setup"
  #endif
#endif

[Setup]
AppId={{D4A1C5B8-7E3F-4A92-8D1E-5F6B7C8D9E0A}
AppName=TOTVS WebAgent Manager
AppVersion={#AppVersion}
AppPublisher=TOTVS Protheus Community
DefaultDirName={localappdata}\Programs\WebAgentManager
DefaultGroupName=WebAgent Manager
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename={#OutputBaseName}
SetupIconFile=app.ico
UninstallDisplayIcon={app}\WebAgentManager.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ChangesAssociations=yes

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktopicon"; Description: "Crear acceso directo en el Escritorio"; GroupDescription: "Accesos directos:"; Flags: checkedonce

[InstallDelete]
; Limpiar archivos heredados de instalaciones antiguas basadas en PowerShell/.bat
Type: filesandordirs; Name: "{app}\src"
Type: files; Name: "{app}\Abrir WebAgent Manager.bat"
Type: files; Name: "{app}\Iniciar.vbs"
Type: files; Name: "{app}\app-1.*.ico"

[Files]
Source: "WebAgentManager.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "app.ico"; DestDir: "{app}"; DestName: "app-icon.ico"; Flags: ignoreversion
Source: "tools\7z.exe"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "tools\7z.dll"; DestDir: "{app}\tools"; Flags: ignoreversion
Source: "config\clientes.json"; DestDir: "{app}\config"; Flags: onlyifdoesntexist skipifsourcedoesntexist
#ifdef IncludeVersions
Source: "versions\*"; DestDir: "{app}\versions"; Flags: ignoreversion recursesubdirs createallsubdirs
#endif

[Registry]
; Asegura que al desinstalar desde Windows también se elimine el protocolo web-agent:
Root: HKCU; Subkey: "Software\Classes\web-agent"; Flags: uninsdeletekey

[Icons]
Name: "{group}\WebAgent Manager"; Filename: "{app}\WebAgentManager.exe"; IconFilename: "{app}\app-icon.ico"
Name: "{group}\Desinstalar WebAgent Manager"; Filename: "{uninstallexe}"
Name: "{autodesktop}\WebAgent Manager"; Filename: "{app}\WebAgentManager.exe"; IconFilename: "{app}\app-icon.ico"; Tasks: desktopicon
Name: "{autodesktop}\WebAgent Manager"; Filename: "{app}\WebAgentManager.exe"; IconFilename: "{app}\app-icon.ico"; Check: ShouldRefreshDesktopIcon

[Run]
Filename: "{sys}\ie4uinit.exe"; Parameters: "-show"; Flags: runhidden skipifdoesntexist
Filename: "{app}\WebAgentManager.exe"; Description: "Abrir TOTVS WebAgent Manager al finalizar"; Flags: nowait postinstall skipifsilent
Filename: "{app}\WebAgentManager.exe"; Flags: nowait skipifnotsilent

[UninstallRun]
Filename: "taskkill"; Parameters: "/f /im web-agent.exe"; Flags: runhidden; RunOnceId: "KillWebAgent"
Filename: "taskkill"; Parameters: "/f /im WebAgentManager.exe"; Flags: runhidden; RunOnceId: "KillWebAgentManager"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\tools"
Type: filesandordirs; Name: "{app}\src"
Type: files; Name: "{app}\crash.log"

[Code]
function ShouldRefreshDesktopIcon: Boolean;
begin
  Result := FileExists(ExpandConstant('{autodesktop}\WebAgent Manager.lnk'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  MsgRes: Integer;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    if DirExists(ExpandConstant('{app}\config')) or DirExists(ExpandConstant('{app}\versions')) then
    begin
      if not UninstallSilent() then
      begin
        MsgRes := MsgBox(
          '¿Deseas eliminar también tu configuración (clientes.json) y las versiones extraídas de WebAgent?',
          mbConfirmation, MB_YESNO);
        if MsgRes = IDYES then
        begin
          DelTree(ExpandConstant('{app}'), True, True, True);
        end;
      end;
    end
    else
    begin
      DelTree(ExpandConstant('{app}'), True, True, True);
    end;
  end;
end;
