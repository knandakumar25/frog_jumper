## Keeps the reference leaderboard layout and only replaces the asynchronous public request.
extends "res://scripts/main_menu/leaderboard.gd"

var response := ""
var available := true

## Invokes the reference response handler with a deterministic successful response or transport failure.
func _ready() -> void:
	Global.stop_menu_music()
	add_row(tr("Player"), tr("Best Score"), true)
	var request := HTTPRequest.new()
	add_child(request)
	var result := HTTPRequest.RESULT_SUCCESS if available else HTTPRequest.RESULT_CANT_CONNECT
	_on_scores_received(result, 200 if available else 0, PackedStringArray(),
		response.to_utf8_buffer(), request)
