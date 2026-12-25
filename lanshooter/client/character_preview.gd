class_name CharacterPreview
extends SubViewportContainer
## Laat het karakter in 3D zien in een menu (hoofdmenu en karaktermaker).
## Eigen kleine 3D-wereld met doorzichtige achtergrond, zodat de menu-
## achtergrond erachter zichtbaar blijft. Draaien: muis slepen of rechterstick.

@export var auto_rotate := true
@export var allow_drag := true

var model: CharacterModel
var _viewport: SubViewport
var _camera: Camera3D
var _turntable: Node3D
var _dragging := false
var _zoom_head := false
var _idle_t := 0.0
## Laat het karakter op de plek lopen (handig om de loopanimatie te zien).
var demo_speed := 0.0


func _ready() -> void:
	stretch = true
	mouse_filter = Control.MOUSE_FILTER_PASS if allow_drag else Control.MOUSE_FILTER_IGNORE

	_viewport = SubViewport.new()
	_viewport.own_world_3d = true
	_viewport.transparent_bg = true
	_viewport.msaa_3d = Viewport.MSAA_DISABLED
	add_child(_viewport)

	var env := WorldEnvironment.new()
	env.environment = Environment.new()
	env.environment.background_mode = Environment.BG_CLEAR_COLOR
	env.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.environment.ambient_light_color = Color(0.55, 0.55, 0.6)
	env.environment.ambient_light_energy = 0.8
	_viewport.add_child(env)

	var key := DirectionalLight3D.new()
	key.rotation = Vector3(deg_to_rad(-35), deg_to_rad(-30), 0)
	key.light_energy = 1.1
	_viewport.add_child(key)
	var rim := DirectionalLight3D.new()   # warm licht van achteren, past bij de zonsondergang
	rim.rotation = Vector3(deg_to_rad(-20), deg_to_rad(150), 0)
	rim.light_color = Color(1.0, 0.65, 0.35)
	rim.light_energy = 0.7
	_viewport.add_child(rim)

	_turntable = Node3D.new()
	_viewport.add_child(_turntable)
	var ground := MeshInstance3D.new()
	var disc := CylinderMesh.new()
	disc.top_radius = 0.65
	disc.bottom_radius = 0.7
	disc.height = 0.05
	disc.radial_segments = 24
	var gmat := StandardMaterial3D.new()
	gmat.albedo_color = Color(0.12, 0.12, 0.13)
	disc.material = gmat
	ground.mesh = disc
	ground.position.y = -0.025
	_turntable.add_child(ground)

	model = CharacterModel.new()
	model.model_layers = 1
	model.rotation.y = PI   # gezicht naar de camera
	_turntable.add_child(model)
	model.apply(CharacterData.load_data())

	_camera = Camera3D.new()
	_camera.fov = 32
	_viewport.add_child(_camera)
	_update_camera(true)


func show_character(data: Dictionary) -> void:
	if model:
		model.apply(data)


## Inzoomen op het hoofd (handig bij kapsel/bril kiezen).
func set_zoom_head(on: bool) -> void:
	_zoom_head = on


func _update_camera(instant := false) -> void:
	var target_pos := Vector3(0, 1.75, 1.5) if _zoom_head else Vector3(0, 1.15, 4.4)
	var look := Vector3(0, 1.68, 0) if _zoom_head else Vector3(0, 0.95, 0)
	_camera.position = target_pos if instant else _camera.position.lerp(target_pos, 0.15)
	_camera.look_at(look)


func _process(delta: float) -> void:
	if _camera == null:
		return
	_update_camera()
	var stick := Input.get_joy_axis(0, JOY_AXIS_RIGHT_X)
	if allow_drag and absf(stick) > 0.2:
		_turntable.rotation.y += stick * 2.5 * delta
		_idle_t = 0.0
	elif auto_rotate and not _dragging:
		_idle_t += delta
		if _idle_t > 2.0:
			_turntable.rotation.y += delta * 0.4
	model.animate(demo_speed, true, delta)


func _gui_input(event: InputEvent) -> void:
	if not allow_drag:
		return
	if event is InputEventMouseButton and event.button_index == MOUSE_BUTTON_LEFT:
		_dragging = event.pressed
		_idle_t = 0.0
	elif event is InputEventMouseMotion and _dragging:
		_turntable.rotation.y += event.relative.x * 0.01
		_idle_t = 0.0
