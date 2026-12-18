"""Static checks for s&box .csx script pitfalls that compile but fail at runtime.

Run: python -I tools/scriptlint.py [--fix]
- An integer literal assigned to a [Sync] float/double property throws in compiled script code
  ("Cannot read System.Int32 as System.Single" in SyncProperty.Set). --fix appends f / .0.
"""
import re, sys, pathlib

root = pathlib.Path(__file__).resolve().parent.parent / "cap_sbox" / "Assets"
files = list(root.rglob("*.csx"))
sync = {}
decl = re.compile(r"\[[^\]]*\bSync\b[^\]]*\](?:\s*\[[^\]]*\])*\s*[^\n;{=\[]*?\b(float|double)\s+(\w+)\s*\{")
for f in files:
    for m in decl.finditer(f.read_text(encoding="utf-8")):
        sync[m.group(2)] = m.group(1)

# Name = 0;  Name += 2;  Name = cond ? 0 : x;  Name = x ? y : 0;  (integer literal, no f/./d suffix)
num = r"-?\d+(?![\d.fFdDeExX])"
fix = "--fix" in sys.argv
bad = 0
for f in files:
    text = f.read_text(encoding="utf-8")
    out = []
    for ln, line in enumerate(text.splitlines(keepends=True), 1):
        for name, typ in sync.items():
            pat = re.compile(rf"(\b{name}\s*(?:=|\+=|-=|\*=|/=)(?!=)\s*)([^;]*);")
            for m in pat.finditer(line):
                expr = m.group(2)
                lits = list(re.finditer(rf"(?<![\w.]){num}", expr))
                # only literals that stand alone or as ternary branches, not inside calls/indexers
                if not lits or not (re.fullmatch(rf"\s*{num}\s*", expr) or re.search(rf"[?:]\s*{num}\s*(?::|$)", expr)):
                    continue
                bad += 1
                print(f"{f.relative_to(root)}:{ln}: [Sync] {typ} {name} gets an int literal: {line.strip()}")
                if fix:
                    suffix = "f" if typ == "float" else ".0"
                    new = re.sub(rf"((?:^|[?:])\s*)({num})(\s*(?::|$))", lambda k: k.group(1) + k.group(2) + suffix + k.group(3), expr)
                    line = line.replace(m.group(0), m.group(1) + new + ";", 1)
        out.append(line)
    if fix:
        f.write_text("".join(out), encoding="utf-8")
print(f"{bad} issue(s), {len(sync)} sync float/double properties")
sys.exit(1 if bad and not fix else 0)
