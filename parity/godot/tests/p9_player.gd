extends Node2D
## Exercises CyberShogun movement, combat, signature abilities, squad swap, and checkpoint reset.

const SHOGUN_SCENE := preload("res://scenes/gameplay/cyber_shogun.tscn")

var _frame := -1
var _player: Node

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var floor_body := StaticBody2D.new()
	floor_body.name = "Floor"
	floor_body.position = Vector2(0, 400)
	var floor_col := CollisionShape2D.new()
	var floor_rect := RectangleShape2D.new()
	floor_rect.size = Vector2(1600, 40)
	floor_col.shape = floor_rect
	floor_body.add_child(floor_col)
	add_child(floor_body)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)

	_player = SHOGUN_SCENE.instantiate()
	_player.name = "CyberShogun"
	_player.position = Vector2(0, 200)
	_player.set("ExternalRespawn", true)
	add_child(_player)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_mark("spawn", "%s|%.1f|%.1f" % [_player.get("OperativeName"), _player.get("CurrentHealth"), _player.get("CurrentShield")])
		5:
			_player.call("PerformPrimaryAttack")
			_mark("primary", _player.get("ActiveAction"))
		12:
			_player.call("TakeDamage", 40.0, Vector2.ZERO)
			_mark("damage", "%.1f|%.1f" % [_player.get("CurrentHealth"), _player.get("CurrentShield")])
		20:
			_player.call("ResetAtCheckpoint", Vector2(100, 200))
			_mark("reset", "%.1f|%.1f|%d" % [_player.position.x, _player.position.y, _player.get("ComboCount")])

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
