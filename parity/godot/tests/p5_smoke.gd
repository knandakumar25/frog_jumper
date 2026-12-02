## Phase 5.0 smoke test for the parity harness (Godot side).
##
## Proves the tooling, not a Godot feature: two Godot recordings of this scene must be identical
## (repeatability), and the Unity twin (`SmokeParityScene` in Tests/PlayMode/Parity) must match it
## within the harness tolerances. Every moving value is a closed-form function of the tick number,
## not an accumulation, so both engines compute exactly the same numbers.
##
## Tree (the order matters: it is the draw order and the trace order):
##   P5Smoke (Node2D, draws the dark panel)
##     Marker   plain Node2D drawing a rectangle under the probe's path (tree-order drawing)
##     Camera   Camera2D at the origin
##     Probe    Area2D moving right 10 px per tick, drawing an orange square
##     Spinner  Area2D, not drawn: rotation and scale change every tick (trace only)
##     Blinker  Area2D drawing a green square; hidden from tick 60 on (visibility in the trace)
extends Node2D

const PANEL := Rect2(-900, -500, 1800, 1000)
const PANEL_COLOR := Color8(20, 24, 40)

var _tick := 0
var _probe: Area2D
var _spinner: Area2D
var _blinker: Area2D


## Builds the tree.
func _ready() -> void:
	_add_rect_node(self, "Marker", Rect2(-100, -100, 200, 200), Color8(60, 90, 160))
	var cam := Camera2D.new()
	cam.name = "Camera"
	add_child(cam)
	cam.make_current()
	_probe = _make_area("Probe", Rect2(-50, -50, 100, 100), Color8(255, 153, 51))
	_spinner = _make_area("Spinner", Rect2(), Color8(0, 0, 0))
	_blinker = _make_area("Blinker", Rect2(-30, -30, 60, 60), Color8(51, 204, 102))
	_blinker.position = Vector2(300, 200)


## Draws the dark panel behind everything.
func _draw() -> void:
	draw_rect(PANEL, PANEL_COLOR)


## Moves everything as a function of the tick number (the recorder's tick f is this `_tick`).
func _physics_process(_delta: float) -> void:
	_probe.position = Vector2(-800 + 10 * _tick, 0)
	_spinner.rotation = 0.01 * _tick
	_spinner.scale = Vector2.ONE * (1.0 + 0.005 * _tick)
	_blinker.visible = _tick < 60
	_tick += 1


## An Area2D (a tracked node type) with an `Art` child that draws `rect` in `color`.
func _make_area(node_name: String, rect: Rect2, color: Color) -> Area2D:
	var area := Area2D.new()
	area.name = node_name
	add_child(area)
	if rect.size != Vector2.ZERO:
		_add_rect_node(area, "Art", rect, color)
	return area


## Adds a child node that draws one rectangle.
func _add_rect_node(parent: Node, node_name: String, rect: Rect2, color: Color) -> void:
	var node := Node2D.new()
	node.set_script(load("res://tools/parity/tests/p5_smoke_rect.gd"))
	node.name = node_name
	node.set("rect", rect)
	node.set("color", color)
	parent.add_child(node)
