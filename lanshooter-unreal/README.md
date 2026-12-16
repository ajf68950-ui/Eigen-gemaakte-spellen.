# Frontline Forge, Unreal-versie

Dit is de Unreal Engine 5-versie van onze LAN-shooter, naast de Godot-versie
(`A:\Claude Games\lanshooter`) en de Unity-versie. Hij heeft dezelfde regels:
tot 12 tegen 12, toeschouwers, poort 8832, "Team 1"/"Team 2" met eigen namen,
dezelfde vier wapens en de map Dagbesteding.

**Status: eerste versie, nog niet gecompileerd.** De code is geschreven zonder
Unreal bij de hand (de laptop was offline). Reken op een paar compileerfouten bij
de eerste keer bouwen; stuur die naar Claude, dan worden ze opgelost.

## Wat je eerst installeert (eenmalig)
1. **Epic Games Launcher** → tabblad Unreal Engine → Library → **Unreal Engine 5.8** installeren
   (~40 GB). Bij "Options" mag je Android/iOS uitvinken.
2. **Visual Studio 2022 Community** met de workload **"Game development with C++"**
   (en in "Individual components": de nieuwste Windows SDK en .NET). Nodig omdat dit een
   C++-project is.
3. Zet deze map op `A:\Claude Games\lanshooter-unreal`.
4. Dubbelklik `Scripts\Open-editor.bat`. De eerste keer duurt bouwen + shaders lang (10-30 min).
   Staat Unreal niet in `C:\Program Files\Epic Games\UE_5.8`? Zet dan eerst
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
| Hurken | Ctrl of C | B (rondje) |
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

## Hoe het in elkaar zit
Alles staat in C++ (`Source/FrontlineForge/`), er zijn geen .uasset- of .umap-bestanden nodig:
het spel start op de lege engine-map en bouwt de map in code.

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
- **Niet getest/gecompileerd** (zie boven). Unreal-versie 5.8 is de nieuwste op dit moment.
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
- Headshot = treffer boven 1,42 m vanaf de voeten (bij hurken naar verhouding lager).
- Scorelimiet 50 kills, ronde 15 minuten, daarna 15 s scorebord en nieuwe ronde.
