## Phase 5 camera rig test scene (Godot side): Camera2D as the game uses it.
##
## Ticks 0 to 179: a follow camera built like `CodeLevel.BuildPlayer` (limits, position smoothing at speed 7, offset
## (0, -80), zoom 0.95, scale 1 / 1.35 under a player scaled 1.35, properties set before `add_child`, then
## `make_current`). The player moves along a fixed path that pushes the view into the top, bottom and right limits.
## On tick 60 the offset changes, on tick 90 the zoom (IsometricMission's 0.88), on tick 120 the right limit and on
## tick 150 the smoothing speed. Tick 180: a cutscene rig (smoothing off, default limits) is added and made current;
## each tick it is driven like `deployment_stage.gd` (position, zoom, offset shake, and zoom multiplied by the
## viewport size over 1920 x 1080, so x and y zoom differ on non-16:9 windows). Tick 260: the follow camera is made
## current again and its smoothing resumes from where it stopped. A 200 px checker shows the view, and a CanvasLayer
## panel must stay fixed on screen whatever the zoom. The recorder traces both cameras' screen centres each tick.
## The Unity twin (`CameraParityScene`) must match.
extends Node2D

var _player: Node2D
var _cam: Camera2D
var _rig: Camera2D


## Builds the checker, the HUD panel, the player and its camera, in the order the twin uses.
func _ready() -> void:
	for gy in range(-2, 9):
		for gx in range(-2, 18):
			var c := Color8(30 + (gx * 37 + 400) % 120, 40 + (gy * 53 + 400) % 120, 60 + ((gx + gy) * 29 + 400) % 140)
			_rect(self, Vector2(gx * 200, gy * 200), Vector2(196, 196), c)

	var hud := CanvasLayer.new()
	hud.name = "Hud"
	hud.layer = 5
	add_child(hud)
	_rect(hud, Vector2(20, 20), Vector2(240, 60), Color8(230, 230, 230))

	_player = Node2D.new()
	_player.name = "Player"
	_player.position = _player_position(0)
	_player.scale = Vector2.ONE * 1.35
	add_child(_player)
	_rect(_player, Vector2(-20, -60), Vector2(40, 60), Color8(240, 80, 60))

	_cam = Camera2D.new()
	_cam.name = "Camera2D"
	_cam.limit_left = 0
	_cam.limit_right = 3200
	_cam.limit_top = -200
	_cam.limit_bottom = 1300
	_cam.position_smoothing_enabled = true
	_cam.position_smoothing_speed = 7.0
	_cam.offset = Vector2(0, -80)
	_cam.zoom = Vector2.ONE * 0.95
	_cam.scale = Vector2.ONE / _player.scale.x
	_player.add_child(_cam)
	_cam.make_current()


## The player's path: right at 14 px per tick, and up and down on a sine.
func _player_position(t: int) -> Vector2:
	return Vector2(300 + 14 * t, 760 - 420 * sin(t * 0.06))


## Moves the player and drives the property changes and the cutscene rig for this tick.
func _physics_process(_delta: float) -> void:
	var t: int = int(get_meta("tick", 0))
	set_meta("tick", t + 1)
	_player.position = _player_position(t)
	if t == 60:
		_cam.offset = Vector2(0, -40)
	elif t == 90:
		_cam.zoom = Vector2(0.88, 0.88)
	elif t == 120:
		_cam.limit_right = 2600
	elif t == 150:
		_cam.position_smoothing_speed = 6.0
	if t == 180:
		_rig = Camera2D.new()
		_rig.name = "CameraRig"
		_rig.position = Vector2(960, 540)
		add_child(_rig)
		_rig.make_current()
	if t >= 180:
		var u := t - 180
		_rig.offset = Vector2.ZERO
		_rig.position = Vector2(960 + sin(u * 0.09) * 65, 540)
		_rig.zoom = Vector2.ONE
		if u < 60:
			_rig.zoom = Vector2.ONE * lerpf(1.05, 1.48, smoothstep(0.0, 1.0, u / 60.0))
		else:
			_rig.zoom = Vector2.ONE * 1.08
			_rig.position = Vector2(960 + clampf(u - 60, 0, 40) * 3, 515)
			if u >= 80 and u < 100:
				_rig.offset.y = sin((u - 80) / 20.0 * PI) * 5
		_rig.zoom *= get_viewport_rect().size / Vector2(1920, 1080)
	if t == 260:
		_cam.make_current()


## Adds a filled Polygon2D rectangle from its top-left corner and size.
func _rect(parent: Node, pos: Vector2, size: Vector2, color: Color) -> void:
	var p := Polygon2D.new()
	p.polygon = PackedVector2Array([pos, pos + Vector2(size.x, 0), pos + size, pos + Vector2(0, size.y)])
	p.color = color
	parent.add_child(p)
