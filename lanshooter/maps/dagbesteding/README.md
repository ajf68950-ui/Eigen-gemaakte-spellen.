# Map: Dagbesteding

Nagebouwd naar de plattegrond van Meedia Dagbesteding (51,6 x 20,8 m, maten uit de
tekening in mm omgerekend naar meters). Binnenmap met plafond, warme lampen, echte
texturen (normal maps), afgeronde meubels, ramen met uitzicht op tuin en bomen.

## Grafisch en prestaties
- Texturen staan in `maps/common/textures/` (zelf gegenereerd, vrij te gebruiken).
- `maps/common/map_kit.gd` voegt alles samen per materiaal en per vak (6-14 m), zodat
  er maar een paar honderd draw calls zijn. Meubels verdwijnen op afstand (LOD).
- `maps/common/props.gd`: alle meubels (stoelen, bureaus met pc, banken, toog, toiletten...).
- Lampen zonder schaduw (goedkoop). De zon schijnt alleen buiten; binnen zit een dak.
- Instellingen > Grafische kwaliteit: Laag (geen zonschaduw, korte LOD),
  Midden (standaard), Hoog (scherpere schaduw, MSAA 2x, glow, verre LOD).

## Bestanden
- `dagbesteding_builder.gd` - bouwt muren, deuren, vloeren en meubels uit lijsten
  (WALLS_H, WALLS_V, BLOCKS, FLOORS). Coordinaten zijn plattegrond-meters:
  x = vanaf de westmuur naar rechts, z = vanaf de noordmuur naar beneden.
- `dagbesteding_world.tscn` - de wereld + licht + 24 spawnplekken (server en online spelen).
- `dagbesteding.tscn` - alleen rondlopen vanuit het hoofdmenu ("Map Dagbesteding verkennen").

## Indeling
- Noordvleugel: 7 kamers (kamer 1 links = spawn Team 1, grote zaal, kantoor met bureaus).
- Gang in het midden met twee glazen tussendeuren.
- Zuidvleugel: linker kolom met 3 kleine kamers, zaal 8, kamers 9-11, sas.
- Toiletblok met hokjes.
- Bar rechts (spawn Team 2) met U-vormige toog, keuken, banken en de ronde zithoek.

## Spawns (12 vs 12)
- Team 1: 12 plekken in kamer 1 (noordwest), kijkrichting naar de deuren.
- Team 2: 12 plekken in de bar (oost), kijkrichting naar de gang.
- De server deelt plekken om de beurt uit, dus bij 12 spelers staat niemand op een ander.

## Server
De server start standaard op deze map. Andere map: `-- --server --map=arena`
(of in Docker `LANSHOOTER_MAP=arena`).

## Gokken (aan te passen in de builder)
- Plafondhoogte 3 m, deuren 1,2 m breed (tekening ~0,9 m).
- Meubels, lampen, ramen en aankleding zijn verzonnen waar de tekening niets zegt.
- Een paar extra deuren voor doorloop: kamer 1 heeft er 2, zaal 8 <-> kamer 9, kamer 11 <-> sas.
- Kantine (bar) heeft één deur naar de gang. Geen palen midden in de gang.
- Schilderijen en borden worden alleen opgehangen waar een dichte muur is (_hang()).
- Voordeur (sas) en nooduitgang van de bar zijn open: je kunt om het pand heen lopen.
  Het buitenterrein wordt begrensd door heggen.
- Kratten en statafels als dekking zijn erbij verzonnen; meubels staan ongeveer waar ze op de tekening staan.
- Geen bovenverdieping (de trap in de keuken is weggelaten).

## Buitenterrein (naar luchtfoto, zonder adres)
- Golfplaatloods + blauwe schuur west, witte container noordoost, garageboxen zuidoost.
- Asfalt: erf west met bussen, oprit zuid langs de gevel, parkeervakken onder, oprit oost.
- Bosjesstrook tussen oprit en parkeerplaats (pad naar de voordeur loopt erdoor), struiken bij de nooduitgang (pad blijft vrij).
- Fietsenstalling met teal dak bij de zuidgevel. Hek rondom het terrein; straat ligt buiten het hek.
- Uitgangen zijn open: je kunt via voordeur en nooduitgang naar buiten en om het pand heen.
