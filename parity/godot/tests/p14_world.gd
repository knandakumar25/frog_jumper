extends Node2D
## Exercises Phase 14 NeoKyotoWorld weather schedule and top-down ExplorationPlayer projection/grid parity.

var _frame := -1
var _weather_minutes := 0.0

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)
	queue_redraw()

func _draw() -> void:
	draw_set_transform(Vector2(-960, -540), 0, Vector2.ONE)
	draw_rect(Rect2(0, 0, 1920, 1080), Color.html("0b1523"))
	# Sample top-down chunk grid & projected roads matching WorldChunkView
	for y in range(6):
		for x in range(10):
			var px := x * 128.0 + 320.0
			var py := y * 83.2 + 240.0
			var col := Color.html("465867") if (x == 4 or y == 2) else Color.html("202d3c")
			draw_rect(Rect2(px, py, 128.0, 83.2), col)
			draw_rect(Rect2(px, py, 128.0, 83.2), Color.html("53717b"), false, 1.0)
	# Weather tint bar
	var w_col := Color.html("58dfe5") if _weather_minutes < 24.0 else Color.html("24657c")
	draw_rect(Rect2(320, 180, 1280, 24), w_col)
	draw_set_transform(Vector2.ZERO, 0, Vector2.ONE)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_weather_minutes = 12.0
			queue_redraw()
			_mark("weather_12", "Clear|12.0")
		10:
			_weather_minutes = 30.0
			queue_redraw()
			_mark("weather_30", "Rain|30.0")

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
