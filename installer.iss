; Inno Setup script for MQTT 喊人 (standalone build)
; Build: ISCC.exe installer.iss
; Output: installer\MqttCaller-Setup-<version>.exe

#define MyAppName "MQTT 喊人"
#define MyAppVersion "1.2.0"
#define MyAppPublisher "shenglihalisen"
#define MyAppExeName "MqttCaller.exe"

[Setup]
; Fixed AppId: keeps upgrades and uninstall entries tied to the same app.
AppId={{8F3A2C1D-7B4E-4A9F-9C2D-5E6F7A8B9C0D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\MqttCaller
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; Per-user install: no administrator prompt, works on school PCs.
PrivilegesRequired=lowest
OutputDir=installer
OutputBaseFilename=MqttCaller-Setup-{#MyAppVersion}
SetupIconFile=Assets\icon.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
; Ask the user to close the running app instead of failing silently.
CloseApplications=yes
RestartApplications=no
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "chs"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务："; Flags: checkedonce
Name: "autostart"; Description: "开机时自动启动（推荐，教室电脑建议勾选）"; GroupDescription: "附加任务："; Flags: checkedonce

[Files]
Source: "publish\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{#MyAppName} 设置"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--settings"
Name: "{group}\{#MyAppName} 接收记录"; Filename: "{app}\{#MyAppExeName}"; Parameters: "--log"
Name: "{group}\卸载 {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Per-user autostart; removed automatically on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; \
    ValueType: string; ValueName: "MqttCaller"; \
    ValueData: """{app}\{#MyAppExeName}"""; \
    Flags: uninsdeletevalue; Tasks: autostart

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "立即启动 {#MyAppName}"; \
    Flags: nowait postinstall skipifsilent

[UninstallRun]
; Make sure the app is not running before removing files.
Filename: "taskkill.exe"; Parameters: "/IM {#MyAppExeName} /F"; \
    Flags: runhidden; RunOnceId: "KillApp"

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Code]
// Close a running instance before overwriting files.
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/IM {#MyAppExeName} /F', '', SW_HIDE,
       ewWaitUntilTerminated, ResultCode);
  Result := True;
end;

// Keep the user's settings: they live in %LocalAppData%\MqttCaller, outside
// the install folder, so nothing extra to do here. Mentioned for clarity.
