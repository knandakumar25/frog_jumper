## Phase 5c test scene (Godot side): AnimatableBody2D platforms, Area2D signals, and ray and shape queries.
##
## - Lift: an AnimatableBody2D (sync_to_physics) moving left and right; Rider (a box) stands on it, is carried by
##   the platform velocity, then walks off (platform_on_leave adds the velocity) and falls to the floor.
## - Elevator: an AnimatableBody2D moving up and down; Passenger (a circle) rides it.
## - Zone: an Area2D the Lift carries Rider into; it also sees the Probe area pass through. Its monitoring is off
##   from tick 265 to 272, while Rider is inside (the exit is emitted at once, the entry is found again after).
## - Probe: a moving Area2D that monitors Zone.
## - Queries: every 5 ticks a ray down through the Elevator and a ray starting inside the Floor (hit_from_inside);
##   every 10 ticks a circle shape query over the Lift (bodies and areas; names sorted).
## Signals and query results go to the recorder as "signal" and "query" events (strings, so both engines print them
## the same). The Unity twin (`PhysicsAreasParityScene`) must match the trace and the events.
extends Node2D

const G := 2500.0

var _tick := 0
var _lift: AnimatableBody2D
var _elevator: AnimatableBody2D
var _rider: CharacterBody2D
var _passenger: CharacterBody2D
var _zone: Area2D
var _probe: Area2D
var _query_circle := CircleShape2D.new()


## Builds the scene in the order the twin uses.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var floor_body := StaticBody2D.new()
	floor_body.name = "Floor"
	floor_body.position = Vector2(0, 400)
	_add_rect(floor_body, Vector2(1700, 40), Color8(70, 80, 110))
	add_child(floor_body)

	_lift = AnimatableBody2D.new()
	_lift.name = "Lift"
	_lift.position = Vector2(-600, 200)
	_add_rect(_lift, Vector2(200, 20), Color8(110, 150, 90))
	add_child(_lift)

	_elevator = AnimatableBody2D.new()
	_elevator.name = "Elevator"
	_elevator.position = Vector2(300, 300)
	_add_rect(_elevator, Vector2(160, 20), Color8(110, 150, 90))
	add_child(_elevator)

	_zone = Area2D.new()
	_zone.name = "Zone"
	_zone.position = Vector2(-150, 150)
	_zone.collision_layer = 8
	_zone.collision_mask = 2 | 4 | 16
	_add_rect(_zone, Vector2(200, 200), Color8(200, 70, 140))
	add_child(_zone)
	_zone.body_entered.connect(func(b): _log_signal("Zone", "body_entered", b))
	_zone.body_exited.connect(func(b): _log_signal("Zone", "body_exited", b))
	_zone.area_entered.connect(func(a): _log_signal("Zone", "area_entered", a))
	_zone.area_exited.connect(func(a): _log_signal("Zone", "area_exited", a))

	_probe = Area2D.new()
	_probe.name = "Probe"
	_probe.position = Vector2(-400, 60)
	_probe.collision_layer = 16
	_probe.collision_mask = 8
	var pcs := CollisionShape2D.new()
	var pc := CircleShape2D.new()
	pc.radius = 30.0
	pcs.shape = pc
	_probe.add_child(pcs)
	_probe.add_child(_poly_circle(30.0, Color8(240, 220, 80)))
	add_child(_probe)
	_probe.area_entered.connect(func(a): _log_signal("Probe", "area_entered", a))
	_probe.area_exited.connect(func(a): _log_signal("Probe", "area_exited", a))

	_rider = CharacterBody2D.new()
	_rider.name = "Rider"
	_rider.position = Vector2(-600, 160)
	_rider.collision_layer = 2
	_add_rect(_rider, Vector2(30, 50), Color8(230, 120, 60))
	add_child(_rider)

	_passenger = CharacterBody2D.new()
	_passenger.name = "Passenger"
	_passenger.position = Vector2(300, 250)
	_passenger.collision_layer = 4
	var ccs := CollisionShape2D.new()
	var cc := CircleShape2D.new()
	cc.radius = 20.0
	ccs.shape = cc
	_passenger.add_child(ccs)
	_passenger.add_child(_poly_circle(20.0, Color8(80, 200, 230)))
	add_child(_passenger)

	_query_circle.radius = 120.0


## A rectangle collision shape plus a Polygon2D of the same size on `parent`.
func _add_rect(parent: Node2D, size: Vector2, color: Color) -> void:
	var cs := CollisionShape2D.new()
	var shape := RectangleShape2D.new()
	shape.size = size
	cs.shape = shape
	parent.add_child(cs)
	var p := Polygon2D.new()
	var h := size / 2.0
	p.polygon = PackedVector2Array([Vector2(-h.x, -h.y), Vector2(h.x, -h.y), Vector2(h.x, h.y), Vector2(-h.x, h.y)])
	p.color = color
	parent.add_child(p)


## A 24-point circle polygon.
func _poly_circle(r: float, color: Color) -> Polygon2D:
	var p := Polygon2D.new()
	var pts := PackedVector2Array()
	for i in 24:
		var a := TAU * i / 24.0
		pts.append(Vector2(cos(a), sin(a)) * r)
	p.polygon = pts
	p.color = color
	return p


## Sends one Area2D signal to the recorder.
func _log_signal(node_name: String, sig: String, other: Node) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {"type": "signal", "node": node_name, "sig": sig, "other": String(other.name)})


## 0 -> 1 -> 0 over `period` ticks (integer maths, then one division).
func _ping(t: int, period: int) -> float:
	var half := period / 2
	var m := t % period
	return float(m if m <= half else period - m) / float(half)


## A float as a 3-decimal string.
func _fmt(v: float) -> String:
	return "%.6f" % v


## One tick, in a fixed order: platforms, monitoring switch, probe, bodies, queries.
func _physics_process(delta: float) -> void:
	var t := _tick
	_lift.position = Vector2(-600 + 400 * _ping(t, 200), 200)
	_elevator.position = Vector2(300, 300 - 200 * _ping(t, 160))
	if t == 265:
		_zone.monitoring = false
	elif t == 272:
		_zone.monitoring = true
	_probe.position = Vector2(-400 + 4 * t, 60)

	var r := _rider
	if not r.is_on_floor():
		r.velocity.y += G * delta
	r.velocity.x = 200.0 if t >= 220 else 0.0
	r.move_and_slide()

	var p := _passenger
	if not p.is_on_floor():
		p.velocity.y += G * delta
	p.move_and_slide()

	var space := get_world_2d().direct_space_state
	if t % 5 == 0:
		var q := PhysicsRayQueryParameters2D.create(Vector2(300, -380), Vector2(300, 380), 1 | 4)
		var hit := space.intersect_ray(q)
		if hit.is_empty():
			_log_query("ray", "none", Vector2.ZERO, Vector2.ZERO)
		else:
			_log_query("ray", String(hit["collider"].name), hit["position"], hit["normal"])
		var qi := PhysicsRayQueryParameters2D.create(Vector2(0, 400), Vector2(0, 500), 1)
		qi.hit_from_inside = true
		var hit_in := space.intersect_ray(qi)
		if hit_in.is_empty():
			_log_query("ray_inside", "none", Vector2.ZERO, Vector2.ZERO)
		else:
			_log_query("ray_inside", String(hit_in["collider"].name), hit_in["position"], hit_in["normal"])
	if t % 10 == 0:
		var sq := PhysicsShapeQueryParameters2D.new()
		sq.shape = _query_circle
		sq.transform = Transform2D(0.0, Vector2(-350, 180))
		sq.collide_with_areas = true
		var names := PackedStringArray()
		for res in space.intersect_shape(sq):
			names.append(String(res["collider"].name))
		names.sort()
		get_tree().call_group("parity_recorder", "scene_event", {"type": "query", "q": "shape", "hits": ",".join(names)})
	_tick += 1


## Sends one ray result to the recorder.
func _log_query(kind: String, hit: String, pos: Vector2, normal: Vector2) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {"type": "query", "q": kind, "hit": hit,
		"x": _fmt(pos.x), "y": _fmt(pos.y), "nx": _fmt(normal.x), "ny": _fmt(normal.y)})
