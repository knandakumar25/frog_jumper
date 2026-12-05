## Records all six operative previews and three public-board states through the shipped scene scripts.
extends Control

const ROSTER := preload("res://scenes/main_menu/character_selection.tscn")
const BOARD := preload("res://scenes/main_menu/leaderboard.tscn")
const BOARD_FIXTURE := preload("res://tools/parity/tests/p8_leaderboard_fixture.gd")
const OPERATIVES := ["CyberShogun", "Oceanus", "SuryaPrime", "MirageBlade", "ApexTitan", "Phoenicia"]
const GRID := "MainLayout/LeftListPanel/VBox/CharacterGrid/"
const POPULATED := '[{"rank":1,"username":"Fixture One","score":43210},{"rank":2,"username":"Fixture Two","score":1200}]'

var _frame := -1
var _screen: Control

## Mounts the real roster with a deterministic starter roster and freezes wall-clock decorations.
func _ready() -> void:
	Global.unlocked_levels = 1
	Global.selected_character = "Cyber Shogun"
	_screen = ROSTER.instantiate() as Control
	add_child(_screen)
	_screen.get_node("AnimatedBackdrop").set("motion_enabled", false)
	_screen.get_node("MainLayout/RightShowcasePanel/VBox/ShogunArtStudy/ArtPreview").set_process(false)

## Visits each roster focus target, then captures populated, empty and unavailable board results.
func _physics_process(_delta: float) -> void:
	_frame += 1
	if _frame >= 1 and _frame <= 11 and _frame % 2 != 0:
		var button := _screen.get_node(GRID + OPERATIVES[(_frame - 1) >> 1]) as Button
		button.grab_focus()
		_emit_state("roster", String(get_viewport().gui_get_focus_owner().name))
	elif _frame == 13:
		_show_board("populated", POPULATED, true)
	elif _frame == 15:
		_show_board("empty", "[]", true)
	elif _frame == 17:
		_show_board("unavailable", "", false)

## Replaces the current view with a fresh board using the reference's row builder and fixture transport.
func _show_board(state: String, response: String, available: bool) -> void:
	_screen.hide()
	_screen.queue_free()
	_screen = BOARD.instantiate() as Control
	_screen.set_script(BOARD_FIXTURE)
	_screen.set("response", response)
	_screen.set("available", available)
	add_child(_screen)
	(_screen.get_node("VBoxContainer/BackButton") as Button).grab_focus()
	_emit_state("leaderboard", state)

## Emits a stable semantic state marker alongside the image captured by ParityRecorder.
func _emit_state(screen: String, state: String) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {
		"type": "query", "screen": screen, "state": state,
	})
