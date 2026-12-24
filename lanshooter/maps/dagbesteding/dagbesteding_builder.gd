@tool
extends Node3D
## Bouwt de map "Dagbesteding" na volgens de plattegrond van Meedia Dagbesteding.
##
## Alle maten komen uit de plattegrond (in meters, omgerekend uit mm).
## Coördinaten in de lijsten hieronder zijn PLATTEGROND-coördinaten:
##   x = meters vanaf de linker buitenkant (west), naar rechts (oost)
##   z = meters vanaf de bovenkant (noord), naar beneden (zuid)
## De builder schuift alles zo dat het midden van het gebouw op (0, 0, 0) ligt.
##
## Grafisch: echte texturen met normal maps, afgeronde meubels, plafond met
## warme lampen (zoals een binnenmap hoort), ramen met uitzicht op tuin/bomen.
## Prestaties: alles wordt per materiaal en per vak van 6x6 m samengevoegd
## (MapKit), meubels verdwijnen op afstand (LOD), lampen zonder schaduw
## (1 render-pass). De zon raakt alleen buiten (renderlaag), dus binnen kost
## de zon niks. Grafische kwaliteit Laag/Midden/Hoog: zie apply_quality().
## @tool = je ziet de map ook in de Godot-editor.

const OX := 25.8
const OZ := 10.42

const WALL_H := 3.0     # GOK: plafondhoogte staat niet op de tekening
const PARAPET_H := 3.5  # buitenmuren steken boven het dak uit
const DOOR_H := 2.15
const DOOR := 1.2       # GOK: deuren 1,2 m (tekening ~0,9 m) voor doorloop
const SILL := 0.9       # vensterbank
const WIN_TOP := 2.35

# ------------------------------------------------------------------ muren
# [a0, a1, b0, b1, deuren, buiten]
#   horizontaal (WALLS_H): a = z (dikte), b = x (lengte)
#   verticaal   (WALLS_V): a = x (dikte), b = z (lengte)
#   deur = [midden, breedte (0 = standaard), draairichting +1/-1 langs de dikte-as]
#   buiten = 0 voor binnenmuur, anders de kant waar buiten is (-1 of +1)
const WALLS_H := [
	[0.0, 0.32, 0.0, 47.59, [], -1],
	[8.40, 8.60, 0.32, 47.39, [
		[1.8, 0, -1], [5.0, 0, -1], [8.2, 0, -1], [16.9, 0, -1], [20.2, 0, -1], [25.6, 0, -1],
		[29.6, 0, -1], [33.6, 0, -1], [37.6, 0, -1], [41.3, 0, -1], [45.4, 0, -1]], 0],
	[11.30, 11.40, 0.32, 6.25, [[3.2, 0, 1]], 0],
	[13.85, 13.95, 0.32, 6.25, [[4.6, 0, 1]], 0],
	[16.87, 16.97, 0.32, 6.25, [[4.6, 0, 1]], 0],
	[12.30, 12.50, 6.25, 27.09, [[7.6, 0, 1], [13.2, 0, 1], [16.6, 0, 1], [19.9, 0, 1], [24.2, 0, 1]], 0],
	[20.52, 20.84, 0.0, 27.09, [], 1],
	[16.35, 16.45, 27.09, 30.85, [[28.97, 2.0, 1]], 0],
	[18.90, 19.22, 26.75, 34.95, [[28.97, 1.8, 1]], 1],   # voordeur (open, naar buiten)
	[10.40, 10.60, 30.85, 34.61, [[32.0, 0, 1]], 0],
	[10.40, 10.60, 34.61, 47.39, [[36.4, 1.6, 1]], 0],   # kantine: één deur (feedback Aljan)
	[10.40, 10.60, 47.39, 51.60, [], -1],
	[20.40, 20.72, 41.10, 51.60, [], 1],
	[12.80, 12.90, 47.59, 51.28, [[50.2, 1.0, -1]], 0],
	[2.80, 2.90, 43.49, 47.39, [[44.6, 1.0, 1]], 0],
	[3.30, 3.40, 24.40, 26.75, [[25.5, 0.9, 1]], 0],
]

const WALLS_V := [
	[0.0, 0.32, 0.0, 20.84, [], -1],
	[6.25, 6.59, 0.32, 8.40, [], 0],
	[18.55, 18.89, 0.32, 8.40, [], 0],
	[26.75, 27.09, 0.32, 8.40, [], 0],
	[30.85, 31.19, 0.32, 8.40, [], 0],
	[39.05, 39.39, 0.32, 8.40, [], 0],
	[43.15, 43.49, 0.32, 8.40, [], 0],
	[47.39, 47.59, 0.0, 10.40, [], 1],
	[24.30, 24.40, 0.32, 3.40, [], 0],
	[6.25, 6.59, 11.30, 20.52, [[19.1, 0, 1]], 0],
	[14.57, 14.67, 12.50, 20.52, [[16.6, 0, 1]], 0],   # GOK: extra deur zaal 8 <-> kamer 9
	[18.55, 18.89, 12.50, 20.52, [], 0],
	[22.65, 22.99, 12.50, 20.52, [], 0],
	[26.75, 27.09, 12.30, 18.90, [[13.9, 0, -1]], 0],
	[26.75, 27.09, 18.90, 20.84, [], 1],
	[15.95, 16.05, 8.60, 12.30, [[10.45, 1.8, 1]], 0],  # glazen tussendeuren gang
	[18.67, 18.77, 8.60, 12.30, [[10.45, 1.8, -1]], 0],
	[30.85, 31.19, 10.60, 18.90, [[13.0, 0, 1]], 0],
	[34.61, 34.95, 10.40, 19.22, [], 0],
	[34.61, 34.95, 19.22, 20.40, [], -1],
	[51.28, 51.60, 10.40, 20.72, [[15.6, 1.2, 1]], 1],   # nooduitgang bar (open)
	[47.39, 47.59, 10.60, 12.80, [], 0],
]

## Dichte buitendeuren (alleen beeld, je kunt niet naar buiten): [horizontaal?, a0, a1, midden, breedte]
## (Leeg: op verzoek van Aljan zijn de buitendeuren open, zodat je om het pand heen kunt.)
const CLOSED_DOORS := []

## Glazen deuren (rest is hout): muren met deze dikte-positie.
const GLASS_DOOR_WALLS := [15.95, 18.67, 16.35, 10.40, 18.90, 51.28]

# ------------------------------------------------------------------ ruimtes
# [x0, z0, x1, z1, vloer, lampen [[x, z], ...]]
const ROOMS := [
	[0.0, 0.0, 6.42, 8.50, "vinyl", [[3.3, 4.4]]],                  # kamer 1 (spawn Team 1)
	[6.42, 0.0, 18.72, 8.50, "vinyl", [[9.6, 4.4], [15.5, 4.4]]],  # grote zaal
	[18.72, 0.0, 26.92, 8.50, "vinyl", [[21.6, 5.2]]],              # kamer 3
	[26.92, 0.0, 31.02, 8.50, "carpet", [[29.0, 4.2]]],             # kamer 4
	[31.02, 0.0, 39.22, 8.50, "carpet", [[33.2, 4.2], [37.0, 4.2]]],# kantoor
	[39.22, 0.0, 43.32, 8.50, "carpet", [[41.3, 4.2]]],             # vergaderkamer
	[43.32, 0.0, 47.59, 8.50, "vinyl", [[45.4, 5.6]]],              # kamer 7
	[0.0, 8.50, 6.59, 11.35, "tiles_corridor", [[3.2, 9.9]]],       # gang west
	[6.59, 8.50, 30.85, 12.40, "tiles_corridor", [[10.6, 10.4], [17.3, 10.4], [23.5, 10.4], [29.0, 11.6]]],
	[30.85, 8.50, 47.59, 10.50, "tiles_corridor", [[35.0, 9.5], [42.0, 9.5]]],
	[0.0, 11.35, 6.59, 13.90, "vinyl", [[3.3, 12.6]]],              # linker kolom
	[0.0, 13.90, 6.59, 16.92, "carpet", [[3.3, 15.4]]],
	[0.0, 16.92, 6.59, 20.84, "vinyl", [[3.3, 18.7]]],
	[6.59, 12.40, 14.62, 20.84, "vinyl", [[8.8, 16.5], [12.4, 16.5]]],  # zaal 8
	[14.62, 12.40, 18.72, 20.84, "carpet", [[16.6, 16.5]]],         # kamer 9
	[18.72, 12.40, 22.82, 20.84, "carpet", [[20.8, 16.5]]],         # kamer 10
	[22.82, 12.40, 27.09, 20.84, "vinyl", [[24.9, 16.0]]],          # kamer 11
	[27.09, 12.40, 30.85, 19.22, "tiles_corridor", [[29.0, 15.8]]], # sas
	[30.85, 10.50, 34.78, 19.22, "tiles_toilet", [[32.0, 12.6], [32.0, 16.8]]],  # toiletten
	[34.78, 10.50, 51.60, 20.72, "planks", [[38.0, 13.6], [42.6, 13.0], [42.8, 18.3], [47.2, 18.6], [50.2, 16.4], [49.4, 11.8]]],  # bar + keuken
]

## Dak/plafond: deze rechthoeken samen dekken het hele gebouw.
const ROOF := [
	[0.0, 0.0, 47.59, 12.40],
	[0.0, 12.30, 27.09, 20.84],
	[27.09, 10.40, 34.95, 19.22],
	[34.61, 10.40, 51.60, 20.72],
]

# Ronde zithoek linksonder in de bar (de "6400" op de tekening = doorsnede).
const ROUND_CENTER := Vector2(38.10, 20.40)
const ROUND_R := 3.15
const ROUND_SEGMENTS := 16

## true = de map met vooraf berekend licht (maps/baked). false = de oude versie uit deze code.
const GEBAKKEN := true
const LAMP_COLOR := Color(1.0, 0.80, 0.58)

var _k: MapKit
## Dichte muurstukken (geen deur/raam): [horizontaal, a0, a1, b0, b1]. Voor het ophangen van spullen.
var _solid_walls := []
var _lights: Array[OmniLight3D] = []


func _ready() -> void:
	rebuild()
	var cfg := get_node_or_null("/root/GameConfig")
	if cfg and cfg.has_signal("settings_changed"):
		cfg.settings_changed.connect(apply_quality)
	apply_quality.call_deferred()


func rebuild() -> void:
	for c in get_children():
		if c.has_meta("generated"):
			c.queue_free()
	_lights.clear()
	_solid_walls.clear()
	# Op de server (geen scherm) alleen botsing bouwen.
	var visuals := Engine.is_editor_hint() or DisplayServer.get_name() != "headless"
	if GEBAKKEN and GebakkenMap.bestaat("dagbesteding"):
		_k = MapKit.new(self, false)   # alleen nog nodig voor de lampen op spelers
		GebakkenMap.plaats(self, "dagbesteding", visuals)
		if visuals:
			_build_lights()
		return
	_k = MapKit.new(self, visuals)

	_build_outside()
	_build_floors()
	for w in WALLS_H:
		_wall(true, w)
	for w in WALLS_V:
		_wall(false, w)
	for cd in CLOSED_DOORS:
		_closed_door(cd)
	_build_round_corner()
	_build_roof()
	_build_toilets()
	_build_bar()
	_furnish()
	_decorate_walls()
	_k.finish()
	if visuals:
		_build_lights()


# ------------------------------------------------------------------ helpers

func W(x: float, z: float, y := 0.0) -> Vector3:
	return Vector3(x - OX, y, z - OZ)


## Transform op plattegrondpositie. yaw (graden): 0 = voorkant naar zuid (+z),
## 90 = naar oost (+x), 180 = naar noord, -90 = naar west.
func T(x: float, z: float, yaw := 0.0, y := 0.0) -> Transform3D:
	return Transform3D(Basis(Vector3.UP, deg_to_rad(yaw)), W(x, z, y))


static func plan_to_world(x: float, z: float, y := 0.0) -> Vector3:
	return Vector3(x - OX, y, z - OZ)


## Box in plattegrond-hoeken (x0,z0)-(x1,z1), van y0 tot y1.
func pbox(x0: float, z0: float, x1: float, z1: float, y0: float, y1: float, mat: String, tier := 0, solid := false, bevel := 0.0) -> void:
	var c := W((x0 + x1) / 2.0, (z0 + z1) / 2.0, (y0 + y1) / 2.0)
	_k.box(Transform3D(Basis.IDENTITY, c), Vector3.ZERO, Vector3(absf(x1 - x0), y1 - y0, absf(z1 - z0)), mat, tier, bevel, solid)


## Zelfde, maar in stukken van max. 3 m (zodat licht per vak klopt).
func pbox_split(x0: float, z0: float, x1: float, z1: float, y0: float, y1: float, mat: String) -> void:
	var nx := maxi(1, int(ceil((x1 - x0) / 3.0)))
	var nz := maxi(1, int(ceil((z1 - z0) / 3.0)))
	for i in nx:
		for j in nz:
			pbox(lerpf(x0, x1, float(i) / nx), lerpf(z0, z1, float(j) / nz),
				lerpf(x0, x1, float(i + 1) / nx), lerpf(z0, z1, float(j + 1) / nz), y0, y1, mat)


# ------------------------------------------------------------------ buiten

func _build_outside() -> void:
	_k.interior = false
	# Terrein naar de luchtfoto (adres bewust weggelaten). Gras met botsing,
	# hek rondom, straat oostelijk buiten het hek.
	pbox(-17.0, -9.0, 78.0, 42.0, -1.0, 0.0, "grass", 0, true)
	# Stoep direct rond het gebouw
	var paths := [
		[-1.6, -1.6, 47.59, 0.0], [-1.6, 0.0, 0.0, 24.4], [0.0, 20.84, 27.09, 22.4],
		[27.09, 19.22, 34.61, 24.4], [34.61, 20.72, 35.0, 22.4], [41.2, 20.72, 53.2, 22.4],
		[47.59, -1.6, 53.2, 10.40], [51.60, 10.40, 53.2, 20.72],
		[53.2, 13.6, 58.0, 17.6],     # nooduitgang bar naar de oostoprit
		[27.5, 28.0, 30.5, 34.0],     # looppad door de bosjes naar het parkeerterrein
	]
	for p in paths:
		pbox(p[0], p[1], p[2], p[3], 0.0, 0.012, "pavement")
	# Rond de erker een strook stoep
	pbox(35.0, 22.4, 41.2, 24.4, 0.0, 0.012, "pavement")
	# Asfalt: westelijk erf, zuidelijke oprit, parkeerterrein, oostoprit, straat
	var asphalt := [
		[-15.5, 11.2, -1.6, 39.5],    # erf west (met bus)
		[-1.6, 24.4, 69.5, 28.0],     # oprit zuid langs de gevel
		[-1.6, 34.0, 48.5, 39.5],     # parkeervakken onder
		[48.5, 28.0, 69.5, 34.5],     # voorplein bij de garageboxen
		[58.0, -6.0, 64.0, 24.4],     # oprit oost
		[64.0, 9.0, 69.5, 15.0],      # aansluiting naar de straat (hek dicht)
		[70.5, -9.0, 77.0, 42.0],     # straat buiten het hek
		[-15.5, -7.0, -1.6, 0.0],     # erf noord-west bij de schuren
	]
	for a in asphalt:
		pbox(a[0], a[1], a[2], a[3], 0.0, 0.015, "asphalt")
	pbox(-15.5, 0.0, -13.8, 11.2, 0.0, 0.015, "asphalt")
	# Parkeervakken + middenlijn straat
	for i in 17:
		var x := 0.0 + i * 2.6
		pbox(x - 0.05, 34.3, x + 0.05, 39.2, 0.015, 0.02, "line_white", 1)
	for i in 9:
		pbox(73.65, -8.0 + i * 5.6, 73.85, -5.0 + i * 5.6, 0.015, 0.02, "line_white", 1)
	# Schuren: grote golfplaatloods west, kleine blauwe schuur, garageboxen zuidoost
	Props.shed(_k, T(-7.7, 7.4, 0), 12.2, 7.6, 4.4)
	Props.shed(_k, T(-8.85, 1.9, 180), 4.7, 2.9, 2.6, "corrugated_blue")
	for i in 3:
		Props.shed(_k, T(51.6 + i * 6.0, 37.4, 180), 5.8, 4.0, 2.8)
	Props.container(_k, T(49.5, 3.5, 90), 4.2, 2.45, 2.6)
	# Auto's en bussen (goede dekking)
	Props.van(_k, T(-8.0, 22.0, 0), "car_white")
	Props.van(_k, T(-11.5, 31.0, 180), "car_white")
	var cars := [[1.3, "car_grey"], [3.9, "car_black"], [9.1, "car_white"], [11.7, "car_red"],
		[16.9, "car_grey"], [22.1, "car_white"], [32.5, "car_black"], [35.1, "car_grey"],
		[40.3, "car_white"], [45.5, "car_red"]]
	for c in cars:
		Props.car(_k, T(c[0], 36.9, 180 + c[0] * 0.3), c[1])
	Props.van(_k, T(42.9, 36.6, 180), "car_white")
	Props.car(_k, T(55.0, 31.2, 90), "car_grey")
	Props.car(_k, T(61.0, 3.0, 0), "car_black")
	# Fietsenstalling (teal dak) zuid van de vleugel
	Props.bike_shelter(_k, T(15.2, 23.5, 0), 7.2)
	# Bosjesstrook tussen oprit en parkeerterrein, borders langs de gevel
	var rng := RandomNumberGenerator.new()
	rng.seed = 4711
	var x := 6.0
	while x < 48.3:
		if x < 27.0 or x > 31.0:
			Props.bush(_k, T(x, 29.3 + rng.randf() * 1.0, rng.randf() * 360.0), 0.9 + rng.randf() * 0.5)
			Props.bush(_k, T(x + 1.0, 32.2 + rng.randf() * 0.8, rng.randf() * 360.0), 0.8 + rng.randf() * 0.5)
		x += 2.0
	for z in [10.6, 12.0, 19.0, 20.6]:
		Props.bush(_k, T(54.6, z, z * 40.0), 1.0)
		Props.bush(_k, T(56.6, z + 0.7, z * 25.0), 0.9)
	for bx in [1.0, 3.2, 5.4, 8.2]:
		Props.bush(_k, T(bx, 21.7, bx * 50.0), 0.55)
	for bx in [43.0, 45.2, 47.4, 49.6]:
		Props.bush(_k, T(bx, 21.7, bx * 50.0), 0.55)
	# Bomen langs de randen
	var trees := [[-14, -5, 7.0], [-4, -5.5, 6.0], [8, -6, 7.5], [20, -5.5, 6.5], [32, -6, 7.0],
		[44, -5.5, 6.5], [54, -6, 7.0], [66.5, -5, 7.5], [66.8, 6, 6.5], [66.8, 20, 7.0],
		[-14, 14, 6.0], [-14.2, 37, 7.0], [3, 30.5, 5.5], [24.5, 31, 6.0], [47, 31.5, 6.5],
		[67, 37.5, 6.0]]
	for tr in trees:
		Props.tree(_k, T(tr[0], tr[1], tr[0] * 37.0), tr[2])
	# Hek rondom (houdt spelers op het terrein)
	Props.fence(_k, T(27.0, -7.6), 85.0)
	Props.fence(_k, T(27.0, 40.2), 85.0)
	Props.fence(_k, T(-15.6, 16.3, 90), 47.8)
	Props.fence(_k, T(69.6, 16.3, 90), 47.8)
	# Lantaarns en een bank bij de ingang
	for lp in [[-2.4, 23.6], [20.0, 28.6], [36.0, 28.6], [57.5, 24.0], [57.5, 0.0], [-2.4, -2.4], [24.0, -2.4]]:
		Props.lamp_post(_k, T(lp[0], lp[1], 0))
	Props.park_bench(_k, T(24.0, 23.6, 180))
	Props.park_bench(_k, T(12.0, -2.6, 0))
	_k.interior = true


# ------------------------------------------------------------------ vloeren, dak

func _build_floors() -> void:
	for r in ROOMS:
		pbox_split(r[0], r[1], r[2], r[3], 0.0, 0.015, r[4])


func _build_roof() -> void:
	for r in ROOF:
		# Systeemplafond (binnen) ...
		_k.interior = true
		pbox_split(r[0], r[1], r[2], r[3], WALL_H, WALL_H + 0.2, "ceiling")
		# ... en grinddak (buiten, werpt schaduw van de zon)
		_k.interior = false
		pbox_split(r[0], r[1], r[2], r[3], WALL_H + 0.2, WALL_H + 0.3, "gravel")
		# Botsing, anders spring je met een raketsprong (Overdrive) door het dak
		var mid := W((r[0] + r[2]) / 2.0, (r[1] + r[3]) / 2.0, WALL_H + 0.15)
		_k.collide(Transform3D(Basis.IDENTITY, mid), Vector3(absf(r[2] - r[0]), 0.3, absf(r[3] - r[1])))
	_k.interior = true
	# Lampen in het plafond
	for r in ROOMS:
		for l in r[5]:
			if r[4] == "planks":
				continue   # bar: hanglampen, zie _build_bar()
			Props.ceiling_panel(_k, T(l[0], l[1]), WALL_H)


func _build_lights() -> void:
	for r in ROOMS:
		for l in r[5]:
			_add_light(W(l[0], l[1], WALL_H - 0.35), 5.5 if r[4] != "planks" else 6.0)
	# Ronde zithoek
	_add_light(W(ROUND_CENTER.x, ROUND_CENTER.y + 0.8, WALL_H - 0.6), 4.0)


func _add_light(pos: Vector3, rng: float) -> void:
	var l := OmniLight3D.new()
	l.position = pos
	l.light_color = LAMP_COLOR
	l.light_energy = 1.4
	l.light_specular = 0.6
	l.omni_range = rng
	l.omni_attenuation = 1.2
	l.shadow_enabled = false
	l.light_cull_mask = MapKit.INTERIOR_LAYER | 1 | 2   # binnen + spelers
	l.distance_fade_enabled = true
	l.distance_fade_begin = 30.0
	l.distance_fade_length = 8.0
	_k.adopt(l)
	_lights.append(l)


# ------------------------------------------------------------------ muren

func _wall(horizontal: bool, w: Array) -> void:
	var a0: float = w[0]
	var a1: float = w[1]
	var b0: float = w[2]
	var b1: float = w[3]
	var doors: Array = w[4]
	var out: int = w[5]
	var thick := a1 - a0
	var glass_doors := false
	for g in GLASS_DOOR_WALLS:
		if is_equal_approx(a0, g):
			glass_doors = true

	# Deuropeningen
	var gaps := []
	for d in doors:
		var dw: float = d[1] if float(d[1]) > 0.0 else DOOR
		gaps.append([float(d[0]) - dw / 2.0, float(d[0]) + dw / 2.0, int(d[2]) if d.size() > 2 else 1])
	gaps.sort_custom(func(p, q): return p[0] < q[0])

	# Stukken tussen de deuren (botsing = volle hoogte, ook waar ramen zitten)
	var solids := []
	var cur := b0
	for g in gaps:
		if g[0] > cur:
			solids.append([cur, g[0]])
		cur = g[1]
	if cur < b1:
		solids.append([cur, b1])

	var top := PARAPET_H if out != 0 else WALL_H
	for s in solids:
		_wall_collision(horizontal, a0, a1, s[0], s[1], 0.0, top)
	for g in gaps:
		_wall_collision(horizontal, a0, a1, g[0], g[1], DOOR_H, top)

	# Ramen alleen in buitenmuren
	var windows := []
	if out != 0:
		windows = _plan_windows(horizontal, a0, a1, b0, b1, gaps)

	# Beeld: muurstukken, met ramen uitgespaard
	for s in solids:
		var pieces := [[s[0], s[1], false]]
		for win in windows:
			var np := []
			for p in pieces:
				if p[2] or win[1] <= p[0] or win[0] >= p[1]:
					np.append(p)
					continue
				if win[0] > p[0]:
					np.append([p[0], win[0], false])
				np.append([win[0], win[1], true])
				if win[1] < p[1]:
					np.append([win[1], p[1], false])
			pieces = np
		for p in pieces:
			if p[2]:
				_window(horizontal, a0, a1, p[0], p[1], out)
			else:
				_wall_visual(horizontal, a0, a1, p[0], p[1], 0.0, top, out, true)
				_solid_walls.append([horizontal, a0, a1, p[0], p[1]])
	for g in gaps:
		_wall_visual(horizontal, a0, a1, g[0], g[1], DOOR_H, top, out, false)
		_door(horizontal, a0, a1, g[0], g[1], g[2], glass_doors, thick)


func _wall_collision(horizontal: bool, a0: float, a1: float, b0: float, b1: float, y0: float, y1: float) -> void:
	var c: Vector3
	var size: Vector3
	if horizontal:
		c = W((b0 + b1) / 2.0, (a0 + a1) / 2.0, (y0 + y1) / 2.0)
		size = Vector3(b1 - b0, y1 - y0, a1 - a0)
	else:
		c = W((a0 + a1) / 2.0, (b0 + b1) / 2.0, (y0 + y1) / 2.0)
		size = Vector3(a1 - a0, y1 - y0, b1 - b0)
	_k.collide(Transform3D(Basis.IDENTITY, c), size)


## Box langs een muur: a = dikte-as, b = lengte-as. Wordt in stukken van 3 m geknipt.
func _wbox(horizontal: bool, a0: float, a1: float, b0: float, b1: float, y0: float, y1: float, mat: String, tier := 0) -> void:
	var n := maxi(1, int(ceil((b1 - b0) / 3.0)))
	for i in n:
		var s0 := lerpf(b0, b1, float(i) / n)
		var s1 := lerpf(b0, b1, float(i + 1) / n)
		if horizontal:
			pbox(s0, a0, s1, a1, y0, y1, mat, tier)
		else:
			pbox(a0, s0, a1, s1, y0, y1, mat, tier)


## Zichtbare muur: binnenmuur = pleister; buitenmuur = baksteen buiten + pleister binnen.
## Plinten onderaan aan de binnenkant(en).
func _wall_visual(horizontal: bool, a0: float, a1: float, b0: float, b1: float, y0: float, y1: float, out: int, plinth: bool) -> void:
	if b1 - b0 < 0.005:
		return
	if out == 0:
		_k.interior = true
		_wbox(horizontal, a0, a1, b0, b1, y0, minf(y1, WALL_H), "plaster")
		if plinth and y0 == 0.0:
			_wbox(horizontal, a0 - 0.012, a0, b0, b1, 0.0, 0.09, "trim", 0)
			_wbox(horizontal, a1, a1 + 0.012, b0, b1, 0.0, 0.09, "trim", 0)
		return
	# Buitenmuur: binnenkant 2 cm pleister, rest baksteen
	var skin := 0.02
	var in_a0 := a1 - skin if out < 0 else a0
	var in_a1 := a1 if out < 0 else a0 + skin
	var br_a0 := a0 if out < 0 else a0 + skin
	var br_a1 := a1 - skin if out < 0 else a1
	_k.interior = true
	_wbox(horizontal, in_a0, in_a1, b0, b1, y0, minf(y1, WALL_H), "plaster_warm")
	if plinth and y0 == 0.0:
		if out < 0:
			_wbox(horizontal, a1, a1 + 0.012, b0, b1, 0.0, 0.09, "trim", 0)
		else:
			_wbox(horizontal, a0 - 0.012, a0, b0, b1, 0.0, 0.09, "trim", 0)
	_k.interior = false
	_wbox(horizontal, br_a0, br_a1, b0, b1, y0, y1, "brick")
	if y1 >= PARAPET_H - 0.01:
		# Afdekkap op de dakrand
		_wbox(horizontal, a0 - 0.03, a1 + 0.03, b0, b1, PARAPET_H, PARAPET_H + 0.05, "metal")
	_k.interior = true


## Ramen verdelen over de vrije stukken van een buitenmuur.
func _plan_windows(horizontal: bool, a0: float, a1: float, b0: float, b1: float, gaps: Array) -> Array:
	var blocked := [[b0 - 1.0, b0 + 0.6], [b1 - 0.6, b1 + 1.0]]
	for g in gaps:
		blocked.append([g[0] - 0.4, g[1] + 0.4])
	for cd in CLOSED_DOORS:
		if cd[0] == horizontal and is_equal_approx(cd[1], a0):
			blocked.append([float(cd[3]) - float(cd[4]) / 2.0 - 0.4, float(cd[3]) + float(cd[4]) / 2.0 + 0.4])
	# Aansluitende muren
	var others: Array = WALLS_V if horizontal else WALLS_H
	for o in others:
		# o: [c0, c1, d0, d1] met c = onze lengte-as, d = onze dikte-as
		if float(o[2]) <= a1 + 0.05 and float(o[3]) >= a0 - 0.05:
			blocked.append([float(o[0]) - 0.45, float(o[1]) + 0.45])
	blocked.sort_custom(func(p, q): return p[0] < q[0])
	var free := []
	var cur := b0
	for bl in blocked:
		if bl[0] > cur:
			free.append([cur, bl[0]])
		cur = maxf(cur, bl[1])
	if cur < b1:
		free.append([cur, b1])
	var wins := []
	for f in free:
		var l: float = f[1] - f[0]
		if l < 1.0:
			continue
		var n := maxi(1, int(floor((l + 0.5) / 2.6)))
		var pitch := l / n
		var ww := minf(1.5, pitch - 0.5)
		if ww < 0.8:
			continue
		for i in n:
			var c: float = f[0] + pitch * (i + 0.5)
			wins.append([c - ww / 2.0, c + ww / 2.0])
	return wins


## Raam: borstwering, glas, bovenstuk, kozijn, vensterbank, radiator.
func _window(horizontal: bool, a0: float, a1: float, b0: float, b1: float, out: int) -> void:
	_wall_visual(horizontal, a0, a1, b0, b1, 0.0, SILL, out, true)
	_wall_visual(horizontal, a0, a1, b0, b1, WIN_TOP, PARAPET_H, out, false)
	var mid := (a0 + a1) / 2.0
	# Glas (zonder schaduw, doorzichtig)
	_k.interior = false
	_wbox(horizontal, mid - 0.006, mid + 0.006, b0, b1, SILL, WIN_TOP, "glass", 0)
	# Kozijn rondom en middenstijl
	_wbox(horizontal, mid - 0.05, mid + 0.05, b0, b0 + 0.06, SILL, WIN_TOP, "frame", 1)
	_wbox(horizontal, mid - 0.05, mid + 0.05, b1 - 0.06, b1, SILL, WIN_TOP, "frame", 1)
	_wbox(horizontal, mid - 0.05, mid + 0.05, b0, b1, WIN_TOP - 0.06, WIN_TOP, "frame", 1)
	_wbox(horizontal, mid - 0.05, mid + 0.05, b0, b1, SILL, SILL + 0.06, "frame", 1)
	var bm := (b0 + b1) / 2.0
	_wbox(horizontal, mid - 0.04, mid + 0.04, bm - 0.025, bm + 0.025, SILL, WIN_TOP, "frame", 1)
	_wbox(horizontal, mid - 0.04, mid + 0.04, b0, b1, 1.75, 1.8, "frame", 1)
	# Buitendorpel
	var o0 := a0 - 0.06 if out < 0 else a1 - 0.02
	var o1 := a0 + 0.02 if out < 0 else a1 + 0.06
	_wbox(horizontal, o0, o1, b0 - 0.03, b1 + 0.03, SILL - 0.04, SILL, "metal", 1)
	# Vensterbank binnen + radiator
	_k.interior = true
	var i0 := a1 - 0.02 if out < 0 else a0 - 0.18
	var i1 := a1 + 0.18 if out < 0 else a0 + 0.02
	_wbox(horizontal, i0, i1, b0 - 0.05, b1 + 0.05, SILL - 0.03, SILL, "granite", 1)
	var face := a1 if out < 0 else a0
	var yaw := 0.0
	var pos := Vector2.ZERO
	if horizontal:
		yaw = 0.0 if out < 0 else 180.0
		pos = Vector2(bm, face)
	else:
		yaw = 90.0 if out < 0 else -90.0
		pos = Vector2(face, bm)
	Props.radiator(_k, T(pos.x, pos.y, yaw), minf(1.2, b1 - b0 - 0.2))


## Kozijn + opengedraaide deur(en) in een deuropening.
func _door(horizontal: bool, a0: float, a1: float, g0: float, g1: float, side: int, glass: bool, thick: float) -> void:
	_k.interior = true
	var fa0 := a0 - 0.02
	var fa1 := a1 + 0.02
	# Kozijn
	_wbox(horizontal, fa0, fa1, g0, g0 + 0.05, 0.0, DOOR_H, "frame", 1)
	_wbox(horizontal, fa0, fa1, g1 - 0.05, g1, 0.0, DOOR_H, "frame", 1)
	_wbox(horizontal, fa0, fa1, g0, g1, DOOR_H - 0.05, DOOR_H, "frame", 1)
	# Deurblad(en), 90 graden open naar 'side'
	var width := g1 - g0 - 0.1
	var double := width > 1.4
	var leaf := width / 2.0 if double else width
	var face := a1 if side > 0 else a0
	var hinges := [[g0 + 0.05, 1]]
	if double:
		hinges.append([g1 - 0.05, -1])
	for h in hinges:
		var hb: float = h[0]
		var along: int = h[1]
		var l0 := face if side > 0 else face - leaf
		var l1 := face + leaf if side > 0 else face
		var b0 := hb + (0.0 if along > 0 else -0.04)
		var b1 := hb + (0.04 if along > 0 else 0.0)
		var mat := "door" if glass else "door_wood"
		# Deurblad loodrecht op de muur: in plattegrond-assen omgedraaid
		if horizontal:
			pbox(b0, l0, b1, l1, 0.02, DOOR_H - 0.03, mat, 1)
			if glass:
				pbox(b0 - 0.002, l0 + 0.1, b1 + 0.002, l1 - 0.1, 0.4, DOOR_H - 0.2, "glass", 1)
			var hz := (l1 - 0.08) if side > 0 else (l0 + 0.08)
			pbox(b0 - 0.05, hz - 0.01, b1 + 0.05, hz + 0.01, 1.0, 1.02, "chrome", 2)
		else:
			pbox(l0, b0, l1, b1, 0.02, DOOR_H - 0.03, mat, 1)
			if glass:
				pbox(l0 + 0.1, b0 - 0.002, l1 - 0.1, b1 + 0.002, 0.4, DOOR_H - 0.2, "glass", 1)
			var hx := (l1 - 0.08) if side > 0 else (l0 + 0.08)
			pbox(hx - 0.01, b0 - 0.05, hx + 0.01, b1 + 0.05, 1.0, 1.02, "chrome", 2)


## Dichte buitendeur: kozijn + glazen deur in de muur (alleen beeld).
func _closed_door(cd: Array) -> void:
	var horizontal: bool = cd[0]
	var a0: float = cd[1]
	var a1: float = cd[2]
	var c: float = cd[3]
	var w: float = cd[4]
	var g0 := c - w / 2.0
	var g1 := c + w / 2.0
	_k.interior = true
	var mid := (a0 + a1) / 2.0
	_wbox(horizontal, a0 - 0.02, a1 + 0.02, g0, g0 + 0.06, 0.0, DOOR_H + 0.1, "frame", 1)
	_wbox(horizontal, a0 - 0.02, a1 + 0.02, g1 - 0.06, g1, 0.0, DOOR_H + 0.1, "frame", 1)
	_wbox(horizontal, a0 - 0.02, a1 + 0.02, g0, g1, DOOR_H + 0.04, DOOR_H + 0.1, "frame", 1)
	_wbox(horizontal, mid - 0.03, mid + 0.03, g0 + 0.06, g1 - 0.06, 0.0, 0.25, "door", 1)
	_wbox(horizontal, mid - 0.004, mid + 0.004, g0 + 0.06, g1 - 0.06, 0.25, DOOR_H + 0.04, "glass", 0)
	_wbox(horizontal, mid - 0.06, mid + 0.06, c - 0.3, c + 0.3, 1.0, 1.04, "chrome", 2)


# ------------------------------------------------------------------ bijzondere stukken

func _build_round_corner() -> void:
	var c := W(ROUND_CENTER.x, ROUND_CENTER.y)
	var segs := ROUND_SEGMENTS
	var step := PI / segs
	for i in segs:
		var a := step * (i + 0.5)
		var basis := Basis(Vector3.UP, -a - PI / 2.0)
		var chord := 2.0 * (ROUND_R + 0.2) * sin(step / 2.0) + 0.03
		var pos := c + Vector3(cos(a) * ROUND_R, 0, sin(a) * ROUND_R)
		var t := Transform3D(basis, pos)
		_k.collide(t * Transform3D(Basis.IDENTITY, Vector3(0, PARAPET_H / 2.0, 0)), Vector3(chord, PARAPET_H, 0.3))
		var windowed := i > 0 and i < segs - 1
		# Lokaal +z wijst naar het midden (binnen). Binnen: pleister; buiten: baksteen; in het midden: ramen (erker)
		_k.interior = false
		if windowed:
			_k.box(t, Vector3(0, SILL / 2.0, -0.01), Vector3(chord, SILL, 0.28), "brick", 0)
			_k.box(t, Vector3(0, (WIN_TOP + PARAPET_H) / 2.0, -0.01), Vector3(chord, PARAPET_H - WIN_TOP, 0.28), "brick", 0)
			_k.box(t, Vector3(0, (SILL + WIN_TOP) / 2.0, 0), Vector3(chord, WIN_TOP - SILL, 0.012), "glass", 0)
			_k.box(t, Vector3(-chord / 2.0 + 0.03, (SILL + WIN_TOP) / 2.0, 0), Vector3(0.06, WIN_TOP - SILL, 0.1), "frame", 1)
		else:
			_k.box(t, Vector3(0, PARAPET_H / 2.0, -0.01), Vector3(chord, PARAPET_H, 0.28), "brick", 0)
		_k.box(t, Vector3(0, PARAPET_H + 0.025, 0), Vector3(chord, 0.05, 0.36), "metal", 0)
		_k.interior = true
		if windowed:
			_k.box(t, Vector3(0, SILL / 2.0, 0.145), Vector3(chord, SILL, 0.01), "plaster_warm", 0)
			_k.box(t, Vector3(0, (WIN_TOP + WALL_H) / 2.0, 0.145), Vector3(chord, WALL_H - WIN_TOP, 0.01), "plaster_warm", 0)
		else:
			_k.box(t, Vector3(0, WALL_H / 2.0, 0.145), Vector3(chord, WALL_H, 0.01), "plaster_warm", 0)
		# Ronde bank met rugkussen
		if i >= 1 and i <= segs - 2:
			var bt := Transform3D(basis, c + Vector3(cos(a), 0, sin(a)) * (ROUND_R - 0.45))
			var bc := 2.0 * (ROUND_R - 0.45) * sin(step / 2.0) + 0.02
			_k.box(bt, Vector3(0, 0.2, 0), Vector3(bc, 0.4, 0.5), "wood_dark", 1, 0.0, true)
			_k.box(bt, Vector3(0, 0.45, 0.02), Vector3(bc, 0.1, 0.46), "fabric_red", 1, 0.03)
			_k.box(bt, Vector3(0, 0.75, -0.2), Vector3(bc, 0.5, 0.12), "fabric_red", 1, 0.04)
	# Vloer, plafond en dak van de halve cirkel
	for r in [[0.0, 0.015, "planks", true], [WALL_H, WALL_H + 0.2, "ceiling", true], [WALL_H + 0.2, WALL_H + 0.3, "gravel", false]]:
		_k.interior = r[3]
		_k.cyl(Transform3D(Basis.IDENTITY, c), Vector3(0, (r[0] + r[1]) / 2.0, 0), ROUND_R, ROUND_R, r[1] - r[0], r[2], 0, 24)
	_k.collide_cyl(Transform3D(Basis.IDENTITY, c + Vector3(0, WALL_H + 0.15, 0)), ROUND_R, 0.3)
	_k.interior = true
	Props.round_table(_k, T(ROUND_CENTER.x, ROUND_CENTER.y + 0.9), 0.75)
	Props.pendant(_k, T(ROUND_CENTER.x, ROUND_CENTER.y + 0.9), WALL_H, 1.1)


func _build_toilets() -> void:
	# Tegels op de muren tot 1,6 m
	pbox(31.19, 10.60, 31.20, 12.40, 0.09, 1.6, "tiles_wall")
	pbox(31.19, 13.60, 31.20, 18.90, 0.09, 1.6, "tiles_wall")
	pbox(34.60, 10.60, 34.61, 18.90, 0.09, 1.6, "tiles_wall")
	pbox(32.60, 10.60, 34.61, 10.61, 0.09, 1.6, "tiles_wall")
	pbox(31.19, 18.89, 34.61, 18.90, 0.09, 1.6, "tiles_wall")
	# Hokjes: tussenwanden (zwevend boven de vloer) en voorwand met deuropeningen
	var cells := [[10.60, 12.10], [12.18, 13.60], [13.68, 15.10], [15.18, 16.60], [16.68, 18.90]]
	for i in cells.size():
		var z0: float = cells[i][0]
		var z1: float = cells[i][1]
		var zc := (z0 + z1) / 2.0
		if i < cells.size() - 1:
			pbox(32.88, z1, 34.61, z1 + 0.04, 0.15, 2.1, "door", 1, true)
			pbox(32.9, z1 - 0.01, 32.94, z1 + 0.05, 0.0, 0.15, "chrome", 2)
		# Voorwand links en rechts van de opening (opening 0,7 m)
		pbox(32.80, z0, 32.84, zc - 0.35, 0.15, 2.1, "door", 1, true)
		pbox(32.80, zc + 0.35, 32.84, z1, 0.15, 2.1, "door", 1, true)
		pbox(32.80, zc - 0.35, 32.84, zc + 0.35, 1.98, 2.1, "door", 1)
		# Open deurtje naar binnen
		pbox(32.84, zc + 0.33, 33.5, zc + 0.35, 0.15, 1.98, "door", 1)
		Props.toilet(_k, T(34.26, zc, -90))
	for z in [15.4, 16.3, 17.2]:
		Props.sink(_k, T(31.19 + 0.25, z, 90))
	Props.bin(_k, T(31.5, 18.5))


func _build_bar() -> void:
	# Toog: U-vorm. [x0, z0, x1, z1, voetsteun-kant ("x-"/"z+"/"x+")]
	var legs := [
		[45.27, 12.40, 45.75, 16.70, "x-"],
		[45.27, 16.22, 49.00, 16.70, "z+"],
		[48.52, 14.60, 49.00, 16.70, "x+"],
	]
	for l in legs:
		pbox(l[0], l[1], l[2], l[3], 0.0, 1.04, "wood_dark", 1, true, 0.01)
		pbox(l[0] - 0.05, l[1] - 0.05, l[2] + 0.05, l[3] + 0.05, 1.04, 1.1, "granite", 1, false, 0.015)
		pbox(l[0] - 0.01, l[1] - 0.01, l[2] + 0.01, l[3] + 0.01, 0.0, 0.08, "trim", 1)
		# Voetsteun
		match l[4]:
			"x-":
				_k.cyl(Transform3D(Basis(Vector3.RIGHT, PI / 2.0), W(l[0] - 0.12, (l[1] + l[3]) / 2.0, 0.22)), Vector3.ZERO, 0.025, 0.025, l[3] - l[1], "chrome", 1, 8)
			"x+":
				_k.cyl(Transform3D(Basis(Vector3.RIGHT, PI / 2.0), W(l[2] + 0.12, (l[1] + l[3]) / 2.0, 0.22)), Vector3.ZERO, 0.025, 0.025, l[3] - l[1], "chrome", 1, 8)
			"z+":
				_k.cyl(Transform3D(Basis(Vector3.FORWARD, PI / 2.0), W((l[0] + l[2]) / 2.0, l[3] + 0.12, 0.22)), Vector3.ZERO, 0.025, 0.025, l[2] - l[0], "chrome", 1, 8)
	# Tapkranen
	for x in [46.4, 46.9, 47.4]:
		_k.cyl(Transform3D(Basis.IDENTITY, W(x, 16.42, 1.24)), Vector3.ZERO, 0.03, 0.03, 0.28, "chrome", 2, 8)
		_k.box(Transform3D(Basis.IDENTITY, W(x, 16.36, 1.36)), Vector3.ZERO, Vector3(0.03, 0.1, 0.03), "black", 2)
	# Krukken
	for x in [45.9, 46.6, 47.3, 48.0, 48.7]:
		Props.stool(_k, T(x, 17.05, 180))
	for z in [15.0, 15.7, 16.4]:
		Props.stool(_k, T(49.35, z, -90))
	# Achter de bar
	Props.bottle_shelf(_k, T(48.5, 12.9, 0), 1.6)
	Props.cabinet(_k, T(50.14, 14.33, 180), 2.2, 0.9, 0.45, "wood_dark", "granite")
	for x in [49.4, 50.0, 50.6]:
		Props.bottle(_k, T(x, 14.33), Vector3(0, 0.94, 0), "bottle_green" if x < 50.0 else "bottle_brown")
	Props.keg(_k, T(46.3, 13.0))
	Props.keg(_k, T(46.85, 13.0))
	Props.bin(_k, T(48.1, 13.3))
	# Hanglampen boven de toog
	for p in [[45.5, 13.4], [45.5, 15.4], [46.9, 16.46], [48.75, 15.6]]:
		Props.pendant(_k, T(p[0], p[1]), WALL_H, 0.9)
	# Keuken
	Props.kitchen(_k, T(49.4, 10.6 + 0.3, 0), 3.0)
	Props.fridge(_k, T(50.95, 12.2, -90))
	# Bank langs de zuidmuur met tafels en stoelen
	for b in [[41.4, 43.1], [43.6, 47.2], [47.7, 51.28]]:
		pbox(b[0], 19.88, b[1], 20.40, 0.0, 0.4, "wood_dark", 1, true, 0.01)
		pbox(b[0] + 0.02, 19.86, b[1] - 0.02, 20.38, 0.4, 0.5, "fabric_red", 1, false, 0.03)
		pbox(b[0] + 0.02, 20.20, b[1] - 0.02, 20.40, 0.5, 1.0, "fabric_red", 1, false, 0.04)
	for x in [42.3, 45.0, 47.7, 50.4]:
		Props.table(_k, T(x, 19.15), 1.2, 0.7, 0.75, "wood_dark", "black")
		Props.chair(_k, T(x - 0.3, 18.45, 0), "wood_dark", "black")
		Props.chair(_k, T(x + 0.3, 18.45, 0), "wood_dark", "black")
		Props.pendant(_k, T(x, 19.15), WALL_H, 1.1)
	# Statafels met krukken (dekking tussen de deuren en de spawn)
	for st in [[37.2, 13.0], [38.8, 14.8], [37.0, 16.6]]:
		Props.high_table(_k, T(st[0], st[1]))
		Props.stool(_k, T(st[0] - 0.55, st[1], 90), 0.75)
		Props.stool(_k, T(st[0] + 0.55, st[1] + 0.2, -90), 0.75)
	# Fusten als dekking
	Props.keg(_k, T(39.2, 17.9))
	Props.keg(_k, T(39.7, 17.9))
	Props.keg(_k, T(39.45, 17.45))
	Props.crate(_k, T(39.5, 18.75), Vector3(0.9, 0.7, 0.6))
	Props.plant(_k, T(35.6, 11.2), 1.2)
	Props.plant(_k, T(50.9, 18.9), 1.0)


# ------------------------------------------------------------------ inrichting

func _furnish() -> void:
	var k := _k
	# --- Kamer 1 (spawn Team 1): lockers, kratten, kapstok
	Props.lockers(k, T(0.57, 4.4, 90), 14)
	Props.crate(k, T(3.1, 7.2), Vector3(0.9, 0.9, 0.9))
	Props.box_carton(k, T(4.6, 7.7, 10), Vector3(0.5, 0.4, 0.4))
	Props.coat_rack(k, T(5.9, 7.9))
	Props.plant(k, T(5.8, 0.8))
	# --- Grote zaal: 4 tafels met stoelen, boekenkasten, knutselkasten
	for tc in [[9.7, 2.7], [13.5, 2.7], [9.7, 5.5], [13.5, 5.5]]:
		Props.table(k, T(tc[0], tc[1]), 2.6, 1.0)
		for dx in [-0.8, 0.0, 0.8]:
			Props.chair(k, T(tc[0] + dx, tc[1] - 0.72, 0), "fabric_blue")
			Props.chair(k, T(tc[0] + dx, tc[1] + 0.72, 180), "fabric_blue")
	Props.bookshelf(k, T(8.0, 0.32 + 0.18, 0), 2.0)
	Props.bookshelf(k, T(11.4, 0.32 + 0.18, 0), 1.6)
	Props.cabinet(k, T(18.25, 4.0, -90), 3.0, 0.9, 0.6, "wood_white", "wood")
	Props.plant(k, T(7.1, 7.8))
	Props.plant(k, T(18.0, 0.9))
	Props.bin(k, T(17.9, 7.9))
	# --- Kamer 3: kantoortje, keukentje, ronde tafel, bank
	Props.desk_pc(k, T(25.5, 0.32 + 0.38, 0), 1.6)
	Props.office_chair(k, T(25.5, 1.55, 180))
	Props.kitchen(k, T(23.2, 8.4 - 0.3, 180), 2.2)
	Props.fridge(k, T(21.7, 8.08, 180))
	Props.round_table(k, T(20.9, 3.6), 0.6)
	for a in [0, 90, 180, 270]:
		var d := Vector3(sin(deg_to_rad(a)), 0, cos(deg_to_rad(a)))
		Props.chair(k, T(20.9 + d.x * 0.75, 3.6 + d.z * 0.75, a + 180.0), "fabric_green")
	Props.sofa(k, T(19.35, 6.2, 90), 2.0, "fabric_grey")
	Props.bookshelf(k, T(21.5, 0.32 + 0.18, 0), 1.6)
	Props.plant(k, T(23.9, 4.0))
	# --- Kamer 4: twee werkplekken, kopieerapparaat, kast
	for x in [28.0, 29.95]:
		Props.desk_pc(k, T(x, 0.32 + 0.38, 0), 1.6)
		Props.office_chair(k, T(x, 1.55, 180))
	Props.copier(k, T(27.5, 7.4, 90))
	Props.cabinet(k, T(30.6, 5.0, -90), 1.5, 1.1, 0.45)
	Props.plant(k, T(30.4, 7.9), 0.9)
	# --- Kantoor: bureaus, kastenwanden, bank
	for x in [32.4, 34.4]:
		Props.desk_pc(k, T(x, 0.32 + 0.38, 0), 1.6)
		Props.office_chair(k, T(x, 1.55, 180))
	Props.desk_pc(k, T(36.4, 0.32 + 0.38, 0), 1.4)
	Props.office_chair(k, T(36.4, 1.55, 180))
	Props.sofa(k, T(38.62, 2.6, -90), 2.6, "fabric_blue")
	Props.cabinet(k, T(32.65, 3.55, 0), 2.9, 1.2, 0.5)
	Props.cabinet(k, T(33.0, 5.05, 180), 3.6, 1.2, 0.5)
	Props.cabinet(k, T(34.55, 6.05, 90), 1.5, 1.2, 0.5)
	Props.desk_pc(k, T(35.9, 7.62, 180), 1.6)
	Props.office_chair(k, T(35.9, 6.8, 0))
	Props.plant(k, T(38.6, 7.8), 1.1)
	# --- Vergaderkamer
	Props.table(k, T(41.3, 3.8, 90), 2.4, 1.1)
	for dz in [-0.75, 0.0, 0.75]:
		Props.chair(k, T(40.5, 3.8 + dz, 90), "fabric_grey")
		Props.chair(k, T(42.1, 3.8 + dz, -90), "fabric_grey")
	Props.plant(k, T(39.9, 7.8))
	# --- Kamer 7: opslag (noord) en printhoek
	Props.bookshelf(k, T(45.4, 0.32 + 0.18, 0), 3.4)
	Props.box_carton(k, T(44.2, 2.2, 15), Vector3(0.5, 0.4, 0.4))
	Props.box_carton(k, T(46.6, 2.1, -10), Vector3(0.6, 0.5, 0.5))
	Props.copier(k, T(46.9, 4.2, -90))
	Props.table(k, T(45.6, 6.0), 1.6, 0.8)
	Props.chair(k, T(45.2, 6.62, 180))
	Props.chair(k, T(46.0, 6.62, 180))
	# --- Gang: banken, kapstokken, planten, kolommen
	pbox(0.40, 8.60, 1.20, 9.40, 0.0, WALL_H, "plaster", 0, true)
	# (Palen midden in de gang en voor kamer 7 weggehaald op verzoek van Aljan.)
	Props.park_bench(k, T(10.6, 12.0, 180))
	Props.park_bench(k, T(22.0, 8.95, 0))
	Props.plant(k, T(15.5, 8.9), 1.1)
	Props.plant(k, T(30.4, 12.0), 1.1)
	Props.plant(k, T(46.9, 10.0), 1.1)
	Props.coat_rack(k, T(27.5, 12.0))
	Props.bin(k, T(19.2, 8.85))
	# --- Linker kolom
	Props.desk_pc(k, T(0.32 + 0.38, 12.6, 90), 1.4)
	Props.office_chair(k, T(1.5, 12.6, -90))
	Props.cabinet(k, T(5.95, 12.4, -90), 1.2, 1.1, 0.5)
	Props.sofa(k, T(0.75, 15.4, 90), 2.0, "fabric_red")
	Props.round_table(k, T(2.2, 15.4), 0.45, 0.45)
	Props.bookshelf(k, T(0.5, 18.7, 90), 2.4)
	Props.crate(k, T(4.4, 19.4), Vector3(1.0, 1.0, 1.0))
	Props.box_carton(k, T(3.2, 19.9, 20), Vector3(0.6, 0.5, 0.5))
	# --- Zaal 8: creatieve ruimte
	for tc in [[9.6, 15.0], [9.6, 18.0]]:
		Props.table(k, T(tc[0], tc[1]), 2.4, 1.0)
		for dx in [-0.7, 0.7]:
			Props.chair(k, T(tc[0] + dx, tc[1] - 0.72, 0), "fabric_red")
			Props.chair(k, T(tc[0] + dx, tc[1] + 0.72, 180), "fabric_red")
	Props.kitchen(k, T(9.8, 12.5 + 0.3, 0), 2.4)
	Props.bookshelf(k, T(14.4, 19.3, -90), 1.6)
	Props.crate(k, T(12.6, 16.6), Vector3(1.0, 1.0, 1.0))
	Props.crate(k, T(12.7, 16.7, 0, 1.0), Vector3(0.7, 0.6, 0.7))
	Props.plant(k, T(7.1, 20.0))
	# --- Kamer 9: computerlokaal
	for z in [14.0, 15.8, 17.6]:
		Props.desk_pc(k, T(18.17, z, -90), 1.4)
		Props.office_chair(k, T(17.35, z, 90))
	Props.table(k, T(15.6, 19.2), 1.6, 0.8)
	Props.chair(k, T(15.6, 18.55, 0))
	# --- Kamer 10: lounge
	Props.sofa(k, T(19.35, 16.5, 90), 2.2, "fabric_green")
	Props.sofa(k, T(21.9, 15.2, -90), 1.0, "fabric_green")
	Props.round_table(k, T(20.6, 16.5), 0.45, 0.45, "wood_dark")
	Props.plant(k, T(22.2, 13.0))
	# --- Kamer 11
	Props.table(k, T(24.8, 16.0), 1.6, 0.9)
	for dx in [-0.4, 0.4]:
		Props.chair(k, T(24.8 + dx, 15.3, 0))
		Props.chair(k, T(24.8 + dx, 16.7, 180))
	Props.bookshelf(k, T(26.55, 17.5, -90), 1.8)
	Props.cabinet(k, T(23.8, 19.76, 180), 1.6, 2.2, 1.4, "wood_white")   # kastje "k8"
	# --- Sas
	pbox(27.6, 17.3, 30.3, 18.5, 0.0, 0.02, "carpet", 1)   # deurmat
	Props.park_bench(k, T(27.4, 17.6, 90))
	Props.coat_rack(k, T(30.4, 15.9))


## Schilderijen, borden, klokken, blussers en bordjes aan de muren.
## Alles gaat via _hang(): die controleert of er op die plek echt een dichte muur
## zit (geen deur, geen raam, niet in de lucht). Anders wordt het overgeslagen.
func _decorate_walls() -> void:
	var k := _k
	# Schilderijen: [x, z, kijkrichting, hoogte midden, breedte, hoogte, kunst]
	# Eén per ruimte, gecentreerd op een rustige muur.
	var pics := [
		[3.3, 8.40, 180, 1.6, 1.0, 0.7, "art0"],     # kamer 1, zuidmuur
		[12.6, 8.40, 180, 1.6, 1.4, 0.9, "art1"],    # grote zaal, zuidmuur tussen de deuren
		[26.75, 5.8, -90, 1.6, 1.0, 0.7, "art2"],    # kamer 3, oostmuur
		[43.49, 5.5, 90, 1.6, 0.9, 0.6, "art3"],     # kamer 7, westmuur
		[6.59, 15.6, 90, 1.6, 1.2, 0.8, "art0"],     # zaal 8, westmuur
		[22.65, 14.2, -90, 1.6, 0.9, 0.6, "art1"],   # kamer 10, oostmuur
		[22.99, 17.0, 90, 1.6, 0.9, 0.6, "art2"],    # kamer 11, westmuur
		[34.95, 15.0, 90, 1.7, 1.4, 0.9, "art3"],    # bar, westmuur
		[3.3, 16.87, 180, 1.5, 0.9, 0.6, "art1"],    # linker kolom, lounge
	]
	for p in pics:
		_hang(p[0], p[1], p[2], p[4], func(t): Props.picture(k, t, p[4], p[5], p[6], "wood_dark"), p[3])
	_hang(6.25, 4.4, -90, 1.8, func(t): Props.whiteboard(k, t), 1.5)       # kamer 1, oostmuur
	_hang(18.55, 6.6, -90, 1.4, func(t): Props.whiteboard(k, t, 1.4, 0.9), 1.5)  # grote zaal
	_hang(31.19, 6.6, 90, 1.4, func(t): Props.whiteboard(k, t, 1.4, 0.9), 1.5)
	_hang(14.57, 14.0, -90, 1.2, func(t): Props.whiteboard(k, t, 1.2, 0.8), 1.6)   # zaal 8
	# Prikborden in de gang, tussen de deuren
	_hang(12.0, 8.60, 0, 1.2, func(t): Props.notice_board(k, t), 1.5)
	_hang(22.0, 12.30, 180, 1.2, func(t): Props.notice_board(k, t), 1.5)
	_hang(39.5, 8.60, 0, 1.2, func(t): Props.notice_board(k, t), 1.5)
	# Tv's
	_hang(39.39, 3.8, 90, 1.4, func(t): Props.tv(k, t, 1.4), 1.6)     # vergaderkamer
	_hang(6.25, 15.4, -90, 1.0, func(t): Props.tv(k, t, 1.0), 1.4)
	_hang(22.65, 16.6, -90, 1.2, func(t): Props.tv(k, t, 1.2), 1.5)
	# Klokken
	for c in [[18.55, 2.0, -90], [31.0, 8.60, 0], [43.0, 10.60, 0]]:
		_hang(c[0], c[1], c[2], 0.35, func(t): Props.clock(k, t), 2.4)
	# Brandblussers (paarse stippen op de plattegrond)
	for e in [[1.5, 11.30, 180], [21.5, 12.30, 180], [38.3, 10.40, 180], [30.85, 15.0, -90], [43.49, 7.0, 90]]:
		_hang(e[0], e[1], e[2], 0.3, func(t): Props.extinguisher(k, t), 0.0)
	# Nooduitgang-bordjes boven de deuren naar buiten en de kantine
	for sgn in [[28.97, 16.35, 180], [28.97, 18.90, 180], [51.28, 15.6, -90], [36.4, 10.60, 0]]:
		Props.exit_sign(k, T(sgn[0], sgn[1], sgn[2], DOOR_H + 0.25))


## Hangt iets aan een muur als daar een dicht stuk muur is van minstens 'width' breed.
## (x, z) = punt op het muurvlak, yaw = kant waar het naartoe kijkt.
func _hang(x: float, z: float, yaw: float, width: float, build: Callable, y: float) -> bool:
	var horizontal := absf(fmod(absf(yaw), 180.0)) < 1.0
	var face := z if horizontal else x
	var along := x if horizontal else z
	# Welke kant van de muur: kijkt naar +z/+x = de a1-kant van die muur.
	var plus := (horizontal and absf(yaw) < 1.0) or (not horizontal and yaw > 0.0)
	for w in _solid_walls:
		if w[0] != horizontal:
			continue
		var wf: float = w[2] if plus else w[1]
		if absf(wf - face) > 0.03:
			continue
		if along - width / 2.0 - 0.1 >= float(w[3]) and along + width / 2.0 + 0.1 <= float(w[4]):
			build.call(T(x, z, yaw, y))
			return true
	if OS.is_debug_build():
		print_verbose("[map] overgeslagen aan muur: (%.2f, %.2f) %d" % [x, z, yaw])
	return false


# ------------------------------------------------------------------ grafische kwaliteit

## Laag / Midden / Hoog. Leest GameConfig "video/quality".
func apply_quality() -> void:
	var q := "medium"
	var cfg := get_node_or_null("/root/GameConfig")
	if cfg and cfg.has_method("get_value") and cfg.DEFAULTS.get("video", {}).has("quality"):
		q = str(cfg.get_value("video", "quality"))
	var ranges := {"low": [0.0, 28.0, 12.0], "medium": [0.0, 45.0, 22.0], "high": [0.0, 80.0, 40.0]}
	var r: Array = ranges.get(q, ranges["medium"])
	for c in get_children():
		if c is MeshInstance3D and c.has_meta("tier"):
			c.visibility_range_end = r[int(c.get_meta("tier"))]
	GebakkenMap.zet_afstanden(self, q)
	for l in _lights:
		l.distance_fade_begin = 18.0 if q == "low" else 30.0
	var world := get_parent()
	var sun := world.get_node_or_null("Sun") as DirectionalLight3D
	if sun:
		sun.set_meta("map_owned", true)   # algemene grafische presets laten deze zon met rust
		sun.shadow_enabled = q != "low"
		sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL if q == "medium" else DirectionalLight3D.SHADOW_PARALLEL_4_SPLITS
		sun.directional_shadow_max_distance = 40.0 if q == "medium" else 70.0
		# De zon schijnt nooit binnen (daar zit een dak), alleen buiten.
		sun.light_cull_mask = 0xFFFFF & ~MapKit.INTERIOR_LAYER
	var env_node := world.get_node_or_null("WorldEnvironment") as WorldEnvironment
	if env_node and env_node.environment:
		env_node.environment.glow_enabled = q == "high"
	if not Engine.is_editor_hint():
		var vp := get_viewport()
		if vp:
			vp.msaa_3d = Viewport.MSAA_2X if q == "high" else Viewport.MSAA_DISABLED
			RenderingServer.directional_shadow_atlas_set_size(4096 if q == "high" else 2048, true)
