@echo off
setlocal
cd /d "%~dp0" || exit /b 1

rem Also support an SDK installed with dotnet-install for the current user.
if exist "%USERPROFILE%\.dotnet\sdk\10.*" set "PATH=%USERPROFILE%\.dotnet;%PATH%"
dotnet --list-sdks 2>nul | findstr /r "^[1-9][0-9]\." >nul
if errorlevel 1 (
    echo Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0
    exit /b 1
)

dotnet build ParoTray.sln -c Release --nologo -warnaserror || exit /b 1
dotnet test ParoTray.sln -c Release --no-build --nologo || exit /b 1

dotnet msbuild src\ParoTray\ParoTray.csproj -t:PackagePortable -p:Configuration=Release -nologo || exit /b 1

echo Ready: artifacts\paro-tray.exe
