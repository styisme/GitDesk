; GitDesk Inno Setup 6 安装包脚本
; 编译前先准备发布目录（默认 ..\publish），或直接运行 installer\build.ps1。
; 手动编译：ISCC.exe /DMyAppVersion=0.5.0 GitDesk.iss

#ifndef MyAppVersion
  #define MyAppVersion "0.5.0"
#endif

#define MyAppName "GitDesk"
#define MyAppPublisher "styisme"
#define MyAppURL "https://github.com/styisme/GitDesk"
#define MyAppExeName "GitDesk.Windows.exe"

[Setup]
; AppId 必须稳定，升级安装时才能识别为同一款应用。
AppId={{154A3E54-7AB9-4886-9E2C-44342F4D831C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
AppComments=Git for Windows, without the command line
AppCopyright=Copyright (C) 2026 {#MyAppPublisher}
VersionInfoVersion={#MyAppVersion}.0
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Installer
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#MyAppVersion}
VersionInfoCopyright=Copyright (C) 2026 {#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; 默认按当前用户安装，不触发 UAC；需要全局安装时可自行改回 admin。
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename={#MyAppName}-{#MyAppVersion}-x64-setup
SetupIconFile=..\src\GitDesk.Windows\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern dynamic
WizardSizePercent=110
WizardImageFile=assets\wizard-large.png
WizardSmallImageFile=assets\wizard-small.png
WizardImageBackColor=$20120B
WizardSmallImageBackColor=$20120B
WizardImageStretch=yes
UsePreviousAppDir=yes
UsePreviousLanguage=yes
UsePreviousTasks=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
CloseApplications=yes
RestartApplications=no
SetupLogging=yes
LicenseFile=..\LICENSE

[CustomMessages]
chinesesimplified.CreateTaskBarIcon=创建任务栏快捷方式
english.CreateTaskBarIcon=Create a taskbar shortcut
chinesesimplified.TaskbarPinHint=提示：如果任务栏没有出现 GitDesk，请在开始菜单中右键 GitDesk，选择“固定到任务栏”。
english.TaskbarPinHint=Tip: If GitDesk does not appear on the taskbar, right-click GitDesk in the Start menu and choose “Pin to taskbar”.

[Languages]
Name: "chinesesimplified"; MessagesFile: "Languages\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "taskbaricon"; Description: "{cm:CreateTaskBarIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; 开始菜单始终创建，保证开始菜单和“固定到任务栏”的右键入口都存在。
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon
; Windows 10 的 User Pinned\TaskBar 目录可以直接认这个 .lnk；Windows 11 若没有出现，
; 可在开始菜单里右键 GitDesk 选择“固定到任务栏”。不写 Taskband 二进制，避免破坏用户任务栏。
Name: "{userappdata}\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: taskbaricon

[Registry]
; 资源管理器右键：在文件夹和文件夹空白处打开 GitDesk。
Root: HKCU; Subkey: "Software\Classes\Directory\shell\GitDesk"; ValueType: string; ValueName: ""; ValueData: "Open in GitDesk"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\shell\GitDesk"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#MyAppExeName},0"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Directory\shell\GitDesk\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\GitDesk"; ValueType: string; ValueName: ""; ValueData: "Open in GitDesk"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\GitDesk"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#MyAppExeName},0"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\Directory\Background\shell\GitDesk\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%V"""; Flags: uninsdeletekey

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurPageChanged(CurPageID: Integer);
begin
  { Windows 11 不允许安装程序静默固定任务栏；勾选任务栏快捷方式时，
    在完成页给出开始菜单右键固定的明确入口，不让用户以为安装失败。 }
  if (CurPageID = wpFinished) and WizardIsTaskSelected('taskbaricon') then
    WizardForm.FinishedLabel.Caption := WizardForm.FinishedLabel.Caption + #13#10#13#10 +
      ExpandConstant('{cm:TaskbarPinHint}');
end;
