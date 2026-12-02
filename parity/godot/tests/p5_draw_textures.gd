## Phase 5b slice 3 test scene (Godot side): textured rectangles, as the game draws them
## (`draw_texture_rect`, `draw_texture_rect_region`, with a modulate colour and a `draw_set_transform` scale).
##
## Static. Draws the three menu-backdrop layers the way `animated_menu_backdrop.gd` does, then a speech
## frame whole, tinted, in a region and mirrored. The Unity twin (`TexturesParityScene`) must match.
extends Node2D

const LAYER := "res://assets/images/menu_backdrops/"
const FRAME := "res://assets/textures/cyber_speech_frame.png"


var _base: Texture2D
var _structure: Texture2D
var _lights: Texture2D
var _frame: Texture2D


## Adds the camera at the origin so the screen centre is the origin.
func _ready() -> void:
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	_base = load(LAYER + "city_base.png")
	_structure = load(LAYER + "city_structure.png")
	_lights = load(LAYER + "city_lights.png")
	_frame = load(FRAME)
	queue_redraw()


## Draws the layers and the frame variants in a fixed layout.
func _draw() -> void:
	var base: Texture2D = _base
	var structure: Texture2D = _structure
	var lights: Texture2D = _lights
	var frame: Texture2D = _frame
	draw_rect(Rect2(-960, -540, 1920, 1080), Color8(7, 13, 23))
	var cover := 1.025
	draw_set_transform(Vector2(-960, -540) + (Vector2(1920, 1080) - Vector2(1920, 1080) * cover) * 0.5, 0.0, Vector2.ONE * cover)
	var bounds := Rect2(Vector2.ZERO, Vector2(1920, 1080))
	draw_texture_rect(base, bounds, false)
	bounds.position = Vector2(5.5, -2.25)
	draw_texture_rect(structure, bounds, false)
	draw_texture_rect(lights, bounds, false, Color(1, 1, 1, 0.9))
	draw_set_transform(Vector2.ZERO)

	draw_texture_rect(frame, Rect2(-900, -500, 256, 160), false)
	draw_texture_rect(frame, Rect2(-620, -500, 200, 200), false, Color(1, 0.6, 0.3, 0.8))
	draw_texture_rect_region(frame, Rect2(-380, -500, 160, 100), Rect2(40, 30, 240, 150))
	draw_texture_rect(frame, Rect2(-180, -340, -256, 160), false)
	draw_texture_rect(frame, Rect2(100, -500, 256, -160), false)
