## Prints Godot's own length, in seconds, for every audio file named in a list.
##
## Run through parity/tools/Measure-GodotAudioLengths.ps1, which passes two user arguments:
##   1. a text file with one absolute audio path per line (mp3, ogg or wav);
##   2. the JSON file to write: {"<path>": <seconds>, ...}. A file Godot cannot load gets -1.0.
## Uses AudioStream*.load_from_file, so the files can live anywhere; no project import is needed.
## Nothing here touches the game project.
extends SceneTree


func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 2:
		push_error("usage: -- <list.txt> <out.json>")
		quit(2)
		return
	var list := FileAccess.open(args[0], FileAccess.READ)
	var lengths := {}
	while not list.eof_reached():
		var path := list.get_line().strip_edges()
		if path == "":
			continue
		var stream: AudioStream = null
		match path.get_extension().to_lower():
			"mp3":
				stream = AudioStreamMP3.load_from_file(path)
			"ogg":
				stream = AudioStreamOggVorbis.load_from_file(path)
			"wav":
				stream = AudioStreamWAV.load_from_file(path)
		lengths[path] = stream.get_length() if stream != null else -1.0
	var out := FileAccess.open(args[1], FileAccess.WRITE)
	out.store_string(JSON.stringify(lengths))
	quit(0)
