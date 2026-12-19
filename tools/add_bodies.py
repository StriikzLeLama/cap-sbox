"""Every CAP prefab except weapons gets a Rigidbody: the Sandbox physgun only grabs Rigidbodies.
Ones that don't already have one spawn frozen (MotionEnabled false), like CAP's gates; the physgun unfreezes on grab.
Run by gen_devices.py; safe to run again."""
import glob, json, os, uuid

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "cap_sbox", "Assets", "cap")


def main():
    n = 0
    for p in glob.glob(os.path.join(ROOT, "**", "*.prefab"), recursive=True):
        if os.path.relpath(p, ROOT).startswith("weapons" + os.sep):  # hand weapons
            continue
        with open(p, encoding="utf-8") as f:
            d = json.load(f)
        comps = d["RootObject"].setdefault("Components", [])
        if any(c.get("__type") in ("Sandbox.Rigidbody", "Rigidbody") for c in comps):
            continue
        comps.append({"__guid": str(uuid.uuid5(uuid.NAMESPACE_URL, p + "#rb")), "__enabled": True, "Flags": 0,
                      "__type": "Sandbox.Rigidbody", "Gravity": True, "MotionEnabled": False})
        with open(p, "w", encoding="utf-8", newline="\n") as f:
            json.dump(d, f, indent=2)
        n += 1
    print(f"{n} prefabs got a frozen Rigidbody")


if __name__ == "__main__":
    main()
