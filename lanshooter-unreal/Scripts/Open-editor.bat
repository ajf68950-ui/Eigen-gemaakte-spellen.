@echo off
rem Opent het project in de Unreal Editor (bouwt eerst de C++-code).
rem Pas UE_ROOT aan als Unreal ergens anders staat.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Program Files\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
call "%UE_ROOT%\Engine\Build\BatchFiles\Build.bat" FrontlineForgeEditor Win64 Development -Project="%PROJ%" -WaitMutex
if errorlevel 1 ( echo. & echo BOUWEN MISLUKT - stuur de foutmelding hierboven naar Claude. & pause & exit /b 1 )
start "" "%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor.exe" "%PROJ%"
