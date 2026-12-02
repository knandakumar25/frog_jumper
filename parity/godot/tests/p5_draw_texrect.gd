## Phase 5b slice 7 test scene (Godot side): `TextureRect` nodes, as the game builds them.
##
## Static. Row A: the six rectangle-filling stretch modes with a square 512 px prop in a 240 x 150 rectangle (scale, keep,
## keep centered, keep aspect, keep aspect centered, keep aspect covered). Row B: a tall 384 x 1024 sheet in 200 x 300
## rectangles with keep aspect centered, keep aspect covered, flip_h and flip_v. Row C: a tiled rectangle (edge tiles are
## cropped), a modulated scale rectangle, and a Nearest keep-aspect-covered rectangle. Every node uses expand_mode
## IGNORE_SIZE so its size can be set freely, like the game's `MenuAuthUI` avatar. The Unity twin (`TexRectParityScene`)
## must match.
extends Node2D

const PROP := "res://assets/environment/shattered_aegis/fortress.png"
const SHEET := "res://assets/world/operative_0.png"


## Adds the camera, a dark backdrop and every rectangle in a fixed order (tree order is draw order).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var bg := Polygon2D.new()
	bg.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	bg.color = Color8(20, 24, 40)
	add_child(bg)

	var prop: Texture2D = load(PROP)
	var sheet: Texture2D = load(SHEET)

	# Row A.
	var modes := [
		TextureRect.STRETCH_SCALE, TextureRect.STRETCH_KEEP, TextureRect.STRETCH_KEEP_CENTERED,
		TextureRect.STRETCH_KEEP_ASPECT, TextureRect.STRETCH_KEEP_ASPECT_CENTERED, TextureRect.STRETCH_KEEP_ASPECT_COVERED,
	]
	for i in modes.size():
		_rect(prop, Vector2(-940 + 310 * i, -500), Vector2(240, 150), modes[i])

	# Row B.
	_rect(sheet, Vector2(-940, -250), Vector2(200, 300), TextureRect.STRETCH_KEEP_ASPECT_CENTERED)
	_rect(sheet, Vector2(-640, -250), Vector2(200, 300), TextureRect.STRETCH_KEEP_ASPECT_COVERED)
	var fh := _rect(sheet, Vector2(-340, -250), Vector2(200, 300), TextureRect.STRETCH_KEEP_ASPECT_CENTERED)
	fh.flip_h = true
	var fv := _rect(sheet, Vector2(-40, -250), Vector2(200, 300), TextureRect.STRETCH_SCALE)
	fv.flip_v = true

	# Row C.
	_rect(prop, Vector2(-940, 120), Vector2(700, 250), TextureRect.STRETCH_TILE)
	var mod := _rect(prop, Vector2(-180, 120), Vector2(300, 200), TextureRect.STRETCH_SCALE)
	mod.modulate = Color(1.0, 0.6, 0.6, 0.8)
	var nn := _rect(prop, Vector2(180, 120), Vector2(300, 200), TextureRect.STRETCH_KEEP_ASPECT_COVERED)
	nn.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## Adds a `TextureRect` with `expand_mode` IGNORE_SIZE at the top-left `pos` with the given size and stretch mode.
func _rect(texture: Texture2D, pos: Vector2, size: Vector2, mode: int) -> TextureRect:
	var r := TextureRect.new()
	r.texture = texture
	r.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	r.stretch_mode = mode
	r.position = pos
	r.size = size
	add_child(r)
	return r
