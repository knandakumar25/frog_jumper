extends Control
## Captures six native front-end presentations at controlled states.

const HOME := preload("res://scenes/main_menu/game_home.tscn")
const MISSIONS := preload("res://scenes/main_menu/level_selection.tscn")
const UPGRADES := preload("res://scenes/main_menu/operative_upgrade_screen.tscn")
const FALLING := preload("res://scenes/main_menu/falling_character.tscn")
const BRIEFING := preload("res://scenes/main_menu/story_intro.tscn")
const LOADING := preload("res://scenes/main_menu/loading_screen.tscn")
const LOADING_CONTENT := "CenterContainer/MainPanel/VBoxContainer/"

var _frame := -1
var _screen: Node

func _ready() -> void:
	Global.unlocked_levels = 1
	Global.set_control_prompt_visible(false)

func _physics_process(_delta: float) -> void:
	_frame += 1
	match _frame:
		1:
			_mount(HOME)
			_screen.get_node("FadeOverlay").hide()
		2:
			var logo := _screen.get_node("CenterContainer/VBoxContainer/TitleLogo") as TextureRect
			_mark("game_home", logo.texture != null)
		5:
			_mount(MISSIONS)
		6:
			var last := _screen.get_node("MainLayout/SectorGrid/Sector12/VBox/Level12") as Button
			_mark("level_selection", last.disabled)
		9:
			_mount(UPGRADES)
			_screen.call("OpenForOperative", "Cyber Shogun")
		10:
			var badge := _screen.get_node("MainVBox/TopCard/VBox/LevelRow/LevelBadge") as Label
			_mark("operative_upgrade_screen", badge.text)
		13:
			var actor := _mount(FALLING) as AnimatedSprite2D
			actor.pause()
			actor.set_frame_and_progress(0, 0.0)
			actor.position = Vector2(960, 300)
			actor.rotation = 0.4
		14:
			var actor := _screen as AnimatedSprite2D
			_mark("falling_character", actor.sprite_frames.get_frame_count("idle") > 0)
		17:
			_mount(BRIEFING)
			_screen.get_node("HBoxContainer/CyberDialogueBubble").set_process(false)
			_screen.get_node("ContinueButton").emit_signal("pressed")
		18:
			var button := _screen.get_node("ContinueButton") as Button
			_mark("story_intro", button.visible)
		21:
			var loading := LOADING.instantiate()
			# The title is already cached. Stop before polling or handing off to it.
			loading.set("TargetScenePath", HOME.resource_path)
			_show(loading)
			_screen.get_node("FadeOverlay").hide()
			_screen.get_node(LOADING_CONTENT + "SpinnerContainer").set_process(false)
		22:
			var status := _screen.get_node(LOADING_CONTENT + "StatusLabel") as Label
			_mark("loading_screen", status.text)

## Removes the previous scene and its environment before binding the next screen.
func _mount(scene: PackedScene) -> Node:
	var screen := scene.instantiate()
	_show(screen)
	return screen

func _show(screen: Node) -> void:
	if is_instance_valid(_screen):
		remove_child(_screen)
		_screen.queue_free()
	_screen = screen
	add_child(screen)
	screen.set_process(false)
	Global.set_control_prompt_visible(false)

func _mark(route: String, value: Variant) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": route, "value": value,
	})
