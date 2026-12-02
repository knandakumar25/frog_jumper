## Phase 5b slice 9 test scene (Godot side): the game's two canvas shaders.
##
## `cyber_dialogue_bubble.gdshader` on two Sprite2D nodes (idle, and transmitting with a pulse and wide aberration) and
## `cyber_scanlines.gdshader` on a full-view Polygon2D, over a plain backdrop. Glitch stays at 0 (its hash is
## float-precision sensitive and is tested by maths only). The Unity twin (`ShadersParityScene`) must match.
extends Node2D

const PROP := "res://assets/environment/shattered_aegis/fortress.png"


## Builds the camera, backdrop, two bubble-shaded sprites and the scanline overlay in tree (draw) order.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()

	var bg := Polygon2D.new()
	bg.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	bg.color = Color8(40, 50, 80)
	add_child(bg)

	var bubble: Shader = load("res://assets/shaders/cyber_dialogue_bubble.gdshader")
	var tex: Texture2D = load(PROP)
	for i in 2:
		var s := Sprite2D.new()
		s.texture = tex
		s.position = Vector2(-400 + 800 * i, 0)
		s.scale = Vector2(1.2, 1.2)
		var m := ShaderMaterial.new()
		m.shader = bubble
		if i == 1:
			m.set_shader_parameter("transmission_pulse", 0.9)
			m.set_shader_parameter("aberration_amount", 0.012)
		s.material = m
		add_child(s)

	var scan: Shader = load("res://assets/shaders/cyber_scanlines.gdshader")
	var p := Polygon2D.new()
	p.polygon = PackedVector2Array([Vector2(-960, -540), Vector2(960, -540), Vector2(960, 540), Vector2(-960, 540)])
	var sm := ShaderMaterial.new()
	sm.shader = scan
	sm.set_shader_parameter("scanline_opacity", 0.3)
	sm.set_shader_parameter("vignette_intensity", 0.8)
	p.material = sm
	add_child(p)
