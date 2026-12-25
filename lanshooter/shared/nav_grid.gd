class_name NavGrid
extends RefCounted
## Raster van plekken waar je kunt staan, uitgerekend uit de botsvormen van de
## geladen map (dus ook voor zelf gemaakte maps). Begint bij een spawnplek en
## breidt uit zolang er vrije vloer is: alles in het raster is bereikbaar.
## Verdiepingen boven elkaar mogen: per vakje kunnen er meer vloeren zijn.
## Gebruikt voor oppakplekken, spawns, doelen en de routes van bots.

const CELL := 0.5
const STEP := 0.36
const RADIUS := 0.33
const MAX_NODES := 40000
const DIRS := [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1),
	Vector2i(1, 1), Vector2i(-1, 1), Vector2i(1, -1), Vector2i(-1, -1)]

var nodes := PackedVector3Array()
var openness := PackedByteArray()   # hoeveel van de 8 buurplekken vrij zijn
var indoor := PackedByteArray()     # 1 = er zit een plafond boven
var _by_cell := {}                  # vakje -> laatst gevonden vloer
var _under := PackedInt32Array()    # volgende vloer in hetzelfde vakje, -1 = geen
var _astar := AStar3D.new()
var _space: PhysicsDirectSpaceState3D
var _shape := PhysicsShapeQueryParameters3D.new()


## Alleen aanroepen vanuit _physics_process, als de map minstens één stap bestaat.
static func build(space: PhysicsDirectSpaceState3D, seeds: Array) -> NavGrid:
	var best: NavGrid = null
	for s in seeds:
		if best and best.nearest(s, 1.5) >= 0:
			continue
		var g := NavGrid.new()
		g._flood(space, s)
		if best == null or g.nodes.size() > best.nodes.size():
			best = g
		if best.nodes.size() > 4000:
			break
	if best == null or best.nodes.is_empty():
		return null
	best._connect_all()
	return best


func _flood(space: PhysicsDirectSpaceState3D, seed_pos: Vector3) -> void:
	_space = space
	var cap := CapsuleShape3D.new()
	cap.radius = RADIUS
	cap.height = 1.75 - STEP
	_shape.shape = cap
	_try_add(Vector2i(roundi(seed_pos.x / CELL), roundi(seed_pos.z / CELL)), seed_pos.y, 1.2)
	var i := 0
	while i < nodes.size() and nodes.size() < MAX_NODES:
		var c := _cell(nodes[i])
		for k in 4:
			_try_add(c + DIRS[k], nodes[i].y, STEP)
		i += 1


func _cell(p: Vector3) -> Vector2i:
	return Vector2i(roundi(p.x / CELL), roundi(p.z / CELL))


func _try_add(c: Vector2i, y: float, step: float) -> void:
	if _at(c, y) >= 0:
		return
	var top := Vector3(c.x * CELL, y + step + 0.3, c.y * CELL)
	var hit := _space.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * (step * 2.0 + 0.3)))
	if hit and hit.normal.y < 0.7:
		# Precies op de naad tussen twee vloerdelen lijkt het een wand: ernaast nog eens meten
		top += Vector3(0.03, 0, 0.03)
		hit = _space.intersect_ray(PhysicsRayQueryParameters3D.create(top, top + Vector3.DOWN * (step * 2.0 + 0.3)))
	if hit.is_empty() or hit.normal.y < 0.7:
		return
	var p: Vector3 = hit.position
	if _at(c, p.y, 1.0) >= 0:
		return   # zelfde vloer, van een andere kant bereikt
	_shape.transform = Transform3D(Basis.IDENTITY, p + Vector3.UP * (STEP + (1.75 - STEP) * 0.5))
	if not _space.intersect_shape(_shape, 1).is_empty():
		return
	_under.append(_by_cell.get(c, -1))
	_by_cell[c] = nodes.size()
	nodes.append(p)
	var up := PhysicsRayQueryParameters3D.create(p + Vector3.UP * 1.5, p + Vector3.UP * 9.0)
	indoor.append(0 if _space.intersect_ray(up).is_empty() else 1)


## Vloer in dit vakje die hooguit max in hoogte scheelt, anders -1.
func _at(c: Vector2i, y: float, max_diff := STEP + 0.02) -> int:
	var n: int = _by_cell.get(c, -1)
	while n >= 0:
		if absf(nodes[n].y - y) <= max_diff:
			return n
		n = _under[n]
	return -1


func _connect_all() -> void:
	openness.resize(nodes.size())
	_astar.reserve_space(nodes.size())
	for i in nodes.size():
		_astar.add_point(i, nodes[i])
	for i in nodes.size():
		var c := _cell(nodes[i])
		var y := nodes[i].y
		var count := 0
		for k in 8:
			var d: Vector2i = DIRS[k]
			var n := _at(c + d, y)
			if n < 0:
				continue
			# schuin alleen als beide rechte buren vrij zijn: nooit door een hoek
			if k >= 4 and (_at(c + Vector2i(d.x, 0), y) < 0 or _at(c + Vector2i(0, d.y), y) < 0):
				continue
			count += 1
			if n > i:
				_astar.connect_points(i, n)
		openness[i] = count
	# Liever door het midden lopen dan langs muren schuren.
	for i in nodes.size():
		_astar.set_point_weight_scale(i, 1.0 if openness[i] == 8 else 1.8)
	_space = null


func nearest(pos: Vector3, max_dist: float, min_open := 0) -> int:
	var c := _cell(pos)
	var r := ceili(max_dist / CELL)
	var best := -1
	var best_d := max_dist * max_dist
	for ring in r + 1:
		for x in range(-ring, ring + 1):
			for z in range(-ring, ring + 1):
				if maxi(absi(x), absi(z)) != ring:
					continue
				var n: int = _by_cell.get(c + Vector2i(x, z), -1)
				while n >= 0:
					var d := nodes[n] - pos
					if absf(d.y) < 1.6:
						d.y *= 0.3   # verder weg = andere verdieping
					if d.length_squared() < best_d and (min_open == 0 or openness[n] >= min_open):
						best_d = d.length_squared()
						best = n
					n = _under[n]
		if best >= 0 and ring * CELL > sqrt(best_d):
			break
	return best


## Route van from naar to. Leeg als er geen is.
func path(from: Vector3, to: Vector3) -> PackedVector3Array:
	var a := nearest(from, 2.5)
	var b := nearest(to, 2.5)
	if a < 0 or b < 0:
		return PackedVector3Array()
	return _astar.get_point_path(a, b)


## Aantal stappen van deze plek naar elke andere (-1 = niet bereikbaar).
func steps_from(start: int) -> PackedInt32Array:
	var steps := PackedInt32Array()
	steps.resize(nodes.size())
	steps.fill(-1)
	if start < 0:
		return steps
	var queue := PackedInt32Array([start])
	steps[start] = 0
	var head := 0
	while head < queue.size():
		var n := queue[head]
		head += 1
		for m in _astar.get_point_connections(n):
			if steps[m] < 0:
				steps[m] = steps[n] + 1
				queue.append(m)
	return steps


## Plekken waar gespeeld wordt, met min_open t/m max_open vrije buurplekken (8 = midden
## op een open stuk, 3 tot 5 = langs een muur of in een hoek). Heeft de map
## binnenruimtes, dan tellen buitenplekken alleen mee als ze dicht bij het gebouw liggen.
func spots(every: int, min_open := 8, max_open := 8) -> PackedInt32Array:
	var inside := PackedInt32Array()
	var outside := PackedInt32Array()
	var rooms := 0
	var near := {}
	for i in range(0, nodes.size(), every):
		if indoor[i] == 1 and openness[i] == 8:
			rooms += every
			near[Vector2i(roundi(nodes[i].x / 6.0), roundi(nodes[i].z / 6.0))] = true
		if openness[i] >= min_open and openness[i] <= max_open:
			if indoor[i] == 1:
				inside.append(i)
			else:
				outside.append(i)
	for i in outside:
		if rooms < 400 or near.has(Vector2i(roundi(nodes[i].x / 6.0), roundi(nodes[i].z / 6.0))):
			inside.append(i)
	return inside


## Vult res aan tot n plekken, steeds de plek die het verst van alle andere ligt.
static func spread(from: PackedVector3Array, n: int, min_dist: float, res := PackedVector3Array()) -> PackedVector3Array:
	if from.is_empty():
		return res
	var dist := PackedFloat32Array()
	dist.resize(from.size())
	var pick := 0
	if res.is_empty():
		var center := Vector3.ZERO
		for p in from:
			center += p
		center /= from.size()
		for i in from.size():
			dist[i] = INF
			if from[i].distance_squared_to(center) < from[pick].distance_squared_to(center):
				pick = i
	else:
		for i in from.size():
			dist[i] = INF
			for r in res:
				dist[i] = minf(dist[i], from[i].distance_squared_to(r))
			if dist[i] > dist[pick]:
				pick = i
		if dist[pick] < min_dist * min_dist:
			return res
	while res.size() < n:
		var at := from[pick]
		res.append(at)
		pick = 0
		for i in from.size():
			dist[i] = minf(dist[i], from[i].distance_squared_to(at))
			if dist[i] > dist[pick]:
				pick = i
		if dist[pick] < min_dist * min_dist:
			break
	return res
