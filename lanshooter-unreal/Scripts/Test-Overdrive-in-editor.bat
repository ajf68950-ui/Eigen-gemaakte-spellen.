@echo off
rem Overdrive tegen 7 bots, met de editor-bestanden. Extra: -odtest -odseconds=60 maakt beelden in Saved\Screenshots en stopt vanzelf.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
"%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor.exe" "%PROJ%" "/Game/Maps/Dagbesteding?listen?game=/Script/FrontlineForge.FFOverdriveMode?Bots=7" -game -windowed -ResX=1280 -ResY=720 -log %*
