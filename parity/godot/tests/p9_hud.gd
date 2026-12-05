extends Control
## Captures CyberCombatHud, CyberVictoryScorecard, and CyberDialogueBubble in deterministic states.

const HUD_SCENE := preload("res://scenes/gameplay/cyber_combat_hud.tscn")
const SCORECARD_SCENE := preload("res://scenes/ui/cyber_victory_scorecard.tscn")
const BUBBLE_SCENE := preload("res://scenes/ui/CyberDialogueBubble.tscn")

var _frame := -1
var _view: Node

func _ready() -> void:
	Global.set_control_prompt_visible(false)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		1:
			_mount(HUD_SCENE)
		2:
			_mark("cyber_combat_hud", true)
		5:
			var card := _mount(SCORECARD_SCENE)
			card.call("ShowScorecard", 140, 3, "KAITO KUROGANE // CYBER SHOGUN")
		6:
			var rank := _view.get_node("RootPanel/MainVBox/RankPanel/RankLabel") as Label
			_mark("cyber_victory_scorecard", rank.text)
		9:
			var bubble := _mount(BUBBLE_SCENE)
			bubble.call("SetDialogueLine", "LINK ESTABLISHED", "AXIOM-7")
			bubble.call("CompleteTyping")
		10:
			_mark("CyberDialogueBubble", true)

func _mount(scene: PackedScene) -> Node:
	if is_instance_valid(_view):
		remove_child(_view)
		_view.queue_free()
	_view = scene.instantiate()
	add_child(_view)
	_view.set_process(false)
	Global.set_control_prompt_visible(false)
	return _view

func _mark(screen: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": screen, "value": value,
	})
