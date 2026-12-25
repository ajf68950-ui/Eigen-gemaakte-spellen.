class_name GoalRules
extends RefCounted
## De teammodi met een doel: Redding, Vlaggenroof, Zones en Laatste Team.
## Dezelfde namen en getallen als in Unity (Core/Modes.cs) en Unreal (FFGoals.h).

const TEAM := "team"
const RESCUE := "redding"
const FLAG := "vlag"
const ZONES := "zones"
const LAST_TEAM := "laatste"

## Alle modi waaruit je kunt kiezen, in menuvolgorde.
const MODES := {
	TEAM: {"name": "Team Deathmatch", "limit": 0,
		"info": "Twee teams, kies je eigen wapen."},
	RESCUE: {"name": "Redding", "limit": 7,
		"info": "Zoek vermiste mensen en breng ze naar jullie ophaalpunt. Eerste team met 7 geredde mensen wint."},
	FLAG: {"name": "Vlaggenroof", "limit": 3,
		"info": "Pak de vlag van de ander en breng hem naar je eigen vlag. Eerste team met 3 vlaggen wint."},
	ZONES: {"name": "Zones", "limit": 150,
		"info": "Verover en bewaak zone A, B en C. Elke zone levert punten op. Eerste team met 150 punten wint."},
	LAST_TEAM: {"name": "Laatste Team", "limit": 4,
		"info": "Eén leven per ronde. Het team dat overblijft wint de ronde. Eerste team met 4 rondes wint."},
	"overdrive": {"name": "Overdrive", "limit": 30,
		"info": "Ieder voor zich. Snel bewegen, wapens en powerups oppakken. Eerste met 30 frags wint."},
}

## Volgorde ligt vast: gaat zo over het netwerk.
enum Kind { PERSON, RESCUE, FLAG, ZONE }
## Persoon: verstopt / wordt geholpen / loopt mee / achtergelaten.
## Vlag: thuis / - / onderweg / op de grond. Zone: rustig / omstreden / verandert.
enum State { IDLE, FINDING, MOVING, DROPPED }
enum Phase { WARMUP, RUNNING, PAUSE, OVER }

# Rondes
const ROUND_TIME := 600.0
const ROUND_PAUSE := 10.0
# Redding
const MIN_LOST := 4
const MAX_LOST := 8
const MAX_FOLLOWERS := 2
const FIND_RADIUS := 1.7
const FIND_TIME := 1.5
const FOLLOW_GAP := 1.3
const FOLLOW_SPEED := 6.8
const NEW_LOST_AFTER := 8.0
const CALL_EVERY := 9.0
const CALL_RANGE := 24.0
# Vlaggenroof
const TOUCH_RADIUS := 1.3
const FLAG_FROM_SPAWN := 12.0   # zonder markering in de map staat de vlag zo ver (m lopen) van de spawn
const FLAG_RETURN := 25.0
# Zones
const ZONE_RADIUS := 4.0
const CAPTURE_TIME := 6.0
const ZONE_POINT_EVERY := 2.5
const MAX_CAPTURERS := 3
# Laatste Team
const DUEL_TIME := 150.0
const DUEL_PAUSE := 5.0
# Hoogteverschil waarbij je nog bij een doel bent (een verdieping hoger telt niet)
const MAX_HEIGHT := 1.6

const POSES := ["zit", "lig", "hurk"]


## Modi die net/goals.gd regelt.
static func is_goal_mode(id: String) -> bool:
	return id == RESCUE or id == FLAG or id == ZONES or id == LAST_TEAM


## Hoeveel mensen er tegelijk vermist zijn.
static func lost_count(players: int) -> int:
	return clampi(3 + players / 4, MIN_LOST, MAX_LOST)


static func near(a: Vector3, b: Vector3, radius: float) -> bool:
	return Vector2(a.x - b.x, a.z - b.z).length_squared() <= radius * radius and absf(a.y - b.y) <= MAX_HEIGHT


static func letter(sub: int) -> String:
	return char(65 + sub)
