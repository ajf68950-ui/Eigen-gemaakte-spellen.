@echo off
rem Maakt de levels Dagbesteding_Licht, Testarena en Ziekenhuis uit de map Import (zie import_gebakken.py).
rem Sluit eerst de Unreal Editor. Het level Dagbesteding blijft zoals het is.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
"%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" "%PROJ%" -ExecutePythonScript="%~dp0import_gebakken.py" -unattended -nosound -nosplash -RenderOffScreen
if errorlevel 1 echo MISLUKT - zie Saved\Logs\FrontlineForge.log
pause
