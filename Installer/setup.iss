[Setup]
AppName=Raytolfas Launcher
AppVersion=
AppVerName=Raytolfas Launcher
AppPublisher=Raytolfas
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Raytolfas Launcher
DefaultGroupName=Raytolfas Launcher
UninstallDisplayIcon={app}\RaytolfasLauncher.exe
Compression=none
SolidCompression=no
OutputDir=.\InstallerOutput
OutputBaseFilename=RaytolfasLauncherSetup
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyMemo=yes
UsePreviousAppDir=no
SetupIconFile=assets\logo.ico

[Files]
Source: "{tmp}\RaytolfasLauncher.exe"; DestDir: "{app}"; Flags: external ignoreversion

[Icons]
Name: "{autoprograms}\Raytolfas Launcher"; Filename: "{app}\RaytolfasLauncher.exe"
Name: "{autodesktop}\Raytolfas Launcher"; Filename: "{app}\RaytolfasLauncher.exe"

[Run]
Filename: "{app}\RaytolfasLauncher.exe"; Description: "Launch Raytolfas Launcher"; Flags: postinstall nowait skipifsilent

[Code]
var
  DownloadPage: TDownloadWizardPage;

function OnDownloadProgress(const Url, BaseName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  Result := True;
end;

procedure CloseRunningLauncher;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM RaytolfasLauncher.exe', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), @OnDownloadProgress);
end;

function GetJsonValue(const AJson, AKey: string): string;
var
  KeyPos, ValStart, ValEnd, i: Integer;
  SearchKey: string;
begin
  Result := '';
  SearchKey := '"' + AKey + '"';
  KeyPos := Pos(SearchKey, AJson);
  if KeyPos > 0 then
  begin
    ValStart := 0;
    for i := KeyPos + Length(SearchKey) to Length(AJson) do
    begin
      if AJson[i] = '"' then
      begin
        ValStart := i + 1;
        Break;
      end;
    end;
    if ValStart > 0 then
    begin
      ValEnd := 0;
      for i := ValStart to Length(AJson) do
      begin
        if AJson[i] = '"' then
        begin
          ValEnd := i;
          Break;
        end;
      end;
      if ValEnd > ValStart then
        Result := Copy(AJson, ValStart, ValEnd - ValStart);
    end;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  JsonPath: string;
  JsonAnsi: AnsiString;
  JsonContent: string;
  DownloadUrl, AppVersionRemote: string;
begin
  if CurPageID = wpReady then
  begin
    Result := False;
    CloseRunningLauncher;

    DownloadPage.Clear;
    DownloadPage.Add('https://github.com/Raytolfas/Assets/raw/refs/heads/main/RaytolfasLauncherMC/update.json', 'update.json', '');
    DownloadPage.Show;

    try
      try
        DownloadPage.Download;
      except
        SuppressibleMsgBox('Failed to download update.json: ' + GetExceptionMessage, mbError, MB_OK, IDOK);
        DownloadPage.Hide;
        Exit;
      end;

      JsonPath := ExpandConstant('{tmp}\update.json');

      if LoadStringFromFile(JsonPath, JsonAnsi) then
      begin
        JsonContent := String(JsonAnsi);
        DownloadUrl := GetJsonValue(JsonContent, 'windows_url');
        AppVersionRemote := GetJsonValue(JsonContent, 'version');

        if DownloadUrl = '' then
        begin
          SuppressibleMsgBox('Failed to extract windows_url from update.json', mbError, MB_OK, IDOK);
          DownloadPage.Hide;
          Exit;
        end;

        if AppVersionRemote <> '' then
          WizardForm.Caption := 'Installing Raytolfas Launcher ' + AppVersionRemote;

        DownloadPage.Clear;
        DownloadPage.Add(DownloadUrl, 'RaytolfasLauncher.exe', '');

        try
          DownloadPage.Download;
          Result := True;
        except
          SuppressibleMsgBox('Failed to download application: ' + GetExceptionMessage, mbError, MB_OK, IDOK);
          Result := False;
        end;
      end
      else
      begin
        SuppressibleMsgBox('Failed to read update.json file', mbError, MB_OK, IDOK);
      end;
    finally
      DownloadPage.Hide;
    end;
  end
  else
    Result := True;
end;