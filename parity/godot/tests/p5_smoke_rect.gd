## A node that draws one filled rectangle (Phase 5.0 harness smoke test).
##
## Parity tests need something to look at that both engines draw the same way: an axis-aligned
## filled rectangle with a colour that is exact in 8 bits. Rotation and scale are not used here
## because rotated edges differ between rasterizers (that is Phase 5b's subject).
extends Node2D

## The rectangle in this node's local pixels (Godot coordinates, origin top-left).
var rect := Rect2()
## Fill colour; set with Color8 so the 8-bit value is exact.
var color := Color.WHITE


## Draws the rectangle once; Godot keeps the drawing until queue_redraw is called.
func _draw() -> void:
	draw_rect(rect, color)
