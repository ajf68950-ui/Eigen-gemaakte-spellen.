class_name StanceInput
extends RefCounted
## Toetsen en controllerknoppen omzetten naar een houding.
##   Hurken   Ctrl of C vasthouden     B/rondje tikken
##   Liggen   Z                        B/rondje even vasthouden
##   Leunen   Q links, E rechts        LB/RB (L1/R1)
## Springen terwijl je hurkt of ligt = opstaan.

const PAD_HOLD := 0.3

var stance := BodyPose.STAND   # wat er naar de server gaat
var lean := 0.0

var _want := BodyPose.STAND    # met een tik gekozen houding (blijft staan)
var _pad_time := -1.0
var _pad_was := false
var _z_was := false
var _key_was := false
var _jump_block := false       # springknop eerst loslaten na opstaan


## Geeft terug of er nu gesprongen mag worden.
func update(delta: float, jump: bool, blocked: bool, can_lie: Callable) -> bool:
	var key := not blocked and (Input.is_physical_key_pressed(KEY_CTRL) or Input.is_physical_key_pressed(KEY_C))
	var z := not blocked and Input.is_physical_key_pressed(KEY_Z)
	var pad := not blocked and Input.is_joy_button_pressed(0, JOY_BUTTON_B)
	var toggle_prone := z and not _z_was
	if pad and not _pad_was:
		_pad_time = 0.0
	elif _pad_time >= 0.0:
		_pad_time += delta
		if blocked:
			_pad_time = -1.0
		elif not pad:
			_pad_time = -1.0
			_want = BodyPose.STAND if _want == BodyPose.CROUCH else BodyPose.CROUCH
		elif _pad_time > PAD_HOLD:
			_pad_time = -1.0
			toggle_prone = true
	if toggle_prone:
		if _want == BodyPose.PRONE:
			_want = BodyPose.STAND
		elif can_lie.call():
			_want = BodyPose.PRONE
	elif key and not _key_was and _want == BodyPose.PRONE:
		_want = BodyPose.STAND   # van liggen naar hurken
	_z_was = z
	_pad_was = pad
	_key_was = key

	if not jump:
		_jump_block = false
	elif _want != BodyPose.STAND:
		_want = BodyPose.STAND
		_jump_block = true
	stance = BodyPose.CROUCH if _want == BodyPose.STAND and key else _want

	lean = 0.0
	if not blocked:
		lean = float(Input.is_physical_key_pressed(KEY_E) or Input.is_joy_button_pressed(0, JOY_BUTTON_RIGHT_SHOULDER)) \
			- float(Input.is_physical_key_pressed(KEY_Q) or Input.is_joy_button_pressed(0, JOY_BUTTON_LEFT_SHOULDER))
	return jump and not _jump_block and stance == BodyPose.STAND


func reset() -> void:
	_want = BodyPose.STAND
	stance = BodyPose.STAND
	lean = 0.0
	_pad_time = -1.0
	_jump_block = true
