@echo off
rem Teammodus met een doel tegen 7 bots: Test-modus-in-editor.bat redding (of vlag, zones, laatste).
rem Tweede woord = map (standaard Dagbesteding). Daarna extra opties, bijvoorbeeld -odtest -odseconds=60: beelden in Saved\Screenshots, stopt vanzelf.
set MODUS=%~1
if "%MODUS%"=="" set MODUS=redding
set KAART=%~2
if "%KAART%"=="" set KAART=Dagbesteding
if "%UE_ROOT%"=="" set UE_ROOT=C:\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
"%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor.exe" "%PROJ%" "/Game/Maps/%KAART%?listen?game=/Script/FrontlineForge.FFGoalsMode?Mode=%MODUS%?Bots=7" -game -windowed -ResX=1280 -ResY=720 -log %3 %4 %5 %6
