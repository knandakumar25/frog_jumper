"""Compare whole-scene Unity captures with the Godot goldens, frame by frame (picture only).

Usage (from the parity folder, with Pillow and numpy available):
    python tools/compare_frames.py level1_arrival [channel_tolerance]

Reads goldens/godot/<job>/1920x1080/frames/*.png and runs/p15/<job>/unity/frames/*.png, and prints, for each tick
present in both, the share of the whole frame and of the middle rows (130 to 960, which leaves out most of the HUD)
whose largest channel difference exceeds the tolerance (default 32), plus the mean absolute difference.
Exit code 0 always: it measures, it does not judge. Pass limits belong in the job file, not here.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image


def main() -> int:
    job = sys.argv[1]
    tol = int(sys.argv[2]) if len(sys.argv) > 2 else 32
    golden = Path("goldens/godot") / sys.argv[3] / "1920x1080" / "frames" if len(sys.argv) > 3 else Path("goldens/godot") / job / "1920x1080" / "frames"
    actual = Path("runs/p15") / job / "unity" / "frames"
    for g in sorted(golden.glob("*.png")):
        u = actual / g.name
        if not u.exists():
            continue
        a = np.asarray(Image.open(g).convert("RGB")).astype(int)
        b = np.asarray(Image.open(u).convert("RGB")).astype(int)
        d = np.abs(a - b)
        peak = d.max(axis=2)
        print(f"{g.name} whole>{tol}: {100 * (peak > tol).mean():5.1f}%  middle rows>{tol}: "
              f"{100 * (peak[130:960] > tol).mean():5.1f}%  mean abs {d.mean():5.1f}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
