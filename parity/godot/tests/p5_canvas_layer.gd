## Phase 5b slice 13 test scene (Godot side): CanvasLayer sorting as the game uses it.
##
## Static. Layers are added out of order (40, 5, a layer under a tinted and moved Node2D, the default 1 with a 150 inside
## it, a hidden 30, a corner 20, then the -10 backdrop), and the world (layer 0) comes last, so draw order can only come
## from the layer numbers. The camera sits off the origin, so world items move on screen and layer items do not. A
## PointLight2D lights the world under a half-transparent HUD panel, which must stay unlit (lights reach layer 0 only).
## The tinted parent's modulate and position must not reach the layer under it. Rectangles are Polygon2D, given by
## top-left corner and size. The Unity twin (`CanvasLayerParityScene`) must match.
extends Node2D


## Builds the camera, the layers, the world and the light, in the order the twin uses.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.position = Vector2(300, 120)
	add_child(cam)
	cam.make_current()

	var l40 := _layer(self, "L40", 40)
	_rect(l40, Vector2(200, 200), Vector2(400, 200), Color8(200, 60, 60))

	var l5 := _layer(self, "L5", 5)
	_rect(l5, Vector2(300, 250), Vector2(400, 200), Color8(60, 200, 60))
	_rect(l5, Vector2(900, 400), Vector2(300, 200), Color8(200, 200, 200, 150))

	var tinted := Node2D.new()
	tinted.name = "Tinted"
	tinted.position = Vector2(500, 500)
	tinted.modulate = Color(1, 0.5, 0.5)
	add_child(tinted)
	_rect(tinted, Vector2(-300, -300), Vector2(200, 100), Color8(200, 200, 200))
	var tinted_hud := _layer(tinted, "TintedHud", 6)
	_rect(tinted_hud, Vector2(100, 700), Vector2(300, 120), Color8(200, 200, 200))

	var l1 := _layer(self, "L1", -999)   # -999: keep Godot's default layer (1)
	_rect(l1, Vector2(400, 300), Vector2(400, 200), Color8(60, 60, 200))
	var l150 := _layer(l1, "L150", 150)
	_rect(l150, Vector2(500, 350), Vector2(150, 150), Color8(240, 220, 40))

	var hidden := _layer(self, "Hidden", 30)
	hidden.visible = false
	_rect(hidden, Vector2(50, 600), Vector2(300, 100), Color8(255, 255, 255))

	var corner := _layer(self, "Corner", 20)
	_rect(corner, Vector2(1700, 900), Vector2(200, 150), Color8(220, 60, 220))

	var back := _layer(self, "Backdrop", -10)
	_rect(back, Vector2(0, 0), Vector2(3000, 2000), Color8(60, 30, 30))
	_rect(back, Vector2(1000, 100), Vector2(200, 600), Color8(120, 90, 40))

	# The world (layer 0).
	_rect(self, Vector2(100, -100), Vector2(500, 350), Color8(200, 200, 200))
	_rect(self, Vector2(500, 0), Vector2(300, 700), Color8(90, 140, 200))

	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 1.0])
	gradient.colors = PackedColorArray([Color(1, 1, 1, 1), Color(1, 1, 1, 0)])
	var tex := GradientTexture2D.new()
	tex.gradient = gradient
	tex.width = 64
	tex.height = 64
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(0.5, 0.0)
	var light := PointLight2D.new()
	light.texture = tex
	light.position = Vector2(300, 50)
	light.color = Color(1, 0.8, 0.4)
	light.energy = 1.5
	light.texture_scale = 6
	add_child(light)


## Adds a CanvasLayer under `parent`; a `layer` of -999 leaves Godot's default.
func _layer(parent: Node, layer_name: String, layer: int) -> CanvasLayer:
	var l := CanvasLayer.new()
	l.name = layer_name
	if layer != -999:
		l.layer = layer
	parent.add_child(l)
	return l


## Adds a filled Polygon2D rectangle from its top-left corner and size.
func _rect(parent: Node, pos: Vector2, size: Vector2, color: Color) -> void:
	var p := Polygon2D.new()
	p.polygon = PackedVector2Array([pos, pos + Vector2(size.x, 0), pos + size, pos + Vector2(0, size.y)])
	p.color = color
	parent.add_child(p)
