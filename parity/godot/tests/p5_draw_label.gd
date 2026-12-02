## Phase 5b slice 11 test scene (Godot side): Label nodes as the game builds them.
##
## Static. Labels with the default theme (Noto Sans 16) and with the overrides the game uses: font, font size, font
## colour, horizontal alignment (left, center, right), vertical alignment (top, center), autowrap (word, word smart),
## TrimEllipsis, uppercase, explicit line breaks, a drop shadow and modulate. Outlines are left for part 2.
## Each label's box is drawn behind it so the layout can be read from the frame. Prints each label's line count and
## minimum size once, so a measurement run can be read from the log. The Unity twin (`LabelParityScene`) must match.
extends Node2D

const FONT_DIR := "res://assets/fonts/"
const SENTENCE := "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down."

## name, position, size (zero = none), text, settings dictionary.
var SPECS := [
	["plain", Vector2(-860, -470), Vector2.ZERO, "Plain label, default theme", {}],
	["left_box", Vector2(-860, -420), Vector2(300, 40), "LEFT", {}],
	["center_box", Vector2(-860, -370), Vector2(300, 40), "CENTER", {"h": 1}],
	["right_box", Vector2(-860, -320), Vector2(300, 40), "RIGHT", {"h": 2}],
	["vcenter_box", Vector2(-860, -270), Vector2(300, 70), "V CENTER", {"h": 1, "v": 1}],
	["multiline", Vector2(-860, -180), Vector2.ZERO, "First line\nSecond line here\nThird", {}],
	["multi_center", Vector2(-540, -180), Vector2(260, 100), "ONE\nTWO LINES\nTHREE", {"h": 1, "v": 1}],
	["wrap_word", Vector2(-860, -50), Vector2(260, 0), SENTENCE, {"wrap": 2}],
	["wrap_smart", Vector2(-560, -50), Vector2(260, 0), SENTENCE, {"wrap": 3}],
	["wrap_center", Vector2(-260, -50), Vector2(260, 160), SENTENCE, {"wrap": 3, "h": 1, "v": 1}],
	["wrap_long_word", Vector2(-860, 150), Vector2(120, 0), "Unbreakablesuperlongword and more", {"wrap": 3}],
	["ellipsis", Vector2(-860, 260), Vector2(170, 30), "THIS TEXT IS TOO LONG TO FIT", {"trim": 3}],
	["upper", Vector2(-860, 300), Vector2.ZERO, "uppercase me, please", {"upper": true}],
	["big_color", Vector2(-860, 340), Vector2.ZERO, "Size 28 amber", {"size": 28, "color": Color8(255, 190, 60)}],
	["shadow", Vector2(-860, 400), Vector2.ZERO, "Shadowed text", {"size": 22, "shadow": Color8(0, 0, 0, 200), "sx": 1, "sy": 2}],
	["modulate", Vector2(-860, 440), Vector2.ZERO, "Half transparent", {"size": 20, "modulate": Color(1, 1, 1, 0.5)}],
	["rajdhani", Vector2(100, -470), Vector2.ZERO, "RAJDHANI BOLD 28", {"font": "Rajdhani-Bold.ttf", "size": 28}],
	["orbitron", Vector2(100, -420), Vector2(500, 50), "ORBITRON CENTER", {"font": "Orbitron-VariableFont.ttf", "size": 22, "h": 1, "v": 1}],
	["comic_wrap", Vector2(100, -350), Vector2(330, 0), SENTENCE, {"font": "ComicNeue-Bold.ttf", "size": 18, "wrap": 3, "h": 1}],
	["medium_right", Vector2(100, -200), Vector2(400, 0), "Rajdhani Medium right aligned", {"font": "Rajdhani-Medium.ttf", "size": 20, "h": 2}],
	["small", Vector2(100, -150), Vector2.ZERO, "Small 11 px label text", {"size": 11}],
	["wrap_small", Vector2(100, -120), Vector2(200, 0), SENTENCE, {"size": 12, "wrap": 2, "color": Color8(0, 220, 255)}],
]

var _labels: Array = []


## Builds the labels and the camera, then logs the measurements.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	for spec in SPECS:
		var l := _make(spec)
		add_child(l)
		# Size is set once the label is in the tree; before that Godot grows it to the unwrapped text width.
		if spec[2] != Vector2.ZERO:
			l.size = spec[2]
		_labels.append(l)
	await get_tree().process_frame
	# Again after one frame: the first layout ran at width 0 (one glyph per line) and grew wrapped labels to that
	# height on the deferred minimum-size update. Godot never shrinks them back on its own.
	for i in SPECS.size():
		if SPECS[i][2] != Vector2.ZERO:
			_labels[i].size = SPECS[i][2]
	await get_tree().process_frame
	for i in SPECS.size():
		var l: Label = _labels[i]
		print("LABEL ", SPECS[i][0], " lines=", l.get_line_count(), " visible=", l.get_visible_line_count(), " min=", l.get_minimum_size(), " size=", l.size, " lh=", l.get_line_height())


## One label from a spec row.
func _make(spec: Array) -> Label:
	var s: Dictionary = spec[4]
	var l := Label.new()
	l.name = spec[0]
	l.text = spec[3]
	l.position = spec[1]
	if s.has("font"):
		l.add_theme_font_override("font", load(FONT_DIR + s["font"]))
	if s.has("size"):
		l.add_theme_font_size_override("font_size", s["size"])
	if s.has("color"):
		l.add_theme_color_override("font_color", s["color"])
	if s.has("shadow"):
		l.add_theme_color_override("font_shadow_color", s["shadow"])
		l.add_theme_constant_override("shadow_offset_x", s["sx"])
		l.add_theme_constant_override("shadow_offset_y", s["sy"])
	if s.has("modulate"):
		l.modulate = s["modulate"]
	l.horizontal_alignment = s.get("h", 0)
	l.vertical_alignment = s.get("v", 0)
	l.autowrap_mode = s.get("wrap", 0)
	l.text_overrun_behavior = s.get("trim", 0)
	l.uppercase = s.get("upper", false)
	return l


## Background and each label's box (the size set, or the minimum size for labels without one).
func _draw() -> void:
	draw_rect(Rect2(-900, -500, 1800, 1000), Color8(20, 24, 40))
	for spec in SPECS:
		if spec[2] != Vector2.ZERO:
			var sz: Vector2 = spec[2]
			if sz.y == 0:
				sz.y = 4
			draw_rect(Rect2(spec[1], sz), Color8(50, 60, 90))
