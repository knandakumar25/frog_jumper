extends Node2D
## Captures the production banner and touch controls on a black reference viewport.

const ACTIONS: Array[String] = ["ui_up", "ui_down", "ui_accept", "ui_cancel", "iso_primary_attack", "world_defend"]
const LAYOUTS := ["platformer", "isometric", "world"]
const FIRST := ["jump", "iso_primary_attack", "world_attack"]
const SECOND := ["attack", "iso_special_ability", "world_dodge"]
const LEFT := ["left", "iso_move_left", "world_left"]
const UP := ["jump", "iso_move_up", "world_up"]
const STYLES := [0, 5, 6, 1, 2, 3, 0]
var _tick := 0
var _mode := 0
var _touch: CanvasLayer
var _stick_origin: Vector2

## Selects a diverse shared context without depending on the menu screen state.
func _ready() -> void:
	InputPromptService.SetPromptContext("phase7", ACTIONS)

## Steps one family or touch interaction at each deterministic reference tick.
func _physics_process(_delta: float) -> void:
	if _tick >= 1 and _tick <= 7:
		if _tick > 1:
			var button := InputEventJoypadButton.new()
			# A synthetic event that selects generic pad prompts without querying a missing USB device.
			button.device = -1
			button.button_index = JOY_BUTTON_A
			button.pressed = true
			InputPromptService.ObserveInput(button)
		InputPromptService.SetStyle(STYLES[_tick - 1], false)
		_event({"type": "prompt", "text": InputPromptService.GetContextText(),
			"rich": InputPromptService.GetRichContextText(18)})
	if _tick == 8:
		Global.set_control_prompt_visible(false)
	if _tick >= 9:
		match (_tick - 9) % 4:
			0: _place_controls(floori(float(_tick - 9) / 4.0))
			1: _hold_controls()
			2: _cancel_controls()
			3: _remove_controls()
	_tick += 1

## Instantiates the production layout and emits rounded placement values in logical pixels.
func _place_controls(mode: int) -> void:
	_mode = mode
	_touch = load("res://scripts/ui/touch/TouchControls.cs").new()
	_touch.call("UseLayout", LAYOUTS[mode])
	add_child(_touch)
	_touch.call("SetWanted", true)
	var stick: Control = _touch.get("Joystick")
	_event({"type": "layout", "name": LAYOUTS[mode], "dpi": DisplayServer.screen_get_dpi()})
	_bounds("Joystick", stick)
	for child in _touch.get_node("Root").get_children():
		if str(child.name).begins_with("Touch_"):
			_bounds(str(child.name), child)

## Drives three fingers through the reference touch handlers and records the resulting action strengths.
func _hold_controls() -> void:
	var stick: Control = _touch.get("Joystick")
	_stick_origin = stick.size * 0.5
	stick.call("_gui_input", _finger(10, true, _stick_origin))
	var drag := InputEventScreenDrag.new()
	drag.index = 10
	drag.position = _stick_origin + Vector2(-0.6, -0.8) * float(stick.get("radius"))
	stick.call("_gui_input", drag)
	for i in 2:
		var button: Control = _touch.call("ButtonFor", FIRST[_mode] if i == 0 else SECOND[_mode])
		button.call("_GuiInput", _finger(11 + i, true, button.size * 0.5))
	Input.flush_buffered_events()
	_strengths("held")

## Cancels one finger and suppresses the overlay to exercise release while other fingers remain down.
func _cancel_controls() -> void:
	var button: Control = _touch.call("ButtonFor", FIRST[_mode])
	var cancel := _finger(11, false, button.size * 0.5)
	cancel.canceled = true
	button.call("_GuiInput", cancel)
	Input.flush_buffered_events()
	_strengths("canceled")
	_touch.call("SetSuppressed", true)
	Input.flush_buffered_events()
	_strengths("suppressed")

## Removes the outgoing overlay before the next mode appears.
func _remove_controls() -> void:
	remove_child(_touch)
	_touch.queue_free()

## Constructs one touch event in the receiving control's local coordinates.
func _finger(index: int, pressed: bool, position: Vector2) -> InputEventScreenTouch:
	var touch := InputEventScreenTouch.new()
	touch.index = index
	touch.pressed = pressed
	touch.position = position
	return touch

## Reports the four representative action states after this fixture step.
func _strengths(step: String) -> void:
	for action in [FIRST[_mode], SECOND[_mode], LEFT[_mode], UP[_mode]]:
		_event({"type": "hold", "step": step, "action": action, "held": Input.is_action_pressed(action),
			"strength_milli": roundi(Input.get_action_strength(action) * 1000)})

## Reports a control rectangle to a tenth of a logical pixel.
func _bounds(action: String, node: Control) -> void:
	_event({"type": "bounds", "action": action, "x": roundi(node.position.x * 10), "y": roundi(node.position.y * 10),
		"w": roundi(node.size.x * 10), "h": roundi(node.size.y * 10)})

## Writes a scene event at the recorder's current tick.
func _event(fields: Dictionary) -> void:
	get_node("/root/ParityRecorder").scene_event(fields)
