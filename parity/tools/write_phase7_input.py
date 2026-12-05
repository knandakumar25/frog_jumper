"""Build the Unity action asset and runtime binding metadata from Capture-Phase7.gd output."""

import argparse
import gzip
import json
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5


# Unity's Y axis is positive up. Godot's signed indices remain in the metadata for prompts.
PAD_BUTTONS = ("buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "select", "systemButton",
               "start", "leftStickPress", "rightStickPress", "leftShoulder", "rightShoulder",
               "dpad/up", "dpad/down", "dpad/left", "dpad/right")
PAD_AXES = (("leftStick/left", "leftStick/right"), ("leftStick/up", "leftStick/down"),
            ("rightStick/left", "rightStick/right"), ("rightStick/up", "rightStick/down"),
            ("leftTrigger", "leftTrigger"), ("rightTrigger", "rightTrigger"))
MOUSE = ("", "leftButton", "rightButton", "middleButton", "scroll/up", "scroll/down",
         "scroll/left", "scroll/right", "backButton", "forwardButton")
KEYS = {"Up": "upArrow", "Down": "downArrow", "Left": "leftArrow", "Right": "rightArrow",
        "Kp Enter": "numpadEnter", "QuoteLeft": "backquote", "Shift": "shift",
        "Menu": "contextMenu", "Ctrl": "ctrl", "Alt": "alt", "Meta": "leftMeta", "Equal": "equals"}


def identity(name):
    """Keep generated action and binding IDs stable across repeated native captures."""
    return str(uuid5(NAMESPACE_URL, "axiom-force/input/" + name))


def control(event):
    """Convert a native binding to the corresponding Unity Input System control path."""
    kind = event["kind"]
    if kind == "key":
        name = event["name"]
        if len(name) == 1 and name.isdigit():
            return "<Keyboard>/digit" + name
        return "<Keyboard>/" + KEYS.get(name, name[0].lower() + name[1:])
    if kind == "axis":
        return "<Gamepad>/" + PAD_AXES[event["code"]][event["direction"] > 0]
    if kind == "button":
        return "<Gamepad>/" + PAD_BUTTONS[event["code"]]
    return "<Mouse>/" + MOUSE[event["code"]]


def binding(action, path, slot, processors="", name="", composite=False, part=False):
    """Construct a Unity Input Action importer binding with a stable identity."""
    return dict(name=name, id=identity(f"{action}/{slot}"), path=path, interactions="",
                processors=processors, groups="", action=action, isComposite=composite,
                isPartOfComposite=part)


def export(actions, root):
    """Preserve the project asset path and meta while replacing the template actions."""
    asset = root / "AxiomForce/Assets/Settings/InputSystem_Actions.inputactions"
    metadata = root / "AxiomForce/Assets/AxiomForce/Resources/Phase7Input.json"
    entries, bindings = [], []
    for action, row in actions.items():
        entries.append(dict(name=action, type="Value", id=identity(action), expectedControlType="Axis",
                            processors="", interactions="", initialStateCheck=True))
        for i, event in enumerate(row["bindings"]):
            path = control(event)
            event["control"] = path
            kind = event["kind"]
            if kind == "key":
                mods = sum((1 << bit) for bit, key in enumerate(("shift", "ctrl", "alt", "meta"))
                           if event.get(key))
                tab = event["name"] == "Tab"
                exact = int(action.startswith("ui_"))
                if mods or tab or exact:
                    autoremap = int(event.get("command_or_control", False))
                    chord = f"GodotKeyChord(modifiers={mods},exact={exact},tab={int(tab)},autoremap={autoremap})"
                    bindings.append(binding(action, chord, f"{i}/chord", composite=True))
                    bindings.append(binding(action, path, i, name="key", part=True))
                    for modifier in ("shift", "ctrl", "alt", "leftMeta", "rightMeta"):
                        bindings.append(binding(action, "<Keyboard>/" + modifier, f"{i}/{modifier}",
                                                name="modifier", part=True))
                    continue
            if kind == "axis":
                composite = f"GodotAxisBinding(deadzone={row['deadzone']})"
                bindings.append(binding(action, composite, f"{i}/axis", composite=True))
                bindings.append(binding(action, path, i, name="direction", part=True))
                continue
            bindings.append(binding(action, path, i))
    asset.write_text(json.dumps({"name": "InputSystem_Actions", "maps": [
        dict(name="AxiomForce", id="df70fa95-8a34-4494-b137-73ab6b9c7d37", actions=entries,
             bindings=bindings)], "controlSchemes": []}, indent=4) + "\n", encoding="utf-8")
    metadata.write_text(json.dumps(actions, indent=2) + "\n", encoding="utf-8")


def main():
    """Keep the unmodified native capture as a compressed, reproducible parity fixture."""
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("capture", type=Path)
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    native = json.loads(args.capture.read_text(encoding="utf-8"))
    fixture = root / "parity/reference/phase7_native.json.gz"
    fixture.write_bytes(gzip.compress(json.dumps(native, ensure_ascii=False, separators=(",", ":"))
                                      .encode("utf-8"), mtime=0))
    export(native["actions"], root)


if __name__ == "__main__":
    main()
