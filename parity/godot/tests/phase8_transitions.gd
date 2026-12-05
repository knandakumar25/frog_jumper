extends Control
## Samples the production deployment and pause scenes without narration or gameplay dependencies.

const DEPLOYMENT := preload("res://scenes/main_menu/deployment_cutscene.tscn")
const PAUSE := preload("res://scenes/gameplay/pause_menu.tscn")
const CUES := [0.0, 1.0, 9.5, 12.0, 22.0, 26.9, 29.0, 34.0, 39.0]
var _deployment: Control
var _pause: Control
var _tick := -1
var _skips := 0

## Creates the original cinematic while preventing automatic progression.
func _ready() -> void:
	_deployment = DEPLOYMENT.instantiate()
	_deployment.set("narration_path", "")
	_deployment.set("transition_to_briefing", false)
	_deployment.connect("completed", _count_skip)
	add_child(_deployment)
	_deployment.set_process(false)

## Samples fixed authored cue boundaries, then opens and closes the actual pause overlay.
func _physics_process(_delta: float) -> void:
	_tick += 1
	if _tick == 0:
		# Sample after the SubViewportContainer lays out its viewport.
		_deployment.call("seek_visuals", 0.0)
	elif _tick <= 17 and _tick % 2 == 1:
		_deployment.call("seek_visuals", CUES[_tick >> 1])
		var shot: Label = _deployment.get_node("UI/ShotLabel")
		var subtitle: Label = _deployment.get_node("UI/SubtitlePanel/Subtitle")
		_mark("deployment", shot.text, subtitle.text)
	elif _tick == 19:
		_deployment.call("finish")
		_deployment.call("finish")
		assert(_skips == 1)
		_deployment.hide()
		_pause = PAUSE.instantiate()
		add_child(_pause)
		_pause.call("pause")
		_mark("pause", "paused", "")
	elif _tick == 21:
		_pause.call("resume")
		_pause.hide()
		_mark("pause", "resumed", "")

## Records the production skip signal so fixture checks cover idempotence.
func _count_skip() -> void:
	_skips += 1

## Emits an engine-independent state marker for each sampled frame.
func _mark(screen: String, state: String, subtitle: String) -> void:
	get_tree().call_group("parity_recorder", "scene_event",
		{"type": "query", "screen": screen, "state": state, "subtitle": subtitle})
