[Setup]
AppId=MusicCatalogStudio
AppName=Music Catalog Studio
AppVersion=1.2.0
DefaultDirName={localappdata}\Programs\MusicCatalogStudio
PrivilegesRequired=lowest
OutputDir=dist
OutputBaseFilename=MusicCatalogStudio_1.2.0_Setup
Compression=lzma2
SolidCompression=yes
ArchitecturesAllowed=x64compatible
UninstallDisplayIcon={app}\MusicCatalogStudio.exe
[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
[Icons]
Name: "{autoprograms}\Music Catalog Studio"; Filename: "{app}\MusicCatalogStudio.exe"
[Run]
Filename: "{app}\MusicCatalogStudio.exe"; Description: "Launch Music Catalog Studio"; Flags: nowait postinstall skipifsilent
