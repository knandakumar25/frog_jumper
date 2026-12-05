extends SceneTree
## Captures reference input and text after the production autoloads initialize.
## Run with --headless --path <Godot reference> --script <absolute script> -- <absolute output>.

## Waits until the runtime action defaults and translation imports have been registered.
func _initialize() -> void:
	call_deferred("_capture")

## Writes native input metadata and every localized key, alias, and subtitle value.
func _capture() -> void:
	var actions := {}
	for action in InputMap.get_actions():
		var events := []
		for event in InputMap.action_get_events(action):
			var record := {"device": event.device}
			if event is InputEventKey:
				record.merge({"kind": "key", "physical": event.physical_keycode,
					"keycode": event.keycode, "name": OS.get_keycode_string(event.physical_keycode if event.physical_keycode else event.keycode),
					"shift": event.shift_pressed, "ctrl": event.ctrl_pressed,
					"alt": event.alt_pressed, "meta": event.meta_pressed,
					"command_or_control": event.command_or_control_autoremap, "location": event.location})
			elif event is InputEventJoypadButton:
				record.merge({"kind": "button", "code": event.button_index})
			elif event is InputEventJoypadMotion:
				record.merge({"kind": "axis", "code": event.axis, "direction": event.axis_value})
			elif event is InputEventMouseButton:
				record.merge({"kind": "mouse", "code": event.button_index, "shift": event.shift_pressed,
					"ctrl": event.ctrl_pressed, "alt": event.alt_pressed, "meta": event.meta_pressed})
			else:
				push_error("Unhandled input event: " + str(event))
				quit(1)
				return
			events.append(record)
		actions[action] = {"deadzone": snappedf(InputMap.action_get_deadzone(action), 0.01), "bindings": events}

	var folder := "res://assets/translations/"
	var keys := {}
	for file in ["Translations - Sheet1.csv", "InputPrompts.csv"]:
		var csv := FileAccess.open(folder + file, FileAccess.READ)
		csv.get_csv_line()
		while not csv.eof_reached():
			var row := csv.get_csv_line()
			if not row.is_empty() and not row[0].is_empty():
				keys[row[0]] = true
	var aliases: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder + "source_aliases.json"))
	for key in aliases:
		keys[key] = true
	var bindings: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder + "subtitle_bindings.json"))
	var coverage: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://docs/voice-coverage/coverage.json"))
	var fallbacks := {}
	for row in coverage.get("entries", coverage.get("cues", [])):
		fallbacks[row.id] = row.get("display_text", row.get("text", ""))

	var languages := {}
	for locale in ["en", "es", "fr", "pt_BR", "de", "it", "pl", "ar", "tr", "ja", "ko", "zh_CN", "he", "zh_TW", "id", "vi", "th"]:
		TranslationServer.set_locale(locale)
		var strings := {}
		for key in keys:
			strings[key] = TranslationServer.translate(key)
		var subtitles := {}
		for cue in bindings:
			var key: String = bindings[cue]
			var value := TranslationServer.translate(key)
			var fallback: String = fallbacks.get(cue, "")
			subtitles[cue] = value if value != key and not value.strip_edges().is_empty() else TranslationServer.translate(fallback)
		languages[locale] = {"strings": strings, "subtitles": subtitles}
	var output := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	output.store_string(JSON.stringify({"actions": actions, "cue_bindings": bindings,
		"cue_fallbacks": fallbacks, "languages": languages}, "\t"))
	output.close()
	quit()
