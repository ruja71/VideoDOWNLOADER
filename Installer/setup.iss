; Inno Setup Script — VideoDownloader
; All three legal statements in one custom page with acceptance checkbox

#define MyAppName "VideoDownloader"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "VideoDownloader"
#define MyAppURL "https://github.com/opencode"
#define MyAppExeName "VideoDownloader.UI.exe"

[Setup]
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
OutputDir=.
OutputBaseFilename=VideoDownloader-Setup-{#MyAppVersion}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=app-icon.ico
UninstallDisplayIcon={app}\app-icon.ico
PrivilegesRequired=admin

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "app-icon.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\BrowserExtension\*"; DestDir: "{app}\BrowserExtension"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\app-icon.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\app-icon.ico"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: checkedonce

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[Code]

var
  AcceptPage: TWizardPage;
  AgreementMemo: TMemo;
  AcceptCheckBox: TNewCheckBox;

const
  AgreementText =
    'LICENSE (MIT LICENSE)' + #13#10 +
    '==============================' + #13#10 + #13#10 +
    'Copyright (c) 2026 VideoDownloader' + #13#10 + #13#10 +
    'Permission is hereby granted, free of charge, to any person obtaining a copy ' +
    'of this software and associated documentation files (the "Software"), to deal ' +
    'in the Software without restriction, including without limitation the rights ' +
    'to use, copy, modify, merge, publish, distribute, sublicense, and/or sell ' +
    'copies of the Software, and to permit persons to whom the Software is ' +
    'furnished to do so, subject to the following conditions:' + #13#10 + #13#10 +
    'The above copyright notice and this permission notice shall be included in ' +
    'all copies or substantial portions of the Software.' + #13#10 + #13#10 +
    'THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR ' +
    'IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, ' +
    'FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE ' +
    'AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER ' +
    'LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING ' +
    'FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS ' +
    'IN THE SOFTWARE.' + #13#10 + #13#10 + #13#10 +

    'DISCLAIMER' + #13#10 +
    '==============================' + #13#10 + #13#10 +
    'VideoDownloader is a tool for downloading video content from the internet. ' +
    'The user bears sole responsibility for:' + #13#10 + #13#10 +
    '1. Lawfulness of downloads - only download content you have permission for ' +
    'or that is not protected by copyright.' + #13#10 +
    '2. Terms of service of target platforms - some platforms prohibit ' +
    'downloading content in their terms of service.' + #13#10 +
    '3. Distribution of downloaded content - sharing protected content without ' +
    'permission is a copyright violation.' + #13#10 + #13#10 +
    'The author of this software is NOT liable for any damages, data loss, ' +
    'legal consequences, or other issues arising from the use or inability ' +
    'to use this software.' + #13#10 + #13#10 +
    'By using this software you confirm that you understand and accept these ' +
    'terms. If you do not agree, do not use the software.' + #13#10 + #13#10 + #13#10 +

    'PRIVACY POLICY' + #13#10 +
    '==============================' + #13#10 + #13#10 +
    'VideoDownloader respects your privacy. This privacy policy explains how ' +
    'the software handles your data:' + #13#10 + #13#10 +
    '1. DATA COLLECTION: VideoDownloader does NOT collect, store, or send any ' +
    'personal data, usage statistics, or analytics to third parties.' + #13#10 + #13#10 +
    '2. DATA PROCESSING: All data is processed exclusively locally on your ' +
    'computer. Downloaded content is saved to a location you choose.' + #13#10 + #13#10 +
    '3. NETWORK TRAFFIC: The application communicates only with servers from ' +
    'which you download video content (YouTube, HLS servers, direct links) ' +
    'and with the FFmpeg download server (gyan.dev) if FFmpeg is not ' +
    'installed on your system.' + #13#10 + #13#10 +
    '4. LOCAL SERVER: The built-in HTTP server (port 9876) for browser ' +
    'integration runs exclusively locally and does not accept external ' +
    'requests from remote devices.' + #13#10 + #13#10 +
    '5. BROWSER PRIVACY: The browser extension does not track your browsing ' +
    'history nor collect any data about you.' + #13#10 + #13#10 +
    '6. APPLICATION DATA: App settings (theme, language, download queue) ' +
    'are stored exclusively locally and can be deleted at any time.' + #13#10 + #13#10 +
    'By using this software you confirm that you have read and understood ' +
    'this privacy policy.';


procedure CheckBoxClick(Sender: TObject);
begin
  WizardForm.NextButton.Enabled := AcceptCheckBox.Checked;
end;

procedure InitializeWizard;
var
  DescLabel: TNewStaticText;
begin
  AcceptPage := CreateCustomPage(wpWelcome,
    'Terms of Use',
    'Please read the following statements before continuing with the installation.');

  DescLabel := TNewStaticText.Create(AcceptPage);
  DescLabel.Parent := AcceptPage.Surface;
  DescLabel.Caption := 'Please read the license, disclaimer, and privacy policy. ' +
    'You must accept the terms to continue with the installation.';
  DescLabel.WordWrap := True;
  DescLabel.Width := AcceptPage.SurfaceWidth;
  DescLabel.Left := 0;
  DescLabel.Top := 0;
  DescLabel.AutoSize := True;

  AgreementMemo := TMemo.Create(AcceptPage);
  AgreementMemo.Parent := AcceptPage.Surface;
  AgreementMemo.Left := 0;
  AgreementMemo.Top := DescLabel.Top + DescLabel.Height + 8;
  AgreementMemo.Width := AcceptPage.SurfaceWidth;
  AgreementMemo.Height := ScaleY(260);
  AgreementMemo.ReadOnly := True;
  AgreementMemo.ScrollBars := ssVertical;
  AgreementMemo.WordWrap := True;
  AgreementMemo.Text := AgreementText;

  AcceptCheckBox := TNewCheckBox.Create(AcceptPage);
  AcceptCheckBox.Parent := AcceptPage.Surface;
  AcceptCheckBox.Top := AgreementMemo.Top + AgreementMemo.Height + 8;
  AcceptCheckBox.Width := AcceptPage.SurfaceWidth;
  AcceptCheckBox.Left := 0;
  AcceptCheckBox.Caption := 'I have read and accept all of the above terms.';
  AcceptCheckBox.Checked := False;
  AcceptCheckBox.OnClick := @CheckBoxClick;

  WizardForm.NextButton.Enabled := False;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = AcceptPage.ID then
    WizardForm.NextButton.Enabled := AcceptCheckBox.Checked;
end;
