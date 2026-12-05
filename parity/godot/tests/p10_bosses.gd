extends Node2D
## Exercises CyberBossMech2D hover + Overdrive transition, CyberDrone2D patrol, and hazard cycles.

const DRONE_SCENE := preload("res://scenes/gameplay/cyber_drone_2d.tscn")
const BOSS_SCENE := preload("res://scenes/gameplay/cyber_boss_mech_2d.tscn")
const FLOOR_SCENE := preload("res://scenes/gameplay/cyber_hazard_floor_2d.tscn")
const LASER_SCENE := preload("res://scenes/gameplay/cyber_laser_grid_2d.tscn")

var _frame := -1
var _drone: Node
var _boss: Node
var _floor: Node
var _laser: Node

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)

	_drone = DRONE_SCENE.instantiate()
	_drone.name = "CyberDrone2D"
	_drone.position = Vector2(-240, 0)
	add_child(_drone)

	_boss = BOSS_SCENE.instantiate()
	_boss.name = "CyberBossMech2D"
	_boss.position = Vector2(200, -40)
	add_child(_boss)

	_floor = FLOOR_SCENE.instantiate()
	_floor.name = "CyberHazardFloor2D"
	_floor.position = Vector2(-100, 180)
	add_child(_floor)

	_laser = LASER_SCENE.instantiate()
	_laser.name = "CyberLaserGrid2D"
	_laser.position = Vector2(0, -160)
	add_child(_laser)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_mark("init", "%d|%.1f|%.1f|%s|%s" % [_boss.get("CurrentPhase"), _boss.get("CurrentHealth"), _drone.get("CurrentHealth"), _floor.get("IsSurging"), _laser.get("IsLaserActive")])
		10:
			_boss.call("TakeDamage", 150.0)
			_drone.call("TakeDamage", 20.0)
			_mark("overdrive", "%d|%.1f|%.1f" % [_boss.get("CurrentPhase"), _boss.get("CurrentHealth"), _drone.get("CurrentHealth")])
		20:
			_mark("patrol", "%.1f|%.1f" % [_boss.position.x, _drone.position.x])

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
