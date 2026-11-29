## Neutral stage used by the parity recorder to record a component scene on its own
## (an actor, pickup, hazard or UI panel that is normally placed inside a level).
##
## The recorder sets `target` before adding the stage to the tree. In _ready the stage adds a
## Camera2D centred on the world origin, then instances the target at the origin. If the target
## brings its own current camera, that camera wins, exactly as it would in a level.
## The stage draws nothing itself, so screenshots show only the component on the clear colour.
extends Node2D

## The scene to record; set by ParityRecorder before the stage enters the tree.
var target: PackedScene


## Adds the fallback camera, then the component at (0, 0).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "ParityCamera"
	cam.position = Vector2.ZERO
	add_child(cam)
	cam.make_current()
	if target != null:
		add_child(target.instantiate())
