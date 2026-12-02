## Phase 5c test scene (Godot side): CharacterBody2D.move_and_slide as the game uses it.
##
## Static bodies (rectangles, one rotated into a 20 degree slope, one one-way platform with the game's 10 px margin)
## and five character bodies, each scripted per tick in its own zone (collision layers keep them apart):
## - Runner: 40 x 80 rectangle, floor_block_on_wall off (as CyberShogun). Runs right, bumps a low ceiling, jumps up
##   through the one-way platform and lands on it, wall-slides on the pillar and wall-jumps off it.
## - Walker: circle on the slope. Lands and stands (floor_stop_on_slope), walks up, stops, walks down (floor snap).
## - Floater: floating mode (as ExplorationPlayer), slides along a box and the top wall.
## - Dropper: circle that lands on Sitter, a character body that never moves, then walks off it.
## Gravity is the project's 2500 px/s^2, applied by the script as the game's actors do. The recorder traces each
## body's position, velocity, floor and wall state every tick. The Unity twin (`PhysicsBodiesParityScene`) must match.
extends Node2D

const G := 2500.0

var _tick := 0
var _runner: CharacterBody2D
var _walker: CharacterBody2D
var _floater: CharacterBody2D
var _dropper: CharacterBody2D
var _run_dir := 1.0
var _wall_jumped := false


## Builds the camera, the static geometry and the bodies, in the order the twin uses.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	_static("Floor", Vector2(0, 400), Vector2(1700, 40), 0.0, false)
	_static("WallLeft", Vector2(-820, 0), Vector2(40, 800), 0.0, false)
	_static("WallRight", Vector2(820, 0), Vector2(40, 800), 0.0, false)
	_static("Top", Vector2(0, -420), Vector2(1700, 40), 0.0, false)
	_static("Pillar", Vector2(200, 150), Vector2(40, 460), 0.0, false)
	_static("Ceiling", Vector2(-700, 250), Vector2(120, 20), 0.0, false)
	_static("OneWay", Vector2(-350, 200), Vector2(400, 20), 0.0, true)
	_static("Slope", Vector2(550, 330), Vector2(300, 40), -0.35, false)
	_static("Box", Vector2(100, -250), Vector2(200, 60), 0.0, false)

	_runner = _body("Runner", Vector2(-750, 340), RectangleShape2D.new(), Vector2(40, 80), 2, 1)
	_runner.floor_block_on_wall = false
	_walker = _body("Walker", Vector2(480, 150), CircleShape2D.new(), Vector2(20, 0), 32, 1)
	_floater = _body("Floater", Vector2(-200, -330), RectangleShape2D.new(), Vector2(30, 30), 16, 1)
	_floater.motion_mode = CharacterBody2D.MOTION_MODE_FLOATING
	_body("Sitter", Vector2(-100, 360), RectangleShape2D.new(), Vector2(60, 40), 4, 0)
	_dropper = _body("Dropper", Vector2(-100, 100), CircleShape2D.new(), Vector2(15, 0), 8, 1 | 4)


## A StaticBody2D with one rectangle, drawn by a Polygon2D child of the same size.
func _static(node_name: String, pos: Vector2, size: Vector2, rot: float, one_way: bool) -> void:
	var b := StaticBody2D.new()
	b.name = node_name
	b.position = pos
	b.rotation = rot
	var cs := CollisionShape2D.new()
	var shape := RectangleShape2D.new()
	shape.size = size
	cs.shape = shape
	if one_way:
		cs.one_way_collision = true
		cs.one_way_collision_margin = 10.0
	b.add_child(cs)
	b.add_child(_poly_rect(size, Color8(70, 80, 110) if not one_way else Color8(110, 150, 90)))
	add_child(b)


## A CharacterBody2D with one shape (size = rectangle size, or x = circle radius) on the given layer and mask.
func _body(node_name: String, pos: Vector2, shape: Shape2D, size: Vector2, layer: int, mask: int) -> CharacterBody2D:
	var b := CharacterBody2D.new()
	b.name = node_name
	b.position = pos
	b.collision_layer = layer
	b.collision_mask = mask
	var cs := CollisionShape2D.new()
	if shape is RectangleShape2D:
		shape.size = size
		b.add_child(cs)
		b.add_child(_poly_rect(size, Color8(230, 120, 60)))
	else:
		shape.radius = size.x
		b.add_child(cs)
		b.add_child(_poly_circle(size.x, Color8(80, 200, 230)))
	cs.shape = shape
	add_child(b)
	return b


func _poly_rect(size: Vector2, color: Color) -> Polygon2D:
	var p := Polygon2D.new()
	var h := size / 2.0
	p.polygon = PackedVector2Array([Vector2(-h.x, -h.y), Vector2(h.x, -h.y), Vector2(h.x, h.y), Vector2(-h.x, h.y)])
	p.color = color
	return p


func _poly_circle(r: float, color: Color) -> Polygon2D:
	var p := Polygon2D.new()
	var pts := PackedVector2Array()
	for i in 24:
		var a := TAU * i / 24.0
		pts.append(Vector2(cos(a), sin(a)) * r)
	p.polygon = pts
	p.color = color
	return p


## One tick of every body's script, in a fixed order.
func _physics_process(delta: float) -> void:
	var t := _tick
	# Runner.
	var r := _runner
	if not r.is_on_floor():
		r.velocity.y += G * delta
	if r.is_on_wall() and not r.is_on_floor() and r.velocity.y > 150.0:
		r.velocity.y = 150.0
	r.velocity.x = _run_dir * 250.0
	if (t == 10 or t == 70 or t == 200) and r.is_on_floor():
		r.velocity.y = -1100.0
	if r.is_on_wall() and not r.is_on_floor() and t >= 130 and not _wall_jumped:
		_wall_jumped = true
		_run_dir = signf(r.get_wall_normal().x)
		r.velocity = Vector2(_run_dir * 250.0, -800.0)
	r.move_and_slide()

	# Walker.
	var w := _walker
	if not w.is_on_floor():
		w.velocity.y += G * delta
	if t >= 60 and t < 120:
		w.velocity.x = 200.0
	elif t >= 180 and t < 240:
		w.velocity.x = -200.0
	else:
		w.velocity.x = 0.0
	w.move_and_slide()

	# Floater.
	var f := _floater
	if t < 60:
		f.velocity = Vector2(400, 150)
	elif t < 150:
		f.velocity = Vector2(-300, -400)
	else:
		f.velocity = Vector2(-500, 100)
	f.move_and_slide()

	# Dropper.
	var d := _dropper
	if not d.is_on_floor():
		d.velocity.y += G * delta
	d.velocity.x = 120.0 if t >= 90 else 0.0
	d.move_and_slide()

	_tick += 1
