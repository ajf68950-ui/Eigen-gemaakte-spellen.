@echo off
rem Bouwt de dedicated server voor Linux (voor Docker op ZimaOS).
rem VEREIST: (1) Unreal Engine uit de broncode (GitHub), niet de Launcher-versie,
rem          (2) de Linux cross-compile toolchain van Epic (zie README).
rem Zet UE_ROOT naar je bron-engine, bijv.:  set UE_ROOT=A:\UnrealEngine
if "%UE_ROOT%"=="" set UE_ROOT=A:\UnrealEngine
set PROJ=%~dp0..\FrontlineForge.uproject
call "%UE_ROOT%\Engine\Build\BatchFiles\RunUAT.bat" BuildCookRun -project="%PROJ%" -server -noclient -serverplatform=Linux -serverconfig=Shipping -build -cook -stage -pak -archive -archivedirectory="%~dp0..\Build" -utf8output
pause
