# Frontline Forge – Unity-versie

Dezelfde LAN-shooter als de Godot-versie, nu in **Unity 6 (URP)** met
**Netcode for GameObjects**. Tot 12 tegen 12, spectators, server op poort
**8832 (UDP)**, dedicated Linux-server voor Docker op ZimaOS.

Alles wordt in code opgebouwd (map, soldaten, wapens, menu's), dus er zijn
geen losse scenes of prefabs om kwijt te raken.

## Wat zit erin

| Onderdeel | Waar |
|---|---|
| Opstarten, menu ↔ spel, dedicated server | `Scripts/Core/App.cs` |
| Instellingen (naam, gevoeligheid, FOV, kwaliteit, volume…) | `Scripts/Core/Settings.cs`, `UI/SettingsPanel.cs` |
| Wapens (zelfde tabel als Godot) | `Scripts/Core/Weapons.cs` |
| Karakter (zelfde keuzes als Godot) | `Scripts/Core/CharacterData.cs`, `Game/CharacterRig.cs`, `UI/CharacterCreator.cs` |
| Netwerk (Netcode, eigen berichten) | `Scripts/Net/Net.cs`, `Net/Packet.cs` |
| Server: teams, schieten, headshots, rondes, bots, admin | `Scripts/Server/ServerGame.cs` |
| Eigen speler, 1e/3e persoon, schieten | `Scripts/Client/PlayerController.cs` |
| Andere spelers, spectator, HUD | `Client/Avatar.cs`, `Client/ClientGame.cs`, `UI/Hud.cs` |
| Hoofdmenu (Spelen, Multiplayer, Admin, Karakter, Instellingen, Afsluiten) | `Scripts/UI/MainMenu.cs` |
| Map Dagbesteding (naar de plattegrond) + Testarena, bewerkbare maps | `Scripts/Maps/`, `Editor/FFMapTools.cs` |
| Project inrichten + bouwen (editor-menu) | `Setup/FFSetup.cs`, `Setup/FFBuild.cs` |
| Docker | `docker/Dockerfile`, `docker/docker-compose.yml` |

## Installeren (eenmalig)

1. Installeer **Unity Hub** en activeer een **Personal**-licentie.
2. Installeer in Unity Hub de nieuwste **Unity 6 LTS** met deze modules:
   - Windows Build Support (Mono) – staat meestal al aan op Windows
   - **Linux Build Support (Mono)**
   - **Linux Dedicated Server Build Support** (voor de Docker-server)
3. Maak in Unity Hub een **nieuw project** met het sjabloon **Universal 3D**,
   naam `lanshooter-unity`, locatie `A:\Claude Games`.
4. Sluit Unity. Dubbelklik in `A:\Claude Games\lanshooter-unity-bestanden` op
   **Zet in Unity-project.bat**. Die kopieert `Assets/FrontlineForge`, `docker/`,
   `README.md` en `.gitignore` naar `A:\Claude Games\lanshooter-unity`.
5. Open het project weer. Onderin (Console) zie je dat Netcode for GameObjects
   en Input System automatisch worden toegevoegd. Vraagt Unity om te
   herstarten (nieuwe invoer): ja.
6. Kies in de menubalk **Frontline Forge › Project opzetten**.
7. Druk op **Play**. Je ziet het hoofdmenu.

## Spelen

- **Spelen**: je bent zelf de server (host), kies map en aantal bots.
  Vrienden doen mee via *Multiplayer* op jouw IP-adres, poort 8832.
- **Multiplayer**: IP van een server invullen (bijv. de ZimaOS-server).
- **Admin**: eerst een eigen wachtwoord voor deze pc. Daarna verbind je als
  admin met een server (server-wachtwoord = `LANSHOOTER_ADMIN_PASSWORD`).
  Teamnamen, spelers verplaatsen of kicken, map wisselen, bots, ronde herstarten.
  In het spel: **F2**. Bij *Spelen* ben je automatisch admin.

Besturing

| | Toetsenbord + muis | Xbox / PlayStation |
|---|---|---|
| Lopen / kijken | WASD / muis | linker- / rechterstick |
| Schieten / richten | links / rechts | RT / LT (R2 / L2) |
| Springen | spatie | A (kruis) |
| Hurken | Ctrl of C vasthouden | B (rondje) tikken |
| Liggen | Z | B (rondje) even vasthouden |
| Om een muur kijken (leunen) | Q links, E rechts | LB / RB (L1 / R1) |
| Sprinten | Shift | L3 |
| Herladen | R | X (vierkant) |
| 1e / 3e persoon | V | Y (driehoek) of d-pad omhoog |
| Scorebord | Tab | View / Share |
| Kaart (groot) | M | d-pad omlaag |
| Team en wapen | B | via Menu / Options |
| Menu | Esc | Menu / Options |
| Spectator: volgende speler / vrije camera | klik / spatie | RB / A |

Springen terwijl je hurkt of ligt betekent: opstaan. Liggend en gehurkt schiet je
nauwkeuriger. Liggen en leunen werken alleen in Team Deathmatch; in Overdrive wisselen
Q/E en LB/RB van wapen.

De minimap staat standaard rechtsboven. In **Instellingen** kies je de hoek
(of zet je hem uit), de grootte en of hij meedraait met je kijkrichting.
Op de kaarten zie je jezelf en je teamgenoten, tegenstanders niet. De grote
kaart heeft vakken (A1, B2, ...) zodat je kunt zeggen waar je bent.

## Overdrive (ieder voor zich, met powerups)

Tweede spelmodus naast Team Deathmatch. Kies hem bij *Spelen* onder **Modus**, of
in het spel via Admin (F2) › *Wissel modus*. Tot 24 spelers, eerste met 30 frags wint;
is het na 10 minuten gelijk, dan beslist de volgende frag.

- Je begint met een pistool zonder munitielimiet. Wapens liggen in de map: Horzel SMG,
  FF-7, Donderbus (hagel), Hamer (raketwerper) en Langboog. Herladen hoeft niet.
- Wisselen: 1 t/m 6, muiswiel of Q/E. Controller: LB/RB of d-pad links/rechts.
- Je loopt sneller. Houd springen vast om door te blijven springen en vaart te houden.
  Een raket op de grond lanceert je omhoog (kost health).
- Health en armor boven de 100 lopen langzaam terug naar 100.
- Powerups duren 30 seconden en liggen op twee vaste plekken, elke keer een andere:

| Powerup | Effect |
|---|---|
| Drieklapper | 3x schade |
| Turbo | sneller lopen en schieten |
| Schim | bijna onzichtbaar |
| Bolwerk | veel minder schade |
| Oplader | health loopt op tot 200 |

Ga je dood, dan laat je je wapen en je powerups vallen. Powerups, megahart en zwaar
pantser staan als gekleurde stip op de minimap zodra ze klaarliggen.

**Oppakplekken**: het spel zoekt zelf bereikbare plekken, in elke map. Wil je ze zelf
kiezen, zet dan MapMarkers met soort **Pickup** in de map-prefab en vul bij *Item* in wat
er ligt (bijv. `Powerup`, `Mega`, `Rocket`). Zodra er één Pickup staat, gebruikt het spel
alleen jouw plekken.

Alle getallen (snelheid, schade, tijden) staan bovenin `Core/Modes.cs` en in de tabel
`ArenaList` in `Core/Weapons.cs`.

Snel testen zonder menu: `FrontlineForge.exe -autoplay dagbesteding -mode overdrive -bots 7`.

## Teammodi met een doel

Naast Team Deathmatch en Overdrive zijn er vier teammodi. Kies ze bij *Spelen* onder
**Modus**, via Admin (F2) of op een server met `LANSHOOTER_MODE`.

| Modus | `LANSHOOTER_MODE` | Doel |
|---|---|---|
| Redding | `redding` | Zoek vermiste mensen. Blijf even bij iemand staan, dan loopt die achter je aan. Breng hem naar jullie ophaalpunt. Eerste met 7 wint. |
| Vlaggenroof | `vlag` | Pak de vlag van de ander en raak je eigen vlag aan. Eerste met 3 wint. |
| Zones | `zones` | Verover zone A, B en C. Elke zone geeft om de 2,5 s een punt. Eerste met 150 wint. |
| Laatste Team | `laatste` | Eén leven per ronde van 2,5 minuut. Eerste met 4 rondes wint. |

- **Redding**: vermisten staan niet op de kaart. Ze roepen om hulp als je in de buurt bent.
  Je kunt twee mensen tegelijk meenemen. Word je uitgeschakeld, dan blijven ze zitten en
  mag iedereen ze meenemen. Na elke redding raakt er weer iemand vermist.
- **Vlaggenroof**: scoren kan alleen als je eigen vlag thuis staat. Een vlag op de grond
  breng je terug door hem aan te raken; na 25 s gaat hij vanzelf terug.
- **Zones**: met meer mensen in een zone gaat het sneller (tot drie).

**Plekken in de map**: zonder markeringen zoekt het spel zelf plekken. Zelf kiezen kan met
MapMarkers: **Survivor** (*Item* = `zit`, `lig` of `hurk`), **Rescue** (*Item* = `straal;team`,
bijvoorbeeld `3;1`; ook de plek van de vlag) en **Zone** (*Item* = `A`, `B` of `C`).
De getallen staan in `GoalRules` in `Core/Modes.cs`.

## Maps zelf bewerken

Maps worden in code gebouwd, maar je kunt ze omzetten naar een gewone Unity-prefab
en die zelf bewerken.

1. Menu **Frontline Forge › Maps › Dagbesteding bewerkbaar maken**. Dat maakt
   `Assets/FrontlineForge/Resources/FFMaps/dagbesteding.prefab` en opent hem.
2. Bewerk naar hartenlust: muren en meubels verschuiven of weghalen, eigen modellen
   of Asset Store-spullen erin slepen, lampen zetten. Ruimtes moeten wel een collider
   hebben (anders loop je erdoorheen).
3. Spawnplekken, botpunten en de startplek van de spectator staan onder **Markers**
   (blauw = Team 1, rood = Team 2, geel = botpunt). Verplaats of dupliceer ze; de pijl
   is de kijkrichting.
4. Naam, omschrijving, omgevingslicht en mist staan in het onderdeel **MapInfo**
   bovenaan de prefab.
5. Bewaar (Ctrl+S) en druk op Play of bouw opnieuw. Het spel en de server gebruiken
   nu jouw versie.

- **Nieuwe lege map**: grond, zon en 12+12 spawns om mee te beginnen. De id is de
  bestandsnaam van de prefab; hernoem het bestand voor een andere id (bijv. voor
  `LANSHOOTER_MAP`).
- Let op: *bewerkbaar maken* opnieuw kiezen overschrijft jouw aanpassingen (je krijgt
  eerst een waarschuwing). Haal je de prefab weg, dan gebruikt het spel weer de map uit code.
- Meshes en materialen van een omgezette map staan in `Assets/FrontlineForge/Maps/<id>/`.

## Licht en materialen

- Na het verplaatsen van muren of lampen: **Frontline Forge › Maps › Licht bakken**. Dat verandert
  alleen het licht, niet jouw aanpassingen. Zonder opnieuw bakken blijft de oude schaduw staan.
- Eigen modellen uit de Asset Store: zet *Generate Lightmap UVs* aan bij het model.
- Modellen (auto's, stoelen, bomen...) staan in `Resources/FFModels` en worden gemaakt met `tools/models.py`.
- Texturen en lucht: Poly Haven (polyhaven.com), licentie CC0. Ophalen met `tools/textures.py` en `tools/sky.py`.

## Bouwen

- **Frontline Forge › Bouw Windows-spel** → `Builds/Windows/FrontlineForge.exe`
- **Frontline Forge › Bouw Linux-server (Docker)** → `Builds/LinuxServer/`

## Server in Docker (ZimaOS)

Na *Bouw Linux-server*, in de projectmap:

```
docker build -f docker/Dockerfile -t frontline-forge-unity-server .
docker compose -f docker/docker-compose.yml up -d
```

Instellingen via omgevingsvariabelen (of `-port`, `-map`, … op de commandoregel):

| Variabele | Standaard | Betekenis |
|---|---|---|
| `LANSHOOTER_PORT` | 8832 | UDP-poort |
| `LANSHOOTER_MAP` | dagbesteding | `dagbesteding` of `arena` |
| `LANSHOOTER_MODE` | team | `team` of `overdrive` |
| `LANSHOOTER_BOTS` | 0 | bots om teams op te vullen |
| `LANSHOOTER_NAME` | Frontline Forge server | servernaam |
| `LANSHOOTER_TEAM1` / `_TEAM2` | Team 1 / Team 2 | teamnamen |
| `LANSHOOTER_ADMIN_PASSWORD` | (leeg = uit) | admin-wachtwoord |
| `LANSHOOTER_TIMELIMIT` | 600 | rondetijd in seconden |
| `LANSHOOTER_SCORELIMIT` | 50 (Overdrive 30) | kills om te winnen |

## Gokken (later aan te passen)

- Wapenwaarden, respawn 5 s, geen friendly fire: zelfde gok als Godot.
- Ronde = Team Deathmatch, 10 minuten of 50 kills, 12 s pauze.
- Beweging gaat van de speler naar de server (server controleert snelheid);
  treffers, schade en munitie beslist de server (met terugspoelen voor ping).
- Arm-houding van de soldaat en de positie van het wapen in 1e persoon zijn
  op gevoel gezet; finetunen in Unity.
- Grafische presets (Laag/Midden/Hoog) zijn een eerste inschatting voor de
  OptiPlex 3070; testen en bijstellen.
- Bots lopen tussen lampposities en schieten op zicht (voor oefenen, niet slim).

## Wat is getest

De code is in de cloud gecompileerd tegen de Unity-bibliotheken en
nagebootste versies van Netcode, Input System, uGUI en URP: geen fouten.
Hij is nog **niet** in Unity zelf gedraaid. De editor-scripts (`Setup/`) zijn
niet meegecompileerd. Verwacht bij de eerste keer openen dus mogelijk een
paar kleine foutjes; stuur de rode regels uit de Console door.
