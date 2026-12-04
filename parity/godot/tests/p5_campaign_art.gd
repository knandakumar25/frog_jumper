## Phase 5 test scene (Godot side): the shared CampaignArtwork helper, drawn as the cutscenes draw it.
##
## The capture copies GDScript only (no C# build), so _draw restates CampaignArtwork.cs (frog_jumper/scripts/ui)
## call for call: DrawEnvironment, DrawSquad (with the judgment_day_intro cues), DrawCivilian, DrawDrone, DrawBoss and
## DrawCommander, and AttachBoss's Sprite2D children on a "Boss" node. Focus() is logged as "query" events for a range
## of cue times. Static: the same picture every tick. The Unity twin (CampaignArtParityScene) calls the ported helper.
extends Node2D

const FAMILY := "judgment_day"
const ART := "res://assets/cutscenes/judgment_day_intro/"
const IDS := ["surya_prime", "oceanus", "cyber_shogun", "phoenicia", "mirage_blade", "apex_titan"]
const NAMES := ["SURYA", "OCEANUS", "KAITO", "AURA", "MIRAGE", "TITAN"]
const COLORS := ["ffe29a", "66d9e8", "f87171", "f472b6", "34d399", "c084fc"]
const POSITIONS := [470.0, 665.0, 860.0, 1055.0, 1250.0, 1450.0]
const SQUAD_SECONDS := 15.0   # SURYA has spoken for 5 s
const LIGHT_SECONDS := 1.0
const FOCUS_TIMES := [0.5, 5.0, 10.35, 10.6, 11.0, 25.0, 60.4, 61.5, 85.0, 95.0]

var _cues: Array = []
var _textures := {}   # path -> Texture2D, as CampaignArtwork's static cache


## Adds the camera at the origin, the boss node with its armour, and logs the focus queries.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	var text := FileAccess.get_file_as_string(ART + "cues.json")
	for cue in JSON.parse_string(text):
		_cues.append([float(cue["start"]), float(cue["end"]), String(cue["speaker"]).to_upper()])
	var boss := Node2D.new()
	boss.name = "Boss"
	boss.position = Vector2(240, -240)
	add_child(boss)
	_attach_boss(boss, FAMILY)
	queue_redraw()


## Logs Focus() once, on the first tick, so the twin can compare the numbers.
func _physics_process(_delta: float) -> void:
	if has_meta("logged"):
		return
	set_meta("logged", true)
	for t in FOCUS_TIMES:
		var p := _focus(float(t), Vector2(900, 500))
		_event({"type": "query", "name": "focus_%s" % str(t), "x": snappedf(p.x, 0.001), "y": snappedf(p.y, 0.001)})


## Everything in the 1920 x 1080 stage space, shifted so the stage centre is the camera centre.
func _draw() -> void:
	draw_set_transform(Vector2(-960, -540))
	_draw_environment(FAMILY, LIGHT_SECONDS, false, true)
	_draw_squad(SQUAD_SECONDS)
	_draw_civilian(Vector2(200, 1000), 150, 0)
	_draw_civilian(Vector2(300, 1000), 150, 1)
	_draw_civilian(Vector2(400, 1000), 150, 2)
	_draw_drone(Vector2(1600, 200), 240)
	_draw_boss(FAMILY, Rect2(1500, 700, 300, 300), Color(0.55, 0.55, 0.6))   # the aftermath stages' tint
	_draw_commander(Vector2(150, 400))


func _path(family: String) -> String:
	return "res://assets/environments/later_campaign/%s/" % family


## CampaignArtwork.Texture: loads once and keeps the texture. Keeping it matters: a texture loaded in _draw and then
## dropped is freed when _draw returns, and Godot draws a freed texture as solid white.
func _tex(path: String) -> Texture2D:
	if _textures.has(path):
		return _textures[path]
	if not ResourceLoader.exists(path):
		return null
	var t: Texture2D = load(path)
	if t != null:
		_textures[path] = t
	return t


## CampaignArtwork.DrawEnvironment.
func _draw_environment(family: String, seconds: float, aftermath: bool, draw_base: bool) -> void:
	var prefix := "aftermath" if aftermath else "environment"
	for layer in ["base", "structure", "lights"]:
		if layer == "base" and not draw_base:
			continue
		var t := _tex(_path(family) + prefix + "_" + layer + ".png")
		if t == null:
			continue
		var alpha: float = 0.86 + sin(seconds * 1.4) * 0.12 if layer == "lights" else 1.0
		draw_texture_rect(t, Rect2(0, 0, 1920, 1080), false, Color(1, 1, 1, alpha))


## CampaignArtwork.SpeakerAt.
func _speaker_at(seconds: float) -> Array:
	for cue in _cues:
		if seconds >= cue[0] and seconds < cue[1]:
			return [cue[2], seconds - cue[0]]
	return ["", 0.0]


## CampaignArtwork.Focus.
func _focus(seconds: float, authored: Vector2) -> Vector2:
	var cue := _speaker_at(seconds)
	var speaker: String = cue[0]
	var index := -1
	for i in NAMES.size():
		if speaker.begins_with(NAMES[i]):
			index = i
			break
	var blend := smoothstep(0.0, 1.0, clampf(float(cue[1]) / 1.2, 0.0, 1.0))
	if speaker.begins_with("AXIOM"):
		return authored.lerp(Vector2(960, 560), blend)
	if speaker.begins_with("VOID COMMANDER"):
		return authored.lerp(Vector2(960, 450), blend)
	if index < 0:
		return authored
	return authored.lerp(Vector2(POSITIONS[index], 575), blend)


## CampaignArtwork.DrawSquad.
func _draw_squad(seconds: float) -> void:
	var cue := _speaker_at(seconds)
	for i in IDS.size():
		var speaking: bool = String(cue[0]).begins_with(NAMES[i])
		var feet := Vector2(POSITIONS[i], 765 + sin(seconds * 1.6 + i) * 1.2)
		var height: float = 255.0 if i == 0 or i == 5 else 235.0
		_draw_operative(IDS[i], feet, height, speaking)
		draw_arc(feet + Vector2(0, 6), 51.0 if speaking else 32.0, 0, TAU, 32,
			Color(Color(COLORS[i]), 0.85 if speaking else 0.25), 3.0 if speaking else 1.0, true)
		if speaking:
			draw_string(ThemeDB.fallback_font, feet + Vector2(-60, -height - 24), NAMES[i],
				HORIZONTAL_ALIGNMENT_LEFT, -1, 20, Color(COLORS[i]))


## CampaignArtwork.DrawOperative.
func _draw_operative(id: String, feet: Vector2, height: float, speaking: bool) -> void:
	var t := _tex("res://assets/characters/rendered/%s_atlas.png" % id)
	if t == null:
		return
	var cell := 256.0
	var baseline := 224.0
	var scale := height / baseline
	var region := Rect2(cell if speaking else 0.0, 0, cell, cell)
	draw_texture_rect_region(t, Rect2(feet.x - cell / 2 * scale, feet.y - baseline * scale, cell * scale, cell * scale), region)


## CampaignArtwork.DrawCivilian.
func _draw_civilian(feet: Vector2, height: float, variant: int) -> void:
	var t := _tex("res://assets/environment/names/civilians.png")
	if t == null:
		return
	variant = clampi(variant, 0, 2)
	var left := 0 if variant == 0 else (171 if variant == 1 else 341)
	var width := 170 if variant == 1 else 171
	var baseline := 443 if variant == 1 else 453
	var centre: float = 74.5 if variant == 0 else (85.0 if variant == 1 else 100.0)
	var scale := height / 394.0
	draw_texture_rect_region(t, Rect2(feet.x - centre * scale, feet.y - baseline * scale, width * scale, baseline * scale),
		Rect2(left, 0, width, baseline))


## CampaignArtwork.DrawDrone.
func _draw_drone(centre: Vector2, width: float) -> void:
	var size := Vector2(width, width / 4)
	for layer in ["structure", "lights"]:
		var t := _tex("res://assets/cutscenes/deployment/live/drone_%s.png" % layer)
		if t != null:
			draw_texture_rect_region(t, Rect2(centre - size / 2, size), Rect2(840, 440, 240, 60))


## CampaignArtwork.AttachBoss.
func _attach_boss(body: Node2D, family: String) -> void:
	for layer in ["structure", "lights"]:
		var t := _tex(_path(family) + "boss_" + layer + ".png")
		if t == null:
			continue
		var s := Sprite2D.new()
		s.name = "Armor_" + layer
		s.texture = t
		s.scale = Vector2.ONE * 0.45
		s.position = Vector2(0, -7)
		s.z_index = 2
		s.texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST
		var m := CanvasItemMaterial.new()
		m.light_mode = CanvasItemMaterial.LIGHT_MODE_UNSHADED
		s.material = m
		body.add_child(s)


## CampaignArtwork.DrawBoss.
func _draw_boss(family: String, destination: Rect2, tint: Color) -> void:
	for layer in ["structure", "lights"]:
		var t := _tex(_path(family) + "boss_" + layer + ".png")
		if t == null:
			continue
		var native := t.get_size()
		var fit := minf(destination.size.x / native.x, destination.size.y / native.y)
		var size := native * fit
		draw_texture_rect(t, Rect2(destination.position + (destination.size - size) * 0.5, size), false, tint)


## CampaignArtwork.DrawCommander.
func _draw_commander(feet: Vector2) -> void:
	_draw_boss("judgment_day", Rect2(feet + Vector2(-130, -225), Vector2(260, 260)), Color.WHITE)


## Logs a scene event through the recorder (stamped with the tick).
func _event(data: Dictionary) -> void:
	get_tree().call_group("parity_recorder", "scene_event", data)
