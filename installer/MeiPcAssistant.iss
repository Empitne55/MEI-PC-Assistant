#define MyAppName "MEI PC Assistant"
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define MyAppPublisher "MEI"
#define MyAppURL "https://github.com/Empitne55/MEI-PC-Assistant"
#define MyAppExeName "MeiPcAssistant.App.exe"

[Setup]
AppId={{E3C0A6D9-7B28-4F13-9E53-9C4A1B2D6E70}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppVerName={#MyAppName} {#AppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
VersionInfoVersion={#AppVersion}.0
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\MEI PC Assistant
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts\installer
OutputBaseFilename=MEI-PC-Assistant-Setup-{#AppVersion}
Compression=lzma2/ultra
SolidCompression=yes
WizardStyle=modern
ShowLanguageDialog=yes
UsePreviousLanguage=yes
CloseApplications=no
RestartApplications=no
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
LicenseFile=..\LICENSE
SetupIconFile=..\src\MeiPcAssistant.App\Assets\app.ico

[Languages]
Name: "russian"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
Root: HKCU; Subkey: "Software\MeiPcAssistant"; ValueType: string; ValueName: "InstallerLanguage"; ValueData: "{code:GetAppLanguage}"; Flags: uninsdeletevalue uninsdeletekeyifempty

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "--lang {code:GetAppLanguage}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  TaskName = 'MeiPcAssistant-BackgroundCheck';

function GetAppLanguage(Param: string): string;
begin
  if CompareText(ExpandConstant('{language}'), 'english') = 0 then
    Result := 'en'
  else
    Result := 'ru';
end;

function RunProcess(const FileName, Params: string): Integer;
var
  ResultCode: Integer;
begin
  ResultCode := -1;
  if not Exec(FileName, Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Result := -1;
    Exit;
  end;
  Result := ResultCode;
end;

procedure KillOwnProcesses();
begin
  RunProcess(ExpandConstant('{sys}\taskkill.exe'), '/IM MeiPcAssistant.App.exe /T /F');
  RunProcess(ExpandConstant('{sys}\taskkill.exe'), '/IM MeiPcAssistant.Elevated.exe /T /F');
  Sleep(300);
end;

function TaskExists(): Boolean;
begin
  Result := RunProcess(
    ExpandConstant('{sys}\schtasks.exe'),
    '/Query /TN "' + TaskName + '"') = 0;
end;

function RemoveBackgroundTask(): Boolean;
begin
  Result := True;
  if not TaskExists() then
    Exit;
  Result := RunProcess(
    ExpandConstant('{sys}\schtasks.exe'),
    '/Delete /TN "' + TaskName + '" /F') = 0;
end;

function RemoveRunValue(const ValueName: string): Boolean;
begin
  Result := True;
  if RegValueExists(HKCU, RunKey, ValueName) then
    Result := RegDeleteValue(HKCU, RunKey, ValueName);
end;

function LocalizedMessage(const EnText, RuText: string): string;
begin
  if CompareText(ExpandConstant('{language}'), 'russian') = 0 then
    Result := RuText
  else
    Result := EnText;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  KillOwnProcesses();
  Result := '';
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  OkTask, OkRun1, OkRun2: Boolean;
  MessageText: string;
begin
  if CurUninstallStep = usUninstall then
  begin
    KillOwnProcesses();
    OkTask := RemoveBackgroundTask();
    OkRun1 := RemoveRunValue('MeiPcAssistant');
    OkRun2 := RemoveRunValue('MeiPcAssistant-BackgroundCheck');
    if not (OkTask and OkRun1 and OkRun2) then
    begin
      MessageText := LocalizedMessage(
        'Some application cleanup entries could not be removed automatically. Details: ',
        'Некоторые служебные записи приложения не удалось удалить автоматически. Подробности: ');
      if not OkTask then
        MessageText := MessageText + #13#10 + LocalizedMessage(
          'Scheduled task MeiPcAssistant-BackgroundCheck — check permissions in Task Scheduler.',
          'Задача планировщика MeiPcAssistant-BackgroundCheck — проверьте права в Планировщике заданий.');
      if not OkRun1 then
        MessageText := MessageText + #13#10 + LocalizedMessage(
          'Registry value HKCU\...\Run\MeiPcAssistant could not be removed.',
          'Не удалось удалить значение реестра HKCU\...\Run\MeiPcAssistant.');
      if not OkRun2 then
        MessageText := MessageText + #13#10 + LocalizedMessage(
          'Registry value HKCU\...\Run\MeiPcAssistant-BackgroundCheck could not be removed.',
          'Не удалось удалить значение реестра HKCU\...\Run\MeiPcAssistant-BackgroundCheck.');
      MsgBox(MessageText, mbError, MB_OK);
    end;
  end;
end;
