## Phase 5 probe (Godot side): maps how the GPU turns a float alpha into the 8-bit value it blends with.
##
## White at alpha a over black gives a pixel equal to the converted alpha, so each column reads one conversion. Columns
## k = 0..254 use the half-way value (k + 0.5) / 255; the nine rows add a nudge of -1e-4, -1e-5, -1e-6, -1e-7, 0, +1e-7,
## +1e-6, +1e-5 and +1e-4 (divided by 255), computed in double precision and rounded to float32 by Color. Columns are
## 7 px wide from x 60; rows are 40 px tall from y 120. A tenth row draws a 0.2 green at the same alphas over a
## Color8(0, 133, 0) strip, to read the blend arithmetic. Static: the same picture every tick.
extends Node2D

const NUDGES := [-1e-4, -1e-5, -1e-6, -1e-7, 0.0, 1e-7, 1e-6, 1e-5, 1e-4]


## Adds the camera at the origin.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	queue_redraw()


## Draws the black panel, the nine alpha rows and the blend row.
func _draw() -> void:
	draw_set_transform(Vector2(-960, -540))
	draw_rect(Rect2(0, 100, 1920, 900), Color.BLACK)
	for r in NUDGES.size():
		for k in 255:
			var a: float = (k + 0.5) / 255.0 + NUDGES[r] / 255.0
			draw_rect(Rect2(60 + k * 7, 120 + r * 40, 7, 40), Color(1, 1, 1, a))
	draw_rect(Rect2(60, 500, 1785, 40), Color8(0, 133, 0))
	for k in 255:
		draw_rect(Rect2(60 + k * 7, 500, 7, 40), Color(0, 0.2, 0, (k + 0.5) / 255.0))
