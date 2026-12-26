; UCF 控制台 0.3.2 Inno Setup 安装器脚本
; 编译：iscc /DAppVersion=0.3.2 /DReleaseOutputDir=... /DExtraDir=... installer.iss
; 默认安装路径：D→Z 第一个非系统盘 + Program Files；没有非系统盘回退 {autopf}

#ifndef AppVersion
  #define AppVersion "0.3.2"
#endif
#ifndef BuildDistDir
  #define BuildDistDir "..\..\build_console\dist"
#endif
#ifndef ReleaseOutputDir
  #define ReleaseOutputDir "..\..\release"
#endif
#ifndef ExtraDir
  #define ExtraDir "..\..\build_console\extras"
#endif

#define AppName "UCF 控制台 " + AppVersion
#define AppExeName "UCF控制台" + AppVersion
#define InstallerBaseName "UCF控制台" + AppVersion
#define InstallFolder "UCF-Console-" + AppVersion

[Setup]
AppId=UCF.Console.{#AppVersion}
AppName={#AppName}
AppVersion={#AppVersion}
DefaultDirName={code:GetDefaultInstallDir}
DefaultGroupName=UCF 控制台
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#AppExeName}.exe
OutputDir={#ReleaseOutputDir}
OutputBaseFilename={#InstallerBaseName}
DisableProgramGroupPage=yes
WizardStyle=modern
LicenseFile=免责声明.txt

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "在桌面创建快捷方式"; GroupDescription: "附加选项:"; Flags: checkedonce

[Files]
; onedir 产物整目录拷入；不打包日志、缓存和构建中间产物。
Source: "{#BuildDistDir}\{#AppExeName}\*"; DestDir: "{app}"; \
    Flags: recursesubdirs createallsubdirs ignoreversion; \
    Excludes: "logs\*,*.log,__pycache__\*,*.pyc,*.pyo,*.spec.bak"
Source: "README.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "免责声明.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ExtraDir}\UCF1.7Q群1095388251.jpg"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#ExtraDir}\win7用不了，只有win10和11能用.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}.exe"
Name: "{commondesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}.exe"; Tasks: desktopicon

[Run]
; 安装结束不自动启动；主 exe 自带 admin manifest，启动时按需弹 UAC。

[UninstallDelete]
; 安装目录固定清理；控制台用户数据由卸载选项决定，默认删除（2026-12-11 用户要求）。
Type: filesandordirs; Name: "{app}"


[Code]
const
  InstallFolder = '{#InstallFolder}';

var
  DeleteUserData: Boolean;

function DeleteUserTree(const Path: string): Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if not DirExists(Path) then
    Exit;
  Exec(ExpandConstant('{sys}\attrib.exe'), '-R "' + Path + '"',
       '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec(ExpandConstant('{sys}\attrib.exe'), '-R "' + Path + '\*" /S /D',
       '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  DelTree(Path, True, True, True);
  if DirExists(Path) then
    Exec(ExpandConstant('{cmd}'), '/c rmdir /s /q "' + Path + '"',
         '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := not DirExists(Path);
end;

function GetDefaultInstallDir(Param: string): string;
var
  DriveCode: Integer;
  Drive: Char;
  SysDrive: string;
  Path: string;
begin
  SysDrive := Uppercase(ExtractFileDrive(ExpandConstant('{win}')));
  for DriveCode := 68 to 90 do
  begin
    Drive := Chr(DriveCode);
    if (Length(SysDrive) > 0) and (Drive <> SysDrive[1]) then
    begin
      Path := Drive + ':\Program Files\' + InstallFolder;
      if DirExists(Drive + ':\') then
      begin
        Result := Path;
        Exit;
      end;
    end;
  end;
  Result := ExpandConstant('{autopf}\') + InstallFolder;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Form: TSetupForm;
  Info: TNewStaticText;
  Check: TNewCheckBox;
  OkBtn, CancelBtn: TNewButton;
  ConsoleDir, ConsoleRoot, ModDir, TempModDir, TempGeoDir, TempRoot: string;
  DataLines, Failed: string;
begin
  if CurUninstallStep = usUninstall then
  begin
    DeleteUserData := False;
    if UninstallSilent then
      Exit;

    ConsoleDir := ExpandConstant('{localappdata}\UCFConsole\{#AppVersion}');
    ConsoleRoot := ExpandConstant('{localappdata}\UCFConsole');
    ModDir := ExpandConstant('{localappdata}\UCFMod');
    TempRoot := GetEnv('TEMP');
    if TempRoot = '' then
      TempRoot := GetEnv('TMP');
    if TempRoot = '' then
      TempRoot := ExpandConstant('{localappdata}\Temp');
    TempModDir := TempRoot + '\ucf_mod';
    TempGeoDir := TempRoot + '\ucf_navedit_cache';

    DataLines := '';
    if DirExists(ConsoleDir) then
      DataLines := DataLines + ConsoleDir + #13#10;
    if DirExists(ModDir) then
      DataLines := DataLines + ModDir + '（游戏位置、历史记录、插件日志）' + #13#10;
    if DirExists(TempModDir) then
      DataLines := DataLines + TempModDir + '（插件回退日志）' + #13#10;
    if DirExists(TempGeoDir) then
      DataLines := DataLines + TempGeoDir + '（工具缓存）' + #13#10;

    if DataLines = '' then
      Exit;

    Form := CreateCustomForm(ScaleX(560), ScaleY(350), False, True);
    try
      Form.Caption := 'UCF 控制台 {#AppVersion} · 卸载选项';

      Info := TNewStaticText.Create(Form);
      Info.Parent := Form;
      Info.Left := ScaleX(18);
      Info.Top := ScaleY(16);
      Info.Width := Form.ClientWidth - ScaleX(36);
      Info.Height := ScaleY(176);
      Info.AutoSize := False;
      Info.WordWrap := True;
      Info.Caption :=
        '卸载会删除安装目录中的程序文件。'#13#10 +
        '下面的控制台用户数据默认删除（已默认勾选）：'#13#10 +
        DataLines +
        '删除后不可恢复，包括游戏位置、历史记录、'#13#10 +
        '部署备份和缓存。取消勾选则保留这些数据。';

      Check := TNewCheckBox.Create(Form);
      Check.Parent := Form;
      Check.Left := ScaleX(18);
      Check.Top := Info.Top + Info.Height + ScaleY(6);
      Check.Width := Form.ClientWidth - ScaleX(36);
      Check.Height := ScaleY(30);
      Check.Caption := '同时删除上述用户数据（不可恢复，默认勾选）';
      Check.Checked := True;

      OkBtn := TNewButton.Create(Form);
      OkBtn.Parent := Form;
      OkBtn.Caption := '继续卸载';
      OkBtn.Width := ScaleX(96);
      OkBtn.Height := ScaleY(25);
      OkBtn.Top := Form.ClientHeight - ScaleY(25 + 14);
      OkBtn.Left := Form.ClientWidth - ScaleX(96 + 8 + 80 + 18);
      OkBtn.ModalResult := mrOk;
      OkBtn.Default := True;

      CancelBtn := TNewButton.Create(Form);
      CancelBtn.Parent := Form;
      CancelBtn.Caption := '取消';
      CancelBtn.Width := ScaleX(80);
      CancelBtn.Height := ScaleY(25);
      CancelBtn.Top := OkBtn.Top;
      CancelBtn.Left := Form.ClientWidth - ScaleX(80 + 18);
      CancelBtn.ModalResult := mrCancel;
      CancelBtn.Cancel := True;

      Form.ActiveControl := OkBtn;
      if Form.ShowModal() = mrOk then
        DeleteUserData := Check.Checked
      else
        Abort;
    finally
      Form.Free();
    end;
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    if DeleteUserData then
    begin
      ConsoleDir := ExpandConstant('{localappdata}\UCFConsole\{#AppVersion}');
      ConsoleRoot := ExpandConstant('{localappdata}\UCFConsole');
      ModDir := ExpandConstant('{localappdata}\UCFMod');
      TempRoot := GetEnv('TEMP');
      if TempRoot = '' then
        TempRoot := GetEnv('TMP');
      if TempRoot = '' then
        TempRoot := ExpandConstant('{localappdata}\Temp');
      TempModDir := TempRoot + '\ucf_mod';
      TempGeoDir := TempRoot + '\ucf_navedit_cache';
      Failed := '';

      if DeleteUserTree(ConsoleDir) then
        RemoveDir(ConsoleRoot)
      else
        Failed := Failed + ConsoleDir + #13#10;

      if not DeleteUserTree(ModDir) then
        Failed := Failed + ModDir + #13#10;
      if not DeleteUserTree(TempModDir) then
        Failed := Failed + TempModDir + #13#10;
      if not DeleteUserTree(TempGeoDir) then
        Failed := Failed + TempGeoDir + #13#10;

      if Failed <> '' then
        MsgBox('以下用户数据未能完全删除，请手动删除：'#13#10 + Failed,
               mbError, MB_OK);
    end;
  end;
end;
