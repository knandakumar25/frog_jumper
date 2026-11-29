"""Compare two parity traces tick by tick (Axiom Force Unity conversion, Phase 1).

Usage:

    uv run python parity/tools/compare_traces.py --expected <dir>/trace.jsonl --actual <dir>/trace.jsonl
        [--pos-tol 0.5] [--ignore-path REGEX ...] [--max-report 40]

Each trace line is {"f": tick, "n": [node, ...]} as written by ParityRecorder.gd (Godot) or the
Unity recorder (later phases). Nodes are matched by their path ("p") within the tick.
Compared fields:
  * pos, vel, center (Camera2D), scl: each component within --pos-tol pixels (default 0.5);
  * rot: within 0.001 rad;
  * anim, fr, playing, vis, floor, wall, cam, layer, hp: exact.
A node present on one side only, or a tick present on one side only, is a difference.
--ignore-path drops nodes whose path matches the regex (used for the known wall-clock list).
Only pure-Python modules are used, so plain `python` works. Exit status 0 if no differences.
"""
import argparse
import json
import re
import sys

VECTOR_FIELDS = ("pos", "vel", "center", "scl", "zoom")
EXACT_FIELDS = ("t", "anim", "fr", "playing", "vis", "floor", "wall", "cam", "layer", "hp")


def load(path):
    """Reads a trace file into {tick: {path: node}}."""
    ticks = {}
    with open(path, encoding="utf-8") as fh:
        for line in fh:
            line = line.strip()
            if not line:
                continue
            row = json.loads(line)
            ticks[row["f"]] = {n["p"]: n for n in row["n"]}
    return ticks


def node_diffs(a, b, pos_tol):
    """Returns a list of human-readable field differences between two node records."""
    out = []
    for key in VECTOR_FIELDS:
        if key in a or key in b:
            va, vb = a.get(key), b.get(key)
            if va is None or vb is None or any(abs(x - y) > pos_tol for x, y in zip(va, vb)):
                out.append(f"{key} {va} != {vb}")
    if ("rot" in a or "rot" in b) and abs(a.get("rot", 0) - b.get("rot", 0)) > 0.001:
        out.append(f"rot {a.get('rot')} != {b.get('rot')}")
    for key in EXACT_FIELDS:
        if a.get(key) != b.get(key):
            out.append(f"{key} {a.get(key)!r} != {b.get(key)!r}")
    return out


def main():
    """Compares the two traces and prints the first differences."""
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--expected", required=True)
    ap.add_argument("--actual", required=True)
    ap.add_argument("--pos-tol", type=float, default=0.5)
    ap.add_argument("--ignore-path", action="append", default=[])
    ap.add_argument("--max-report", type=int, default=40)
    args = ap.parse_args()

    ignore = [re.compile(p) for p in args.ignore_path]
    keep = lambda path: not any(r.search(path) for r in ignore)
    exp, act = load(args.expected), load(args.actual)
    reports = []
    for tick in sorted(set(exp) | set(act)):
        if tick not in exp or tick not in act:
            reports.append(f"tick {tick}: only in {'actual' if tick not in exp else 'expected'}")
            continue
        ea = {p: n for p, n in exp[tick].items() if keep(p)}
        aa = {p: n for p, n in act[tick].items() if keep(p)}
        for path in sorted(set(ea) | set(aa)):
            if path not in ea or path not in aa:
                reports.append(f"tick {tick} {path}: only in {'actual' if path not in ea else 'expected'}")
                continue
            for d in node_diffs(ea[path], aa[path], args.pos_tol):
                reports.append(f"tick {tick} {path}: {d}")
    for line in reports[: args.max_report]:
        print(line)
    print(f"{len(exp)} expected tick(s), {len(act)} actual tick(s), {len(reports)} difference(s)")
    sys.exit(1 if reports else 0)


if __name__ == "__main__":
    main()
