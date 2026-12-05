## Captures the reference menu's local presentation without contacting Clerk or the accounts API.
extends Control

const MENU := preload("res://scenes/main_menu/main_menu.tscn")
const SETTINGS := "SettingsPopup/VBoxContainer/AudioOptions/VBoxContainer/"
const SESSIONS := "ContinuePopup/VBoxContainer/ScrollContainer/SessionsContainer"

var _menu: Control
var _frame := -1

## Mounts the authored menu, isolates saves, and fixes the backdrop's animation clock.
func _ready() -> void:
	get_node("/root/SessionManager").call("UseInMemoryStoreForTests")
	get_node("/root/SessionManager").call("create_new_session", "Cyber Shogun")
	_menu = MENU.instantiate() as Control
	add_child(_menu)
	_menu.get_node("AnimatedBackdrop").set("motion_enabled", false)

## Visits guest, synthetic browser and account responses, confirmations, and both settings lists.
func _physics_process(_delta: float) -> void:
	_frame += 1
	if _frame == 1:
		_state("guest")
	elif _frame == 3:
		_browser_waiting(true)
		_state("browser_waiting")
	elif _frame == 5:
		_browser_waiting(false)
		_show_fixture_profile()
		(_menu.get_node("ButtonContainer/SignInHint") as Label).text = "Loading your saves… If this takes long, check your connection."
		_state("account_loading")
	elif _frame == 7:
		_enable_campaign_controls()
		_menu.get_node("MenuSessionUI").call("OpenNewGame")
		_state("new_game")
	elif _frame == 21:
		_menu.call("CloseAllPopups")
		_menu.get_node("MenuSessionUI").call("OpenContinue")
		var campaign := _menu.get_node(SESSIONS).get_child(2).get_child(0)
		campaign.set("SubText", "Level 1   |   Score 0   |   2157-01-01 00:00")
		_state("continue")
	elif _frame == 35:
		_menu.get_node(SESSIONS).get_child(2).get_child(1).emit_signal("Pressed")
		_state("delete")
	elif _frame == 49:
		var message := _menu.get_node("ConfirmPopup/VBoxContainer/ConfirmLabel") as Label
		message.text += "\nThe save service could not be reached."
		_state("save_failed")
	elif _frame == 51:
		_menu.call("_on_confirm_no_pressed")
		_menu.get_node(SESSIONS).get_child(0).get_child(0).emit_signal("Pressed")
		_state("purge")
	elif _frame == 65:
		_menu.call("_on_settings_pressed")
	elif _frame == 66:
		_open_dropdown("LanguageDropdown")
		_state("language")
	elif _frame == 69:
		_menu.get_node(SETTINGS + "LanguageDropdown").call("ClosePopup")
		_open_dropdown("DisplayDropdown")
		_state("display")

## Supplies the browser waiting controls with fake status, preserving the reference's widget layout.
func _browser_waiting(waiting: bool) -> void:
	var browser := _menu.get_node("ProfileContainer/BrowserSignInUI") as VBoxContainer
	for child in browser.get_child(0).get_children():
		(child as Button).disabled = waiting
	(browser.get_child(1) as Label).text = tr("AUTH_WAITING") if waiting else ""
	for child in browser.get_child(2).get_children():
		(child as Button).visible = waiting
	if waiting:
		(browser.get_child(2).get_child(1) as Button).grab_focus()

## Supplies a visible identity to the dynamically constructed profile widgets.
func _show_fixture_profile() -> void:
	var inner := _menu.get_node("ProfileContainer/ProfileFrame").get_child(0)
	var account := inner.get_child(1) as Control
	var username := account.get_child(1).get_child(1) as Label
	username.text = "parity-operative"
	account.show()
	(inner.get_child(2) as Control).hide()
	(_menu.get_node("ProfileContainer/BrowserSignInUI") as Control).hide()

## Supplies an account-ready gate for visual fixtures without a live account.
func _enable_campaign_controls() -> void:
	_menu.get_node("ButtonContainer/Play").set("IsDisabled", false)
	_menu.get_node("ButtonContainer/Roster").set("IsDisabled", false)
	(_menu.get_node("ButtonContainer/ContinueButton") as Control).show()
	(_menu.get_node("ButtonContainer/SignInHint") as Control).hide()

## Opens a reference settings list through its real pointer handler.
func _open_dropdown(name: String) -> void:
	var dropdown := _menu.get_node(SETTINGS + name) as Control
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = dropdown.get_global_rect().get_center()
	get_viewport().push_input(click, true)

## Records one stable semantic state alongside the following screenshot.
func _state(state: String) -> void:
	get_tree().call_group("parity_recorder", "scene_event", {"type": "query", "screen": "main_menu", "state": state})

## Releases the fixture's replacement store after the scene finishes.
func _exit_tree() -> void:
	var sessions := get_node_or_null("/root/SessionManager")
	if sessions != null:
		sessions.call("UseServiceStore")
