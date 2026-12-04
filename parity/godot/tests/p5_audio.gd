## Phase 5f audio test scene (Godot side): AudioStreamPlayer and AudioStreamPlayer2D as the game uses them.
##
## Every player is a child of this scene, built in _ready in the order below (the Unity twin, AudioParityScene, builds
## the same list). The schedule in _physics_process covers: untagged, tagged (mono and stereo) and 24 kHz MP3, OGG and
## WAV files; pitch_scale 1.5; play(from); restarting a playing player; stop() mid-clip; stream_paused on and off; a
## looping OGG; a finished -> play() loop (how the game loops music); tones built in code as 16-bit AudioStreamWAV (as
## UISoundManager does); an AudioStreamPlayer2D; autoplay; the SFX, Music and Voice buses with volume_db set.
##
## Each tick, for every player that is playing or just stopped, the scene logs an "audio_tick" event with
## playing and the playback position in whole microseconds; each finished signal logs an "audio_finished" event.
## The recorder adds its own audio_start and audio_stop events. Godot records in Movie Maker mode, so audio is mixed
## exactly one frame (1/60 s) at a time and these numbers are the same in every run.
extends Node2D

const A := "res://assets/"

var _players := {}          # name -> player, in build order
var _order: Array[String] = []
var _was_playing := {}
var _again_left := 3        # "Again" restarts itself from finished this many times
var _tone: AudioStreamWAV


## Builds every player (stopped, except Autoplay) in a fixed order.
func _ready() -> void:
	_tone = _make_tone(600.0, 900.0, 0.08, 0.3)
	_add("Coin", AudioStreamPlayer.new(), A + "music/retro-coin-1-236677.mp3", "SFX", -6.0)
	_add("Tagged", AudioStreamPlayer.new(), A + "audio/english/m02.event.a0cc5d89538f.mp3", "Voice", 0.0)
	_add("Thai", AudioStreamPlayer.new(), A + "speech/AXIOM-7/thai/AXIOM-7-8.mp3", "Voice", -3.0)
	_add("Ogg", AudioStreamPlayer.new(), A + "audio/names/scanner_live.ogg", "SFX", 0.0)
	_add("Wav", AudioStreamPlayer.new(), A + "audio/sfx/katana_slash.wav", "SFX", -2.0)
	_add("Pitch", AudioStreamPlayer.new(), A + "music/retro-coin-1-236677.mp3", "SFX", 0.0)
	_players["Pitch"].pitch_scale = 1.5
	_add("From", AudioStreamPlayer.new(), A + "music/retro-coin-1-236677.mp3", "SFX", 0.0)
	_add("Paused", AudioStreamPlayer.new(), A + "audio/sfx/blade_clash.wav", "SFX", 0.0)
	var loop_stream := (load(A + "audio/names/scanner_warning.ogg") as AudioStreamOggVorbis).duplicate() as AudioStreamOggVorbis
	loop_stream.loop = true
	_add("Loop", AudioStreamPlayer.new(), "", "Music", -8.0, loop_stream)
	_add("Again", AudioStreamPlayer.new(), A + "audio/sfx/shield_hit.wav", "SFX", 0.0)
	_players["Again"].finished.connect(_on_again_finished)
	_add("Tone", AudioStreamPlayer.new(), "", "SFX", -4.0, _tone)
	var spatial := AudioStreamPlayer2D.new()
	spatial.position = Vector2(500, 300)
	spatial.max_distance = 1200.0
	_add("Spatial", spatial, A + "music/retro-coin-1-236677.mp3", "SFX", -16.0)
	_add("Arcade", AudioStreamPlayer.new(), A + "music/arcade-game-jump-epic-stock-media-1-00-00.mp3", "Music", 0.0)
	var auto := AudioStreamPlayer.new()
	auto.autoplay = true
	_add("Autoplay", auto, A + "audio/sfx/blade_dash.wav", "Music", -10.0)


## Adds one player with its stream, bus and volume, and logs its finished signal.
func _add(node_name: String, p: Node, path: String, bus: String, db: float, stream: AudioStream = null) -> void:
	p.name = node_name
	p.set("stream", stream if stream != null else load(path))
	p.set("bus", bus)
	p.set("volume_db", db)
	p.connect("finished", func(): _event({"type": "audio_finished", "node": node_name}))
	add_child(p)
	_players[node_name] = p
	_order.append(node_name)
	_was_playing[node_name] = false


## Runs the schedule for this tick, then logs every playing (or just stopped) player.
func _physics_process(_delta: float) -> void:
	var t: int = int(get_meta("tick", 0))
	set_meta("tick", t + 1)
	match t:
		2: _players["Coin"].play()
		4: _players["Ogg"].play()
		6: _players["Wav"].play()
		9: _players["Wav"].play()                 # restart while playing
		10: _players["Tagged"].play()
		20: _players["Thai"].play()
		30: _players["Pitch"].play()
		40: _players["From"].play(0.1)
		50: _players["Paused"].play()
		55: _players["Paused"].stream_paused = true
		70: _players["Paused"].stream_paused = false
		80: _players["Loop"].play()
		90: _players["Again"].play()
		100: _players["Tone"].play()
		103: _players["Tone"].play()
		110: _players["Spatial"].play()
		120: _players["Thai"].stop()
		130: _players["Arcade"].play()
		200: _players["Loop"].stop()
	for n in _order:
		var p: Node = _players[n]
		var playing: bool = p.get("playing")
		if playing or _was_playing[n]:
			var pos: float = p.call("get_playback_position")
			_event({"type": "audio_tick", "node": n, "playing": playing, "us": int(round(pos * 1000000.0))})
		_was_playing[n] = playing


## "Again" plays itself again from its finished signal, as the game loops a track.
func _on_again_finished() -> void:
	if _again_left > 0:
		_again_left -= 1
		_players["Again"].play()


## Logs a scene event through the recorder (stamped with the tick).
func _event(data: Dictionary) -> void:
	get_tree().call_group("parity_recorder", "scene_event", data)


## A tone built exactly like UISoundManager.GenerateSynthTone: 44.1 kHz 16-bit mono, frequency sweep, sine envelope.
func _make_tone(start_freq: float, end_freq: float, seconds: float, volume: float) -> AudioStreamWAV:
	var rate := 44100
	var total := int(rate * seconds)
	var data := PackedByteArray()
	data.resize(total * 2)
	var phase := 0.0
	for i in total:
		var k := float(i) / total
		var freq := lerpf(start_freq, end_freq, k)
		var env := sin(k * PI)
		phase += 2.0 * PI * freq / rate
		var v := int(clampf(sin(phase) * env * volume * 32767.0, -32768.0, 32767.0))
		data.encode_s16(i * 2, v)
	var w := AudioStreamWAV.new()
	w.format = AudioStreamWAV.FORMAT_16_BITS
	w.mix_rate = rate
	w.stereo = false
	w.loop_mode = AudioStreamWAV.LOOP_DISABLED
	w.data = data
	return w
