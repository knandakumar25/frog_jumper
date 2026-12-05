## Parity recorder for the Godot reference game (Axiom Force Unity conversion, Phase 1).
##
## Purpose: record "golden" data from the Godot build so the Unity rebuild can be compared
## against it frame by frame. It is copied into `frog_jumper/tools/parity/` only while a
## recording runs (see `parity/tools/Invoke-GodotCapture.ps1`) and is registered as an
## autoload through a temporary `override.cfg`, so the reference `project.godot` never changes.
##
## Inputs (user command-line arguments after `--`):
##   --parity-job=<absolute path to a job JSON>   what to load, how long, which frames to shoot
##   --parity-out=<absolute output folder>         where trace, events, frames and meta go
##   --parity-size=<WxH>                           the window size the run was started with
## Without --parity-job the node does nothing, so a stray copy can never affect normal play.
##
## Outputs in the output folder:
##   trace.jsonl   one line per physics tick: tracked nodes' position, velocity, animation, frame,
##                 visibility and health (if the node exposes one)
##   events.jsonl  sound start/stop, scene changes, pause changes and captured log lines
##   frames/NNNNNN.png  root viewport screenshots at the frames the job lists
##   meta.json     engine version, seed, fps, window and viewport size, frame count, result
##
## Determinism: the global RNG is seeded with the job's seed immediately before the target scene
## is instanced, and the run is expected to use `--fixed-fps 60`. Wall-clock driven visuals
## (Time.get_ticks_msec in the game code) cannot be pinned and are listed in PARITY_HARNESS.md.
extends Node

const STAGE_SCRIPT := "res://tools/parity/ParityStage.gd"
## Property names checked (in order) to report a node's health, if it has any.
const HEALTH_NAMES := ["Health", "CurrentHealth", "health", "current_health", "Hp", "HP"]

var _job: Dictionary = {}
var _out_dir := ""
var _requested_size := Vector2i.ZERO
var _active := false
var _frame := -1                 ## physics ticks since the target scene was added
var _total_frames := 0
var _exact_ticks := false
var _shots := {}                 ## frame number -> true, for screenshots still to take
var _pending_shots := 0          ## screenshots waiting for frame_post_draw
var _stop_on_scene_change := false  ## end the run when the target scene hands over (cutscenes)
var _target_scene_path := ""
var _particle_count := 0         ## emitters seeded so far
var _timeline: Array = []        ## input steps sorted by frame
var _timeline_index := 0
var _trace_lines := PackedStringArray()
var _event_lines := PackedStringArray()
var _audio_state := {}           ## instance id -> {"playing": bool, "pos": float}
var _last_scene_path := ""
var _last_paused := false
var _errors := PackedStringArray()
var _finished := false
var _logger: Object = null


## Reads the command line; stays inert unless a job is given.
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	add_to_group("parity_recorder")  # test scenes log events with get_tree().call_group("parity_recorder", "scene_event", {...})
	# Run after every game node in the same tick, so traces show the tick's final state.
	process_physics_priority = 100000
	process_priority = 100000
	var args := _parse_args(OS.get_cmdline_user_args())
	if not args.has("parity-job"):
		set_physics_process(false)
		set_process(false)
		return
	_out_dir = args.get("parity-out", "")
	if args.has("parity-size"):
		var parts: PackedStringArray = String(args["parity-size"]).split("x")
		if parts.size() == 2:
			_requested_size = Vector2i(int(parts[0]), int(parts[1]))
	var text := FileAccess.get_file_as_string(args["parity-job"])
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY or _out_dir == "":
		push_error("ParityRecorder: unreadable job %s" % args["parity-job"])
		get_tree().quit(2)
		return
	_job = parsed
	DirAccess.make_dir_recursive_absolute(_out_dir.path_join("frames"))
	_total_frames = int(_job.get("frames", 300))
	_exact_ticks = bool(_job.get("exact_ticks", false))
	# Optional shorter length per resolution ("frames_by_size": {"2400x1080": 1200}).
	var frames_by_size: Dictionary = _job.get("frames_by_size", {})
	var run_size := "%dx%d" % [_requested_size.x, _requested_size.y]
	if frames_by_size.has(run_size):
		_total_frames = int(frames_by_size[run_size])
	# Regular screenshots: "screenshot_every" frames, optionally overridden per resolution
	# ("screenshot_every_by_size": {"2400x1080": 120}), plus the always-taken last frame.
	var every := int(_job.get("screenshot_every", 0))
	var by_size: Dictionary = _job.get("screenshot_every_by_size", {})
	var size_key := "%dx%d" % [_requested_size.x, _requested_size.y]
	if by_size.has(size_key):
		every = int(by_size[size_key])
	if every > 0:
		for f in range(0, _total_frames, every):
			_shots[f] = true
		_shots[_total_frames - 1] = true
	_stop_on_scene_change = bool(_job.get("stop_on_scene_change", false))
	for f in _job.get("screenshots", []):
		# Shots past the last recorded tick could never be taken, so they are rejected up front.
		if int(f) < _total_frames:
			_shots[int(f)] = true
		else:
			_errors.append("screenshot frame %d is not below frames %d" % [int(f), _total_frames])
	_timeline = _job.get("timeline_steps", [])
	_timeline.sort_custom(func(a, b): return int(a["frame"]) < int(b["frame"]))
	_install_logger()
	# Particle emitters draw from their own random generator, not the global one, so each new
	# emitter is given a fixed seed in the order it enters the tree. The seeds are logged so the
	# Unity port can give the same emitter the same seed.
	get_tree().node_added.connect(_on_node_added)
	# Defer so every other autoload has finished _ready before the target scene appears.
	_start_scene.call_deferred()


## Gives every CPU/GPU particle emitter a fixed seed (1157 + order of appearance) and restarts
## it, so its random spread is the same in every run. Emitters added before the target scene
## (autoload decorations) are seeded too.
func _on_node_added(node: Node) -> void:
	if not (node is CPUParticles2D or node is GPUParticles2D):
		return
	if not ("use_fixed_seed" in node):
		return
	var s := 1157 + _particle_count
	_particle_count += 1
	node.use_fixed_seed = true
	node.seed = s
	_event({"type": "particle_seed", "path": String(node.name), "seed": s})


## Turns ["--a=b", "--c"] into {"a": "b", "c": ""}.
func _parse_args(raw: PackedStringArray) -> Dictionary:
	var result := {}
	for a in raw:
		if not a.begins_with("--"):
			continue
		var body := a.substr(2)
		var eq := body.find("=")
		if eq < 0:
			result[body] = ""
		else:
			result[body.substr(0, eq)] = body.substr(eq + 1)
	return result


## Captures engine log lines (print, push_error, push_warning) into the event log when the
## engine offers the Logger API (Godot 4.5+). Older engines simply skip this.
func _install_logger() -> void:
	if not ClassDB.class_exists("Logger"):
		return
	var script := GDScript.new()
	script.source_code = """extends Logger
var sink: Callable
func _log_message(message: String, error: bool) -> void:
	sink.call("error" if error else "info", message)
func _log_error(function: String, file: String, line: int, code: String, rationale: String, editor_notify: bool, error_type: int, script_backtrace: Array) -> void:
	sink.call("error", "%s:%d %s %s" % [file, line, code, rationale])
"""
	if script.reload() != OK:
		return
	_logger = script.new()
	_logger.sink = _on_log
	OS.add_logger(_logger)


## Logger sink: buffers log lines with the current frame number.
func _on_log(level: String, message: String) -> void:
	if _finished:
		return
	_event({"type": "log", "level": level, "text": message.strip_edges()})


## Forces the window to the requested recording size. global.gd maximizes the window at start-up
## (and again when the signed-out defaults load), which would make the size depend on the
## monitor; a borderless window at (0, 0) lets sizes wider than the desktop (2400x1080) be used.
## Returns true when the window had to be changed.
func _enforce_window() -> bool:
	if _requested_size == Vector2i.ZERO:
		return false
	if DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_WINDOWED \
			and DisplayServer.window_get_size() == _requested_size:
		return false
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_BORDERLESS, true)
	DisplayServer.window_set_position(Vector2i.ZERO)
	DisplayServer.window_set_size(_requested_size)
	return true


## Seeds the RNG and replaces the blank main scene with the job's scene (or a stage around it).
func _start_scene() -> void:
	_enforce_window()
	# Let the window resize settle (two frames) before the recorded scene starts.
	await get_tree().process_frame
	await get_tree().process_frame
	seed(int(_job.get("seed", 1157)))
	var packed := load(String(_job["scene"])) as PackedScene
	if packed == null:
		_errors.append("scene failed to load: %s" % _job["scene"])
		_finish(3)
		return
	var root: Node
	if String(_job.get("mode", "scene")) == "stage":
		root = load(STAGE_SCRIPT).new()
		root.name = "ParityStage"
		root.set("target", packed)
	else:
		root = packed.instantiate()
	var tree := get_tree()
	var old := tree.current_scene
	tree.root.add_child(root)
	tree.current_scene = root
	if old != null and old != root:
		old.queue_free()
	_frame = 0
	_active = true


## Applies due input steps, then records the tick (runs after all game physics this tick).
func _physics_process(_delta: float) -> void:
	if not _active or _finished:
		return
	if _exact_ticks and _frame >= _total_frames:
		return
	_apply_timeline()
	_record_trace()
	_record_audio()
	_record_scene_state()
	_frame += 1


## Screenshots are taken in the idle step, after the frame for the current tick has been drawn.
func _process(_delta: float) -> void:
	if not _active or _finished:
		return
	if _enforce_window():
		_event({"type": "window_reset", "size": [_requested_size.x, _requested_size.y]})
	var shot_frame := _frame - 1  # the tick just completed by _physics_process
	if _frame >= _total_frames and _shots.is_empty() and _pending_shots == 0:
		_finish(0)
		return
	if _shots.has(shot_frame):
		_shots.erase(shot_frame)
		_pending_shots += 1
		await RenderingServer.frame_post_draw
		_save_frame(shot_frame)
		_pending_shots -= 1


## Sends each due timeline step as an InputEventAction, so both polled input and GUI focus react.
func _apply_timeline() -> void:
	while _timeline_index < _timeline.size() and int(_timeline[_timeline_index]["frame"]) <= _frame:
		var step: Dictionary = _timeline[_timeline_index]
		_timeline_index += 1
		var action := String(step["action"])
		if not InputMap.has_action(action):
			_errors.append("frame %d: unknown action %s" % [_frame, action])
			continue
		var ev := InputEventAction.new()
		ev.action = action
		ev.pressed = bool(step.get("pressed", true))
		ev.strength = float(step.get("strength", 1.0)) if ev.pressed else 0.0
		Input.parse_input_event(ev)
		_event({"type": "input", "action": action, "pressed": ev.pressed})


## Writes one trace line holding every tracked node's state for this tick.
func _record_trace() -> void:
	var nodes := []
	_collect(get_tree().current_scene, nodes)
	_trace_lines.append(JSON.stringify({"f": _frame, "n": nodes}))


## Walks the scene tree depth first (stable order) and adds tracked node types to `out`.
func _collect(node: Node, out: Array) -> void:
	if node == null:
		return
	var entry := {}
	if node is CharacterBody2D:
		entry = _node2d(node)
		entry["vel"] = _v(node.velocity)
		entry["floor"] = node.is_on_floor()
		entry["wall"] = node.is_on_wall()
	elif node is Area2D or node is Camera2D:
		entry = _node2d(node)
		if node is Camera2D:
			entry["cam"] = node.is_current()
			entry["zoom"] = _v(node.zoom)
			entry["center"] = _v(node.get_screen_center_position())
	elif node is AnimatedSprite2D:
		entry = _node2d(node)
		entry["anim"] = String(node.animation)
		entry["fr"] = node.frame
		entry["playing"] = node.is_playing()
	elif node is CanvasLayer:
		entry = {"t": "CanvasLayer", "layer": node.layer, "vis": node.visible}
	if not entry.is_empty():
		entry["p"] = String(get_tree().current_scene.get_path_to(node)) if get_tree().current_scene else String(node.get_path())
		for hn in HEALTH_NAMES:
			var hv = node.get(hn)
			if hv != null and (typeof(hv) == TYPE_INT or typeof(hv) == TYPE_FLOAT):
				entry["hp"] = hv
				break
		out.append(entry)
	for child in node.get_children():
		_collect(child, out)


## Common Node2D fields: type, global position (rounded to 1/1000 px), rotation, scale, visibility.
func _node2d(n: Node2D) -> Dictionary:
	return {"t": n.get_class(), "pos": _v(n.global_position), "rot": snappedf(n.global_rotation, 0.0001),
		"scl": _v(n.global_scale), "vis": n.is_visible_in_tree()}


## Vector2 -> [x, y] rounded to 0.001, so JSON stays small and stable.
func _v(v: Vector2) -> Array:
	return [snappedf(v.x, 0.001), snappedf(v.y, 0.001)]


## Logs audio starts and stops (and restarts of an already playing player).
func _record_audio() -> void:
	var players := []
	_collect_audio(get_tree().root, players)
	var seen := {}
	for p in players:
		var id: int = p.get_instance_id()
		seen[id] = true
		var playing: bool = p.playing
		var pos: float = p.get_playback_position() if playing else 0.0
		var prev = _audio_state.get(id, {"playing": false, "pos": 0.0})
		var restarted: bool = playing and prev["playing"] and pos + 0.05 < float(prev["pos"])
		if (playing and not prev["playing"]) or restarted:
			_event({"type": "audio_start", "path": _audio_path(p), "clip": p.stream.resource_path if p.stream else "",
				"bus": String(p.bus), "db": snappedf(p.volume_db, 0.01), "pitch": snappedf(p.pitch_scale, 0.0001)})
		elif not playing and prev["playing"]:
			_event({"type": "audio_stop", "path": _audio_path(p)})
		_audio_state[id] = {"playing": playing, "pos": pos}
	for id in _audio_state.keys():
		if not seen.has(id):
			_audio_state.erase(id)


## Finds every AudioStreamPlayer / AudioStreamPlayer2D, including autoload ones.
func _collect_audio(node: Node, out: Array) -> void:
	if node is AudioStreamPlayer or node is AudioStreamPlayer2D:
		out.append(node)
	for child in node.get_children():
		_collect_audio(child, out)


## A stable name for an audio player: its path from the root.
func _audio_path(p: Node) -> String:
	return String(get_tree().root.get_path_to(p))


## Logs scene changes and pause changes.
func _record_scene_state() -> void:
	var scene := get_tree().current_scene
	var path := scene.scene_file_path if scene else ""
	if scene and path == "":
		path = String(scene.name)
	if path != _last_scene_path:
		_event({"type": "scene", "scene": path})
		if _target_scene_path == "":
			_target_scene_path = path
		elif _stop_on_scene_change and path != _target_scene_path:
			# The cutscene handed over to the next scene: stop here, keep one last screenshot.
			_total_frames = _frame + 1
			_shots.clear()
			_shots[_frame] = true
		_last_scene_path = path
	if get_tree().paused != _last_paused:
		_last_paused = get_tree().paused
		_event({"type": "pause", "paused": _last_paused})


## Adds one event line stamped with the current frame.
func _event(data: Dictionary) -> void:
	data["f"] = _frame
	_event_lines.append(JSON.stringify(data))


## Logs an event from a test scene (for example an Area2D signal or a query result). The dictionary must hold
## "type"; the tick number "f" is added. Values should be strings or ints so both engines print them alike.
func scene_event(data: Dictionary) -> void:
	_event(data)


## Saves the root viewport image for `frame` as frames/NNNNNN.png.
func _save_frame(frame: int) -> void:
	var img := get_viewport().get_texture().get_image()
	if img == null:
		_errors.append("frame %d: no viewport image" % frame)
		return
	if _requested_size != Vector2i.ZERO and img.get_size() != _requested_size:
		_errors.append("frame %d: image %s but window requested %s" % [frame, img.get_size(), _requested_size])
	img.save_png(_out_dir.path_join("frames/%06d.png" % frame))


## Writes trace, events and meta, then quits with `code` (non-zero if anything went wrong).
func _finish(code: int) -> void:
	if _finished:
		return
	_finished = true
	if _logger != null:
		OS.remove_logger(_logger)
	_write_lines("trace.jsonl", _trace_lines)
	_write_lines("events.jsonl", _event_lines)
	var meta := {
		"job": _job.get("id", ""),
		"scene": _job.get("scene", ""),
		"mode": _job.get("mode", "scene"),
		"seed": int(_job.get("seed", 1157)),
		"engine": Engine.get_version_info().get("string", ""),
		"physics_ticks_per_second": Engine.physics_ticks_per_second,
		"max_fps": Engine.max_fps,
		"window_size": [DisplayServer.window_get_size().x, DisplayServer.window_get_size().y],
		"viewport_size": [get_viewport().get_visible_rect().size.x, get_viewport().get_visible_rect().size.y],
		"requested_size": [_requested_size.x, _requested_size.y],
		"frames_recorded": _frame,
		"errors": _errors,
		"result": "ok" if code == 0 and _errors.is_empty() else "failed",
	}
	var f := FileAccess.open(_out_dir.path_join("meta.json"), FileAccess.WRITE)
	f.store_string(JSON.stringify(meta, "  ", true))
	f.close()
	get_tree().quit(code if code != 0 else (0 if _errors.is_empty() else 4))


## Writes a list of lines to a file in the output folder.
func _write_lines(file_name: String, lines: PackedStringArray) -> void:
	var f := FileAccess.open(_out_dir.path_join(file_name), FileAccess.WRITE)
	f.store_string("\n".join(lines) + ("\n" if lines.size() > 0 else ""))
	f.close()
