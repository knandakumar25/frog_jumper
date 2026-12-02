## Phase 5b slice 4 test scene (Godot side): `Line2D` and `Polygon2D` nodes, as the game builds them.
##
## Static. Row 1: simple trails and the laser-beam style (round caps). Row 2: joint modes (sharp, bevel, round, the
## sharp-limit fallback). Row 3: closed lines and overlapping translucent lines. Row 4: polygons (convex, concave,
## offset, rotated and scaled nodes, translucent, a bow tie that Godot refuses to draw). The Unity twin
## (`NodesParityScene`) builds the same nodes with `GodotLine2D` and `GodotPolygon2D` and must match.
extends Node2D

var _order := 0


## Adds the camera at the origin, then every node in a fixed order (tree order is draw order).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	_poly(Vector2.ZERO, PackedVector2Array([Vector2(-900, -500), Vector2(900, -500), Vector2(900, 500), Vector2(-900, 500)]), Color8(20, 24, 40))

	var orange := Color8(255, 153, 51)
	var cyan := Color8(0, 220, 255)
	var pink := Color8(255, 60, 140)
	var white := Color8(240, 240, 240)
	var zig := PackedVector2Array([Vector2(0, 40), Vector2(40, -20), Vector2(80, 40), Vector2(120, -20), Vector2(160, 40)])

	# Row 1: trails and beams.
	_line(Vector2(-800, -400), PackedVector2Array([Vector2(-6, 0), Vector2(-26, 0)]), 3.0, orange)
	_line(Vector2(-700, -400), PackedVector2Array([Vector2(0, 0), Vector2(0, 120)]), 6.0, cyan)
	var beam := _line(Vector2(-600, -400), PackedVector2Array([Vector2(0, 0), Vector2(0, 120)]), 3.5, Color(0, 0.94, 1, 0.95))
	beam.begin_cap_mode = Line2D.LINE_CAP_ROUND
	beam.end_cap_mode = Line2D.LINE_CAP_ROUND
	var box := _line(Vector2(-500, -400), PackedVector2Array([Vector2(0, 0), Vector2(0, 120)]), 14.0, pink)
	box.begin_cap_mode = Line2D.LINE_CAP_BOX
	box.end_cap_mode = Line2D.LINE_CAP_BOX
	var thick := _line(Vector2(-400, -400), PackedVector2Array([Vector2(0, 0), Vector2(120, 40)]), 24.0, white)
	thick.begin_cap_mode = Line2D.LINE_CAP_ROUND
	thick.end_cap_mode = Line2D.LINE_CAP_BOX
	var fine := _line(Vector2(-240, -400), PackedVector2Array([Vector2(0, 0), Vector2(100, 90)]), 1.0, white)
	fine.end_cap_mode = Line2D.LINE_CAP_ROUND

	# Row 2: joints.
	var sharp := _line(Vector2(-800, -150), zig, 12.0, cyan)
	sharp.joint_mode = Line2D.LINE_JOINT_SHARP
	var bevel := _line(Vector2(-580, -150), zig, 12.0, orange)
	bevel.joint_mode = Line2D.LINE_JOINT_BEVEL
	var rnd := _line(Vector2(-360, -150), zig, 12.0, pink)
	rnd.joint_mode = Line2D.LINE_JOINT_ROUND
	var rnd3 := _line(Vector2(-140, -150), zig, 12.0, white)
	rnd3.joint_mode = Line2D.LINE_JOINT_ROUND
	rnd3.round_precision = 3
	var tight := _line(Vector2(80, -150), PackedVector2Array([Vector2(0, 0), Vector2(100, 10), Vector2(0, 24)]), 10.0, cyan)
	tight.joint_mode = Line2D.LINE_JOINT_SHARP
	var capped := _line(Vector2(260, -150), zig, 8.0, orange)
	capped.joint_mode = Line2D.LINE_JOINT_ROUND
	capped.begin_cap_mode = Line2D.LINE_CAP_ROUND
	capped.end_cap_mode = Line2D.LINE_CAP_ROUND
	var back := _line(Vector2(500, -150), PackedVector2Array([Vector2(0, 0), Vector2(80, 0), Vector2(0, 0)]), 10.0, pink)
	back.joint_mode = Line2D.LINE_JOINT_ROUND

	# Row 3: closed lines and overlap.
	var square := _line(Vector2(-800, 100), PackedVector2Array([Vector2(0, 0), Vector2(90, 0), Vector2(90, 90), Vector2(0, 90)]), 10.0, cyan)
	square.closed = true
	var tri := _line(Vector2(-640, 100), PackedVector2Array([Vector2(0, 90), Vector2(45, 0), Vector2(90, 90)]), 10.0, orange)
	tri.closed = true
	tri.joint_mode = Line2D.LINE_JOINT_ROUND
	var tri_b := _line(Vector2(-500, 100), PackedVector2Array([Vector2(0, 90), Vector2(45, 0), Vector2(90, 90)]), 10.0, pink)
	tri_b.closed = true
	tri_b.joint_mode = Line2D.LINE_JOINT_BEVEL
	_line(Vector2(-340, 100), PackedVector2Array([Vector2(0, 0), Vector2(140, 80)]), 18.0, Color(0.67, 0.34, 0.93, 0.4))
	_line(Vector2(-340, 100), PackedVector2Array([Vector2(0, 80), Vector2(140, 0)]), 18.0, Color(1.0, 0.6, 0.2, 0.4))
	var spin := _line(Vector2(-120, 140), PackedVector2Array([Vector2(-60, 0), Vector2(60, 0)]), 8.0, white)
	spin.rotation = 0.5
	var squash := _line(Vector2(120, 140), PackedVector2Array([Vector2(-60, -30), Vector2(0, 30), Vector2(60, -30)]), 8.0, cyan)
	squash.scale = Vector2(1.5, 0.8)
	squash.joint_mode = Line2D.LINE_JOINT_ROUND

	# Row 4: polygons.
	_poly(Vector2(-800, 280), PackedVector2Array([Vector2(0, 0), Vector2(90, 0), Vector2(45, 80)]), orange)
	_poly(Vector2(-660, 280), PackedVector2Array([Vector2(0, 0), Vector2(0, 80), Vector2(40, 40), Vector2(80, 80), Vector2(80, 0)]), cyan)
	var off := _poly(Vector2(-520, 280), PackedVector2Array([Vector2(0, 0), Vector2(70, 0), Vector2(70, 70), Vector2(0, 70)]), pink)
	off.offset = Vector2(10, 5)
	var rot := _poly(Vector2(-340, 320), PackedVector2Array([Vector2(-40, -20), Vector2(40, -20), Vector2(40, 20), Vector2(-40, 20)]), white)
	rot.rotation = 0.4
	var big := _poly(Vector2(-180, 320), PackedVector2Array([Vector2(-30, -30), Vector2(30, -30), Vector2(30, 30), Vector2(-30, 30)]), cyan)
	big.scale = Vector2(2.0, 0.5)
	_poly(Vector2(0, 280), PackedVector2Array([Vector2(0, 0), Vector2(100, 60), Vector2(0, 90)]), Color(0.67, 0.34, 0.93, 0.5))
	_poly(Vector2(160, 280), PackedVector2Array([Vector2(0, 0), Vector2(80, 80), Vector2(80, 0), Vector2(0, 80)]), orange)
	_poly(Vector2(300, 280), PackedVector2Array([Vector2(0, 0), Vector2(60, 20), Vector2(70, 80), Vector2(20, 100), Vector2(-20, 50)]), pink)


## Adds a solid `Line2D` at `pos` (default joint and caps) and returns it.
func _line(pos: Vector2, points: PackedVector2Array, width: float, color: Color) -> Line2D:
	var l := Line2D.new()
	l.position = pos
	l.points = points
	l.width = width
	l.default_color = color
	add_child(l)
	return l


## Adds a solid `Polygon2D` at `pos` and returns it.
func _poly(pos: Vector2, polygon: PackedVector2Array, color: Color) -> Polygon2D:
	var p := Polygon2D.new()
	p.position = pos
	p.polygon = polygon
	p.color = color
	add_child(p)
	return p
