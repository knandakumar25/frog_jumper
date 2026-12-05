## Records the authored guest menu's focus and synthesized sound cues after real device input.
extends Control

const MENU := preload("res://scenes/main_menu/main_menu.tscn")

var _menu: Control
var _frame := -1
var _playing: Dictionary = {}
var _cues := PackedStringArray()
var _touch_point: Vector2

## Mounts the production menu without bypassing its account gate or focus setup.
func _ready() -> void:
	get_viewport().gui_focus_changed.connect(_focus_changed)
	_menu = MENU.instantiate() as Control
	add_child(_menu)
	_menu.get_node("AnimatedBackdrop").set("motion_enabled", false)

## Steps through keyboard navigation, controller cancel/submit, and a touch tap.
func _physics_process(_delta: float) -> void:
	_frame += 1
	_sample_audio()
	match _frame:
		2: _sample("guest")
		4, 10, 16: _key(KEY_DOWN, true)
		5, 11, 17: _key(KEY_DOWN, false)
		8: _sample("keyboard_roster")
		14: _sample("keyboard_instructions")
		20: _sample("keyboard_settings")
		22: _key(KEY_ENTER, true)
		23: _key(KEY_ENTER, false)
		26: _sample("keyboard_open")
		28: _joy(JOY_BUTTON_B, true)
		29: _joy(JOY_BUTTON_B, false)
		32: _sample("controller_cancel")
		34: _touch(true)
		35: _touch(false)
		38: _sample("touch_open")
		40: _joy(JOY_BUTTON_A, true)
		41: _joy(JOY_BUTTON_A, false)
		44: _sample("controller_submit")
	_sample_audio()

## Sends a keyboard event through Godot's normal InputMap and viewport routing.
func _key(key: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.keycode = key
	event.physical_keycode = key
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

## Sends a controller button through the same InputMap used during play.
func _joy(button: JoyButton, pressed: bool) -> void:
	var event := InputEventJoypadButton.new()
	# A synthetic device has no platform vendor or product record.
	event.device = -1
	event.button_index = button
	event.pressed = pressed
	event.pressure = 1.0 if pressed else 0.0
	Input.parse_input_event(event)
	Input.flush_buffered_events()

## Taps the authored Instructions control using the reference's touch-to-mouse input emulation.
func _touch(pressed: bool) -> void:
	if pressed:
		var target := _menu.get_node("ButtonContainer/Instructions") as Control
		_touch_point = get_viewport().get_final_transform() * target.get_global_transform_with_canvas() * (target.size * 0.5)
	var event := InputEventScreenTouch.new()
	event.index = 0
	event.pressed = pressed
	event.position = _touch_point
	Input.parse_input_event(event)
	Input.flush_buffered_events()

## Records playback starts even when a pooled player repeats the same tone on a later step.
func _sample_audio() -> void:
	var manager := get_node("/root/UISoundManager")
	for i in range(8):
		var player := manager.get_node("UIAudioPlayer_%s" % i) as AudioStreamPlayer
		if player.playing and not _playing.get(i, false):
			_cues.append(str(roundi(player.stream.get_length() * 1000.0)))
		_playing[i] = player.playing

## Logs transient focus selections for diagnosing extra or missing navigation cues.
func _focus_changed(control: Control) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {"type": "focus", "node": String(control.name)})

## Samples focus, modal ownership and synthesized audio starts since the previous checkpoint.
func _sample(step: String) -> void:
	_cues.sort()
	var selected := get_viewport().gui_get_focus_owner()
	var panel := ""
	for name in ["SettingsPopup", "InstructionsPopup"]:
		if (_menu.get_node(name) as Control).visible:
			panel = name
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "scenario": "guest_menu_input", "step": step,
		"focus": String(selected.name) if selected != null else "", "panel": panel,
		"cues_ms": ",".join(_cues) if step != "guest" else "",
	})
	_cues.clear()
