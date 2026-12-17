@echo off
rem Kopieert Frontline Forge naar het Unity-project A:\Claude Games\lanshooter-unity
rem Eerst in Unity Hub een nieuw project maken (sjabloon Universal 3D, naam lanshooter-unity, locatie A:\Claude Games) en Unity sluiten.
set "BRON=%~dp0"
set "DOEL=%~dp0..\lanshooter-unity"
if not exist "%DOEL%\Assets" (
  echo Het Unity-project bestaat nog niet: %DOEL%
  echo Maak het eerst in Unity Hub: Nieuw project, sjabloon Universal 3D,
  echo naam lanshooter-unity, locatie A:\Claude Games. Sluit daarna Unity.
  pause
  exit /b 1
)
robocopy "%BRON%Assets\FrontlineForge" "%DOEL%\Assets\FrontlineForge" /E /NFL /NDL /NJH /NJS
robocopy "%BRON%docker" "%DOEL%\docker" /E /NFL /NDL /NJH /NJS
copy /y "%BRON%README.md" "%DOEL%\" >nul
copy /y "%BRON%.gitignore" "%DOEL%\" >nul
echo Klaar. Open het project in Unity Hub en kies Frontline Forge ^> Project opzetten.
pause
