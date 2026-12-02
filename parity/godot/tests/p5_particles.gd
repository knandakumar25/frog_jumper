## Phase 5d test scene (Godot side): `CPUParticles2D` as the game builds it, with fixed seeds.
##
## Every emitter copies the settings of a game emitter: one-shot bursts created at runtime (drone sparks, drone
## explosion, shogun slash, boss explosion with the default gravity), the boss thruster and the missile trail (sphere
## emission) on moving nodes, the hazard floor sparks (rectangle emission, scale curve, switched off on tick 120 and on
## again on tick 160), and the palace petals (9 s pre-process, rectangle emission) under a moving parent. Particles use
## global coordinates, as in the game, so moving emitters leave their particles behind. The parity recorder gives every
## emitter a fixed seed as it enters the tree (1157 + order of appearance) and logs it as a `particle_seed` event, so the
## random draws repeat; the Unity twin (`ParticlesParityScene`) seeds the same way and must draw the same pixels.
extends Node2D

var _thruster: CPUParticles2D
var _trail: CPUParticles2D
var _sparks: CPUParticles2D
var _rig: Node2D


## Builds the camera, the backdrop and the emitters that exist from the start, in a fixed order (tree order is draw order).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var bg := Polygon2D.new()
	bg.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	bg.color = Color8(20, 24, 40)
	add_child(bg)

	_rig = Node2D.new()
	_rig.name = "Rig"
	_rig.position = Vector2(0, -300)
	add_child(_rig)
	var petals := _emitter("Petals", Vector2(0, -150), _rig)
	petals.amount = 70
	petals.lifetime = 9.0
	petals.preprocess = 9.0
	petals.emission_shape = CPUParticles2D.EMISSION_SHAPE_RECTANGLE
	petals.emission_rect_extents = Vector2(900, 10)
	petals.gravity = Vector2(-45, 70)
	petals.initial_velocity_min = 10.0
	petals.initial_velocity_max = 40.0
	petals.direction = Vector2(-1, 1)
	petals.spread = 30.0
	petals.color = Color(0.95, 0.6, 0.78, 0.8)
	petals.scale_amount_min = 1.8
	petals.scale_amount_max = 3.5

	_thruster = _emitter("Thruster", Vector2(-500, 100), self)
	_thruster.amount = 18
	_thruster.lifetime = 0.35
	_thruster.direction = Vector2(0, 1)
	_thruster.spread = 35.0
	_thruster.gravity = Vector2(0, 200)
	_thruster.initial_velocity_min = 50.0
	_thruster.initial_velocity_max = 120.0
	_thruster.scale_amount_min = 2.5
	_thruster.scale_amount_max = 4.0
	_thruster.color = Color(0, 0.94, 1, 0.9)

	_trail = _emitter("Trail", Vector2(-700, 300), self)
	_trail.amount = 12
	_trail.lifetime = 0.2
	_trail.emission_shape = CPUParticles2D.EMISSION_SHAPE_SPHERE
	_trail.emission_sphere_radius = 3.0
	_trail.direction = Vector2(-1, 0)
	_trail.spread = 20.0
	_trail.gravity = Vector2(0, 0)
	_trail.initial_velocity_min = 40.0
	_trail.initial_velocity_max = 80.0
	_trail.scale_amount_min = 2.0
	_trail.scale_amount_max = 3.5
	_trail.color = Color(1, 0.55, 0.1, 0.8)

	var floor_node := Node2D.new()
	floor_node.name = "HazardFloor"
	floor_node.position = Vector2(300, 400)
	add_child(floor_node)
	_sparks = _emitter("Sparks", Vector2(100, 0), floor_node)
	_sparks.amount = 20
	_sparks.lifetime = 0.35
	_sparks.emission_shape = CPUParticles2D.EMISSION_SHAPE_RECTANGLE
	_sparks.emission_rect_extents = Vector2(100, 2)
	_sparks.direction = Vector2(0, -1)
	_sparks.spread = 45.0
	_sparks.gravity = Vector2(0, 300)
	_sparks.initial_velocity_min = 60.0
	_sparks.initial_velocity_max = 140.0
	_sparks.scale_amount_min = 2.0
	_sparks.scale_amount_max = 3.5
	var curve := Curve.new()
	curve.add_point(Vector2(0, 1))
	curve.add_point(Vector2(1, 0))
	_sparks.scale_amount_curve = curve
	_sparks.color = Color(0, 0.94, 1, 1)

	_drone_sparks(Vector2(-200, -100), "DroneSparksA")


## A new emitter named `node_name` at `pos` under `parent`. It starts emitting, as every CPUParticles2D does once it is
## in the tree; the recorder seeds it when it is added.
func _emitter(node_name: String, pos: Vector2, parent: Node) -> CPUParticles2D:
	var p := CPUParticles2D.new()
	p.name = node_name
	p.position = pos
	parent.add_child(p)
	return p


## CyberDrone2D hit sparks: 16 one-shot particles, scale 1.8 on the node (it only scales the spread, not the size).
func _drone_sparks(pos: Vector2, node_name: String) -> void:
	var p := _emitter(node_name, pos, self)
	p.amount = 16
	p.lifetime = 0.3
	p.one_shot = true
	p.explosiveness = 0.95
	p.spread = 180.0
	p.initial_velocity_min = 80.0
	p.initial_velocity_max = 180.0
	p.color = Color(0, 0.94, 1, 1)
	p.gravity = Vector2(0, 120)
	p.scale = Vector2(1.8, 1.8)


## Moves the rig and the moving emitters, starts the runtime bursts and switches the hazard sparks.
func _physics_process(_delta: float) -> void:
	var t: int = int(get_meta("tick", 0))
	set_meta("tick", t + 1)
	_rig.position = Vector2(-2.0 * t, -300)
	_thruster.position = Vector2(-500 + 3 * t, 100 + 40 * sin(t * 0.05))
	_trail.position = Vector2(-700 + 6 * t, 300)
	if t == 120:
		_sparks.emitting = false
	elif t == 160:
		_sparks.emitting = true
	if t == 40:
		var e := _emitter("DroneExplosion", Vector2(200, -150), self)
		e.amount = 32
		e.lifetime = 0.5
		e.one_shot = true
		e.explosiveness = 0.98
		e.spread = 180.0
		e.initial_velocity_min = 120.0
		e.initial_velocity_max = 260.0
		e.color = Color(1, 0.3, 0.1, 1)
		e.gravity = Vector2(0, 150)
		e.scale = Vector2(2.5, 2.5)
	elif t == 90:
		var s := _emitter("Slash", Vector2(-300, 150), self)
		s.amount = 14
		s.lifetime = 0.25
		s.one_shot = true
		s.explosiveness = 0.92
		s.spread = 45.0
		s.initial_velocity_min = 140.0
		s.initial_velocity_max = 280.0
		s.color = Color(0.9, 0.2, 1, 1)
		s.gravity = Vector2(0, 50)
		s.scale = Vector2(1.5, 1.5)
		s.direction = Vector2(1, -0.15)
	elif t == 150:
		var b := _emitter("BossExplosion", Vector2(600, 0), self)
		b.amount = 28
		b.lifetime = 0.45
		b.one_shot = true
		b.explosiveness = 0.95
		b.spread = 180.0
		b.initial_velocity_min = 100.0
		b.initial_velocity_max = 220.0
		b.color = Color(1.0, 0.3, 0.1, 1)
		b.scale = Vector2(2.5, 2.5)
	elif t == 200:
		_drone_sparks(Vector2(-200, 50), "DroneSparksB")
