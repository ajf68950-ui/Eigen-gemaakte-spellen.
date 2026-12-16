@echo off
rem Start het spel los van de editor (venster). Meerdere keer starten = meerdere spelers.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Program Files\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
start "" "%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor.exe" "%PROJ%" -game -windowed -ResX=1280 -ResY=720 -log
