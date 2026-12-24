class_name MenuBackground
extends Control
## Eigen achtergrond voor de menu's: schemering boven een legerbasis met
## bergen, wachttoren, prikkeldraad en zoeklichten die heen en weer zwaaien.
## Alles getekend met _draw (geen plaatjes, geen 3D), dus heel licht.
##
## Eigen plaatje gebruiken? Zet een PNG of JPG op één van deze plekken:
##   - res://client/achtergrond.png  (zit dan in het spel ingebouwd)
##   - user://achtergrond.png         (alleen op jouw pc; in Windows is dat
##     %APPDATA%\Godot\app_userdata\Frontline Forge\achtergrond.png)
## Dan wordt dat plaatje getoond in plaats van de getekende achtergrond.

const IMAGE_PATHS := ["user://achtergrond.png", "user://achtergrond.jpg",
	"res://client/achtergrond.png", "res://client/achtergrond.jpg"]

var _image: Texture2D
var _time := 0.0
var _redraw_timer := 0.0
var _far: PackedVector2Array
var _near: PackedVector2Array
var _dust: Array = []


func _ready() -> void:
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	_image = _find_image()
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	for i in 40:
		_dust.append([rng.randf(), rng.randf(), rng.randf_range(0.5, 2.0), rng.randf_range(0.004, 0.015)])
	resized.connect(_rebuild)
	_rebuild()


func _find_image() -> Texture2D:
	for path in IMAGE_PATHS:
		if path.begins_with("res://") and ResourceLoader.exists(path):
			return load(path)
		if path.begins_with("user://") and FileAccess.file_exists(path):
			var img := Image.load_from_file(path)
			if img:
				return ImageTexture.create_from_image(img)
	return null


func _process(delta: float) -> void:
	_time += delta
	# Max ~30 keer per seconde opnieuw tekenen: scheelt werk op oude pc's.
	_redraw_timer += delta
	if _redraw_timer >= 1.0 / 30.0:
		_redraw_timer = 0.0
		queue_redraw()


## Berglijnen alleen opnieuw uitrekenen als het venster van grootte verandert.
func _rebuild() -> void:
	var s := size
	_far = _ridge(s, 0.58, 0.09, 1.3, 0.0)
	_near = _ridge(s, 0.7, 0.06, 2.7, 1.7)


func _ridge(s: Vector2, base: float, amp: float, freq: float, seed_off: float) -> PackedVector2Array:
	var pts := PackedVector2Array()
	pts.append(Vector2(0, s.y))
	var steps := 48
	for i in steps + 1:
		var x := float(i) / steps
		var y := base - amp * (0.6 * sin(x * 6.0 * freq + seed_off) + 0.3 * sin(x * 17.0 * freq + seed_off * 2.0) \
			+ 0.15 * sin(x * 41.0 + seed_off))
		pts.append(Vector2(x * s.x, y * s.y))
	pts.append(Vector2(s.x, s.y))
	return pts


func _draw() -> void:
	var s := size
	if _image:
		_draw_image(s)
		_draw_vignette(s)
		return

	# Lucht: van donkerblauw boven naar oranje bij de horizon.
	var top := Color(0.06, 0.08, 0.12)
	var mid := Color(0.2, 0.17, 0.2)
	var low := Color(0.78, 0.42, 0.18)
	draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(s.x, 0), Vector2(s.x, s.y * 0.35), Vector2(0, s.y * 0.35)]),
		PackedColorArray([top, top, mid, mid]))
	draw_polygon(PackedVector2Array([Vector2(0, s.y * 0.35), Vector2(s.x, s.y * 0.35), Vector2(s.x, s.y * 0.68), Vector2(0, s.y * 0.68)]),
		PackedColorArray([mid, mid, low, low]))

	# Zon, laag aan de horizon met gloed.
	var sun := Vector2(s.x * 0.68, s.y * 0.6)
	for i in 6:
		draw_circle(sun, s.y * (0.05 + i * 0.035), Color(1.0, 0.6, 0.25, 0.07))
	draw_circle(sun, s.y * 0.05, Color(1.0, 0.78, 0.45))

	# Zoeklichten achter de bergen.
	for i in 2:
		var origin := Vector2(s.x * (0.25 + i * 0.5), s.y * 0.72)
		var ang := -PI / 2.0 + sin(_time * (0.25 + i * 0.07) + i * 2.0) * 0.55
		var dir := Vector2.from_angle(ang)
		var side := dir.orthogonal() * s.y * 0.09
		var tip := origin + dir * s.y * 0.9
		draw_colored_polygon(PackedVector2Array([origin, tip + side, tip - side]), Color(1.0, 0.95, 0.8, 0.06))

	draw_colored_polygon(_far, Color(0.14, 0.13, 0.17))
	draw_colored_polygon(_near, Color(0.08, 0.08, 0.1))

	# Grond
	draw_rect(Rect2(0, s.y * 0.8, s.x, s.y * 0.2), Color(0.05, 0.05, 0.06))
	_draw_tower(Vector2(s.x * 0.12, s.y * 0.8), s.y)
	_draw_fence(s)

	# Stofjes die langzaam omhoog zweven.
	for d in _dust:
		var p := Vector2(fmod(d[0] + _time * d[3] * 0.3, 1.0) * s.x, fmod(d[1] - _time * d[3] + 10.0, 1.0) * s.y)
		draw_circle(p, d[2], Color(1.0, 0.8, 0.55, 0.25))

	_draw_vignette(s)


func _draw_tower(foot: Vector2, h: float) -> void:
	var c := Color(0.03, 0.03, 0.04)
	var th := h * 0.34
	var w := h * 0.1
	# Poten
	draw_line(foot + Vector2(-w * 0.5, 0), foot + Vector2(-w * 0.35, -th), c, 4.0)
	draw_line(foot + Vector2(w * 0.5, 0), foot + Vector2(w * 0.35, -th), c, 4.0)
	draw_line(foot + Vector2(-w * 0.45, -th * 0.3), foot + Vector2(w * 0.4, -th * 0.65), c, 2.0)
	draw_line(foot + Vector2(w * 0.45, -th * 0.3), foot + Vector2(-w * 0.4, -th * 0.65), c, 2.0)
	# Hut en dak
	draw_rect(Rect2(foot + Vector2(-w * 0.55, -th - h * 0.07), Vector2(w * 1.1, h * 0.07)), c)
	draw_colored_polygon(PackedVector2Array([foot + Vector2(-w * 0.7, -th - h * 0.07),
		foot + Vector2(0, -th - h * 0.12), foot + Vector2(w * 0.7, -th - h * 0.07)]), c)
	# Lampje in de toren knippert
	if fmod(_time, 2.0) < 1.4:
		draw_circle(foot + Vector2(0, -th - h * 0.04), 3.0, Color(1.0, 0.55, 0.2, 0.9))


func _draw_fence(s: Vector2) -> void:
	var c := Color(0.02, 0.02, 0.03)
	var y0 := s.y * 0.86
	var gap := s.x / 14.0
	for i in 15:
		var x := i * gap
		draw_line(Vector2(x, s.y), Vector2(x + 4, y0), c, 5.0)
	for j in 3:
		var y := y0 + 14.0 + j * 18.0
		var pts := PackedVector2Array()
		for i in 29:
			var x := i * gap * 0.5
			pts.append(Vector2(x, y + (6.0 if i % 2 == 0 else 0.0) * (1.0 if j != 1 else -1.0)))
		draw_polyline(pts, c, 1.5)


func _draw_image(s: Vector2) -> void:
	# "Cover": plaatje vult het hele scherm, zonder uitrekken.
	var ts := _image.get_size()
	var scale_f := maxf(s.x / ts.x, s.y / ts.y)
	var draw_size := ts * scale_f
	draw_texture_rect(_image, Rect2((s - draw_size) / 2.0, draw_size), false)


func _draw_vignette(s: Vector2) -> void:
	# Links donkerder zodat de menuknoppen goed leesbaar zijn.
	var dark := Color(0, 0, 0, 0.65)
	var clear := Color(0, 0, 0, 0)
	draw_polygon(PackedVector2Array([Vector2(0, 0), Vector2(s.x * 0.5, 0), Vector2(s.x * 0.5, s.y), Vector2(0, s.y)]),
		PackedColorArray([dark, clear, clear, dark]))
	var bottom := Color(0, 0, 0, 0.5)
	draw_polygon(PackedVector2Array([Vector2(0, s.y * 0.75), Vector2(s.x, s.y * 0.75), Vector2(s.x, s.y), Vector2(0, s.y)]),
		PackedColorArray([clear, clear, bottom, bottom]))
