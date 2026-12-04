; Installateur PC Organizer (Inno Setup 6.3+)
; Compilé automatiquement par GitHub Actions : iscc installer\setup.iss /DAppVersion=x.y.z

#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{9B3F2C61-5E7A-4C1D-8F3B-2A6D4E9C1B70}
AppName=PC Organizer
AppVersion={#AppVersion}
AppVerName=PC Organizer {#AppVersion}
AppPublisher=amaout
AppPublisherURL=https://github.com/amaout/pc-organizer
DefaultDirName={autopf}\PC Organizer
DefaultGroupName=PC Organizer
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=PcOrganizer-Setup-{#AppVersion}
SetupIconFile=..\src\PcOrganizer.App\Assets\app.ico
UninstallDisplayIcon={app}\PcOrganizer.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; Pas besoin d'être administrateur pour installer
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0.17763

[Languages]
Name: "french"; MessagesFile: "compiler:Languages\French.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\PC Organizer"; Filename: "{app}\PcOrganizer.exe"
Name: "{autodesktop}\PC Organizer"; Filename: "{app}\PcOrganizer.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\PcOrganizer.exe"; Description: "{cm:LaunchProgram,PC Organizer}"; Flags: nowait postinstall skipifsilent

[Registry]
; À la désinstallation : retire le lancement automatique s'il avait été activé
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "PcOrganizer"; Flags: uninsdeletevalue

[UninstallRun]
Filename: "schtasks.exe"; Parameters: "/Delete /F /TN ""PC Organizer\Rappel hebdomadaire"""; Flags: runhidden; RunOnceId: "SupprimerRappel"
