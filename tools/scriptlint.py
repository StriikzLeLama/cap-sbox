"""Static checks for s&box .csx script pitfalls that compile (or fail silently) but break at runtime.

Run: python -I tools/scriptlint.py
Every rule was checked in the editor (engine 26.12.18); docs/CONVENTIONS.md explains them.
"""
import re, sys, pathlib

root = pathlib.Path(__file__).resolve().parent.parent / "cap_sbox" / "Assets"
files = sorted(root.rglob("*.csx"))
bad = 0

def strip(text):
    """Blanks comments and string contents, keeping offsets and line breaks."""
    def blank(m):
        s = m.group(0)
        return re.sub(r"[^\n]", " ", s) if s[0] == "/" else s[0] + re.sub(r"[^\n]", " ", s[1:-1]) + s[-1]
    return re.sub(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\\n])*"', blank, text, flags=re.S)

code = {f: strip(f.read_text(encoding="utf-8")) for f in files}

def report(f, pos, text):
    global bad
    bad += 1
    print(f"{f.relative_to(root)}:{code[f].count(chr(10), 0, pos) + 1}: {text}")

# classes: base name, and where each one is
bases, where, extra = {}, [], set()
for f, t in code.items():
    for m in re.finditer(r"\bclass\s+(\w+)(?:\s*:\s*([\w.]+))?", t):
        bases[m.group(1)] = (m.group(2) or "").split(".")[-1]
        start = t.find("{", m.end())
        if "," in t[m.end():start]: extra.add(m.group(1))
        depth = 0
        for end in range(start, len(t)):
            depth += (t[end] == "{") - (t[end] == "}")
            if depth == 0: break
        where.append((f, start, end, m.group(1)))
parents = {b for b in bases.values() if b in bases}

def owner(f, pos):
    inside = [w for w in where if w[0] == f and w[1] < pos < w[2]]
    return max(inside, key=lambda w: w[1])[3] if inside else ""

statics = {m.group(1) for t in code.values() for m in re.finditer(r"\bstatic\s+[\w<>\[\]?]+\s+(\w+)\s*\(", t)}
linq = r"\.(?:Where|Select|Any|All|First|FirstOrDefault|Last|LastOrDefault|Count|OrderBy|OrderByDescending|ThenBy|Sum|Max|Min|MinBy|MaxBy|RemoveAll|ForEach)\(\s*"
simple = [
    (r"\bGameObject\.Clone\s*\(", "GameObject.Clone( path, … ) fails at run time: clone a prefab held in a [Property], or GameObject.GetPrefab( path )"),
    (r"(?<!\w)GetType\s*\(\s*\)", "GetType() is unavailable: test with `is`, or TypeLibrary.GetType( x )"),
    (r"\{\s*get;\s*protected set;", "{ get; protected set; } auto-property is refused"),
    (r"Tooltip\? IPressable\.GetTooltip[^;]*?(?<![\w.])new\s*\(", "target-typed new() for a Tooltip? fails when a player looks at it"),
    (r"(?<![\w.])new Button\b|<Button>", "Button is ambiguous: write Sandbox.UI.Button"),
    (r"\bclass\s+\w+\s*:[^{\n]*\b(?:IDamageable|ICollisionListener)\b(?!\.)", "IDamageable / ICollisionListener on a script class is refused"),
    (r"\bGameObject\.Clone\(\s*\"", "GameObject.Clone( path ) is unavailable: use a prefab property"),
    (r"\{\s*get;\s*\}\s*=", "get-only auto-property is refused: use a readonly field"),
    (r"\bResourceLibrary\b", "ResourceLibrary is unavailable: use a prefab property, or GameResource.Load<T>( path )"),
    (r"\bDestroyAsync\s*\(", "DestroyAsync is unavailable"),
    (r"\bawait GameTask\b", "GameTask can't be awaited in a script: await the component's Task.DelaySeconds"),
    (r"\n[ \t]+(?:(?:private|internal)\s+)?enum\s+\w+", "a private nested enum is refused: declare it public or outside the class"),
    (r"(?:^|\n)\s*(?:(?:public|private|protected|static|readonly)\s+)*(?:List|Dictionary|HashSet)<[^;=\n]*\(\w[^;=\n]*\)>\s+\w+\s*(?:=|;|\{)[^\n]*new\(\)", "collection of tuples in a field: the file can't be reloaded, use parallel lists"),
    (r"\bListen\s*\(", "GameObjectSystem.Listen is refused, and a system whose constructor fails keeps every game from loading: use a component"),
    (r"\bGameObjectSystem\s*<", "GameObjectSystem<T> is refused: derive from GameObjectSystem"),
    (r"\bPhysicsBodyType\b", "PhysicsBodyType is unavailable: look for a Rigidbody"),
    (r"\bHasAccess\s*\(", "HasAccess is unavailable: CapFind.OwnedBy"),
]
plain = {"float", "int", "bool", "string", "double", "Vector3", "Color", "Component", "Action", "Transform"}
method = re.compile(r"^[ \t]*(?:\[[^\n]*\][ \t]*)*((?:(?:private|protected|static|virtual|async)\s+)*)(?:void|bool|float|int|string|[A-Z][\w<>?\[\].]*)\s+(\w+)\s*\(([^;{=()]*(?:=[^;{()]*)?)\)\s*(?:\{|=>)", re.M)
for f, t in code.items():
    for pat, text in simple:
        for m in re.finditer(pat, t): report(f, m.start(), text)
    # what an object builds when it starts: saved or copied, it would be there twice
    for m in re.finditer(r"NetworkMode = NetworkMode\.Never\b[^\n]*(?:\n[^\n]*)?", t):
        if "GameObjectFlags.NotSaved" not in m.group(0): report(f, m.start(), "a part made here needs Flags = GameObjectFlags.NotSaved: a copy or a saved game would have it twice")
    for m in re.finditer(linq + r"((?:\w+\.)*)(\w+)\s*\)", t):
        if m.group(2) in statics or m.group(1) in ("char.", "string."): report(f, m.start(), f"static method group {m.group(1)}{m.group(2)} as a delegate: use a lambda")
    for m in method.finditer(t):
        cls = owner(f, m.start(2))
        if cls not in parents or m.group(2) == "if": continue
        if "[Rpc" in t[t.rfind("\n\n", 0, m.start(2)) + 1:m.start(2)].replace("\r", "").rsplit("}", 1)[-1] and not re.search(r"\bp(?:ublic|rotected)\b", m.group(1)):
            report(f, m.start(2), f"make {cls}.{m.group(2)} public: base code can't always call an [Rpc] on a script subclass"); continue
        types = [a.split()[0] for a in re.split(r",(?![^<]*>)", m.group(3)) if a.strip()]
        risky = [x for x in types if x not in plain]
        if risky: report(f, m.start(2), f"make {cls}.{m.group(2)}( {', '.join(risky)} ) public: base code can't call it on a script subclass")

# A private member of ANOTHER object whose class has script subclasses can't be reached (it fails at run time only).
hidden = re.compile(r"^\t(?!public|\[|//|return|using)((?:(?:private|protected|internal|readonly|override|virtual|async)\s+)*)(?!static|const)[\w<>\[\],.? ]+?\s+(\w+)\s*(?:[;({=]|=>)", re.M)
for f, start, end, name in where:
    if name not in parents: continue
    for member in {m.group(2) for m in hidden.finditer(code[f], start, end)}:
        for m in re.finditer(r"\b([a-z_]\w*)[!?]?\." + member + r"\b", code[f][start:end]):
            if m.group(1) not in ("this", "base"): report(f, start + m.start(), f"{m.group(0)}: a private member of another {name} is out of reach, make it public")

# A script class with an update of its own, between a script class above it and one below that adds an interface: with
# another addon that writes "global::" in a declaration, the engine (26.12.18, its issue 12936) refuses every script.
for f, start, end, name in where:
    if bases[name] not in bases or not any(bases[x] == name for x in extra): continue
    m = re.compile(r"\boverride void On(?:Fixed|Pre)?(?:Update|Render)\b").search(code[f], start, end)
    if m: report(f, m.start(), f"{name} can't have its own update: let the classes under it call a plain method (see CapEnergySource.SourceTick)")

# An async method that starts another one itself, without waiting for it, is dropped at its own next await ("The async
# script is no longer current"), without a word in the log: a plain method has to start it.
starters = {m.group(1) for t in code.values() for m in re.finditer(r"\basync\s+Task(?:<[^>\n]*>)?\s+(\w+)\s*\(", t)}
for f, t in code.items():
    for m in re.finditer(r"^(\t+)[^\n]*\basync\s+Task\b[^\n]*\n\1\{\n(.*?)^\1\}", t, re.M | re.S):
        for s in re.finditer(r"_ = (?:\w+[!?]?\.)*(\w+)\(", m.group(2)):
            if s.group(1) in starters and "await" in re.split(r"\breturn;", m.group(2)[s.end():])[0]:
                report(f, m.start(2) + s.start(), f"an async method can't start {s.group(1)} itself and await afterwards: start it from a plain method")

# The scripts of every addon a player has share one space of names: the same name twice and the engine takes none of them.
for f, t in code.items():
    for m in re.finditer(r"^(?:(?:public|internal|sealed|static|partial|readonly) )*(?:class|struct|interface|enum|record(?: struct| class)?|delegate \S+) (?!Cap)(\w+)", t, re.M):
        report(f, m.start(), f"name it Cap{m.group(1)}: another addon may have a {m.group(1)} too")

print(f"{bad} issue(s) in {len(files)} scripts")
sys.exit(1 if bad else 0)
