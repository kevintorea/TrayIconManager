@echo off
setlocal
cd /d "%~dp0"
dotnet publish "TrayIconManager\TrayIconManager.csproj" -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:IncludeNativeLibrariesForSelfExtract=true
if errorlevel 1 (
  echo.
  echo ERROR: No se pudo compilar. Comprueba que tienes instalado .NET 8 SDK.
  pause
  exit /b 1
)
echo.
echo Compilacion terminada.
echo Ejecutable:
echo %~dp0TrayIconManager\bin\Release\net8.0-windows\win-x64\publish\TrayIconManager.exe
pause
