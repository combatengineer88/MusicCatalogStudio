[Setup]
SetupIconFile=src\MusicCatalogStudio.ico
AppId=MusicCatalogStudio
AppName=Music Catalog Studio
AppVersion=1.4.1
DefaultDirName={localappdata}\Programs\MusicCatalogStudio
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=MusicCatalogStudio_1.4.1_Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
UninstallDisplayIcon={app}\MusicCatalogStudio.exe
[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Music Catalog Studio"; Filename: "{app}\MusicCatalogStudio.exe"; IconFilename: "{app}\MusicCatalogStudio.exe"
[Run]
Filename: "{app}\MusicCatalogStudio.exe"; Description: "Launch Music Catalog Studio"; Flags: nowait postinstall skipifsilent
