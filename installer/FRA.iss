#define AppName "Freedom Remote Assistant"
#define AppVersion "0.1.0"
#define AppPublisher "Фридом"
#define AppExeName "FreedomRemoteAssistant.exe"

[Setup]
AppId={{B1A5B6E1-2C72-4C5C-9C36-FAF0A0000001}}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\Freedom\FRA
DefaultGroupName={#AppName}
OutputDir=..\artifacts
OutputBaseFilename=Freedom-Remote-Assistant-Setup-x64
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#AppExeName}

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"

[Tasks]
Name: "host"; Description: "Рабочая станция — принимать запросы на поддержку"; GroupDescription: "Роль этого компьютера:"; Flags: checkedonce
Name: "admin"; Description: "Консоль специалиста — подключаться к компьютерам"; GroupDescription: "Роль этого компьютера:"
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"; GroupDescription: "Дополнительно:"; Flags: unchecked

[Files]
Source: "..\publish\{#AppExeName}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Рабочая станция FRA"; Filename: "{app}\{#AppExeName}"; Parameters: "--host"; Tasks: host
Name: "{group}\Консоль специалиста FRA"; Filename: "{app}\{#AppExeName}"; Parameters: "--admin"; Tasks: admin
Name: "{autodesktop}\Рабочая станция FRA"; Filename: "{app}\{#AppExeName}"; Parameters: "--host"; Tasks: host desktopicon
Name: "{autodesktop}\Консоль специалиста FRA"; Filename: "{app}\{#AppExeName}"; Parameters: "--admin"; Tasks: admin desktopicon

[Run]
Filename: "{app}\{#AppExeName}"; Parameters: "{code:GetLaunchMode}"; Description: "Запустить Freedom Remote Assistant"; Flags: postinstall nowait skipifsilent

[Code]
function GetLaunchMode(Param: String): String;
begin
  Result := '--host';
  if WizardIsTaskSelected('admin') and not WizardIsTaskSelected('host') then
    Result := '--admin'
  else if WizardIsTaskSelected('admin') and WizardIsTaskSelected('host') then
    Result := '--both';
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if CurPageID = wpSelectTasks then
  begin
    if not WizardIsTaskSelected('host') and not WizardIsTaskSelected('admin') then
    begin
      MsgBox('Выберите хотя бы одну роль: Рабочая станция или Консоль специалиста.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;
