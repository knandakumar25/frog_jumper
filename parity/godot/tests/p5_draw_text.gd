## Phase 5b slice 10 test scene (Godot side): `draw_string` with the fallback font, as the game's `_draw` code calls it.
##
## Static. Rows of strings at several sizes, alignments, widths (clipping) and colours, a multi-word
## line and a long line with a width limit. Also prints each string's `get_string_size` once, so a measurement run can
## be read from the log. The Unity twin (`TextParityScene`) must place glyphs where Godot does.
extends Node2D

const STRINGS := ["DEMOLITION BEACON", "DATA-BLADE", "EXTRACTION", "// SIGNAL LOCKED", "Hello, World! 0123456789", "AVATAR Type Wolf To.", "fi fl ffi office"]


## Adds the camera at the origin.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	var f := ThemeDB.fallback_font
	_log_fonts()
	print("FONT ", f.get_font_name(), " ", f.get_class(), " height16=", f.get_height(16), " ascent16=", f.get_ascent(16))
	for s in STRINGS:
		for size in [11, 15, 24]:
			print("SIZE ", size, " ", s, " -> ", f.get_string_size(s, HORIZONTAL_ALIGNMENT_LEFT, -1, size))


## Draws the string rows.
func _draw() -> void:
	draw_rect(Rect2(-900, -500, 1800, 1000), Color8(20, 24, 40))
	var f := ThemeDB.fallback_font
	var y := -420.0
	for size in [11, 15, 24]:
		var x := -860.0
		for s in STRINGS:
			draw_string(f, Vector2(x, y), s, HORIZONTAL_ALIGNMENT_LEFT, -1, size, Color8(240, 240, 240))
			y += size + 10
		y += 24
	# Alignment inside a width, width clippingand colours.
	var cyan := Color8(0, 220, 255)
	draw_string(f, Vector2(-860, 40), "LEFT in 300", HORIZONTAL_ALIGNMENT_LEFT, 300, 16, cyan)
	draw_string(f, Vector2(-860, 70), "CENTER in 300", HORIZONTAL_ALIGNMENT_CENTER, 300, 16, cyan)
	draw_string(f, Vector2(-860, 100), "RIGHT in 300", HORIZONTAL_ALIGNMENT_RIGHT, 300, 16, cyan)
	draw_string(f, Vector2(-860, 130), "CLIPPED to eighty pixels wide", HORIZONTAL_ALIGNMENT_LEFT, 80, 16, cyan)
	draw_string(f, Vector2(-860, 160), "translucent", HORIZONTAL_ALIGNMENT_LEFT, -1, 20, Color8(255, 153, 51, 128))
	_draw_fonts()
	draw_set_transform(Vector2(300, 100), 0.3, Vector2(1.5, 1.5))
	draw_string(f, Vector2.ZERO, "rotated and scaled", HORIZONTAL_ALIGNMENT_LEFT, -1, 20, Color8(120, 255, 160))


## Fonts the game loads for Labels (name, path); measured and drawn on the right side of the view.
const FONTS := [
	["Orbitron", "res://assets/fonts/Orbitron-VariableFont.ttf"],
	["Rajdhani-Bold", "res://assets/fonts/Rajdhani-Bold.ttf"],
	["Rajdhani-Medium", "res://assets/fonts/Rajdhani-Medium.ttf"],
	["Rajdhani-Regular", "res://assets/fonts/Rajdhani-Regular.ttf"],
	["ComicNeue-Regular", "res://assets/fonts/ComicNeue-Regular.ttf"],
	["ComicNeue-Bold", "res://assets/fonts/ComicNeue-Bold.ttf"],
]
const FONT_TEXT := "AXIOM FORCE: Wolf To 0123 Hello"


## Logs each extra font's string sizes (read from the log by the unit tests).
func _log_fonts() -> void:
	for e in FONTS:
		var ft: Font = load(e[1])
		for size in [12, 18, 28]:
			print("FSIZE ", e[0], " ", size, " ", ft.get_string_size(FONT_TEXT, HORIZONTAL_ALIGNMENT_LEFT, -1, size), " h=", ft.get_height(size), " a=", ft.get_ascent(size))


## Draws one line per extra font at 18 px.
var _fonts: Array = []


func _draw_fonts() -> void:
	if _fonts.is_empty():
		for e in FONTS:
			_fonts.append(load(e[1]))
	var y := -400.0
	for i in FONTS.size():
		var ft: Font = _fonts[i]
		draw_string(ft, Vector2(200, y), FONT_TEXT, HORIZONTAL_ALIGNMENT_LEFT, -1, 18, Color8(240, 240, 240))
		draw_string(ft, Vector2(200, y + 30), FONT_TEXT, HORIZONTAL_ALIGNMENT_LEFT, -1, 28, Color8(255, 200, 80))
		y += 80
