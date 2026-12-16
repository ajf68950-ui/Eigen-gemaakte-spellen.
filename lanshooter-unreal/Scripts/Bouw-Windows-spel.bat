@echo off
rem Maakt een speelbare Windows-versie in Build\Windows (kopieer die map naar elke pc).
if "%UE_ROOT%"=="" set UE_ROOT=C:\Program Files\Epic Games\UE_5.8
set PROJ=%~dp0..\FrontlineForge.uproject
call "%UE_ROOT%\Engine\Build\BatchFiles\RunUAT.bat" BuildCookRun -project="%PROJ%" -platform=Win64 -clientconfig=Shipping -build -cook -stage -pak -archive -archivedirectory="%~dp0..\Build" -utf8output
pause
