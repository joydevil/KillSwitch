[Setup]
SetupIconFile=G:\Project\KillSwitch\app.ico
AppName=KillSwitch
AppVersion=1.0.1
AppPublisher=joydevil
AppPublisherURL=https://t.me
DefaultDirName={autopf}\KillSwitch
DefaultGroupName=KillSwitch
OutputDir=G:\Project\KillSwitch\Installer_Out
OutputBaseFilename=KillSwitch_Setup_v1.0.1
Compression=lzma2
SolidCompression=yes
PrivilegesRequired=admin
WizardStyle=modern

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на Рабочем столе"; GroupDescription: "Дополнительные значки:"

[Files]
Source: "G:\Project\KillSwitch\Release_Build\KillSwitch.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\KillSwitch v1.0.1"; Filename: "{app}\KillSwitch.exe"
Name: "{autodesktop}\KillSwitch v1.0.1"; Filename: "{app}\KillSwitch.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\KillSwitch.exe"; Description: "Запустить KillSwitch v1.0.1"; Flags: nowait postinstall skipifsilent
