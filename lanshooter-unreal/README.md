# Frontline Forge, Unreal-versie

Dit is de Unreal Engine 5-versie van onze LAN-shooter, naast de Godot-versie
(`A:\Claude Games\lanshooter`) en de Unity-versie. Hij heeft dezelfde regels:
tot 12 tegen 12, toeschouwers, poort 8832, "Team 1"/"Team 2" met eigen namen,
dezelfde vier wapens en de map Dagbesteding.

**Status: gecompileerd met Unreal 5.9.0, getest op 23-12-2026.** Menu, teamkeuze, wapenkeuze en
spawnen op het level Dagbesteding werken, ook via een lokale testserver. Lopen, schieten, rondes en
controllers zijn nog niet getest.

## Wat je eerst installeert (eenmalig)
1. **Epic Games Launcher** → tabblad Unreal Engine → Library → **Unreal Engine 5.9** installeren
   (~40 GB). Bij "Options" mag je Android/iOS uitvinken.
2. **Visual Studio 2022 Community** met de workload **"Game development with C++"**
   (en in "Individual components": de nieuwste Windows SDK en .NET). Nodig omdat dit een
   C++-project is.
3. Zet deze map op `A:\Claude Games\lanshooter-unreal`.
4. Dubbelklik `Scripts\Open-editor.bat`. De eerste keer duurt bouwen + shaders lang (10-30 min).
   Staat Unreal niet in `C:\Epic Games\UE_5.9`? Zet dan eerst
   `set UE_ROOT=...` of pas de regel in de .bat aan.

## Spelen
- In de editor: op Play drukken (of `Scripts\Test-client-in-editor.bat` voor een los venster).
- Hoofdmenu: **Spelen** (eigen spel; anderen kunnen meedoen op jouw IP), **Multiplayer**
  (naam + IP van de server), **Karakter**, **Instellingen**, **Admin**, **Afsluiten**.
- In het spel eerst team kiezen (of Toeschouwen), dan wapen. **M** / Start opent dit scherm opnieuw.

| Actie | Toetsenbord/muis | Xbox / PlayStation |
|---|---|---|
| Lopen / kijken | WASD / muis | linker / rechter stick |
| Schieten / richten | linker / rechter muisknop | RT / LT (R2 / L2) |
| Springen | spatie | A (kruisje) |
| Hurken | Ctrl of C vasthouden | B (rondje) tikken |
| Liggen | Z | B (rondje) even vasthouden |
| Om een muur kijken (leunen) | Q links, E rechts | LB / RB (L1 / R1) |
| Sprinten | Shift | linker stick indrukken |
| Herladen | R | X (vierkant) |
| 1e / 3e persoon | V | D-pad omhoog |
| Scorebord | Tab (vasthouden) | Select / View |
| Team/wapen kiezen | M | Start / Menu |
| Menu | Esc | - |
| Toeschouwen | klik links/rechts = volgende/vorige, spatie = vrije camera | RB/LB, Y |

PlayStation-controllers: onder Windows het makkelijkst via Steam Input of DS4Windows
(werkt dan als Xbox-controller). GOK: als omhoog/omlaag kijken met de stick omgekeerd is,
zet dan "Y-as omkeren" aan in Instellingen.

## Overdrive
Snelle modus, ieder voor zich: wapens, leven, pantser en powerups liggen in de map. De teammodus blijft gewoon bestaan.
- Hoofdmenu: **Modus** op Overdrive en dan **Deze modus spelen tegen bots** (vrienden kunnen meedoen op jouw IP), of `Scripts\Test-Overdrive-in-editor.bat`.
- Wapens: 1 t/m 6, muiswiel, Q/E, LB/RB of X. Springen vasthouden = vaart houden. Geen sprinten, hurken, liggen, leunen of herladen.
- 30 frags of 10 minuten. Bij gelijke stand wint de volgende frag. Esc / Start: menu met uitleg, en meedoen of toekijken.
- Powerups (30 s): Drieklapper (3x schade), Turbo, Schim (bijna onzichtbaar), Bolwerk (minder schade), Oplader (leven loopt op tot 200).
- Eigen oppakplekken: zet in het level een Target Point met twee Actor Tags: `Pickup` en een soort (`rocket`, `shotgun`, `sniper`,
  `rifle`, `smg`, `ammo`, `health`, `health_big`, `mega`, `shard`, `armor`, `armor_heavy` of `powerup`). Zonder zulke punten verdeelt de server alles zelf.
- Server: achter de mapnaam `?game=/Script/FrontlineForge.FFOverdriveMode?Bots=7?Frags=30?Minutes=10`, of `LANSHOOTER_MODE=overdrive`
  met `LANSHOOTER_BOTS`, `LANSHOOTER_FRAG_LIMIT` en `LANSHOOTER_ROUND_MINUTES`.
- Getallen: `FFOverdrive.h/.cpp`. Regels: `FFOverdriveMode`. Speler: `FFArena`. Beeld en geluid: `FFOverdriveFx`. HUD: `FFOverdriveHUD.cpp`.

## Redding, Vlaggenroof, Zones en Laatste Team
Vier teammodi met een doel, met bots. Kies ze in het hoofdmenu bij **Modus**, of start `Scripts\Test-modus-in-editor.bat redding`
(of `vlag`, `zones`, `laatste`). Zelfde regels en getallen als in de Unity- en Godot-versie, en ze werken op alle maps.
- **Redding**: zoek vermiste mensen (ze roepen en zwaaien), blijf er even bij en breng ze naar jullie ophaalpunt. Maximaal 2 tegelijk. Tot 7.
- **Vlaggenroof**: pak de vlag van de ander en breng hem naar je eigen vlag, die dan thuis moet staan. Tot 3.
- **Zones**: sta met meer mensen dan de ander in zone A, B of C. Elke zone levert punten op. Tot 150.
- **Laatste Team**: een leven per ronde. Het team dat overblijft wint de ronde. Tot 4 rondes.
- Eigen plekken: zet in het level een Target Point met Actor Tags. Zonder zulke punten kiest de server zelf plekken.
  - vermiste: `Survivor` en een houding (`zit`, `lig` of `hurk`), de pijl is de kijkrichting
  - ophaalpunt en vlag: `Rescue`, `Team1` of `Team2`, en eventueel de straal in meters (bijvoorbeeld `2.5`)
  - zone: `Zone` en `A`, `B` of `C`
- Server: achter de mapnaam `?game=/Script/FrontlineForge.FFGoalsMode?Mode=redding?Bots=11?Score=7?Minutes=10`, of `LANSHOOTER_MODE=redding`
  met `LANSHOOTER_BOTS`, `LANSHOOTER_SCORE_LIMIT` en `LANSHOOTER_ROUND_MINUTES`.
- Getallen: `FFGoals.h/.cpp`. Regels en bots: `FFGoalsMode`. Modellen: `FFGoal`. Stand: `FFGoalState`. HUD: `FFGoalHUD.cpp`.

## Servers
- **Zelf hosten** (geen extra installatie): Hoofdmenu → Spelen of Multiplayer → "Zelf hosten".
  Vrienden verbinden met jouw IP. Windows Firewall moet UDP 8832 toestaan.
- **Testserver op de laptop**: `Scripts\Test-server-in-editor.bat` (dedicated server via de editor,
  admin-wachtwoord `test`). Verbinden met `127.0.0.1`.
- **Dedicated server in Docker op ZimaOS**: Unreal kan een losse server alleen bouwen met de
  **engine uit de broncode** (GitHub, eerst je Epic-account aan GitHub koppelen) plus de
  **Linux cross-compile toolchain** van Epic. Daarna `Scripts\Bouw-Linux-server.bat`, dan in deze map:
  `docker build -f docker/Dockerfile -t frontlineforge-unreal-server .` en `docker/docker-compose.yml`
  gebruiken. Dat is een flinke klus (bron-engine bouwen kost uren en ~200 GB); doe het pas als
  het spel zelf goed werkt.

Instellingen van de server (Docker env of opdrachtregel):
`LANSHOOTER_TEAM1`, `LANSHOOTER_TEAM2`, `LANSHOOTER_ADMIN_PASSWORD`, `LANSHOOTER_SCORE_LIMIT` (50),
`LANSHOOTER_ROUND_MINUTES` (15). Poort 8832/UDP.

## Admin
- Hoofdmenu → Admin: kies de eerste keer een wachtwoord (alleen voor deze pc). Daar stel je
  teamnamen in en start je een server met die namen.
- In een spel: Esc → Admin, of console (~): `FFAdmin <wachtwoord> <opdracht>`.
  Opdrachten: `teamname 1 Rood`, `kick Piet`, `move Piet 2` (0 = toeschouwer), `restart`, `scorelimit 30`.
  Als host ben je altijd admin.

## De map bewerken
De map is een gewoon level: `Content/Maps/Dagbesteding`. De kleuren staan in `Content/Maps/Materials`.
1. Dubbelklik `Scripts\Open-editor.bat` of de snelkoppeling "Frontline Forge (Unreal) bewerken" op het
   bureaublad. Dagbesteding opent vanzelf.
2. Klik een muur, meubel of lamp aan en verplaats (W), draai (E) of schaal (R) hem.
   Rechts in de Outliner staat alles in mappen: Muren, Vloeren, Plafond, Meubels, Buiten, Licht en Spawns.
3. Een kleur aanpassen: open een `MI_...` in `Content/Maps/Materials` en wijzig "Color".
   Dat geldt voor alles met dat materiaal.
4. Startplekken zijn de PlayerStarts met tag `Team1`, `Team2` (12 per team) en `Spectator`.
   Verslepen mag; laat de tag staan.
5. Opslaan met Ctrl+S en testen met Play.

**Let op:** `Scripts\Map-opnieuw-maken.bat` (dat `bake_map.py` draait) maakt de map opnieuw uit de code en
**overschrijft je eigen wijzigingen**. Het vraagt eerst om "JA" en zet een kopie in `Saved\MapBackups`.

## Hoe het in elkaar zit
De spelcode staat in C++ (`Source/FrontlineForge/`). Het spel start op het level `Content/Maps/Dagbesteding`.
Heeft een level geen startplekken voor teams, dan bouwt `FFMapBuilder` de map in code.

| Bestand | Wat |
|---|---|
| `FFWeapons` | wapentabel (zelfde waarden als Godot `weapons.gd`) |
| `FFMapBuilder` | map Dagbesteding uit de plattegrond-lijsten (bron: Godot `layout.json`), buitenterrein, lampen, 12+12 spawns |
| `FFCharacter` | soldaat: lopen, hurken, sprinten, schieten, headshots, 1e/3e persoon |
| `FFGameMode` | teams (max 12), respawn 5 s, rondes, teamnamen, admin-opdrachten |
| `FFGameState` / `FFPlayerState` | teamscores, tijd, killfeed / kills, doden, headshots, schade |
| `FFPlayerController` | menu's tonen, team/wapen/profiel naar de server, toeschouwen |
| `FFHUD` | richtkruis, leven, munitie, hitmarker, killfeed, scorebord |
| `FFMenus` | hoofdmenu, karaktermaker, instellingen, admin, team- en wapenkeuze |
| `FFGameInstance` | profiel opslaan (naam, karakter, instellingen), hosten/verbinden |

## Gokken en wat nog niet af is
- **Lopen, schieten en rondes zijn nog niet getest** (zie boven). Gebouwd met Unreal 5.9.0.
- Grafisch is dit "fase 1": map en soldaat zijn opgebouwd uit gladde basisvormen met effen
  kleuren. Echte modellen/texturen (bijv. gratis van Fab/Quixel) en animaties zijn fase 2.
- Licht: geen Lumen/Nanite/virtuele schaduwen, zodat het op een Intel UHD 630 kan draaien.
  Standaard staat kwaliteit op **Laag** met 85% resolutie en max 60 fps. Of het echt soepel loopt
  op de OptiPlex moet de test uitwijzen; Unreal 5 is zwaarder dan Godot.
- Helderheid (belichting) is een gok; mogelijk moet `AutoExposureMinBrightness` in `FFMapBuilder` bij.
- Map bijgewerkt naar de Godot-versie van 16-12 avond (layout.json): uitgangen open (voordeur, nooduitgang bar),
  kantine 1 deur, ronde erker, buitenterrein met asfalt, schuren, container, auto's, fietsenstalling, bosjes,
  bomen en hek rondom. Geen adres in de game.
- Nog geen geluid, geen ramen in de rechte buitenmuren, geen bots, geen terugspoelen bij treffers
  (lag compensation; op LAN merk je dat nauwelijks). Friendly fire staat uit.
- Klassiek inputsysteem (geen Enhanced Input), omdat dat zonder assets werkt.
- Headshot = treffer boven 1,42 m vanaf de voeten (bij hurken 1,14 m, liggend alleen het hoofd zelf; zie `FFBodyPose`).
- Scorelimiet 50 kills, ronde 15 minuten, daarna 15 s scorebord en nieuwe ronde.
