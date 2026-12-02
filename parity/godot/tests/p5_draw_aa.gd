## Phase 5b slice 2 test scene (Godot side): anti-aliased lines, arcs and polylines, as the game draws them
## (`draw_line(..., width, true)`, `draw_arc(..., width, true)`, `draw_polyline(..., width, true)`).
##
## Static. Rows: horizontal lines of several widths at whole and half pixel positions, vertical lines,
## diagonals, translucent lines, full and partial arcs, and polylines with joints. The Unity twin
## (`AaParityScene`) must reproduce Godot's feathered edges pixel for pixel.
extends Node2D

const PANEL := Rect2(-900, -500, 1800, 1000)


## Adds the camera at the origin so the screen centre is the origin.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()


## Draws all anti-aliased shapes in a fixed layout.
func _draw() -> void:
	draw_rect(PANEL, Color8(20, 24, 40))
	var white := Color8(240, 240, 240)
	var cyan := Color8(0, 220, 255)
	var orange := Color8(255, 153, 51)
	var pink := Color8(255, 60, 140)
	var soft := Color(0.67, 0.34, 0.93, 0.32)

	# Row 1: horizontal lines, whole and fractional positions.
	draw_line(Vector2(-780, -400), Vector2(-620, -400), white, 3.0, true)
	draw_line(Vector2(-780, -380.5), Vector2(-620, -380.5), white, 3.0, true)
	draw_line(Vector2(-780, -360.25), Vector2(-620, -360.25), white, 3.0, true)
	draw_line(Vector2(-780, -340), Vector2(-620, -340), cyan, 1.5, true)
	draw_line(Vector2(-780, -320), Vector2(-620, -320), cyan, 6.0, true)
	draw_line(Vector2(-780, -290), Vector2(-620, -290), orange, 12.0, true)
	draw_line(Vector2(-780, -260), Vector2(-620, -260), soft, 16.0, true)
	# Vertical lines.
	draw_line(Vector2(-560, -410), Vector2(-560, -250), white, 3.0, true)
	draw_line(Vector2(-530.5, -410), Vector2(-530.5, -250), white, 3.0, true)
	draw_line(Vector2(-500, -410), Vector2(-500, -250), pink, 8.0, true)
	# Diagonals.
	draw_line(Vector2(-440, -410), Vector2(-340, -250), orange, 3.0, true)
	draw_line(Vector2(-300, -410), Vector2(-200, -250), cyan, 8.0, true)
	draw_line(Vector2(-160, -250), Vector2(-60, -410), pink, 4.0, true)
	draw_line(Vector2(-20, -410), Vector2(100, -380), white, 1.5, true)

	# Row 2: arcs.
	draw_arc(Vector2(-720, -120), 50, 0.0, TAU, 32, cyan, 2.0, true)
	draw_arc(Vector2(-590, -120), 50, 0.0, TAU, 32, orange, 4.0, true)
	draw_arc(Vector2(-460, -120), 50, 0.2, 4.0, 20, pink, 5.0, true)
	draw_arc(Vector2(-330, -120), 50, 0.0, PI, 12, white, 6.0, true)
	draw_arc(Vector2(-200, -120), 40, 0.0, TAU, 48, Color(0.55, 0.9, 1.0, 0.65), 3.0, true)

	# Row 3: polylines with joints.
	draw_polyline(PackedVector2Array([Vector2(-780, 100), Vector2(-720, 40), Vector2(-660, 100), Vector2(-600, 40), Vector2(-540, 100)]), cyan, 3.0, true)
	draw_polyline(PackedVector2Array([Vector2(-480, 100), Vector2(-420, 40), Vector2(-360, 100)]), orange, 8.0, true)
	draw_polyline(PackedVector2Array([Vector2(-300, 40), Vector2(-220, 40), Vector2(-220, 100), Vector2(-300, 100), Vector2(-300, 40)]), pink, 4.0, true)
	draw_polyline(PackedVector2Array([Vector2(-160, 100), Vector2(-100, 60), Vector2(-40, 100), Vector2(20, 50)]), white, 2.5, true)
