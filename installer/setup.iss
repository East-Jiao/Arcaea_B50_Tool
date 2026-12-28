; Arcaea B50 Tool 安装包脚本（Inno Setup 6）
;
; 构建方法：先跑 build-installer.ps1（内部执行 dotnet publish + ISCC），
; 或手动：
;   dotnet publish ..\Arcaea_B50_Tool\Arcaea_B50_Tool.csproj -c Release -r win-x64 --self-contained true -o ..\Arcaea_B50_Tool\bin\Publish
;   ISCC.exe setup.iss
;
; 设计决定：
; - 自包含发布（win-x64），目标机器不需要装 .NET 运行时，双击即装。
; - 按用户安装（PrivilegesRequired=lowest）：本工具把成绩/曲绘/快照写在 exe 旁边的
;   Data/ Image/ B50/ 里，装进 Program Files 会让非管理员用户存不了数据；
;   装到 %LocalAppData%\Programs 则无需 UAC 提权，数据也可写。
; - 安装包只带程序本体，不带任何用户数据——新装机器从空白开始。

#define MyAppName "Arcaea B50 Tool"
#define MyAppVersion "1.1.0"
#define MyAppExeName "Arcaea_B50_Tool.exe"
#define MyAppPublisher "East-Jiao"
#define MyAppURL "https://github.com/East-Jiao/Arcaea_B50_Tool"

[Setup]
; AppId 是升级识别用的固定 GUID，不要改——改了老版本卸不掉、升级变重装
AppId={{7E7B2F4A-3C1D-4E8B-9A6F-2D5C8E1B4A73}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
DefaultDirName={localappdata}\Programs\Arcaea_B50_Tool
DefaultGroupName=Arcaea B50 Tool
DisableProgramGroupPage=yes
DisableWelcomePage=no
OutputDir=output
OutputBaseFilename=Arcaea_B50_Tool_Setup_{#MyAppVersion}
SetupIconFile=..\Arcaea_B50_Tool\Images\icon.ico
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; 升级时若程序正在运行，先提示关掉再覆盖文件
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
; bin\Publish 由 build-installer.ps1 生成（dotnet publish 自包含输出）
Source: "..\Arcaea_B50_Tool\bin\Publish\*"; DestDir: "{app}"; Excludes: "\Data,\B50,\Image,*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

Source: "..\Arcaea_B50_Tool\bin\Publish\Image\default.png"; DestDir: "{app}\Image"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent