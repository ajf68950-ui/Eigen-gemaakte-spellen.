# Testmap + speler

Grijze low-poly testbaan (80 x 80 m) om lopen, rennen, springen en kijken te testen.

## Starten
1. Installeer **Godot 4.8** (standaardversie, niet .NET) van godotengine.org.
2. Open `lanshooter/project.godot` in Godot.
3. Druk op **F5** (of open `maps/testmap/testmap.tscn` en druk op **F6**).

## Besturing
| Actie | Toetsenbord/muis | Xbox | PlayStation |
|---|---|---|---|
| Lopen | WASD of pijltjes | Linkerstick | Linkerstick |
| Kijken | Muis | Rechterstick | Rechterstick |
| Sprinten | Shift (vasthouden) | L3 klikken (blijft aan tot je stopt) | L3 klikken |
| Springen | Spatie | A | Kruisje |
| Muis los / pauze | Esc | Start | Options |
| Hulp aan/uit | F3 | Back/View | Share/Create |
| Terug naar start | R | | |

## Wat staat er op de map
- Dekking van 1,2 m (hurken, later) en 2,5 m in het midden, kratten verspreid.
- Twee gebouwtjes (west en oost) met een ingang.
- Uitkijkplatform van 3 m (noord) met trap en helling.
- Springtest: blokken van 0,5 / 1,0 / 1,5 m (1,0 m is het maximum).
- Gat-springtest: 2, 3 en 4 m.
- Hellingen van 15°, 30°, 45° (net te lopen) en 55° (te steil).
- Twee spawnpunten (SpawnA, SpawnB) voor later team-spel.

## Blokken toevoegen
Open `testmap_builder.gd` en zet een regel bij in `BLOCKS`:
`[Vector3(x, y, z), Vector3(breedte, hoogte, diepte), "prop"]` (y = midden van het blok).

## Prestaties (Intel UHD 630)
- Compatibility-renderer (OpenGL 3.3), geen MSAA, geen glow/fog/SSAO.
- Eén zon met schaduw over 2 splits tot 50 m, kleine schaduwkaart (2048).
- Alleen boxen en 3 gedeelde materialen met een 64x64 rastertextuur.
- Het FPS-getal staat linksboven. Lukt 60 fps niet, zet dan eerst in de Sun-node
  `shadow_enabled` uit en meld het even.
