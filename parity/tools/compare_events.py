"""Compare two parity event logs (Axiom Force Unity conversion, Phase 1).

Usage:

    uv run python parity/tools/compare_events.py --expected <dir>/events.jsonl --actual <dir>/events.jsonl
        [--types audio_start,audio_stop,scene,pause,input] [--frame-tol 0] [--include-logs]

Events are {"f": frame, "type": ..., ...} lines written by the recorder. By default the
gameplay-relevant types are compared in order: sound starts and stops (clip, bus, volume dB,
pitch), scene changes, pause changes, input, particle seeds, and the "signal" and "query" events test scenes
log through the recorder's scene_event (Area2D signals, ray and shape query results, and the audio test's audio_tick and audio_finished). Log lines ("type": "log") differ between engines,
so they are compared only with --include-logs (used for Godot-vs-Godot repeat runs).
Two events match when every field is equal and their frames differ by at most --frame-tol.
Pure Python; exit status 0 if the sequences match.
"""
import argparse
import json
import re
import sys


# Parts of log text that change between identical runs and carry no gameplay meaning:
# object ids ("<AnimatedSprite2D#57931728813>") and the debug print's millisecond clock
# ("[4459] Sprite playing", BaseCharacter.cs:87). They are replaced before comparing.
_VOLATILE = [
    (re.compile(r"#\d+"), "#<id>"),
    (re.compile(r"^\[\d+\]"), "[<ms>]"),
]


def normalise(ev):
    """Masks volatile parts of log text so repeat runs compare equal."""
    if ev.get("type") == "log":
        text = ev.get("text", "")
        for pattern, repl in _VOLATILE:
            text = pattern.sub(repl, text)
        ev = dict(ev, text=text)
    return ev


def load(path, types):
    """Reads events of the selected types, in file order."""
    out = []
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            line = line.strip()
            if line:
                ev = json.loads(line)
                if ev.get("type") in types:
                    out.append(normalise(ev))
    return out


def same(a, b, frame_tol):
    """True when two events agree on every field and their frames are within tolerance."""
    if abs(a.get("f", 0) - b.get("f", 0)) > frame_tol:
        return False
    keys = (set(a) | set(b)) - {"f"}
    return all(a.get(k) == b.get(k) for k in keys)


def main():
    """Compares the two event sequences and prints the first mismatch."""
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--expected", required=True)
    ap.add_argument("--actual", required=True)
    ap.add_argument("--types", default="audio_start,audio_stop,scene,pause,input,particle_seed,signal,query,audio_tick,audio_finished")
    ap.add_argument("--frame-tol", type=int, default=0)
    ap.add_argument("--include-logs", action="store_true")
    args = ap.parse_args()

    types = set(args.types.split(","))
    if args.include_logs:
        types.add("log")
    exp, act = load(args.expected, types), load(args.actual, types)
    for i, (a, b) in enumerate(zip(exp, act)):
        if not same(a, b, args.frame_tol):
            print(f"event {i}: expected {json.dumps(a)}")
            print(f"event {i}: actual   {json.dumps(b)}")
            print(f"{len(exp)} expected, {len(act)} actual: MISMATCH")
            sys.exit(1)
    if len(exp) != len(act):
        extra = exp[len(act)] if len(exp) > len(act) else act[len(exp)]
        print(f"length differs ({len(exp)} expected, {len(act)} actual); first extra: {json.dumps(extra)}")
        sys.exit(1)
    print(f"{len(exp)} event(s) match")
    sys.exit(0)


if __name__ == "__main__":
    main()
