# Maps bakken voor Godot

De maps in `maps/baked/` komen uit dezelfde mapcode als de Unity-versie
(`lanshooter-unity/Assets/FrontlineForge/Scripts/Maps`). Het licht is vooraf berekend in
Blender, dus tijdens het spelen zijn er geen lampen of schaduwen nodig.

- Opnieuw bakken: `bash tools/maps_bakken/bakken.sh dagbesteding` (of `arena`, `ziekenhuis`).
- Nieuwe map: regel in `kaarten.py`; lampen, zon en lucht (`foto/lucht_<id>.hdr`) komen uit de mapcode.
- `WERK=/tmp/map` bewaart de tussenstappen, dan kun je `naar_godot.py` en `maak_scene.gd` los herhalen.
- `uitvoer/` haalt de vormen en botsing uit de Unity-code, zonder Unity.
- `bake.py` berekent het licht, `naar_godot.py` haalt ruis weg, `maak_scene.gd` maakt de scenes.
- Oude versie van Dagbesteding terug: zet `GEBAKKEN` op `false` in
  `maps/dagbesteding/dagbesteding_builder.gd`.
- `wereld_scene.py` maakt `maps/<id>/<id>_world.tscn` met spawns, vermisten, ophaalpunten en zones.
- Foto-texturen en lucht: Poly Haven, CC0 (vrij te gebruiken).
