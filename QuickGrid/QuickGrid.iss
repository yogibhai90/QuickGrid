; Build the app first with the dotnet publish command in README.md.
; Then open this file with Inno Setup 6 and compile it to create Setup-QuickGrid.exe.
#define MyAppName "QuickGrid"
#define MyAppVersion "0.1.0"
#define MyAppPublisher "QuickGrid"
#define MyAppExeName "QuickGrid.exe"

[Setup]
AppId={{7D6D93C1-BA3A-4A4A-9D16-1B11B8B80D20}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\QuickGrid
DefaultGroupName=QuickGrid
OutputDir=installer-output
OutputBaseFilename=Setup-QuickGrid
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=lowest

[Files]
Source: "bin\Release\net8.0-windows\win-x64\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\QuickGrid"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\QuickGrid"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch QuickGrid"; Flags: nowait postinstall skipifsilent
