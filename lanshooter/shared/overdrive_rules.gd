class_name OverdriveRules
extends RefCounted
## Alle getallen van de spelmodus Overdrive op één plek: ieder voor zich, heel
## snel bewegen, wapens en powerups oppakken. Zelfde waarden als in de
## Unity-versie (Core/Modes.cs), zodat beide versies hetzelfde spelen.
## Waarden zijn een eerste GOK en later te balanceren.

const MODE := "overdrive"
const MAX_PLAYERS := 24
const FRAG_LIMIT := 30
const ROUND_TIME := 600.0
const ROUND_PAUSE := 9.0           # eindstand in beeld
const RESPAWN_TIME := 1.5
const SPAWN_PROTECTION := 1.2
const SOFT_MAX := 100              # boven 100 loopt leven/pantser langzaam terug
const HARD_MAX := 200
const ARMOR_ABSORB := 0.66

# Beweging
const SPEED := 8.0
const JUMP := 6.6
const GRAVITY := 19.0
const FRICTION := 6.0
const GROUND_ACCEL := 11.0
const AIR_ACCEL := 1.6
const AIR_CONTROL := 3.5           # rad/s bijsturen in de lucht
const MAX_SPEED := 17.0
const SWITCH_TIME := 0.2

# Powerups
enum Power { TRIPLE, TURBO, GHOST, SHIELD, REGEN }
const POWER_COUNT := 5
const POWER_IDS := ["triple", "turbo", "ghost", "shield", "regen"]
const POWER_TIME := 30.0
const POWER_FIRST := 20.0
const POWER_RESPAWN := 75.0
const TRIPLE_MULT := 3.0
const SHIELD_MULT := 0.33
const TURBO_SPEED := 1.35
const TURBO_FIRE := 1.35
const REGEN_PER_SEC := 12.0

# Raketten
const ROCKET_SPEED := 27.0
const SPLASH_RADIUS := 3.4
const KNOCKBACK := 12.5
const SELF_DAMAGE := 0.5
const PELLETS := 10

const START_WEAPON := "pistol"
const WEAPON_ORDER := ["pistol", "smg", "rifle", "shotgun", "rocket", "sniper"]
const WEAPON_SHORT := {"pistol": "Pistool", "smg": "Horzel", "rifle": "FF-7",
	"shotgun": "Donderbus", "rocket": "Hamer", "sniper": "Langboog"}

## Zelfde velden als Weapons.LIST. "mag" = kogels bij oppakken, "reserve" = maximum.
const WEAPONS := {
	"pistol": {"name": "P9 Pistool", "damage": 12, "head_mult": 1.5, "interval": 0.16, "auto": true,
		"mag": 999, "reserve": 999, "reload": 0.1, "spread": [0.5, 0.25], "falloff": [60.0, 200.0, 0.8],
		"range": 250.0, "zoom": 60.0, "kick": 0.004},
	"smg": {"name": "Horzel SMG", "damage": 9, "head_mult": 1.4, "interval": 0.065, "auto": true,
		"mag": 80, "reserve": 200, "reload": 0.1, "spread": [1.8, 0.9], "falloff": [14.0, 45.0, 0.6],
		"range": 250.0, "zoom": 62.0, "kick": 0.002},
	"rifle": {"name": "FF-7 Aanvalsgeweer", "damage": 14, "head_mult": 1.5, "interval": 0.1, "auto": true,
		"mag": 50, "reserve": 150, "reload": 0.1, "spread": [0.6, 0.3], "falloff": [60.0, 200.0, 0.8],
		"range": 250.0, "zoom": 50.0, "kick": 0.003},
	"shotgun": {"name": "Donderbus", "damage": 10, "head_mult": 1.2, "interval": 0.95, "auto": true,
		"mag": 10, "reserve": 30, "reload": 0.1, "spread": [7.5, 6.0], "falloff": [8.0, 25.0, 0.35],
		"range": 250.0, "zoom": 65.0, "kick": 0.02},
	"rocket": {"name": "Hamer raketwerper", "damage": 100, "head_mult": 1.0, "interval": 0.8, "auto": true,
		"mag": 8, "reserve": 30, "reload": 0.1, "spread": [0.0, 0.0], "falloff": [60.0, 200.0, 1.0],
		"range": 250.0, "zoom": 60.0, "kick": 0.015},
	"sniper": {"name": "Langboog .338", "damage": 80, "head_mult": 1.8, "interval": 1.4, "auto": true,
		"mag": 6, "reserve": 20, "reload": 0.1, "spread": [0.0, 0.0], "falloff": [60.0, 200.0, 0.8],
		"range": 250.0, "zoom": 22.0, "kick": 0.02},
}

## Alles wat je kunt oppakken. respawn in seconden.
const ITEMS := {
	"health": {"name": "Verband", "color": Color(0.35, 0.9, 0.4), "respawn": 20.0, "amount": 25},
	"health_big": {"name": "Medkit", "color": Color(0.95, 0.85, 0.3), "respawn": 25.0, "amount": 50},
	"mega": {"name": "Megahart", "color": Color(0.25, 0.65, 1.0), "respawn": 45.0, "amount": 100},
	"shard": {"name": "Pantserplaatje", "color": Color(0.6, 0.75, 0.6), "respawn": 20.0, "amount": 5},
	"armor": {"name": "Kogelvest", "color": Color(1.0, 0.8, 0.2), "respawn": 25.0, "amount": 50},
	"armor_heavy": {"name": "Zwaar pantser", "color": Color(1.0, 0.3, 0.2), "respawn": 30.0, "amount": 100},
	"ammo": {"name": "Munitie", "color": Color(0.8, 0.6, 0.35), "respawn": 20.0},
	"smg": {"name": "Horzel SMG", "color": Color(0.9, 0.9, 0.5), "respawn": 8.0, "weapon": true},
	"rifle": {"name": "FF-7 Aanvalsgeweer", "color": Color(0.9, 0.65, 0.3), "respawn": 8.0, "weapon": true},
	"shotgun": {"name": "Donderbus", "color": Color(1.0, 0.5, 0.2), "respawn": 8.0, "weapon": true},
	"rocket": {"name": "Hamer raketwerper", "color": Color(1.0, 0.25, 0.15), "respawn": 8.0, "weapon": true},
	"sniper": {"name": "Langboog .338", "color": Color(0.4, 0.9, 0.6), "respawn": 8.0, "weapon": true},
	"triple": {"name": "Drieklapper", "color": Color(0.65, 0.3, 1.0), "power": 0, "info": "3x schade"},
	"turbo": {"name": "Turbo", "color": Color(1.0, 0.85, 0.1), "power": 1, "info": "sneller lopen en schieten"},
	"ghost": {"name": "Schim", "color": Color(0.6, 0.95, 1.0), "power": 2, "info": "bijna onzichtbaar"},
	"shield": {"name": "Bolwerk", "color": Color(0.95, 0.55, 0.15), "power": 3, "info": "veel minder schade"},
	"regen": {"name": "Oplader", "color": Color(1.0, 0.25, 0.45), "power": 4, "info": "leven loopt op tot 200"},
}

const PLAYER_COLORS := [Color(0.9, 0.3, 0.2), Color(0.25, 0.5, 0.95), Color(0.95, 0.75, 0.2),
	Color(0.3, 0.8, 0.4), Color(0.75, 0.4, 0.9), Color(0.95, 0.55, 0.2), Color(0.3, 0.8, 0.85),
	Color(0.9, 0.45, 0.65)]


static func is_power(kind: String) -> bool:
	return ITEMS.has(kind) and ITEMS[kind].has("power")


static func color_of(id: int) -> Color:
	return PLAYER_COLORS[absi(id) % PLAYER_COLORS.size()]


## Hagelkorrel i van schot seq. Server en client rekenen dezelfde uit.
static func pellet(basis: Basis, seq: int, i: int, spread_deg: float) -> Vector3:
	var rng := RandomNumberGenerator.new()
	rng.seed = seq * 397 + i * 7919
	return cone(basis, spread_deg * 0.5, rng.randf(), rng.randf())


## Richting binnen een kegel rond -Z van basis. u en v zijn 0..1.
static func cone(basis: Basis, half_deg: float, u: float, v: float) -> Vector3:
	var a := deg_to_rad(half_deg) * sqrt(u)
	var r := v * TAU
	return (basis * Vector3(sin(a) * cos(r), sin(a) * sin(r), -cos(a))).normalized()


## Eén stap van de snelle beweging. Draait gelijk op server en eigen client.
## Springknop vasthouden = meteen weer springen en je snelheid houden.
static func move(vel: Vector3, wish: Vector3, floor_: bool, jump: bool, turbo: bool, dt: float) -> Vector3:
	var top := SPEED * (TURBO_SPEED if turbo else 1.0)
	var flat := Vector3(vel.x, 0, vel.z)
	var want := top * minf(wish.length(), 1.0)
	var dir := wish.normalized()
	var grounded := floor_ and not jump
	if grounded:
		var sp := flat.length()
		if sp > 0.01:
			flat *= maxf(0.0, sp - maxf(sp, 3.0) * FRICTION * dt) / sp
		else:
			flat = Vector3.ZERO
	var add := want - flat.dot(dir)
	if add > 0.0 and want > 0.0:
		flat += dir * minf(add, (GROUND_ACCEL if grounded else AIR_ACCEL) * want * dt)
	if not grounded and want > 0.0:
		var sp2 := flat.length()
		if sp2 > 0.5 and flat.dot(dir) > 0.0:
			var ang := flat.signed_angle_to(dir, Vector3.UP)
			flat = flat.rotated(Vector3.UP, clampf(ang, -AIR_CONTROL * dt, AIR_CONTROL * dt))
	flat = flat.limit_length(MAX_SPEED)
	var y := vel.y
	if floor_ and jump:
		y = JUMP
	elif floor_:
		y = minf(y, 0.0) if y < 1.0 else y
	if not grounded:
		y = maxf(y - GRAVITY * dt, -30.0)
	return Vector3(flat.x, y, flat.z)
