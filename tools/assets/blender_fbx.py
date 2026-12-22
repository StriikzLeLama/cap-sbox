"""Runs inside a background Blender:  blender -b --factory-startup --python blender_fbx.py -- jobs.json

jobs.json is a list of model descriptions written by convert.py (see dump_job there). For each one this
builds the mesh (and an armature when the model has bones that move), then exports:
  <fbx>              mesh (+ armature in its reference pose)
  <anim_fbx> per seq armature only, one action (when the model has animated sequences)

Units: the scene is set to 1 unit = 1 inch (scale_length 0.0254) and exported with FBX_SCALE_UNITS, so the FBX
declares inches and also stores raw inch values. Axes: identity (Z up, Source/s&box convention).
"""
import json
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"
    s.unit_settings.scale_length = 0.0254


def mat4(m34):
    return Matrix((m34[0], m34[1], m34[2], (0.0, 0.0, 0.0, 1.0)))


def local_mat(pos, quat):
    x, y, z, w = quat
    return Matrix.Translation(Vector(pos)) @ Quaternion((w, x, y, z)).to_matrix().to_4x4()


def build_armature(job):
    arm = bpy.data.armatures.new("skeleton")
    obj = bpy.data.objects.new("skeleton", arm)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    ebs = []
    for b in job["bones"]:
        eb = arm.edit_bones.new(b["name"])
        eb.head = (0, 0, 0)
        eb.tail = (0, 1, 0)
        ebs.append(eb)
    for b, eb in zip(job["bones"], ebs):
        if b["parent"] >= 0:
            eb.parent = ebs[b["parent"]]
        eb.matrix = mat4(b["world"])  # bone Y axis = Source bone Y axis; exported with primary axis Y = no correction
        eb.length = 2.0
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def build_mesh(job, obj_desc, arm_obj):
    """One Blender object per entry of job['objects'] (bodygroup choices), each with only its own vertices."""
    used = sorted({i for t in obj_desc["tris"] for i in t[:3]})
    remap = {old: new for new, old in enumerate(used)}
    verts = [job["verts"][i] for i in used]
    tris = [[remap[t[0]], remap[t[1]], remap[t[2]], t[3]] for t in obj_desc["tris"]]
    me = bpy.data.meshes.new(obj_desc["name"])
    # tris: [a, b, c, material_index], already counter-clockwise
    me.from_pydata([v["p"] for v in verts], [], [t[:3] for t in tris])
    me.polygons.foreach_set("material_index", [t[3] for t in tris])
    uv = me.uv_layers.new(name="UVMap")
    uv.data.foreach_set("uv", [c for t in tris for i in t[:3] for c in (verts[i]["uv"][0], 1.0 - verts[i]["uv"][1])])
    for name in job["materials"]:
        me.materials.append(bpy.data.materials.get(name) or bpy.data.materials.new(name))
    me.normals_split_custom_set([verts[i]["n"] for t in tris for i in t[:3]])
    me.update()
    obj = bpy.data.objects.new(obj_desc["name"], me)
    bpy.context.scene.collection.objects.link(obj)
    if arm_obj:
        groups = [obj.vertex_groups.new(name=b["name"]) for b in job["bones"]]
        for vi, v in enumerate(verts):
            for w, bi in zip(v["w"], v["b"]):
                groups[bi].add([vi], w, "ADD")
        obj.parent = arm_obj
        mod = obj.modifiers.new("skeleton", "ARMATURE")
        mod.object = arm_obj
    return obj


def build_collision(col):
    """All hulls in one mesh, one connected piece per hull (ModelDoc: import_mode HullPerElement)."""
    import bmesh
    bm = bmesh.new()
    for h in col["hulls"]:
        vs = [bm.verts.new(p) for p in h["v"]]
        if h["f"]:
            for f in h["f"]:
                try:
                    bm.faces.new([vs[i] for i in f])
                except ValueError:  # duplicate face
                    pass
        else:
            bmesh.ops.convex_hull(bm, input=vs, use_existing_faces=False)
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    me = bpy.data.meshes.new("collision")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("collision", me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def bake_action(job, arm_obj, seq):
    rest_local = []
    for b in job["bones"]:
        w = mat4(b["world"])
        rest_local.append(mat4(job["bones"][b["parent"]]["world"]).inverted() @ w if b["parent"] >= 0 else w)
    act = bpy.data.actions.new(seq["name"])
    arm_obj.animation_data_create()
    arm_obj.animation_data.action = act
    scene = bpy.context.scene
    scene.render.fps = max(1, round(seq["fps"]))
    scene.frame_start, scene.frame_end = 0, max(0, len(seq["frames"]) - 1)
    for f, frame in enumerate(seq["frames"]):
        for i, (pos, quat) in enumerate(frame):
            pb = arm_obj.pose.bones[i]
            pb.matrix_basis = rest_local[i].inverted() @ local_mat(pos, quat)
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)


def export(path, objs, anim):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Y", axis_up="Z", object_types={"ARMATURE", "MESH"}, mesh_smooth_type="OFF",
        add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=False,
        bake_anim=anim, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
        bake_anim_simplify_factor=0.0, bake_anim_force_startend_keying=True, path_mode="STRIP")


def run(job):
    reset()
    if job.get("only_collision"):
        export(job["collision"]["fbx"], [build_collision(job["collision"])], False)
        return
    arm = build_armature(job) if job["armature"] else None
    meshes = [build_mesh(job, o, arm) for o in job["objects"]]
    export(job["fbx"], meshes + ([arm] if arm else []), False)
    if job.get("collision"):
        export(job["collision"]["fbx"], [build_collision(job["collision"])], False)
    for seq in job.get("anims", []):
        reset()
        arm = build_armature(job)
        bake_action(job, arm, seq)
        export(seq["fbx"], [arm], True)


if __name__ == "__main__":
    jobs = json.load(open(sys.argv[sys.argv.index("--") + 1]))
    failed = []
    for path in jobs:
        job = json.load(open(path))
        try:
            run(job)
            print("FBX OK", job["fbx"])
        except Exception as e:  # keep going: one broken model must not stop the batch
            failed.append(job["fbx"])
            print("FBX FAIL", job["fbx"], repr(e))
    print("FBX DONE", len(jobs) - len(failed), "ok,", len(failed), "failed")
