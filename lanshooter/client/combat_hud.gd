extends CanvasLayer
## Gevechts-HUD: vizierkruis, leven, kogels, hitmarker, schaderichting,
## killfeed, dood-scherm en de richtkijker van de sniper.
## Alles wordt getekend met _draw: scherp op elke resolutie, geen plaatjes.

var combat: Node

var _root: Control
var _hit_t := 0.0
var _hit_head := false
var _hit_kill := false
var _spread_kick := 0.0
var _damage_dirs: Array = []      # [hoek, tijd]
var _feed: Array = []             # [tekst, tijd, kleur]
var _font: Font


func _ready() -> void:
	layer = 5
	_root = Control.new()
	_root.set_anchors_preset(Control.PRESET_FULL_RECT)
	_root.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_root.draw.connect(_draw_hud)
	add_child(_root)
	_font = ThemeDB.fallback_font
	combat.kill_happened.connect(_on_kill)


func hit_marker(_dmg: int, head: bool, kill: bool) -> void:
	_hit_t = 0.25 if not kill else 0.45
	_hit_head = head
	_hit_kill = kill


func on_shot() -> void:
	_spread_kick = minf(_spread_kick + 0.35, 1.0)


func damage_from(pos: Vector3) -> void:
	var cam: Camera3D = combat.game.camera
	if cam == null:
		return
	var v := cam.global_transform.affine_inverse() * pos
	_damage_dirs.append([atan2(v.x, -v.z), 1.2])


func _on_kill(killer: int, victim: int, weapon: String, head: bool) -> void:
	var infos: Dictionary = combat.game.infos
	var kn: String = infos[killer].name if infos.has(killer) else "?"
	var vn: String = infos[victim].name if infos.has(victim) else "?"
	var me := multiplayer.get_unique_id()
	var col := Color(1, 1, 1)
	if killer == me:
		col = UiTheme.ACCENT
	elif victim == me:
		col = Color(1, 0.4, 0.35)
	_feed.append(["%s  [%s%s]  %s" % [kn, Weapons.get_def(weapon).name, "  HS" if head else "", vn], 6.0, col])
	while _feed.size() > 5:
		_feed.pop_front()


func _process(delta: float) -> void:
	_hit_t = maxf(_hit_t - delta, 0.0)
	_spread_kick = move_toward(_spread_kick, 0.0, delta * 3.0)
	for d in _damage_dirs:
		d[1] -= delta
	_damage_dirs = _damage_dirs.filter(func(d): return d[1] > 0.0)
	for f in _feed:
		f[1] -= delta
	_feed = _feed.filter(func(f): return f[1] > 0.0)
	_root.queue_redraw()


func _draw_hud() -> void:
	var c: Node = combat
	var size := _root.size
	var mid := size * 0.5
	var t: float = c.now()

	# killfeed rechtsboven
	var y := 70.0
	for f in _feed:
		var a := clampf(f[1], 0.0, 1.0)
		var w := _font.get_string_size(f[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 16).x
		_root.draw_rect(Rect2(size.x - w - 34, y - 18, w + 20, 26), Color(0, 0, 0, 0.45 * a))
		_root.draw_string(_font, Vector2(size.x - w - 24, y), f[0], HORIZONTAL_ALIGNMENT_LEFT, -1, 16, Color(f[2], a))
		y += 30

	if c.game.overdrive.on:
		_draw_overdrive(size, mid)
		return
	if c.game.goals.frozen():
		return   # eindstand in beeld
	if c.dead_until > 0.0:
		if c.game.goals.mode == GoalRules.LAST_TEAM and t > c.dead_until + 3.0:
			return   # één leven per ronde: verder rondkijken
		_draw_dead(size, maxf(c.dead_until - t, 0.0))
		return
	if not c.is_alive():
		return
	var d := Weapons.get_def(c.my_weapon)

	# richtkijker sniper
	if c.aiming and c.my_weapon == "sniper" and c.game.camera.fov < 30.0:
		_draw_scope(size)
	elif not c.aiming:
		_draw_crosshair(mid, d)
	elif c.my_weapon != "rifle":
		_root.draw_circle(mid, 1.6, Color(1, 1, 1, 0.8))

	_draw_hits(mid)
	# leven linksonder
	var me := multiplayer.get_unique_id()
	var hp := int(c.health.get(me, 100))
	var hp_rect := Rect2(28, size.y - 58, 240, 10)
	_root.draw_rect(Rect2(20, size.y - 92, 260, 70), Color(0, 0, 0, 0.45))
	_root.draw_string(_font, Vector2(28, size.y - 66), "%d" % hp, HORIZONTAL_ALIGNMENT_LEFT, -1, 30,
		Color(1, 0.35, 0.3) if hp <= 30 else Color.WHITE)
	_root.draw_string(_font, Vector2(84, size.y - 68), "LEVEN", HORIZONTAL_ALIGNMENT_LEFT, -1, 13, UiTheme.TEXT_DIM)
	_root.draw_rect(hp_rect, Color(1, 1, 1, 0.12))
	var fill := Rect2(hp_rect.position, Vector2(hp_rect.size.x * hp / 100.0, hp_rect.size.y))
	_root.draw_rect(fill, Color(1, 0.3, 0.25) if hp <= 30 else Color(0.92, 0.93, 0.94))

	# kogels rechtsonder
	var box := Rect2(size.x - 300, size.y - 92, 280, 70)
	_root.draw_rect(box, Color(0, 0, 0, 0.45))
	_root.draw_rect(Rect2(box.position, Vector2(3, box.size.y)), UiTheme.ACCENT)
	_root.draw_string(_font, box.position + Vector2(16, 22), str(d.name).to_upper(), HORIZONTAL_ALIGNMENT_LEFT, -1, 13, UiTheme.TEXT_DIM)
	var ammo_col := Color.WHITE if c.mag > int(d.mag) / 4 else Color(1, 0.45, 0.3)
	_root.draw_string(_font, box.position + Vector2(16, 58), "%d" % c.mag, HORIZONTAL_ALIGNMENT_LEFT, -1, 32, ammo_col)
	_root.draw_string(_font, box.position + Vector2(76, 58), "/ %d" % c.reserve, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, UiTheme.TEXT_DIM)
	# kogelstreepjes
	var n := int(d.mag)
	var bw := minf(4.0, 120.0 / n)
	for i in n:
		var col2 := Color(1, 1, 1, 0.85) if i < c.mag else Color(1, 1, 1, 0.15)
		_root.draw_rect(Rect2(box.end.x - 14 - (n - i) * (bw + 1.5), box.position.y + 12, bw, 12), col2)
	if c.reloading_until > 0.0:
		var left: float = maxf(c.reloading_until - t, 0.0)
		var p := 1.0 - left / float(d.reload)
		_root.draw_string(_font, mid + Vector2(-38, 56), "HERLADEN", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, UiTheme.ACCENT)
		_root.draw_rect(Rect2(mid + Vector2(-40, 64), Vector2(80, 3)), Color(1, 1, 1, 0.2))
		_root.draw_rect(Rect2(mid + Vector2(-40, 64), Vector2(80 * p, 3)), UiTheme.ACCENT)
	elif c.mag == 0 and c.reserve == 0:
		_root.draw_string(_font, mid + Vector2(-60, 56), "GEEN KOGELS", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(1, 0.4, 0.3))
	elif c.mag <= int(d.mag) / 4:
		_root.draw_string(_font, mid + Vector2(-70, 56), "HERLAAD  [R]", HORIZONTAL_ALIGNMENT_LEFT, -1, 14, Color(1, 1, 1, 0.75))

	_root.draw_string(_font, Vector2(size.x - (360 if c.game.goals.on else 300), size.y - 100), "M = team/wapen   R = herladen   RMB = richten" + ("   Tab = stand" if c.game.goals.on else ""),
		HORIZONTAL_ALIGNMENT_LEFT, -1, 12, Color(1, 1, 1, 0.4))


## Overdrive heeft een eigen HUD; hier alleen vizier, treffers en richtkijker.
func _draw_overdrive(size: Vector2, mid: Vector2) -> void:
	if not combat.is_alive() or combat.dead_until > 0.0:
		return
	if combat.aiming and combat.my_weapon == "sniper" and combat.game.camera.fov < 32.0:
		_draw_scope(size)
	else:
		_draw_crosshair(mid, Weapons.get_def(combat.my_weapon))
	_draw_hits(mid)


## Hitmarker en rode bogen voor de richting van schade.
func _draw_hits(mid: Vector2) -> void:
	if _hit_t > 0.0:
		var col := Color(1, 1, 1) if not _hit_head else UiTheme.ACCENT
		if _hit_kill:
			col = Color(1, 0.25, 0.2)
		var s := 7.0 + (_hit_t * 10.0)
		for sx in [-1, 1]:
			for sy in [-1, 1]:
				var v := Vector2(sx, sy)
				_root.draw_line(mid + v * 5.0, mid + v * s, Color(col, minf(_hit_t * 6.0, 1.0)), 2.0, true)

	# schade-richting: rode boog rond het midden
	for dd in _damage_dirs:
		var ang: float = dd[0] - PI / 2
		_root.draw_arc(mid, 90.0, ang - 0.35, ang + 0.35, 16, Color(1, 0.15, 0.1, clampf(dd[1], 0, 1) * 0.8), 6.0, true)


func _draw_crosshair(mid: Vector2, d: Dictionary) -> void:
	var gap := 4.0 + float(d.spread[0]) * 3.0 + _spread_kick * 10.0
	var len := 8.0
	var col := Color(1, 1, 1, 0.9)
	var sh := Color(0, 0, 0, 0.5)
	for v in [Vector2.RIGHT, Vector2.LEFT, Vector2.UP, Vector2.DOWN]:
		_root.draw_line(mid + v * gap, mid + v * (gap + len), sh, 4.0)
		_root.draw_line(mid + v * gap, mid + v * (gap + len), col, 2.0)
	_root.draw_circle(mid, 1.2, col)


func _draw_scope(size: Vector2) -> void:
	var mid := size * 0.5
	var r := size.y * 0.46
	var black := Color(0, 0, 0, 1)
	# zwart rondom de lens
	_root.draw_rect(Rect2(0, 0, mid.x - r, size.y), black)
	_root.draw_rect(Rect2(mid.x + r, 0, size.x - mid.x - r, size.y), black)
	var pts := PackedVector2Array()
	var steps := 64
	for half in [0, 1]:
		pts.clear()
		var sign := -1.0 if half == 0 else 1.0
		for i in steps + 1:
			var a := PI * i / steps
			pts.append(mid + Vector2(-cos(a) * r, sign * sin(a) * r))
		pts.append(Vector2(mid.x + r, mid.y + sign * mid.y + sign))
		pts.append(Vector2(mid.x - r, mid.y + sign * mid.y + sign))
		_root.draw_colored_polygon(pts, black)
	_root.draw_arc(mid, r, 0, TAU, 96, Color(0.05, 0.05, 0.05), 6.0, true)
	# dradenkruis met dikke buitenstukken
	var thin := Color(0, 0, 0, 0.9)
	_root.draw_line(mid - Vector2(r, 0), mid + Vector2(r, 0), thin, 1.2, true)
	_root.draw_line(mid - Vector2(0, r), mid + Vector2(0, r), thin, 1.2, true)
	for v in [Vector2.RIGHT, Vector2.LEFT, Vector2.DOWN]:
		_root.draw_line(mid + v * r * 0.45, mid + v * r, thin, 5.0)
	for i in range(1, 5):
		_root.draw_line(mid + Vector2(-6, i * r * 0.08), mid + Vector2(6, i * r * 0.08), thin, 1.2)
	_root.draw_circle(mid, 1.6, Color(1, 0.15, 0.1))


func _draw_dead(size: Vector2, left: float) -> void:
	_root.draw_rect(Rect2(Vector2.ZERO, size), Color(0.25, 0, 0, 0.25))
	var mid := size * 0.5
	var title := "UITGESCHAKELD"
	var w := _font.get_string_size(title, HORIZONTAL_ALIGNMENT_LEFT, -1, 40).x
	_root.draw_string(_font, Vector2(mid.x - w / 2, mid.y - 30), title, HORIZONTAL_ALIGNMENT_LEFT, -1, 40, Color(1, 0.4, 0.35))
	var sub := "door %s  —  terug over %d s   (M = ander wapen/team)" % [combat.killed_by, ceili(left)]
	if combat.game.goals.mode == GoalRules.LAST_TEAM:
		sub = "door %s" % combat.killed_by
	var w2 := _font.get_string_size(sub, HORIZONTAL_ALIGNMENT_LEFT, -1, 18).x
	_root.draw_string(_font, Vector2(mid.x - w2 / 2, mid.y + 6), sub, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, UiTheme.TEXT)
