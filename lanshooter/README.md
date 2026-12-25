# Frontline Forge

Eigen LAN-shooter voor onze game-avonden: tot **12 tegen 12**, met toeschouwers,
eigen server (later als Docker op ZimaOS), website en admin dashboard.
"Frontline Forge" is een werktitel.

Gemaakt met **Godot 4.8** en de **Compatibility-renderer** (OpenGL 3.3). Daardoor
draait het ook op oude pc's zonder videokaart, zoals een Dell OptiPlex 3070
(Intel UHD 630).

## Wat werkt er nu (versie 0.1.0)

- Voorscherm met knoppen: *Testmap spelen*, *Server joinen* (nog uit), *Instellingen*, *Afsluiten*.
- Instellingenscherm: spelernaam, muis- en controllergevoeligheid, Y-as omkeren,
  FOV, render-schaal, volledig scherm, V-Sync en volume. Wordt opgeslagen.
- Houdingen (niet in Overdrive): hurken = Ctrl of C vasthouden (controller: B/rondje tikken), liggen = Z (B/rondje even
  vasthouden), om een muur kijken = Q en E (LB/RB, L1/R1), springen = spatie (A/kruisje). Springen als je hurkt of ligt = opstaan.
  Test: `godot --headless --path . --script res://test/houdingen.gd` (of met beeld: `-- --shots=<map>`).
- Menu werkt met muis, toetsenbord en controller (pijltjes/stick + A of Kruisje).

De testmap, de speler en de server komen uit aparte onderdelen die nu gebouwd worden.

## Zo start je het

1. Download **Godot 4.8 stable** (de gewone versie, niet .NET) via
   <https://godotengine.org/download>. Uitpakken is genoeg, installeren hoeft niet.
2. Start Godot, klik op **Importeren** en kies het bestand `project.godot` in deze map.
3. Druk op **F5** (of de afspeelknop rechtsboven) om het spel te starten.

De eerste keer importeert Godot de bestanden; dat duurt even.

### Tips voor oude pc's (OptiPlex 3070)

- Zet in *Instellingen* de **render-schaal** op 0.6 tot 0.75: de wereld wordt dan
  op lagere resolutie getekend, de menu's blijven scherp.
- Laat V-Sync aan om haperen te voorkomen.

## Overdrive (ieder voor zich, met powerups)

Tweede spelmodus naast de teammodus: heel snel bewegen, wapens, leven, pantser en
powerups oppakken. De eerste met 30 frags wint, na 10 minuten wint wie voorstaat.

- Tegen bots: hoofdmenu, *Spelen*, *Overdrive tegen bots*.
- Als server: `FrontlineForge.console.exe --headless -- --server --mode=overdrive --bots=7`
  (Docker: `LANSHOOTER_MODE=overdrive`, `LANSHOOTER_BOTS`, `LANSHOOTER_FRAG_LIMIT`,
  `LANSHOOTER_ROUND_MINUTES`). Zonder `--mode` draait de server de teammodus.
- Getallen: `shared/overdrive_rules.gd`. Server: `net/overdrive_server.gd`. Beeld en
  geluid: `client/overdrive_view.gd` en `client/overdrive_hud.gd`.
- Eigen oppakplekken in een map: zet `Marker3D`'s in de groep `pickup` met metadata
  `item` (`rocket`, `mega`, `armor_heavy`, `powerup` enz.). Zonder die markers verdeelt
  de server alles zelf over de map.
- Een nieuwe client werkt nog met een oudere server, maar dan alleen in de teammodus.

## Teammodi met een doel

| Modus | `--mode` / `LANSHOOTER_MODE` | Doel |
|---|---|---|
| Redding | `redding` | Zoek vermiste mensen en breng ze naar jullie ophaalpunt. Eerste met 7 wint. |
| Vlaggenroof | `vlag` | Pak de vlag van de ander en breng hem naar je eigen vlag. Eerste met 3 wint. |
| Zones | `zones` | Verover en bewaak zone A, B en C. Eerste met 150 punten wint. |
| Laatste Team | `laatste` | Eén leven per ronde van 2,5 minuut. Eerste met 4 rondes wint. |

- Tegen bots: hoofdmenu, *Spelen*, *Tegen bots: kies een modus*. Stand bekijken: Tab.
- Als server: `FrontlineForge.console.exe --headless -- --server --mode=redding --bots=11`
  (Docker: `LANSHOOTER_MODE`, `LANSHOOTER_BOTS`, `LANSHOOTER_SCORE_LIMIT`, `LANSHOOTER_ROUND_MINUTES`).
- Getallen: `shared/goal_rules.gd` (zelfde als in Unity en Unreal). Server: `net/goals_server.gd`.
  Beeld en geluid: `client/goal_view.gd` en `client/goal_hud.gd`.
- Eigen plekken in een map met `Marker3D`'s in een groep: `survivor` (metadata `pose`: `zit`, `lig`
  of `hurk`), `rescue` (metadata `team` 1 of 2 en `radius`; ook de plek van de vlag) en `zone`
  (metadata `name`: `A`, `B` of `C`). Zonder die markers zoekt de server zelf plekken.
- Iedereen heeft deze versie nodig, ook de server. In de teammodus werkt een oudere server nog.
- Controleren: `test/doelen_regels.gd` (regels) en `test/doelen.gd` (beelden).

## Mappenindeling

| Map | Inhoud |
|---|---|
| `autoload/` | Globale scripts, o.a. `GameConfig` (instellingen en vaste waarden) |
| `client/` | Menu's, instellingen, HUD en scorebord |
| `player/` | Speler: besturing (toetsenbord/muis + Xbox/PlayStation-controller) |
| `maps/` | Eén submap per map, bv. `maps/testmap/` |
| `shared/` | Gedeeld door client en server: wapens, teams, rondes, score |
| `net/` | Netwerkcode (verbinden, hosten, synchroniseren) |
| `server/` | Dedicated server en Dockerfile |
| `docker/` | docker-compose voor ZimaOS |
| `web/` | Website (`site/`) en admin dashboard (`admin/`), los van Godot |

`web/` en `docker/` hebben een `.gdignore`, zodat Godot ze overslaat.

## Exporteren

In `export_presets.cfg` staan drie presets: **Windows**, **Linux** en
**Linux Server** (headless, zonder graphics, voor Docker). Godot vraagt de
eerste keer om de *export templates* te downloaden (Editor → Export-sjablonen beheren).
Builds komen in `build/` en worden niet in git gezet.

## Aannames (graag checken)

- Standaard serverpoort is **8832** (UDP). Maximaal **8 toeschouwers**: gekozen als
  beginwaarde. Beide staan in `autoload/game_config.gd`.
- Werktitel *Frontline Forge* kan nog veranderen.
