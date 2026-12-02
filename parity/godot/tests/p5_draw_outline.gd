## Phase 5b slice 11 part 2 test scene (Godot side): Label text outlines and shadow outlines.
##
## Static. Labels with `outline_size` (the game uses 3 to 10) and `font_outline_color`, at several font sizes and
## fonts, a translucent outline, and shadows with the default `shadow_outline_size` (1), 0 and 4, alone and together
## with an outline. Large sizes make the outline width easy to read from the frame. The Unity twin
## (`OutlineParityScene`) must match.
extends Node2D

const FONT_DIR := "res://assets/fonts/"

## name, position, text, settings dictionary.
var SPECS := [
	["o1_16", Vector2(-860, -470), "Outline 1 at 16", {"outline": 1}],
	["o3_16", Vector2(-860, -430), "Outline 3 at 16", {"outline": 3}],
	["o4_20", Vector2(-860, -390), "Outline 4 at 20", {"outline": 4, "size": 20}],
	["o6_24", Vector2(-860, -340), "Outline 6 at 24", {"outline": 6, "size": 24}],
	["o8_32", Vector2(-860, -280), "Outline 8 at 32", {"outline": 8, "size": 32}],
	["o10_48", Vector2(-860, -210), "Outline 10 at 48", {"outline": 10, "size": 48}],
	["o5_red", Vector2(-860, -110), "Red outline 5", {"outline": 5, "size": 28, "ocolor": Color8(220, 30, 40)}],
	["o4_trans", Vector2(-860, -50), "Translucent outline 4", {"outline": 4, "size": 28, "ocolor": Color8(0, 200, 255, 120)}],
	["o4_dark_text", Vector2(-860, 10), "Dark text, light outline", {"outline": 4, "size": 26, "color": Color8(20, 24, 40), "ocolor": Color8(240, 240, 240)}],
	["shadow_default", Vector2(-860, 80), "Shadow, outline 1 (default)", {"size": 24, "shadow": Color8(0, 0, 0, 220), "sx": 3, "sy": 3}],
	["shadow_0", Vector2(-860, 130), "Shadow, outline 0", {"size": 24, "shadow": Color8(0, 0, 0, 220), "sx": 3, "sy": 3, "souter": 0}],
	["shadow_4", Vector2(-860, 180), "Shadow, outline 4", {"size": 24, "shadow": Color8(200, 40, 200, 220), "sx": 3, "sy": 3, "souter": 4}],
	["both", Vector2(-860, 240), "Outline 4 and shadow", {"size": 28, "outline": 4, "shadow": Color8(0, 0, 0, 200), "sx": 1, "sy": 2}],
	["rajdhani", Vector2(100, -470), "RAJDHANI OUTLINE 8", {"font": "Rajdhani-Bold.ttf", "size": 36, "outline": 8, "ocolor": Color8(10, 10, 30)}],
	["orbitron", Vector2(100, -400), "ORBITRON OUTLINE 4", {"font": "Orbitron-VariableFont.ttf", "size": 28, "outline": 4, "ocolor": Color8(0, 120, 255)}],
	["comic", Vector2(100, -340), "Comic outline 6", {"font": "ComicNeue-Bold.ttf", "size": 30, "outline": 6}],
	["huge", Vector2(100, -270), "Wg 10", {"size": 96, "outline": 10, "ocolor": Color8(255, 140, 0)}],
]


## Builds the labels and the camera.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	for spec in SPECS:
		add_child(_make(spec))


## One label from a spec row.
func _make(spec: Array) -> Label:
	var s: Dictionary = spec[3]
	var l := Label.new()
	l.name = spec[0]
	l.text = spec[2]
	l.position = spec[1]
	if s.has("font"):
		l.add_theme_font_override("font", load(FONT_DIR + s["font"]))
	if s.has("size"):
		l.add_theme_font_size_override("font_size", s["size"])
	if s.has("color"):
		l.add_theme_color_override("font_color", s["color"])
	if s.has("outline"):
		l.add_theme_constant_override("outline_size", s["outline"])
	if s.has("ocolor"):
		l.add_theme_color_override("font_outline_color", s["ocolor"])
	if s.has("shadow"):
		l.add_theme_color_override("font_shadow_color", s["shadow"])
		l.add_theme_constant_override("shadow_offset_x", s["sx"])
		l.add_theme_constant_override("shadow_offset_y", s["sy"])
	if s.has("souter"):
		l.add_theme_constant_override("shadow_outline_size", s["souter"])
	return l


## A mid-grey backdrop so black and white outlines both show.
func _draw() -> void:
	draw_rect(Rect2(-900, -500, 1800, 1000), Color8(90, 100, 120))
