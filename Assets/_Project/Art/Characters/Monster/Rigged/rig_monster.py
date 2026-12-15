"""Rig the Hollow Mall monster (monster_VR.glb) and export monster_rigged.fbx.

Builds a ~37 bone armature that follows the hunched sculpt, skins the mesh parts
with automatic weights, then fixes the parts that auto weights cannot handle:
eyes (100% Eye_L / Eye_R), teeth (upper -> Head, lower -> Jaw), fingers, toes
and claws.  Exports a Y-up FBX ready for Unity.

Run headless:
    & "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" -b -P rig_monster.py
"""
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT = r"C:\Users\ELITE\Documents\Default Project\HollowMall"
MONSTER = os.path.join(PROJECT, "Assets", "_Project", "Art", "Characters", "Monster")
SRC_GLB = os.path.join(MONSTER, "Source", "monster_VR.glb")
OUT_DIR = os.path.join(MONSTER, "Rigged")
OUT_FBX = os.path.join(OUT_DIR, "monster_rigged.fbx")


def log(*a):
    print("[rig]", *a, flush=True)


# --------------------------------------------------------------------------- helpers
def loose_parts(obj):
    """Return lists of vertex indices, one per connected component."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    seen = set()
    parts = []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack = [v]
        comp = []
        seen.add(v.index)
        while stack:
            cur = stack.pop()
            comp.append(cur.index)
            for e in cur.link_edges:
                o = e.other_vert(cur)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
        parts.append(comp)
    bm.free()
    return parts


def part_info(obj, comp):
    cos = [obj.data.vertices[i].co.copy() for i in comp]
    ctr = sum(cos, Vector()) / len(cos)
    ys = [c.y for c in cos]
    zs = [c.z for c in cos]
    return dict(verts=comp, cos=cos, center=ctr, ymin=min(ys), ymax=max(ys),
                zmin=min(zs), zmax=max(zs))


def point_segment_dist(p, a, b):
    ab = b - a
    t = 0.0 if ab.length_squared == 0 else max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length


# --------------------------------------------------------------------------- import
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC_GLB)
objs = {n: bpy.data.objects[n] for n in ("body", "fingers_toes", "claws", "teeth", "eyes")}
body, fingers, claws, teeth, eyes = (objs[n] for n in ("body", "fingers_toes", "claws", "teeth", "eyes"))
meshes = [body, fingers, claws, teeth, eyes]
log("imported", SRC_GLB)

# --------------------------------------------------------------------------- digit parts
# Hand finger tubes and foot toe tubes are separate loose parts; read their
# knuckle / tip positions so the finger bones sit inside the actual mesh.
hand_digits, foot_digits = [], []
for comp in loose_parts(fingers):
    info = part_info(fingers, comp)
    if info["ymax"] < -0.5:  # hands reach the floor far in front of the body
        info["side"] = "L" if info["center"].x > 0 else "R"
        info["base"] = sum((c for c in info["cos"] if c.y > info["ymax"] - 0.03), Vector())
        info["base"] /= max(1, sum(1 for c in info["cos"] if c.y > info["ymax"] - 0.03))
        info["tip"] = sum((c for c in info["cos"] if c.y < info["ymin"] + 0.03), Vector())
        info["tip"] /= max(1, sum(1 for c in info["cos"] if c.y < info["ymin"] + 0.03))
        hand_digits.append(info)
    else:
        info["side"] = "L" if info["center"].x > 0 else "R"
        foot_digits.append(info)

digit_specs = []  # (bone_name, base, tip, side, part_verts)
for side in ("L", "R"):
    parts = [p for p in hand_digits if p["side"] == side]
    thumb = max(parts, key=lambda p: p["base"].y)  # thumb knuckle sits closest to the wrist
    fingers_ = sorted((p for p in parts if p is not thumb),
                      key=lambda p: abs(p["base"].x - thumb["base"].x))
    digit_specs.append(("Thumb_" + side, thumb["base"], thumb["tip"], side, thumb["verts"]))
    for i, p in enumerate(fingers_, 1):
        digit_specs.append((f"Finger_{i:02d}_{side}", p["base"], p["tip"], side, p["verts"]))
log("hand digits:", [d[0] for d in digit_specs])

# --------------------------------------------------------------------------- armature
arm_data = bpy.data.armatures.new("MonsterRig")
arm = bpy.data.objects.new("MonsterRig", arm_data)
bpy.context.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')

bone_geo = {}  # name -> (head, tail) for later nearest-bone queries


def add_bone(name, head, tail, parent=None, connect=False, deform=True):
    eb = arm_data.edit_bones.new(name)
    eb.head = Vector(head)
    eb.tail = Vector(tail)
    if parent:
        eb.parent = arm_data.edit_bones[parent]
        eb.use_connect = connect
    eb.use_deform = deform
    bone_geo[name] = (eb.head.copy(), eb.tail.copy())
    return eb


# Core skeleton.  Coordinates are Blender Z-up, meters; they follow the SDF
# landmark joints of the sculpt so the rest pose IS the hunched pose.
add_bone("Root", (0, 0, 0), (0, 0, 0.25), deform=False)
add_bone("Hips", (0, .50, .88), (0, .15, .95), "Root")
add_bone("Spine_01", (0, .15, .95), (0, -.20, 1.12), "Hips", True)
add_bone("Spine_02", (0, -.20, 1.12), (0, -.42, 1.27), "Spine_01", True)
add_bone("Spine_03", (0, -.42, 1.27), (0, -.54, 1.33), "Spine_02", True)
add_bone("Chest", (0, -.54, 1.33), (0, -.68, 1.37), "Spine_03", True)
add_bone("Neck", (0, -.68, 1.37), (0, -.78, 1.39), "Chest", True)
add_bone("Head", (0, -.78, 1.39), (0, -1.00, 1.35), "Neck", True)
add_bone("Jaw", (0, -.76, 1.29), (0, -.97, 1.00), "Head")
add_bone("Eye_L", (.072, -.985, 1.395), (.072, -1.05, 1.395), "Head")
add_bone("Eye_R", (-.072, -.985, 1.395), (-.072, -1.05, 1.395), "Head")

for s, suf in ((1, "L"), (-1, "R")):
    add_bone(f"Shoulder_{suf}", (s * .10, -.38, 1.26), (s * .30, -.28, 1.23), "Chest")
    add_bone(f"UpperArm_{suf}", (s * .30, -.28, 1.23), (s * .66, -.12, .95), f"Shoulder_{suf}", True)
    add_bone(f"Forearm_{suf}", (s * .66, -.12, .95), (s * .50, -.84, .16), f"UpperArm_{suf}", True)
    add_bone(f"Hand_{suf}", (s * .50, -.84, .16), (s * .475, -1.03, .085), f"Forearm_{suf}", True)
    add_bone(f"Thigh_{suf}", (s * .20, .45, .88), (s * .42, .08, .52), "Hips")
    add_bone(f"Shin_{suf}", (s * .42, .08, .52), (s * .30, .52, .11), f"Thigh_{suf}", True)
    add_bone(f"Foot_{suf}", (s * .30, .52, .11), (s * .30, .35, .05), f"Shin_{suf}", True)
    add_bone(f"Toe_{suf}", (s * .30, .35, .05), (s * .30, .20, .035), f"Foot_{suf}", True)

# One curl bone per finger, inside each finger tube.
for name, base, tip, side, _verts in digit_specs:
    add_bone(name, base, base + (tip - base) * 0.85, f"Hand_{side}")

# Consistent roll so animators get predictable local axes.
for eb in arm_data.edit_bones:
    d = (eb.tail - eb.head).normalized()
    eb.align_roll(Vector((0, 0, 1)) if abs(d.z) < 0.9 else Vector((0, -1, 0)))

bpy.ops.object.mode_set(mode='OBJECT')
log("armature built:", len(arm_data.bones), "bones")

# --------------------------------------------------------------------------- skinning
def select_only(objs_, active):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs_:
        o.select_set(True)
    bpy.context.view_layer.objects.active = active


def try_auto_weights():
    select_only(meshes, arm)
    try:
        bpy.ops.object.parent_set(type='ARMATURE_AUTO')
        return True
    except RuntimeError as e:
        log("ARMATURE_AUTO failed:", e)
        return False


def fallback_weights(obj):
    """Simple capsule-distance weights, only used if bone heat fails."""
    bones = [b for b in arm.data.bones if b.use_deform]
    groups = {b.name: obj.vertex_groups.new(name=b.name) for b in bones}
    for v in obj.data.vertices:
        ds = []
        for b in bones:
            h = arm.matrix_world @ b.head_local
            t = arm.matrix_world @ b.tail_local
            ds.append((point_segment_dist(v.co, h, t), b.name))
        ds.sort()
        nearest = ds[:4]
        ws = [(1.0 / (d + 1e-4) ** 2, n) for d, n in nearest]
        tot = sum(w for w, _ in ws)
        for w, n in ws:
            groups[n].add([v.index], w / tot, 'REPLACE')


auto_ok = try_auto_weights()
if not auto_ok:
    for m in meshes:
        if not any(md.type == 'ARMATURE' for md in m.modifiers):
            select_only([m], arm)
            bpy.ops.object.parent_set(type='ARMATURE_NAME')
            fallback_weights(m)
for m in meshes:  # guarantee an armature modifier on every part
    if not any(md.type == 'ARMATURE' for md in m.modifiers):
        md = m.modifiers.new("Armature", 'ARMATURE')
        md.object = arm

# --------------------------------------------------------------------------- weight fixes
def set_weights(obj, verts, bone_name):
    for vg in obj.vertex_groups:
        vg.remove(verts)
    vg = obj.vertex_groups.get(bone_name) or obj.vertex_groups.new(name=bone_name)
    vg.add(verts, 1.0, 'REPLACE')


# Eyes: 100% to their eye bone (+X is the character's left).
eye_l = [v.index for v in eyes.data.vertices if v.co.x > 0]
eye_r = [v.index for v in eyes.data.vertices if v.co.x <= 0]
eyes.vertex_groups.clear()
set_weights(eyes, eye_l, "Eye_L")
set_weights(eyes, eye_r, "Eye_R")
# Eye bones must only drive the eyeballs, never the socket skin.
for m in (body, fingers, claws, teeth):
    for gname in ("Eye_L", "Eye_R"):
        vg = m.vertex_groups.get(gname)
        if vg:
            m.vertex_groups.remove(vg)
log("eyes fixed:", len(eye_l), "-> Eye_L,", len(eye_r), "-> Eye_R")

# Teeth: each tooth is a loose part; the narrow end is the tip.  Upper teeth
# point down (tip low) and follow Head, lower teeth point up and follow Jaw.
def spread(pts):
    if not pts:
        return 0.0
    ctr = sum(pts, Vector()) / len(pts)
    return max((p - ctr).length for p in pts)


teeth.vertex_groups.clear()
n_head = n_jaw = 0
for comp in loose_parts(teeth):
    info = part_info(teeth, comp)
    span = info["zmax"] - info["zmin"]
    lo = [c for c in info["cos"] if c.z < info["zmin"] + 0.15 * span]
    hi = [c for c in info["cos"] if c.z > info["zmax"] - 0.15 * span]
    if spread(lo) < spread(hi):  # narrow end at the bottom -> upper tooth
        set_weights(teeth, comp, "Head")
        n_head += 1
    else:
        set_weights(teeth, comp, "Jaw")
        n_jaw += 1
log(f"teeth fixed: {n_head} upper -> Head, {n_jaw} lower -> Jaw")

# Fingers / toes / claws: rigid 100% assignment to their own digit bone.
for name, _base, _tip, _side, verts in digit_specs:
    set_weights(fingers, verts, name)
for info in foot_digits:
    set_weights(fingers, info["verts"], "Toe_" + info["side"])

# Claws: hand claws snap to the finger whose fingertip ring is nearest, foot
# claws to the Toe bone (the spec has no per-toe bones).
for comp in loose_parts(claws):
    info = part_info(claws, comp)
    if info["center"].y < -0.5:
        best = min(digit_specs, key=lambda d: (d[2] - info["center"]).length)[0]
    else:
        best = "Toe_L" if info["center"].x > 0 else "Toe_R"
    set_weights(claws, comp, best)
log("claws fixed -> finger tips / toes")

# Unity-friendly: max 4 influences per vertex, normalized.
for m in meshes:
    select_only([m], m)
    bpy.ops.object.vertex_group_limit_total(limit=4)
    bpy.ops.object.vertex_group_normalize_all(lock_active=False)
    # Drop groups that ended up with no weights (auto weights creates many).
    used = {m.vertex_groups[g.group].name for v in m.data.vertices for g in v.groups if g.weight > 0}
    for vg in list(m.vertex_groups):
        if vg.name not in used:
            m.vertex_groups.remove(vg)

# --------------------------------------------------------------------------- export
os.makedirs(OUT_DIR, exist_ok=True)
select_only(meshes + [arm], arm)
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL',
    apply_unit_scale=True,
    global_scale=1.0,
    axis_forward='-Z',
    axis_up='Y',
    add_leaf_bones=False,
    bake_anim=False,
    colors_type='SRGB',
    mesh_smooth_type='OFF',
)

log("EXPORTED:", OUT_FBX)
log("bones:", len(arm.data.bones))
for m in meshes:
    log(f"  {m.name}: {len(m.vertex_groups)} vertex groups, modifiers={[md.type for md in m.modifiers]}")
