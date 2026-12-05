"""Compare two parity screenshot sets pixel by pixel (Axiom Force Unity conversion, Phase 1).

Usage (Python with Pillow and numpy, for example through uv):

    uv run --system-certs --with pillow --with numpy python parity/tools/compare_frames.py \
        --expected <run>/<job>/<size>/frames --actual <run>/<job>/<size>/frames \
        [--masks parity/jobs/<job>.json] [--heatmaps <folder>] [--max-changed-pct 0.0] [--max-delta 0]

Frames are paired by file name (NNNNNN.png = frame number). For each pair it reports:
  * size match (a size difference is always a failure),
  * changed-pixel percentage (a pixel counts as changed if any RGB channel differs by more than
    --channel-tolerance, default 0),
  * the largest channel difference.
Rectangles listed under "masks" in the job file ({"x","y","w","h"} in pixels of the frame, or
{"x","y","w","h","sizes":["1920x1080"]} to limit a mask to one resolution) are ignored, which is
how the known wall-clock driven visuals in docs/PARITY_HARNESS.md are excluded.
A missing frame on either side is a failure. With --heatmaps, a red-on-grey image of the changed
pixels is written for every pair that differs. Exit status: 0 if every pair is within limits.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def load_masks(job_path, size_name):
    """Returns the job's mask rectangles that apply to this resolution (or all, if unscoped)."""
    if not job_path:
        return []
    job = json.loads(Path(job_path).read_text(encoding="utf-8"))
    masks = []
    for m in job.get("masks", []):
        sizes = m.get("sizes")
        if sizes and size_name not in sizes:
            continue
        masks.append((int(m["x"]), int(m["y"]), int(m["w"]), int(m["h"])))
    return masks


def compare_pair(a_path, b_path, masks, channel_tol, foreground=None):
    """Compares two PNGs; returns a dict of results and the boolean change map (or None)."""
    a = np.asarray(Image.open(a_path).convert("RGBA"), dtype=np.int16)
    b = np.asarray(Image.open(b_path).convert("RGBA"), dtype=np.int16)
    if a.shape != b.shape:
        return {"size_ok": False, "expected": list(a.shape[1::-1]), "actual": list(b.shape[1::-1])}, None
    diff = np.abs(a[..., :3] - b[..., :3]).max(axis=2)
    keep = np.ones(diff.shape, dtype=bool)
    for x, y, w, h in masks:
        keep[max(y, 0):y + h, max(x, 0):x + w] = False
    changed = (diff > channel_tol) & keep
    total = int(keep.sum())
    result = {
        "size_ok": True,
        "changed_pct": round(100.0 * int(changed.sum()) / total, 4) if total else 0.0,
        "max_delta": int(diff[keep].max()) if total else 0,
    }
    if foreground:
        # The black background can dominate a whole-frame percentage. This check
        # measures the shape and color where either capture drew the widget.
        cutoff = int(foreground["threshold"])
        visible_a = (a[..., :3].max(axis=2) > cutoff) & keep
        visible_b = (b[..., :3].max(axis=2) > cutoff) & keep
        region = visible_a | visible_b
        pixels = int(region.sum())
        result["foreground_overlap"] = float((visible_a & visible_b).sum()) / pixels if pixels else 1.0
        result["foreground_changed"] = float((diff[region] > foreground["channel_tolerance"]).sum()) / pixels if pixels else 0.0
    return result, changed


def write_heatmap(base_path, changed, out_path):
    """Writes the expected frame in grey with changed pixels in red."""
    grey = np.asarray(Image.open(base_path).convert("L"), dtype=np.uint8) // 3
    rgb = np.stack([grey, grey, grey], axis=2)
    rgb[changed] = [255, 0, 0]
    Image.fromarray(rgb).save(out_path)


def main():
    """Parses arguments, compares every frame pair and prints a per-frame report."""
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--expected", required=True)
    ap.add_argument("--actual", required=True)
    ap.add_argument("--masks", default="", help="job JSON whose 'masks' list is applied")
    ap.add_argument("--size", default="", help="resolution name for size-scoped masks (default: parent folder name)")
    ap.add_argument("--heatmaps", default="")
    ap.add_argument("--channel-tolerance", type=int, default=0)
    ap.add_argument("--max-changed-pct", type=float, default=0.0)
    ap.add_argument("--max-delta", type=int, default=0)
    args = ap.parse_args()

    exp, act = Path(args.expected), Path(args.actual)
    size_name = args.size or exp.parent.name
    masks = load_masks(args.masks, size_name)
    names = sorted({p.name for p in exp.glob("*.png")} | {p.name for p in act.glob("*.png")})
    failures = 0
    for name in names:
        a, b = exp / name, act / name
        if not a.exists() or not b.exists():
            print(f"{name}: MISSING ({'expected' if not a.exists() else 'actual'})")
            failures += 1
            continue
        result, changed = compare_pair(a, b, masks, args.channel_tolerance)
        if not result["size_ok"]:
            print(f"{name}: SIZE {result['expected']} vs {result['actual']}")
            failures += 1
            continue
        ok = result["changed_pct"] <= args.max_changed_pct and result["max_delta"] <= args.max_delta
        print(f"{name}: {'ok  ' if ok else 'DIFF'} changed {result['changed_pct']}% max delta {result['max_delta']}")
        if not ok:
            failures += 1
            if args.heatmaps:
                Path(args.heatmaps).mkdir(parents=True, exist_ok=True)
                write_heatmap(a, changed, Path(args.heatmaps) / name)
    print(f"{len(names)} frame(s), {failures} failing")
    sys.exit(1 if failures or not names else 0)


if __name__ == "__main__":
    main()
