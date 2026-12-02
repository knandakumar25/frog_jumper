## Phase 5b slice 5 test scene (Godot side): `Sprite2D` nodes, as the game builds them.
##
## Static. Row A: a 512 px prop stretched to a non-square size with Nearest (the game's pixel-art pattern), the same
## with Linear, a half-size default sprite, and a region. Row B: the 4x8 operative sheet (frames, flips, `centered`
## off with an offset). Row C: `modulate`, `self_modulate`, inherited modulate, an inherited `texture_filter` and an
## override, and a rotated, squashed Nearest sprite. The Unity twin (`SpritesParityScene`) must match.
extends Node2D

const FORTRESS := "res://assets/environment/shattered_aegis/fortress.png"
const CIVILIANS := "res://assets/environment/shattered_aegis/civilians.png"
const SHEET := "res://assets/world/operative_0.png"


## Adds the camera, a dark backdrop and every sprite in a fixed order (tree order is draw order).
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var bg := Polygon2D.new()
	bg.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	bg.color = Color8(20, 24, 40)
	add_child(bg)

	var fortress: Texture2D = load(FORTRESS)
	var civilians: Texture2D = load(CIVILIANS)
	var sheet: Texture2D = load(SHEET)

	# Row A.
	var a1 := _sprite(self, fortress, Vector2(-650, -330))
	a1.scale = Vector2(400, 200) / fortress.get_size()
	a1.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	var a2 := _sprite(self, fortress, Vector2(-200, -330))
	a2.scale = Vector2(400, 200) / fortress.get_size()
	a2.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
	var a3 := _sprite(self, civilians, Vector2(250, -330))
	a3.scale = Vector2(0.5, 0.5)
	var a4 := _sprite(self, fortress, Vector2(720, -330))
	a4.region_enabled = true
	a4.region_rect = Rect2(100, 100, 200, 150)

	# Row B: the operative sheet is 4 columns x 8 rows (96 x 128 cells).
	var frames := [0, 5, 13, 31]
	for i in range(frames.size()):
		var s := _sprite(self, sheet, Vector2(-700 + i * 140, -20))
		s.hframes = 4
		s.vframes = 8
		s.frame = frames[i]
		s.offset = Vector2(0, -23)
		s.scale = Vector2.ONE * 0.65
	var fh := _sheet(self, sheet, Vector2(-140, -20), 5)
	fh.flip_h = true
	var fv := _sheet(self, sheet, Vector2(0, -20), 5)
	fv.flip_v = true
	var fhv := _sheet(self, sheet, Vector2(140, -20), 5)
	fhv.flip_h = true
	fhv.flip_v = true
	var nc := _sheet(self, sheet, Vector2(280, -20), 13)
	nc.centered = false
	nc.offset = Vector2(10, 10)
	var nearest_sheet := _sheet(self, sheet, Vector2(420, -20), 13)
	nearest_sheet.scale = Vector2.ONE * 1.5
	nearest_sheet.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST

	# Row C: modulate and filter inheritance.
	var m1 := _sprite(self, fortress, Vector2(-700, 250))
	m1.scale = Vector2.ONE * 0.25
	m1.modulate = Color(1, 0.5, 0.5, 0.7)
	var m2 := _sprite(self, fortress, Vector2(-540, 250))
	m2.scale = Vector2.ONE * 0.25
	m2.self_modulate = Color(0.5, 0.5, 1, 0.8)
	var holder := Node2D.new()
	holder.position = Vector2(-380, 250)
	holder.modulate = Color(0.5, 1, 0.5, 0.6)
	add_child(holder)
	var c1 := _sprite(holder, fortress, Vector2.ZERO)
	c1.scale = Vector2.ONE * 0.25
	var c2 := _sprite(holder, fortress, Vector2(140, 0))
	c2.scale = Vector2.ONE * 0.25
	c2.self_modulate = Color(1, 1, 0.2, 0.5)
	var filt := Node2D.new()
	filt.position = Vector2(-60, 250)
	filt.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
	add_child(filt)
	var f1 := _sprite(filt, fortress, Vector2.ZERO)
	f1.scale = Vector2.ONE * 0.2
	var f2 := _sprite(filt, fortress, Vector2(140, 0))
	f2.scale = Vector2.ONE * 0.2
	f2.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR
	var spin := _sprite(self, fortress, Vector2(500, 250))
	spin.rotation = 0.4
	spin.scale = Vector2(0.35, 0.2)
	spin.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## Adds a `Sprite2D` with `texture` under `parent` at `pos` and returns it.
func _sprite(parent: Node, texture: Texture2D, pos: Vector2) -> Sprite2D:
	var s := Sprite2D.new()
	s.texture = texture
	s.position = pos
	parent.add_child(s)
	return s


## Adds a `Sprite2D` showing frame `frame` of the 4 x 8 operative sheet, with the game's offset and scale.
func _sheet(parent: Node, texture: Texture2D, pos: Vector2, frame: int) -> Sprite2D:
	var s := _sprite(parent, texture, pos)
	s.hframes = 4
	s.vframes = 8
	s.frame = frame
	s.offset = Vector2(0, -23)
	s.scale = Vector2.ONE * 0.65
	return s
