extends Node2D
## Exercises Phase 12 CoolantVent cycling and Neutralize() parity.

var _frame := -1
var _vent: Node
var _floor: Node

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)

	var plat_script := load("res://scripts/gameplay/PalacePlatform.cs")
	_floor = plat_script.new()
	_floor.name = "FacilityFloor"
	_floor.position = Vector2(-240, 120)
	_floor.set("Size", Vector2(480, 48))
	_floor.set("Surface", 5) # Concrete
	add_child(_floor)

	var vent_script := load("res://scripts/gameplay/CoolantVent.cs")
	_vent = vent_script.new()
	_vent.name = "CoolantVent"
	_vent.position = Vector2(0, 120)
	_vent.set("VentHeight", 200.0)
	_vent.set("VentWidth", 48.0)
	_vent.set("ActiveDuration", 2.0)
	_vent.set("InactiveDuration", 2.0)
	add_child(_vent)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_mark("init", "%s|%s" % [_vent.get("IsVenting"), _vent.get("IsNeutralized")])
		12:
			_vent.call("Neutralize")
			_mark("neutralized", "%s|%s" % [_vent.get("IsVenting"), _vent.get("IsNeutralized")])

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
