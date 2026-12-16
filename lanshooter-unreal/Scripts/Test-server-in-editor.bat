@echo off
rem Start een dedicated server met de editor-bestanden (geen bron-engine nodig).
rem Alleen om te testen op de laptop; voor Docker zie Bouw-Linux-server.bat.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Program Files\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
"%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor.exe" "%PROJ%" /Engine/Maps/Entry -server -log -port=8832 -AdminPassword=test
