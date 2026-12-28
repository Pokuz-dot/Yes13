@echo off
chcp 65001 >nul
cd /d "%~dp0"

if exist "Avalo.exe" (
    "Avalo.exe" %*
) else (
    dotnet run --project Avalo.csproj -- %*
)
if errorlevel 1 pause
