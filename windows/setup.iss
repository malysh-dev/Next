; SourceRoot and ProductVersion are supplied by build.ps1.
#ifndef SourceRoot
  #error Build with windows\build.ps1
#endif

[Setup]
AppId={{BC314B7C-977F-4F29-9543-C56DF8ED624F}
AppName=ЦДЗ
AppVersion={#ProductVersion}
AppVerName=ЦДЗ {#ProductVersion}
AppPublisher=malysh-dev
AppPublisherURL=https://github.com/malysh-dev/CDZ
AppSupportURL=https://github.com/malysh-dev/CDZ/issues
AppUpdatesURL=https://github.com/malysh-dev/CDZ/releases
VersionInfoCompany=malysh-dev
VersionInfoDescription=Установка ЦДЗ
VersionInfoVersion={#ProductVersion}.0
VersionInfoProductName=ЦДЗ
VersionInfoProductVersion={#ProductVersion}
DefaultDirName={localappdata}\Programs\CDZ
DefaultGroupName=ЦДЗ
UninstallDisplayIcon={app}\CDZ.exe
UninstallDisplayName=ЦДЗ
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
AppMutex=Local\CdzDesk_821F0D8_v2
CloseApplications=no
RestartApplications=no
DisableWelcomePage=no
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableStartupPrompt=yes
ShowLanguageDialog=no
UsePreviousTasks=yes
OutputDir=..\artifacts\windows
OutputBaseFilename=CDZ-Setup
SetupIconFile=..\ui\icon.ico
WizardStyle=modern dynamic
WizardImageFile=wizard.png
WizardImageFileDynamicDark=wizard.png
WizardSmallImageFile=..\ui\mark.png
WizardSmallImageFileDynamicDark=..\ui\mark.png
Compression=lzma2/max
SolidCompression=yes

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"

[Messages]
WelcomeLabel1=Установка ЦДЗ
WelcomeLabel2=Приложение соберёт письменные задания и тесты из МЭШ по дням. После запуска выберите учебники и войдите в дневник.%n%nЦДЗ установится только для вашей учётной записи Windows. При обновлении задания и настройки сохранятся.
FinishedHeadingLabel=ЦДЗ установлено
FinishedLabel=Открыть ЦДЗ можно из меню «Пуск». Чтобы проверять задания в фоне, сверните приложение в трей.
SelectTasksLabel2=Ярлык в меню «Пуск» появится автоматически. Выберите, где ещё открывать ЦДЗ.
SetupAppRunningError=Закройте ЦДЗ перед установкой. Если приложение свёрнуто, откройте его через значок в трее и закройте крестиком.%n%nЗатем нажмите «ОК», чтобы продолжить.
UninstallAppRunningError=Перед удалением закройте ЦДЗ крестиком. Если приложение свёрнуто, откройте его через значок в трее.

[Tasks]
Name: "desktopicon"; Description: "Создать ярлык на рабочем столе"

[Files]
Source: "{#SourceRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{userprograms}\ЦДЗ"; Filename: "{app}\CDZ.exe"; WorkingDir: "{app}"; Comment: "Домашние задания из МЭШ"
Name: "{userdesktop}\ЦДЗ"; Filename: "{app}\CDZ.exe"; WorkingDir: "{app}"; Comment: "Домашние задания из МЭШ"; Tasks: desktopicon

[Run]
Filename: "{app}\CDZ.exe"; Flags: nowait; Check: RestartOpen
Filename: "{app}\CDZ.exe"; Parameters: "--background"; Flags: nowait; Check: RestartTray
Filename: "{app}\CDZ.exe"; Description: "Открыть ЦДЗ"; Flags: nowait postinstall skipifsilent; Check: HasWebView
Filename: "https://developer.microsoft.com/microsoft-edge/webview2/"; Description: "Для запуска нужен WebView2 Runtime. Открыть страницу Microsoft"; Flags: shellexec nowait postinstall skipifsilent; Check: not HasWebView

[Code]
function HasRuntimeAt(Key: Integer): Boolean;
var
  Version: String;
begin
  Result := RegQueryStringValue(Key, 'Software\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', 'pv', Version)
            and (Version <> '') and (Version <> '0.0.0.0');
end;

function HasWebView: Boolean;
begin
  Result := HasRuntimeAt(HKLM32) or HasRuntimeAt(HKCU);
end;

function RestartOpen: Boolean;
begin
  Result := WizardSilent and HasWebView and (ExpandConstant('{param:CDZRETURN|}') = 'open');
end;

function RestartTray: Boolean;
begin
  Result := WizardSilent and HasWebView and (ExpandConstant('{param:CDZRETURN|}') = 'tray');
end;

procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Target: String;
  RunKey: String;
begin
  if Step = usPostUninstall then begin
    RunKey := 'Software\Microsoft\Windows\CurrentVersion\Run';
    if RegQueryStringValue(HKCU, RunKey, 'CdzDesk', Target) and
      (CompareText(Target, '"' + ExpandConstant('{app}\CDZ.exe') + '" --background') = 0) then
      RegDeleteValue(HKCU, RunKey, 'CdzDesk');
  end;
end;
