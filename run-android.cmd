@echo off
cd /d "%~dp0"
title Uno Survey (Android)
echo Plug in the phone with USB debugging on. The app installs and opens on it.
dotnet build UnoSurvey\UnoSurvey.csproj -f net10.0-android -c Release -t:Run
if errorlevel 1 pause
