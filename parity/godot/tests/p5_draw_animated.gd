## Phase 5b slice 6 test scene (Godot side): `AnimatedSprite2D` nodes, as the game builds them.
##
## Eight cyber_shogun sprites in two rows, all started in `_ready` like the game does. Row A: a looping idle, a looping
## run, a one-shot blade dash (56 fps, ends on its last frame) and a one-shot sword attack. Row B: a run at speed_scale
## 0.5, a run played backwards, a paused frame (`frame` set by hand, flipped and modulated) and a one-shot karate attack
## with `centered` off and an offset. The recorder traces `anim`, `fr` and `playing` every frame, so the frame timing is
## compared exactly, and screenshots show the drawing. The Unity twin (`AnimatedParityScene`) must match.
extends Node2D

const FRAMES := "res://assets/characters/rendered/cyber_shogun.tres"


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

	var frames: SpriteFrames = load(FRAMES)

	var a1 := _anim(frames, Vector2(-690, -200), "A1")
	a1.play("idle")
	var a2 := _anim(frames, Vector2(-230, -200), "A2")
	a2.play("running")
	var a3 := _anim(frames, Vector2(230, -200), "A3")
	a3.play("blade_dash")
	var a4 := _anim(frames, Vector2(690, -200), "A4")
	a4.play("sword_attack")

	var b1 := _anim(frames, Vector2(-690, 200), "B1")
	b1.speed_scale = 0.5
	b1.play("running")
	var b2 := _anim(frames, Vector2(-230, 200), "B2")
	b2.play_backwards("running")
	var b3 := _anim(frames, Vector2(230, 200), "B3")
	b3.animation = "falling"
	b3.frame = 3
	b3.flip_h = true
	b3.modulate = Color(1.0, 0.6, 0.6, 0.8)
	var b4 := _anim(frames, Vector2(690, 200), "B4")
	b4.centered = false
	b4.offset = Vector2(-60, -90)
	b4.play("karate_attack")


## Adds an `AnimatedSprite2D` with the shogun frames at `pos` under the name `node_name`, scaled so a 256 px frame is about 180 px.
func _anim(frames: SpriteFrames, pos: Vector2, node_name: String) -> AnimatedSprite2D:
	var s := AnimatedSprite2D.new()
	s.name = node_name
	s.sprite_frames = frames
	s.position = pos
	s.scale = Vector2(0.7, 0.7)
	add_child(s)
	return s
