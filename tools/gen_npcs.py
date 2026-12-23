"""Generate the .prefab and .sent of CAP's four NPCs in cap_sbox/Assets/cap/npcs/.

Run: python tools/gen_npcs.py   (idempotent: GUIDs are derived from the names)

CAP's are Half-Life 2's metropolice and citizen with another model, health and weapon
(reference/cap_lua/lua/stargate/shared/misc.lua, list "CAP.NPC"). These are Sandbox's CombatNpc in the same way:
its AI, its citizen animations, CAP's health and weapon, hostile like the metropolice or friendly like the citizen.
CAP's body is worn like clothes by the hidden human (tools/assets/bodies.py).
"""
import json
import uuid
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "cap_sbox" / "Assets" / "cap" / "npcs"

def combat(kind, count):
    """Sandbox's own soldier lines."""
    return [f"#npc.speech.combat.{kind}.{i + 1}" for i in range(count)]


# file stem, title, health, weapon prefab, friendly, body, lines on spotting someone, taunts
NPCS = [
    ("wraith", "Wraith", 300, "wraith_stunner", False, "pg_props/pg_charaktere/pg_wraith_test", [], []),
    ("prior", "Prior", 200, "ori_staff", False, "tiny/playermodels/prior_pm", ["Hallowed are the Ori."], ["Hallowed are the Ori."]),
    ("goauld", "Goa'uld", 200, "staff", False, "viktork/player/anubis", ["Jaffa, kree!"], ["Kneel before your god!"]),
    ("sg_soldier", "SG Soldier", 200, "p90", True, "viktork/player/scout_tau", combat("spot", 7), combat("taunt", 8)),
]


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap_sbox/npcs/" + "/".join(parts)))


def comp(stem, kind, **values):
    return {"__type": kind, "__guid": guid(stem, kind), "__enabled": True, "Flags": 0, **values}


def go(stem, name, components, children=(), tags=""):
    return {"__guid": guid(stem, "go", name), "__version": 2, "Flags": 0, "Name": name, "Position": "0,0,0",
            "Rotation": "0,0,0,1", "Scale": "1,1,1", "Tags": tags, "Enabled": True, "NetworkMode": 2, "NetworkFlags": 0,
            "NetworkOrphaned": 0, "NetworkTransmit": True, "OwnerTransfer": 1,
            "Components": components, "Children": list(children)}


def write(stem, title, health, weapon, friendly, model, spot, taunt):
    body = {"_type": "component", "component_id": guid(stem, "Sandbox.SkinnedModelRenderer"),
            "go": guid(stem, "go", "body"), "component_type": "SkinnedModelRenderer"}
    soldier = friendly
    root = go(stem, stem, tags="npc", components=[
        comp(stem, "Sandbox.NavMeshAgent", Acceleration=150, Height=64, Radius=16, MaxSpeed=120, Separation=0.25,
             UpdatePosition=True, UpdateRotation=False),
        comp(stem, "Sandbox.Npcs.CombatNpc.CombatNpc", DisplayName=title, Health=health, Friendly=friendly,
             Renderer=body, FollowDistance=256 if friendly else 150, IdleBehaviour="Patrol", PatrolRadius=2048,
             WeaponChoices=[{"_type": "gameobject", "prefab": f"cap/weapons/{weapon}.prefab"}],
             SpotLines=spot, TauntLines=taunt, PainLines=combat("pain", 5) if soldier else [],
             PatrolLines=combat("patrol", 8) if soldier else []),
        comp(stem, "Sandbox.Npcs.Layers.NavigationLayer", RunDistance=200, RunSpeed=150, StopDistance=10, TurnSpeed=4, WalkSpeed=85),
        comp(stem, "Sandbox.Npcs.Layers.AnimationLayer", EnableFootstepSounds=True, FootstepVolume=1),
        comp(stem, "Sandbox.Npcs.CitizenNpcAnimator"),
        comp(stem, "Sandbox.Npcs.Layers.SpeechLayer"),
        comp(stem, "Sandbox.Npcs.Layers.SensesLayer", FieldOfView=200, HearingRange=1200, QuietSpeed=120, SightRange=8192,
             ScanTags="player,npc"),
        comp(stem, "Sandbox.Rigidbody", AngularDamping=2, LinearDamping=0.5, MassOverride=90, MotionEnabled=False, Gravity=True,
             Locking={"X": False, "Y": False, "Z": False, "Pitch": True, "Yaw": False, "Roll": True}),
    ], children=[
        go(stem, "body", [
            comp(stem, "Sandbox.SkinnedModelRenderer", Model="models/citizen_human/human.vmdl", BodyGroups=0, CreateBoneObjects=True,
                 UseAnimGraph=True, RenderType="On", Tint="1,1,1,1",
                 Animation={"Graph": "animations/sandbox_player.ag",
                            "Parameters": {"floats": {"scale_height": 1, "scale_heel": 0}}}),
            comp(stem, "Sandbox.ModelHitboxes", Renderer=body, Target={"_type": "gameobject", "go": guid(stem, "go", stem)}),
        ], [go(stem, "clothes", [{**comp(stem, "Sandbox.SkinnedModelRenderer", Model=f"models/{model}.vmdl", BoneMergeTarget=body,
                                          RenderType="On", Tint="1,1,1,1"), "__guid": guid(stem, "clothes")}])]),
        go(stem, "collider", [comp(stem, "Sandbox.BoxCollider", Center="0,0,37.5", Scale="25,25,75")]),
    ])
    doc = {"RootObject": root, "ResourceVersion": 2, "ShowInMenu": False, "MenuPath": None, "MenuIcon": None,
           "DontBreakAsTemplate": False, "__references": [], "__version": 2}
    (OUT / f"{stem}.prefab").write_text(json.dumps(doc, indent=2), encoding="utf-8")
    sent = {"Prefab": f"cap/npcs/{stem}.prefab", "Title": title,
            "Description": "Follows you when used." if friendly else "Hostile.", "Category": "Npc/Humanoid",
            "__references": [], "__version": 0}
    (OUT / f"{stem}.sent").write_text(json.dumps(sent, indent=2), encoding="utf-8")


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    for npc in NPCS:
        write(*npc)
    print(f"{len(NPCS)} NPCs written to {OUT}")
