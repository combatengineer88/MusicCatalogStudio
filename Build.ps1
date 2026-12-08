$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0' }
dotnet publish src/MusicCatalogStudio.csproj -c Release -r win-x64 --self-contained true -o publish
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Compress-Archive -Path publish\* -DestinationPath MusicCatalogStudio_1.4.1_win-x64.zip -Force
$iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (Test-Path $iscc) { & $iscc Installer.iss; if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' } } else { Write-Host 'Portable ZIP built. Install Inno Setup 6 to build the installer.' }
