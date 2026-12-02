## Phase 5b test scene 1 (Godot side): every shape primitive the game draws, static.
##
## Covers draw_rect (filled and outline), draw_line (thin and wide, axis-aligned and diagonal),
## draw_circle, draw_arc, draw_polyline, draw_colored_polygon, draw_polygon (per-vertex colours)
## and draw_set_transform (rotation and non-uniform scale). Nothing moves, so the recorder's
## screenshots at ticks 0 and 2 must be identical; the Unity twin (`ShapesParityScene`) must
## match them pixel for pixel. Colours are exact 8-bit values (Color8).
extends Node2D

const PANEL := Rect2(-900, -500, 1800, 1000)


## Adds the camera at the origin so the screen centre is the origin.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()


## Draws all shapes in a fixed layout, one row per primitive family.
func _draw() -> void:
	draw_rect(PANEL, Color8(20, 24, 40))
	var white := Color8(240, 240, 240)
	var cyan := Color8(0, 220, 255)
	var orange := Color8(255, 153, 51)
	var green := Color8(51, 204, 102, 160)
	var pink := Color8(255, 60, 140)

	# Row 1 (y -400): rectangles.
	draw_rect(Rect2(-780, -420, 120, 70), cyan)
	draw_rect(Rect2(-620, -420, 120, 70), green)
	draw_rect(Rect2(-460, -420, 120, 70), orange, false)
	draw_rect(Rect2(-300, -420, 120, 70), orange, false, 4.0)
	draw_rect(Rect2(-140, -420, 120, 70), white, false, 1.0)
	draw_rect(Rect2(20.5, -419.5, 119, 69), pink)

	# Row 2 (y -300): lines of several widths, axis-aligned.
	draw_line(Vector2(-780, -300), Vector2(-620, -300), white)
	draw_line(Vector2(-780, -285), Vector2(-620, -285), white, 1.0)
	draw_line(Vector2(-780, -270), Vector2(-620, -270), white, 2.0)
	draw_line(Vector2(-780, -250), Vector2(-620, -250), white, 5.0)
	draw_line(Vector2(-780, -225), Vector2(-620, -225), white, 12.0)
	draw_line(Vector2(-580, -300), Vector2(-580, -210), cyan, 1.0)
	draw_line(Vector2(-560, -300), Vector2(-560, -210), cyan, 3.0)
	draw_line(Vector2(-530, -300), Vector2(-530, -210), cyan, 8.0)
	# Diagonals.
	draw_line(Vector2(-480, -300), Vector2(-380, -210), orange)
	draw_line(Vector2(-340, -300), Vector2(-240, -210), orange, 3.0)
	draw_line(Vector2(-200, -300), Vector2(-100, -210), orange, 9.0)
	draw_line(Vector2(-60, -210), Vector2(40, -300), pink, 4.0)

	# Row 3 (y -120): filled circles.
	draw_circle(Vector2(-740, -120), 6, white)
	draw_circle(Vector2(-680, -120), 20, cyan)
	draw_circle(Vector2(-570, -120), 60, green)
	draw_circle(Vector2(-420, -120), 35, orange)
	draw_circle(Vector2(-330, -120), 12.5, pink)

	# Row 4 (y 20): arcs, varying point count and width.
	draw_arc(Vector2(-730, 20), 50, 0.0, PI, 8, cyan)
	draw_arc(Vector2(-610, 20), 50, 0.0, PI, 32, cyan, 3.0)
	draw_arc(Vector2(-490, 20), 50, 0.0, TAU, 64, orange, 6.0)
	draw_arc(Vector2(-370, 20), 50, 0.5, 4.5, 24, pink, 10.0)
	draw_arc(Vector2(-250, 20), 50, -1.0, 1.0, 16, white, 1.0)

	# Row 5 (y 160): polylines and polygons.
	draw_polyline(PackedVector2Array([Vector2(-780, 200), Vector2(-720, 140), Vector2(-660, 200), Vector2(-600, 140), Vector2(-540, 200)]), cyan, 6.0)
	draw_polyline(PackedVector2Array([Vector2(-480, 200), Vector2(-420, 140), Vector2(-360, 200)]), orange)
	draw_colored_polygon(PackedVector2Array([Vector2(-300, 140), Vector2(-240, 130), Vector2(-190, 170), Vector2(-220, 210), Vector2(-290, 200)]), green)
	draw_colored_polygon(PackedVector2Array([Vector2(-140, 210), Vector2(-140, 130), Vector2(-100, 170), Vector2(-60, 130), Vector2(-60, 210)]), pink)
	draw_polygon(PackedVector2Array([Vector2(0, 140), Vector2(80, 140), Vector2(80, 210), Vector2(0, 210)]),
			PackedColorArray([Color8(255, 0, 0), Color8(0, 255, 0), Color8(0, 0, 255), Color8(255, 255, 0)]))

	# Row 6 (y 300): transforms.
	draw_set_transform(Vector2(-600, 330), 0.3, Vector2(1.5, 0.7))
	draw_rect(Rect2(-60, -30, 120, 60), cyan)
	draw_circle(Vector2(0, 0), 20, orange)
	draw_line(Vector2(-80, 0), Vector2(80, 0), white, 3.0)
	draw_set_transform(Vector2(-200, 330), -0.6, Vector2.ONE)
	draw_rect(Rect2(-50, -25, 100, 50), pink)
	draw_arc(Vector2(0, 0), 60, 0, PI, 16, white, 3.0)
	draw_set_transform(Vector2.ZERO, 0, Vector2.ONE)
