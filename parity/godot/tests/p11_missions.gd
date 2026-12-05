extends Node2D
## Exercises Phase 11 mission primitives: PalacePlatform, PalaceMovingPlatform, PalaceObjective, and AbilityGate.

var _frame := -1
var _platform: Node
var _mover: Node
var _beacon: Node
var _gate: Node

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)

	var plat_script := load("res://scripts/gameplay/PalacePlatform.cs")
	_platform = plat_script.new()
	_platform.name = "PalacePlatform"
	_platform.position = Vector2(-200, 120)
	_platform.set("Size", Vector2(400, 48))
	add_child(_platform)

	var mover_script := load("res://scripts/gameplay/PalaceMovingPlatform.cs")
	_mover = mover_script.new()
	_mover.name = "PalaceMovingPlatform"
	_mover.position = Vector2(-90, 20)
	_mover.set("Size", Vector2(180, 28))
	_mover.set("Travel", Vector2(180, 0))
	_mover.set("Period", 4.0)
	add_child(_mover)

	var obj_script := load("res://scripts/gameplay/PalaceObjective.cs")
	_beacon = obj_script.new()
	_beacon.name = "DemolitionBeacon"
	_beacon.position = Vector2(140, 120)
	_beacon.set("Kind", "Beacon")
	_beacon.set("ShieldCharges", 1)
	add_child(_beacon)

	var gate_script := load("res://scripts/gameplay/AbilityGate.cs")
	_gate = gate_script.new()
	_gate.name = "RubbleGate"
	_gate.position = Vector2(-140, 120)
	_gate.set("Size", Vector2(100, 140))
	add_child(_gate)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_mark("init", "%s|%s|%.1f|%s" % [_beacon.get("Shielded"), _beacon.get("Collected"), _beacon.get("CurrentHealth"), _gate.get("Cleared")])
		10:
			var dropped: bool = _beacon.call("HitShield")
			_beacon.call("TakeDamage", 210.0)
			var cleared: bool = _gate.call("ReceiveAbility", "slam", Vector2(-140, 80), 1.0)
			_mark("cleared", "%s|%s|%s|%s" % [dropped, _beacon.get("Collected"), cleared, _gate.get("Cleared")])
		20:
			_mark("mover", "%.1f" % _mover.position.x)

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
