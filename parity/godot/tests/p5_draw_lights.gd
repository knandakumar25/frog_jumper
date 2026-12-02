## Phase 5b slice 8 test scene (Godot side): `PointLight2D`, as the game builds its eye, aura and glow lights.
##
## Static. Opaque rectangles, a translucent rectangle and a Sprite2D with translucent edges sit under lights that use the
## game's radial `GradientTexture2D` (64 x 64, white to transparent, fill from the centre to the top edge's middle).
## Covered: a plain white light (the aura), a strong red one (energy 3.5, the boss eye), two overlapping lights (cyan and
## amber), a Sub-blend light, a Mix-blend light, a rotated and non-uniformly scaled light, a hidden light (no effect) and a
## light with a texture offset. The Unity twin (`LightsParityScene`) must match.
extends Node2D

const PROP := "res://assets/environment/shattered_aegis/fortress.png"

var _light_texture: GradientTexture2D


## Adds the camera, backdrop, lit items and lights in a fixed order (tree order is draw order).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var bg := Polygon2D.new()
	bg.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	bg.color = Color8(20, 24, 40)
	add_child(bg)

	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 1.0])
	gradient.colors = PackedColorArray([Color(1, 1, 1, 1), Color(1, 1, 1, 0)])
	_light_texture = GradientTexture2D.new()
	_light_texture.gradient = gradient
	_light_texture.width = 64
	_light_texture.height = 64
	_light_texture.fill = GradientTexture2D.FILL_RADIAL
	_light_texture.fill_from = Vector2(0.5, 0.5)
	_light_texture.fill_to = Vector2(0.5, 0.0)

	# Lit items.
	_rect(Vector2(-600, -170), Vector2(300, 220), Color8(90, 140, 200))
	_rect(Vector2(-100, -170), Vector2(300, 220), Color8(200, 200, 200))
	_rect(Vector2(-60, -120), Vector2(160, 100), Color8(255, 255, 255, 128))
	_rect(Vector2(360, -170), Vector2(380, 220), Color8(120, 200, 120))
	var prop: Texture2D = load(PROP)
	var s := Sprite2D.new()
	s.texture = prop
	s.position = Vector2(360, -170)
	s.scale = Vector2(0.4, 0.4)
	add_child(s)
	_rect(Vector2(-600, 210), Vector2(300, 220), Color8(200, 120, 120))
	_rect(Vector2(-100, 210), Vector2(300, 220), Color8(120, 120, 200))
	_rect(Vector2(300, 210), Vector2(300, 220), Color8(200, 200, 120))
	_rect(Vector2(700, -60), Vector2(160, 160), Color8(180, 180, 180))
	_rect(Vector2(700, 260), Vector2(200, 200), Color8(160, 100, 200))

	# Lights.
	_light(Vector2(-600, -170), Color(1, 1, 1, 1), 0.85, 4.0)
	_light(Vector2(-100, -170), Color(1.0, 0.15, 0.2, 1), 3.5, 3.0)
	_light(Vector2(300, -170), Color(0.0, 0.94, 1.0, 1), 1.2, 5.0)
	_light(Vector2(420, -170), Color(1.0, 0.6, 0.0, 1), 1.0, 4.0)
	var sub := _light(Vector2(-600, 210), Color(1, 1, 1, 1), 1.0, 4.0)
	sub.blend_mode = Light2D.BLEND_MODE_SUB
	var mix := _light(Vector2(-100, 210), Color(0.2, 1.0, 0.3, 1), 1.0, 3.0)
	mix.blend_mode = Light2D.BLEND_MODE_MIX
	var rot := _light(Vector2(300, 210), Color(1, 1, 1, 1), 1.0, 4.0)
	rot.rotation = 0.5
	rot.scale = Vector2(2, 1)
	var hidden := _light(Vector2(700, -60), Color(1, 1, 1, 1), 2.0, 4.0)
	hidden.visible = false
	var off := _light(Vector2(700, 260), Color(1.0, 0.2, 1.0, 1), 1.5, 3.0)
	off.offset = Vector2(60, 40)


## Adds a filled rectangle centred on `centre`.
func _rect(centre: Vector2, size: Vector2, color: Color) -> void:
	var p := Polygon2D.new()
	var h := size / 2.0
	p.polygon = PackedVector2Array([centre + Vector2(-h.x, -h.y), centre + Vector2(h.x, -h.y), centre + Vector2(h.x, h.y), centre + Vector2(-h.x, h.y)])
	p.color = color
	add_child(p)


## Adds a `PointLight2D` with the shared radial texture.
func _light(pos: Vector2, color: Color, energy: float, scale_value: float) -> PointLight2D:
	var l := PointLight2D.new()
	l.texture = _light_texture
	l.position = pos
	l.color = color
	l.energy = energy
	l.texture_scale = scale_value
	add_child(l)
	return l
