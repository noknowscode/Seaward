@echo off
rem Builds and runs the desktop head (Skia, Win32).
cd /d "%~dp0"
title Uno Survey (desktop)
dotnet run -f net10.0-desktop --project UnoSurvey\UnoSurvey.csproj
if errorlevel 1 pause
