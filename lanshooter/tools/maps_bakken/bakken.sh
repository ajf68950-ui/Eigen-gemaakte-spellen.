#!/bin/bash
# Bakt een map opnieuw vanuit de Unity-mapcode: bash bakken.sh dagbesteding   (of arena, ziekenhuis)
# Nodig: dotnet 8, python3 met bpy scipy pillow pyoidn, en Godot 4.8 (GODOT=/pad/naar/godot). Duurt 5 tot 20 minuten.
set -e
MAP=$1; HIER=$(cd "$(dirname "$0")" && pwd); PROJ=$(cd "$HIER/../.." && pwd); GODOT=${GODOT:-godot}
export FF=${FF:-$PROJ/../lanshooter-unity/Assets/FrontlineForge}; W=${WERK:-}; [ -n "$W" ] || { W=$(mktemp -d); trap 'rm -rf "$W"' EXIT; }
cp -r "$HIER/uitvoer" "$W/uitvoer"; sed -i "s#../../../../lanshooter-unity/Assets/FrontlineForge#$FF#" "$W/uitvoer/h.csproj"
(cd "$W/uitvoer" && FF="$FF" dotnet run -- "$MAP" "$W/$MAP.bin")
LAMP=${LAMP:-60} python3 "$HIER/bake.py" "$W/$MAP.bin" "$W/uit" x "${RES:-2048}" "${STRALEN:-72}" ${PUNTSTRALEN:-48}
python3 "$HIER/naar_godot.py" "$W/uit" "$W/$MAP.bin.col" "$MAP" "$PROJ" "$FF/Resources/FFTextures"
[ "$MAP" = arena ] || [ "$MAP" = dagbesteding ] || python3 "$HIER/wereld_scene.py" "$W/$MAP.bin.json" "$PROJ"
"$GODOT" --headless --path "$PROJ" --import
"$GODOT" --headless --path "$PROJ" -s tools/maps_bakken/maak_scene.gd -- "$MAP"
rm -rf "$PROJ/maps/baked/_tussen"
