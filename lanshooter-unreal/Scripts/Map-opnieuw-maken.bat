@echo off
rem Maakt Content\Maps\Dagbesteding opnieuw vanuit de code (FFMapBuilder).
rem LET OP: je eigen aanpassingen aan de map gaan dan weg (kopie in Saved\MapBackups).
rem Sluit eerst de Unreal Editor.
if "%UE_ROOT%"=="" set UE_ROOT=C:\Epic Games\UE_5.9
set PROJ=%~dp0..\FrontlineForge.uproject
if not exist "%~dp0..\Content\Maps\Dagbesteding.umap" goto bake
echo De map bestaat al. Opnieuw maken gooit je eigen aanpassingen weg.
set ANTW=
set /p ANTW=Typ JA om door te gaan:
if /i not "%ANTW%"=="JA" exit /b 1
set FF_BAKE_OVERWRITE=1
:bake
"%UE_ROOT%\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" "%PROJ%" -run=pythonscript -script="%~dp0bake_map.py" -unattended -nullrhi -nosound
if errorlevel 1 echo MISLUKT - zie Saved\Logs\FrontlineForge.log
pause
