class_name GebakkenMap
extends Node3D
## Zet een gebakken map neer: beeld met vooraf berekend licht (maps/baked/<id>_beeld.scn)
## en botsing (<id>_botsing.scn). De server zonder scherm laadt alleen de botsing.
## Opnieuw bakken: zie tools/maps_bakken/README.md.

const PAD := "res://maps/baked/%s_%s.scn"
## Afstand waarop meubels (tier 1) en klein spul (tier 2) verdwijnen, per grafische kwaliteit.
const AFSTAND := {"low": [0.0, 34.0, 14.0], "medium": [0.0, 55.0, 24.0], "high": [0.0, 90.0, 45.0]}

@export var map_id := "arena"


static func bestaat(id: String) -> bool:
	return ResourceLoader.exists(PAD % [id, "beeld"]) and ResourceLoader.exists(PAD % [id, "botsing"])


## Voegt botsing en (met scherm) beeld toe onder `ouder`.
static func plaats(ouder: Node3D, id: String, met_beeld: bool) -> void:
	for deel in (["botsing", "beeld"] if met_beeld else ["botsing"]):
		var n: Node = load(PAD % [id, deel]).instantiate()
		n.set_meta("generated", true)
		ouder.add_child(n)


static func kwaliteit(ouder: Node3D) -> String:
	var cfg := ouder.get_node_or_null("/root/GameConfig")
	if cfg and cfg.has_method("get_value") and cfg.DEFAULTS.get("video", {}).has("quality"):
		return str(cfg.get_value("video", "quality"))
	return "medium"


static func zet_afstanden(ouder: Node3D, q: String) -> void:
	var beeld := ouder.get_node_or_null("Beeld")
	if beeld == null:
		return
	var r: Array = AFSTAND.get(q, AFSTAND["medium"])
	for c in beeld.get_children():
		if c is MeshInstance3D:
			c.visibility_range_end = r[int(c.get_meta("tier", 0))]


func _ready() -> void:
	plaats(self, map_id, DisplayServer.get_name() != "headless")
	var cfg := get_node_or_null("/root/GameConfig")
	if cfg and cfg.has_signal("settings_changed"):
		cfg.settings_changed.connect(_pas_kwaliteit_toe)
	_pas_kwaliteit_toe.call_deferred()


func _pas_kwaliteit_toe() -> void:
	var q := kwaliteit(self)
	zet_afstanden(self, q)
	var zon := get_parent().get_node_or_null("Sun") as DirectionalLight3D
	if zon:
		zon.set_meta("map_owned", true)
		zon.shadow_enabled = q != "low"
	var env := get_parent().get_node_or_null("WorldEnvironment") as WorldEnvironment
	if env and env.environment:
		env.environment.glow_enabled = q == "high"
	get_viewport().use_occlusion_culling = get_node_or_null("Beeld/Schild") != null
	get_viewport().msaa_3d = Viewport.MSAA_2X if q == "high" else Viewport.MSAA_DISABLED
