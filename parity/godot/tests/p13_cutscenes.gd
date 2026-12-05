extends Node2D
## Exercises Phase 13 CyberGraveIntro Seek/Finish lifecycle and CampaignArtwork stage rendering parity.

const FAMILY := "cyber_grave"
const ART := "res://assets/cutscenes/cyber_grave_intro/"
const IDS := ["surya_prime", "oceanus", "cyber_shogun", "phoenicia", "mirage_blade", "apex_titan"]
const NAMES := ["SURYA", "OCEANUS", "KAITO", "AURA", "MIRAGE", "TITAN"]
const COLORS := ["ffe29a", "66d9e8", "f87171", "f472b6", "34d399", "c084fc"]
const POSITIONS := [470.0, 665.0, 860.0, 1055.0, 1250.0, 1450.0]

var _frame := -1
var _intro: Node
var _seconds := 2.0
var _cues: Array = []
var _textures := {}

func _ready() -> void:
	Global.set_control_prompt_visible(false)

	var cam := Camera2D.new()
	cam.name = "Camera"
	cam.enabled = true
	add_child(cam)

	var text := FileAccess.get_file_as_string(ART + "cues.json")
	for cue in JSON.parse_string(text):
		_cues.append({
			"start": float(cue["start"]),
			"end": float(cue["end"]),
			"speaker": str(cue["speaker"]).to_upper(),
		})

	var intro_script := load("res://scripts/ui/CyberGraveIntro.cs")
	_intro = intro_script.new()
	_intro.name = "CyberGraveIntro"
	_intro.visible = false
	_intro.set("EnterMissionOnFinish", false)
	add_child(_intro)
	queue_redraw()

func _draw() -> void:
	draw_set_transform(Vector2(-960, -540), 0, Vector2.ONE)
	_draw_environment(FAMILY, _seconds)
	_draw_squad(_seconds)
	draw_set_transform(Vector2.ZERO, 0, Vector2.ONE)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		2:
			_seconds = 2.0
			_intro.call("Seek", 2.0)
			queue_redraw()
			_mark("seek_2", "%s|%s" % [_intro.get("Elapsed"), _intro.get("HasFinished")])
		10:
			_seconds = 15.0
			_intro.call("Seek", 15.0)
			queue_redraw()
			_mark("seek_15", "%s|%s" % [_intro.get("Elapsed"), _intro.get("HasFinished")])
		14:
			_intro.call("Finish")
			_mark("finished", "%s|%s" % [_intro.get("Elapsed"), _intro.get("HasFinished")])

func _draw_environment(family: String, seconds: float) -> void:
	var root := "res://assets/environments/later_campaign/%s/" % family
	for layer in ["base", "structure", "lights"]:
		var tex := _load_tex("%senvironment_%s.png" % [root, layer])
		if tex == null:
			continue
		var alpha := 0.86 + sin(seconds * 1.4) * 0.12 if layer == "lights" else 1.0
		draw_texture_rect(tex, Rect2(0, 0, 1920, 1080), false, Color(1, 1, 1, alpha))

func _draw_squad(seconds: float) -> void:
	var speaker := ""
	for cue in _cues:
		if seconds >= cue["start"] and seconds < cue["end"]:
			speaker = cue["speaker"]
			break
	for i in range(IDS.size()):
		var op_name: String = NAMES[i]
		var speaking := speaker.begins_with(op_name)
		var feet := Vector2(POSITIONS[i], 765.0 + sin(seconds * 1.6 + i) * 1.2)
		var height := 255.0 if (i == 0 or i == 5) else 235.0
		var tex := _load_tex("res://assets/characters/rendered/%s_atlas.png" % IDS[i])
		if tex != null:
			var scale := height / 224.0
			var sx := 256.0 if speaking else 0.0
			draw_texture_rect_region(tex, Rect2(feet.x - 128.0 * scale, feet.y - 224.0 * scale, 256.0 * scale, 256.0 * scale), Rect2(sx, 0, 256, 256), Color.WHITE)
		var c := Color.html(COLORS[i])
		c.a = 0.85 if speaking else 0.25
		draw_arc(Vector2(feet.x, feet.y + 6.0), 51.0 if speaking else 32.0, 0.0, TAU, 32, c, 3.0 if speaking else 1.0, true)
		if speaking:
			draw_string(ThemeDB.fallback_font, Vector2(feet.x - 60.0, feet.y - height - 24.0), op_name, HORIZONTAL_ALIGNMENT_LEFT, -1, 20, Color.html(COLORS[i]))

func _load_tex(path: String) -> Texture2D:
	if _textures.has(path):
		return _textures[path]
	var tex: Texture2D = load(path) if ResourceLoader.exists(path) else null
	_textures[path] = tex
	return tex

func _mark(step: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": step, "value": value,
	})
