## Phase 5 probe (Godot side): how Godot's Mobile renderer turns float canvas colours into 8-bit pixels.
##
## Row 1: opaque grey rectangles at float levels chosen between two 8-bit values (0.5 is 127.5, 0.55 is 140.25, ...).
## Row 2: white at float alphas over black (draw_rect). Row 3: the same alphas with draw_colored_polygon (vertex
## colours). Row 4: the same alphas as a modulate on a white texture (draw_texture_rect). Rows 5 and 6: a float colour at each alpha over a float blue, as a rectangle and as a texture modulate, which tests the blend arithmetic. Each cell is 60 x 60 at a
## fixed place, so a reader can sample its centre. Static: the same picture every tick.
extends Node2D

const LEVELS := [0.5, 0.55, 0.6, 0.123, 0.9, 0.3, 0.7, 0.001, 0.999, 0.0627]
var _white: ImageTexture


## Adds the camera at the origin and builds a 4 x 4 white texture for the modulate row.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	var img := Image.create(4, 4, false, Image.FORMAT_RGBA8)
	img.fill(Color.WHITE)
	_white = ImageTexture.create_from_image(img)
	queue_redraw()


## Draws the four rows of probe cells on a black panel.
func _draw() -> void:
	draw_set_transform(Vector2(-960, -540))
	draw_rect(Rect2(0, 100, 1920, 900), Color.BLACK)
	for i in LEVELS.size():
		var v: float = LEVELS[i]
		var x := 100.0 + i * 170.0
		draw_rect(Rect2(x, 150, 60, 60), Color(v, v, v))
		draw_rect(Rect2(x, 350, 60, 60), Color(1, 1, 1, v))
		draw_colored_polygon(PackedVector2Array([Vector2(x, 550), Vector2(x + 60, 550), Vector2(x + 60, 610), Vector2(x, 610)]), Color(1, 1, 1, v))
		draw_texture_rect(_white, Rect2(x, 750, 60, 60), false, Color(1, 1, 1, v))
		draw_rect(Rect2(x, 880, 60, 60), Color(0.37, 0.52, 0.81))
		draw_rect(Rect2(x, 880, 60, 60), Color(0.95, 0.2, 0.33, v))
		draw_colored_polygon(PackedVector2Array([Vector2(x, 950), Vector2(x + 60, 950), Vector2(x + 60, 990), Vector2(x, 990)]), Color(0.37, 0.52, 0.81))
		draw_texture_rect(_white, Rect2(x, 950, 60, 40), false, Color(0.95, 0.2, 0.33, v))
