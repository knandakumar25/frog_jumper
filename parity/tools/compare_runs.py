"""Compare two whole parity recording runs in one process (Axiom Force Unity conversion, Phase 1).

Usage:

    uv run --system-certs --with pillow --with numpy python parity/tools/compare_runs.py \
        --expected <run A> --actual <run B> [--include-logs] [--heatmaps <dir>] [--measure <out.json>]

For every <job>/<size> folder in --expected it compares screenshots, the per-tick trace and the
event log against the same folder in --actual, using compare_frames, compare_traces and
compare_events (same rules, no extra Python start-up per job).

Per-job settings come from parity/jobs/<job>.json:
  masks                 rectangles ignored in screenshots
  ignore_paths          trace node paths (regex) that are not compared
  frame_limits          {"max_changed_pct": x, "max_delta": y, "channel_tolerance": t} allowed screenshot
                        difference; a pixel counts as changed when a color channel differs by more than t
                        (default 0, every difference counts)
  event_frame_tol       allowed frame difference for matching events (default 0)
  event_types           additional fixture event kinds to compare in order
  ignore_event_types    event kinds left out of this job's comparison (each job file gives the reason)
  event_path_aliases    {"actual path": "expected path"} for audio players whose node path is an engine
                        detail (each job file gives the reason); the rest of the event is still compared
  foreground_limits     overlap and color difference for black-background fixture frames
  tick_count_tol        allowed difference in recorded tick count (default 0)
These limits exist only for the known wall-clock items listed in docs/PARITY_HARNESS.md.

--measure writes, per folder, the largest screenshot difference and trace/event results seen,
which is how the limits for the known items are measured from two Godot runs.
Exit status 0 if every folder is within its limits.
Use --require-job and --require-size to reject incomplete fixture sets.
"""
import argparse
import json
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import compare_events  # noqa: E402
import compare_frames  # noqa: E402
import compare_traces  # noqa: E402

PARITY = Path(__file__).resolve().parent.parent


def job_settings(job_id):
    """Reads the job file's comparison settings (empty dict if the job file is missing)."""
    path = PARITY / "jobs" / f"{job_id}.json"
    return json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}


def frames_result(exp, act, job, size_name, heat_dir):
    """Compares screenshots and records the worst whole-frame and foreground measurements."""
    masks = []
    for m in job.get("masks", []):
        if m.get("sizes") and size_name not in m["sizes"]:
            continue
        masks.append((int(m["x"]), int(m["y"]), int(m["w"]), int(m["h"])))
    limits = job.get("frame_limits", {})
    max_pct = float(limits.get("max_changed_pct", 0.0))
    max_delta = int(limits.get("max_delta", 0))
    channel_tol = int(limits.get("channel_tolerance", 0))
    foreground = job.get("foreground_limits")
    names = sorted({p.name for p in exp.glob("*.png")} | {p.name for p in act.glob("*.png")})
    worst_pct, worst_delta, failing = 0.0, 0, 0
    overlap, fg_changed = 1.0, 0.0
    for name in names:
        a, b = exp / name, act / name
        if not a.exists() or not b.exists():
            failing += 1
            continue
        res, changed = compare_frames.compare_pair(a, b, masks, channel_tol, foreground)
        if not res["size_ok"]:
            failing += 1
            continue
        worst_pct = max(worst_pct, res["changed_pct"])
        worst_delta = max(worst_delta, res["max_delta"])
        foreground_ok = True
        if foreground:
            overlap = min(overlap, res["foreground_overlap"])
            fg_changed = max(fg_changed, res["foreground_changed"])
            foreground_ok = (res["foreground_overlap"] >= foreground["min_overlap"]
                             and res["foreground_changed"] <= foreground["max_changed"])
        if res["changed_pct"] > max_pct or res["max_delta"] > max_delta or not foreground_ok:
            failing += 1
            if heat_dir:
                heat_dir.mkdir(parents=True, exist_ok=True)
                compare_frames.write_heatmap(a, changed, heat_dir / name)
    return failing == 0 and bool(names), worst_pct, worst_delta, failing, len(names), overlap, fg_changed


def trace_result(exp_file, act_file, job, pos_tol):
    """Compares traces; returns (ok, number of differences, first difference text)."""
    ignore = [re.compile(p) for p in job.get("ignore_paths", [])]
    keep = lambda path: not any(r.search(path) for r in ignore)
    exp, act = compare_traces.load(exp_file), compare_traces.load(act_file)
    tick_tol = int(job.get("tick_count_tol", 0))
    diffs = []
    if abs(len(exp) - len(act)) > tick_tol:
        diffs.append(f"tick count {len(exp)} vs {len(act)}")
    for tick in sorted(set(exp) & set(act)):
        ea = {p: n for p, n in exp[tick].items() if keep(p)}
        aa = {p: n for p, n in act[tick].items() if keep(p)}
        for path in sorted(set(ea) | set(aa)):
            if path not in ea or path not in aa:
                diffs.append(f"tick {tick} {path}: only in one run")
                continue
            for d in compare_traces.node_diffs(ea[path], aa[path], pos_tol):
                diffs.append(f"tick {tick} {path}: {d}")
    return not diffs, len(diffs), diffs[0] if diffs else ""


def events_result(exp_file, act_file, job, include_logs):
    """Compares event sequences; returns (ok, message)."""
    types = {"audio_start", "audio_stop", "scene", "pause", "input", "particle_seed", "signal", "query", "audio_tick", "audio_finished"}
    types.update(job.get("event_types", []))
    types.difference_update(job.get("ignore_event_types", []))
    if include_logs:
        types.add("log")
    exp, act = compare_events.load(exp_file, types), compare_events.load(act_file, types)
    # Rename only the listed actual paths, so every other field (clip, bus, dB, pitch, frame) is still checked.
    aliases = job.get("event_path_aliases", {})
    for ev in act:
        if ev.get("path") in aliases:
            ev["path"] = aliases[ev["path"]]
    tol = int(job.get("event_frame_tol", 0))
    for i, (a, b) in enumerate(zip(exp, act)):
        if not compare_events.same(a, b, tol):
            return False, f"event {i}: {json.dumps(a)} vs {json.dumps(b)}"
    if len(exp) != len(act):
        return False, f"event count {len(exp)} vs {len(act)}"
    return True, f"{len(exp)} events"


def missing_capture(root, job_id, size, job):
    """Reports a missing, incomplete, or failed recording for one required job and viewport."""
    directory = root / job_id / size
    try:
        metadata = json.loads((directory / "meta.json").read_text(encoding="utf-8"))
    except (OSError, ValueError) as error:
        return str(error)
    if metadata.get("result") != "ok":
        return f"recording result is {metadata.get('result')!r}"
    width, height = (int(value) for value in size.split("x"))
    if metadata.get("requested_size") != [width, height]:
        return "metadata has a different viewport size"
    for name in ("trace.jsonl", "events.jsonl"):
        log = directory / name
        if not log.is_file() or log.stat().st_size == 0:
            return f"{name} is missing or empty"
    total_ticks = job.get("frames_by_size", {}).get(size, job.get("frames", 300))
    every = job.get("screenshot_every_by_size", {}).get(size, job.get("screenshot_every", 0))
    screenshots = set(job.get("screenshots", []))
    if every > 0:
        screenshots.update(range(0, total_ticks, every))
        screenshots.add(total_ticks - 1)
    for tick in sorted(screenshots):
        if not (directory / "frames" / f"{tick:06d}.png").is_file():
            return f"screenshot at tick {tick} is missing"
    return ""


def main():
    """Walks both runs, prints one line per folder, optionally writes measurements."""
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--expected", required=True)
    ap.add_argument("--actual", required=True)
    ap.add_argument("--include-logs", action="store_true")
    ap.add_argument("--heatmaps", default="")
    ap.add_argument("--measure", default="")
    ap.add_argument("--pos-tol", type=float, default=0.5)
    ap.add_argument("--require-job", action="append", default=[])
    ap.add_argument("--require-size", action="append", default=[])
    args = ap.parse_args()

    exp_root, act_root = Path(args.expected), Path(args.actual)
    if bool(args.require_job) != bool(args.require_size):
        ap.error("--require-job and --require-size must be supplied together")
    for job_id in args.require_job:
        job = job_settings(job_id)
        if not job:
            ap.error(f"missing job definition for {job_id!r}")
        for size in args.require_size:
            for root in (exp_root, act_root):
                if reason := missing_capture(root, job_id, size, job):
                    print(f"{root / job_id / size}: {reason}", file=sys.stderr)
                    return 1
    measurements, bad = {}, 0
    rows = 0
    for job_dir in sorted(p for p in exp_root.iterdir() if p.is_dir()):
        job = job_settings(job_dir.name)
        for size_dir in sorted(p for p in job_dir.iterdir() if p.is_dir()):
            rows += 1
            other = act_root / job_dir.name / size_dir.name
            key = f"{job_dir.name}/{size_dir.name}"
            if not other.exists():
                print(f"{key:44} MISSING in actual")
                bad += 1
                continue
            heat = Path(args.heatmaps) / job_dir.name / size_dir.name if args.heatmaps else None
            f_ok, pct, delta, f_fail, f_total, overlap, fg_changed = frames_result(
                size_dir / "frames", other / "frames", job, size_dir.name, heat)
            t_ok, t_n, t_first = trace_result(size_dir / "trace.jsonl", other / "trace.jsonl", job, args.pos_tol)
            e_ok, e_msg = events_result(size_dir / "events.jsonl", other / "events.jsonl", job, args.include_logs)
            ok = f_ok and t_ok and e_ok
            bad += 0 if ok else 1
            measurements[key] = {"max_changed_pct": pct, "max_delta": delta, "frames_failing": f_fail,
                                 "frames": f_total, "trace_diffs": t_n, "trace_first": t_first,
                                 "events_ok": e_ok, "events": e_msg}
            if job.get("foreground_limits"):
                measurements[key].update(foreground_overlap=overlap, foreground_changed=fg_changed)
            print(f"{key:44} {'ok  ' if ok else 'DIFF'} frames {f_total - f_fail}/{f_total} "
                  f"(worst {pct}% / {delta})  trace {'ok' if t_ok else str(t_n) + ' diffs'}  "
                  f"events {'ok' if e_ok else 'DIFF'}")
            if not t_ok:
                print(f"    trace: {t_first}")
            if not e_ok:
                print(f"    events: {e_msg[:300]}")
    if args.measure:
        Path(args.measure).write_text(json.dumps(measurements, indent=2), encoding="utf-8")
    print(f"{rows} folder(s) compared, {bad} with differences.")
    return 1 if bad else 0


if __name__ == "__main__":
    raise SystemExit(main())
