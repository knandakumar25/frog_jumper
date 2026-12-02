## Phase 5b slice 12 test scene (Godot side): RichTextLabel as the game builds it.
##
## Static. Labels set up like `InputGlyphText.CreateLabel` (BBCode on, fit_content, no scrolling, WordSmart wrap,
## normal_font_size, default_color, optional normal_font, LinearWithMipmaps), with the BBCode the game produces:
## `[img height=H]path[/img]` button images, `[lb]` and `[rb]` escapes, and the story intro's `[center]` and
## `[color]`. Also the dialogue bubble's typewriter (`visible_characters`), the `SetButton` overlay (fixed size,
## centred both ways) and the outline and shadow `Upgrade` copies. Each label's box is drawn behind it. Prints each
## label's measurements once, so a measurement run can be read from the log. The Unity twin (`RichParityScene`)
## must match.
extends Node2D

const FONT_DIR := "res://assets/fonts/"
const IMG := "res://assets/ui/input_prompts/xbox_series/"
const SENTENCE := "Operative Wolf, the beacon is armed. Reach the extraction point before the grid locks down."


## name, position, width, height (0 = fit_content), bbcode text, settings dictionary.
func _specs() -> Array:
	var a := "[img height=22]" + IMG + "face_south.png[/img]"
	var b := "[img height=27]" + IMG + "face_east.png[/img]"
	var lt := "[img height=27]" + IMG + "trigger_left.png[/img]"
	return [
		["plain", Vector2(-860, -470), 400, 0, "Plain rich text at sixteen", {}],
		["img_inline", Vector2(-860, -430), 400, 0, "Press " + a + " to jump", {}],
		["img_wrap", Vector2(-860, -370), 220, 0, "Hold " + lt + " and press " + b + " to dash through the laser grid", {"size": 20}],
		["center_img", Vector2(-860, -230), 500, 0, "PRESS " + b + " TO START", {"size": 20, "font": "Orbitron-VariableFont.ttf", "color": Color(0, 0.94, 1, 0.95), "h": 1}],
		["story", Vector2(-860, -170), 600, 0, "[center][color=#00FF00]LOS ANGELES, 2157[/color][/center]\n\n" + SENTENCE, {"size": 23, "font": "Rajdhani-Medium.ttf", "color": Color(0.92, 0.96, 1)}],
		["escapes", Vector2(-860, -20), 400, 0, "[lb]Q[rb] Quit  [lb]ESC[rb] Back", {}],
		["typewriter", Vector2(-860, 20), 500, 0, SENTENCE, {"size": 23, "font": "Rajdhani-Medium.ttf", "color": Color(0.92, 0.96, 1), "visible": 53}],
		["button_overlay", Vector2(-860, 120), 300, 50, "Confirm " + a, {"h": 1, "v": 1, "fit": false}],
		["outline", Vector2(-860, 200), 500, 0, "Outlined rich text " + a, {"size": 22, "outline": 4, "ocolor": Color8(10, 10, 30)}],
		["shadow", Vector2(-860, 250), 500, 0, "Shadowed rich text", {"size": 22, "shadow": Color8(0, 0, 0, 200)}],
		["big_img", Vector2(100, -470), 600, 0, "Big " + "[img height=38]" + IMG + "face_north.png[/img]" + " prompt at 28", {"size": 28}],
		["two_lines", Vector2(100, -400), 600, 0, "First paragraph\nSecond paragraph " + a, {"size": 18}],
		["help", Vector2(100, -320), 260, 0, "Move " + "[img height=22]" + IMG + "stick_left_left.png[/img]" + " Jump " + a + " Attack " + "[img height=22]" + IMG + "face_west.png[/img]" + " Pause " + "[img height=22]" + IMG + "start.png[/img]", {}],
	]


var _labels: Array = []


## Builds the labels and the camera, then logs the measurements.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	var specs := _specs()
	for spec in specs:
		var l := _make(spec)
		add_child(l)
		l.size = Vector2(spec[2], spec[3])
		_labels.append(l)
	await get_tree().process_frame
	# Again after one frame, as in p5_draw_label: the first layout can run at width 0.
	for i in specs.size():
		_labels[i].size = Vector2(specs[i][2], specs[i][3])
	await get_tree().process_frame
	for i in specs.size():
		var l: RichTextLabel = _labels[i]
		print("RICH ", specs[i][0], " lines=", l.get_line_count(), " chars=", l.get_total_character_count(), " ch=", l.get_content_height(), " cw=", l.get_content_width(), " min=", l.get_minimum_size(), " size=", l.size, " parsed=", l.get_parsed_text().c_escape())


## One label from a spec row, set up like InputGlyphText.CreateLabel.
func _make(spec: Array) -> RichTextLabel:
	var s: Dictionary = spec[5]
	var l := RichTextLabel.new()
	l.name = spec[0]
	l.position = spec[1]
	l.bbcode_enabled = true
	l.fit_content = s.get("fit", true)
	l.scroll_active = false
	l.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	l.mouse_filter = Control.MOUSE_FILTER_IGNORE
	l.texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	l.add_theme_font_size_override("normal_font_size", s.get("size", 16))
	l.add_theme_color_override("default_color", s.get("color", Color.WHITE))
	if s.has("font"):
		l.add_theme_font_override("normal_font", load(FONT_DIR + s["font"]))
	if s.has("outline"):
		l.add_theme_constant_override("outline_size", s["outline"])
		l.add_theme_color_override("font_outline_color", s["ocolor"])
	if s.has("shadow"):
		l.add_theme_color_override("font_shadow_color", s["shadow"])
	l.horizontal_alignment = s.get("h", 0)
	l.vertical_alignment = s.get("v", 0)
	l.text = spec[4]
	if s.has("visible"):
		l.visible_characters = s["visible"]
	return l


## Background and each label's box (the given width, and 4 px tall for fit_content labels).
func _draw() -> void:
	draw_rect(Rect2(-900, -500, 1800, 1000), Color8(20, 24, 40))
	for spec in _specs():
		draw_rect(Rect2(spec[1], Vector2(spec[2], spec[3] if spec[3] > 0 else 4)), Color8(50, 60, 90))
