#dim Ver[4]
#expr ParseVersion("bin\Still.exe", Ver[0], Ver[1], Ver[2], Ver[3])
#define BuildVersion Str(Ver[0]) + "." + Str(Ver[1]) + "." + Str(Ver[2])
[Setup]
AppId={{7E2BC55A-A118-4A6F-BA6B-A06B245097CF}
AppName=Still
AppVersion={#BuildVersion}
AppVerName=Still {#BuildVersion}
AppPublisher=Still
DefaultDirName={localappdata}\Programs\Still
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=bin
OutputBaseFilename=Still-Setup-x64
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=Still.ico
UninstallDisplayIcon={app}\Still-stripes.ico
ChangesAssociations=yes
CloseApplications=no
RestartApplications=no
UsePreviousTasks=yes

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts"

[Files]
Source: "LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "SUPPORT.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Still-sky.jpg"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist
Source: "vendor\libwebpdecoder.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "vendor\libwebp-LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Still.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "bin\Still-image.ico"; DestDir: "{app}"; Flags: ignoreversion
Source: "Still.ico"; DestDir: "{app}"; DestName: "Still-stripes.ico"; Flags: ignoreversion
Source: "vendor\fonts\D-DIN.ttf"; DestDir: "{autofonts}"; FontInstall: "D-DIN"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "vendor\fonts\D-DIN-Bold.ttf"; DestDir: "{autofonts}"; FontInstall: "D-DIN Bold"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "vendor\fonts\IBMPlexSans-Regular.ttf"; DestDir: "{autofonts}"; FontInstall: "IBM Plex Sans"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "vendor\fonts\IBMPlexSans-Bold.ttf"; DestDir: "{autofonts}"; FontInstall: "IBM Plex Sans Bold"; Flags: onlyifdoesntexist uninsneveruninstall
Source: "vendor\fonts\*"; DestDir: "{app}\fonts"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\Still"; Filename: "{app}\Still.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Still-stripes.ico"; AppUserModelID: "Still.ImageViewer"; Comment: "Browse and edit pictures"
Name: "{userdesktop}\Still"; Filename: "{app}\Still.exe"; WorkingDir: "{app}"; IconFilename: "{app}\Still-stripes.ico"; AppUserModelID: "Still.ImageViewer"; Tasks: desktopicon; Comment: "Browse and edit pictures"

[Registry]
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "Still"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Still.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Still-stripes.ico"",0"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\Still"; ValueType: string; ValueName: ""; ValueData: "View with Still"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\Still"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Still-stripes.ico"",0"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\Still"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Single"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\Still\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Still.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\StillEdit"; ValueType: string; ValueName: ""; ValueData: "Edit with Still"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\StillEdit"; ValueType: string; ValueName: "Icon"; ValueData: """{app}\Still-stripes.ico"",0"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\StillEdit"; ValueType: string; ValueName: "MultiSelectModel"; ValueData: "Single"
Root: HKCU; Subkey: "Software\Classes\SystemFileAssociations\image\shell\StillEdit\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Still.exe"" --edit ""%1"""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jpg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jpeg"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".png"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".apng"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jfif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".bmp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".gif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".tif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".tiff"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".webp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".heic"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".avif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".ico"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jpe"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".dib"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".heif"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jxl"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".jxr"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".wdp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".hdp"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".dds"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".tga"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".qoi"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".cr2"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".nef"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".arw"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".dng"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".orf"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".rw2"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Applications\Still.exe\SupportedTypes"; ValueType: string; ValueName: ".cur"; ValueData: ""
Root: HKCU; Subkey: "Software\Classes\Still.Image"; ValueType: string; ValueName: ""; ValueData: "Still Image"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\Still.Image\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: """{app}\Still-image.ico"",0"
Root: HKCU; Subkey: "Software\Classes\Still.Image\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\Still.exe"" ""%1"""
Root: HKCU; Subkey: "Software\Still\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "Still"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Still\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Lightweight image viewer and editor"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jpg"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jpeg"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".png"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".apng"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jfif"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".bmp"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".gif"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tif"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tiff"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".webp"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".heic"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".avif"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".ico"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jpe"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".dib"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".heif"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jxl"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".jxr"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wdp"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".hdp"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".dds"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".tga"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".qoi"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".cr2"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".nef"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".arw"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".dng"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".orf"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".rw2"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\Still\Capabilities\FileAssociations"; ValueType: string; ValueName: ".cur"; ValueData: "Still.Image"
Root: HKCU; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Still"; ValueData: "Software\Still\Capabilities"; Flags: uninsdeletevalue

[Run]
Filename: "{app}\Still.exe"; Flags: nowait; Check: RestartRequested

[Code]
function RestartRequested: Boolean;
begin
  Result := ExpandConstant('{param:STILLREOPEN|0}') = '1';
end;

procedure CurStepChanged(Step: TSetupStep);
var
  LegacyKey, OldCommand: string;
begin
  if Step = ssPostInstall then begin
    LegacyKey := 'Software\Classes\SystemFileAssociations\image\shell\MintFrame';
    if RegQueryStringValue(HKCU, LegacyKey + '\command', '', OldCommand) then
      if CompareText(OldCommand, '"' + ExpandConstant('{app}\Still.exe') + '" --edit "%1"') = 0 then
        RegDeleteKeyIncludingSubkeys(HKCU, LegacyKey);
  end;
end;
