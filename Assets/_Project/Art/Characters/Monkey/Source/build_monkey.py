r"""Build an original cute stylized chimp VR avatar for Hollow Mall.

Run from this folder (PowerShell):
    & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b -P build_monkey.py

Outputs (written next to this file):
    monkey_parts.glb     - separate named parts for the VR rig
    monkey_avatar.blend  - editable source scene

The design is an original stylized chimp: round cream face mask over
near-black fur, big round ears with pink inner ears, a cream belly patch and
mitten hands with lighter palms. It is not based on, nor a copy of, any
existing game character.
"""

import math
import os

import bpy
from mathutils import Vector

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
GLB_PATH = os.path.join(BASE_DIR, "monkey_parts.glb")
BLEND_PATH = os.path.join(BASE_DIR, "monkey_avatar.blend")


# ---------------------------------------------------------------------------
# Generic helpers
# ---------------------------------------------------------------------------
def reset_scene():
    if bpy.context.object is not None and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for blocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials):
        for block in list(blocks):
            if block.users == 0:
                blocks.remove(block)


def material(name, color, roughness=0.85, metallic=0.0):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    mat.diffuse_color = (*color, 1.0)  # Workbench preview colour
    return mat


def _finish(obj, name, mat, scale=None, rotation=None):
    obj.name = name
    obj.data.name = name
    if scale is not None:
        obj.scale = scale
    if rotation is not None:
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = rotation
    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def sphere(name, radius, location, scale=(1, 1, 1), mat=None, segments=16, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(
        segments=segments, ring_count=rings, radius=radius, location=location
    )
    return _finish(bpy.context.active_object, name, mat, scale)


def cone(name, radius_base, radius_tip, depth, location, direction, mat=None, vertices=12):
    bpy.ops.mesh.primitive_cone_add(
        vertices=vertices,
        radius1=radius_base,
        radius2=radius_tip,
        depth=depth,
        location=location,
    )
    rotation = Vector((0.0, 0.0, 1.0)).rotation_difference(Vector(direction).normalized())
    return _finish(bpy.context.active_object, name, mat, None, rotation)


def tube(name, points, radius, mat, radii=None, resolution=2):
    curve = bpy.data.curves.new(name, "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = radius
    curve.bevel_resolution = resolution
    curve.use_fill_caps = True
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    for i, (point, co) in enumerate(zip(spline.points, points)):
        point.co = (co[0], co[1], co[2], 1.0)
        if radii is not None:
            point.radius = radii[i]
    obj = bpy.data.objects.new(name, curve)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.active_object
    obj.data.materials.append(mat)
    return obj


def join_parts(parts, name):
    if len(parts) == 1:
        obj = parts[0]
        obj.name = name
        obj.data.name = name
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.shade_smooth()
        return obj
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.active_object
    obj.name = name
    obj.data.name = name
    bpy.ops.object.shade_smooth()
    return obj


# ---------------------------------------------------------------------------
# Materials
# ---------------------------------------------------------------------------
def build_materials():
    return {
        "fur": material("Monkey_Fur_NearBlack", (0.024, 0.021, 0.025), 0.9),
        "face": material("Monkey_Face_Cream", (0.93, 0.88, 0.78), 0.8),
        "belly": material("Monkey_Belly_Cream", (0.92, 0.83, 0.67), 0.85),
        "pink": material("Monkey_Ear_Inner_Pink", (0.83, 0.49, 0.50), 0.8),
        "palm": material("Monkey_Palm_Light", (0.72, 0.58, 0.46), 0.75),
        "eye": material("Monkey_Eye_Dark", (0.015, 0.012, 0.010), 0.3),
        "glint": material("Monkey_Eye_Glint", (0.95, 0.95, 0.95), 0.2),
        "nose": material("Monkey_Nose", (0.28, 0.20, 0.16), 0.6),
        "mouth": material("Monkey_Mouth", (0.16, 0.10, 0.09), 0.6),
    }


# ---------------------------------------------------------------------------
# Avatar parts
# ---------------------------------------------------------------------------
def build_head(mats):
    parts = []
    # Round skull + a little fur tuft on top.
    parts.append(sphere("skull", 0.175, (0, 0, 0.92), (1.0, 0.95, 1.0),
                        mats["fur"], segments=24, rings=12))
    parts.append(sphere("tuft_a", 0.045, (0.0, 0.015, 1.085), (1.2, 1.1, 0.75),
                        mats["fur"], segments=12, rings=6))
    parts.append(sphere("tuft_b", 0.030, (0.035, 0.025, 1.065), (1.0, 1.0, 0.8),
                        mats["fur"], segments=10, rings=5))
    parts.append(sphere("tuft_c", 0.028, (-0.032, 0.02, 1.07), (1.0, 1.0, 0.8),
                        mats["fur"], segments=10, rings=5))

    # Cream face mask (the fur cap shows around its rim) + muzzle.
    parts.append(sphere("face_mask", 0.165, (0.0, -0.115, 0.915), (0.90, 0.45, 0.85),
                        mats["face"], segments=24, rings=12))
    parts.append(sphere("muzzle", 0.07, (0.0, -0.175, 0.858), (1.25, 0.8, 0.75),
                        mats["face"], segments=16, rings=8))

    # Nostrils.
    for sx in (-1, 1):
        parts.append(sphere("nostril", 0.007, (sx * 0.014, -0.229, 0.872),
                            (1.0, 0.5, 0.8), mats["nose"], segments=8, rings=4))

    # Eyes with a tiny highlight.
    for sx in (-1, 1):
        parts.append(sphere("eye", 0.020, (sx * 0.052, -0.185, 0.945),
                            (1.0, 0.6, 1.15), mats["eye"], segments=12, rings=6))
        parts.append(sphere("eye_glint", 0.0052, (sx * 0.057, -0.198, 0.951),
                            (1, 1, 1), mats["glint"], segments=8, rings=4))

    # Smile arc hugging the muzzle surface.
    smile_points = []
    for i in range(9):
        t = -1.0 + 2.0 * i / 8.0
        x = 0.042 * t
        z = 0.836 + 0.020 * t * t
        nx = x / 0.0875
        nz = (z - 0.858) / 0.0525
        rem = math.sqrt(max(0.0, 1.0 - nx * nx - nz * nz))
        y = -0.175 - 0.056 * rem - 0.004
        smile_points.append((x, y, z))
    parts.append(tube("smile", smile_points, 0.0045, mats["mouth"]))

    # Big round ears with pink inner ears.
    for sx in (-1, 1):
        parts.append(sphere("ear", 0.075, (sx * 0.165, 0.005, 0.965), (1.0, 0.55, 1.0),
                            mats["fur"], segments=16, rings=8))
        parts.append(sphere("ear_inner", 0.050, (sx * 0.168, -0.028, 0.965),
                            (0.7, 0.35, 0.75), mats["pink"], segments=14, rings=7))

    return join_parts(parts, "Head")


def build_torso(mats):
    parts = [
        sphere("body", 0.15, (0.0, 0.0, 0.60), (1.0, 0.8, 1.3),
               mats["fur"], segments=24, rings=12),
        sphere("belly", 0.11, (0.0, -0.105, 0.56), (0.9, 0.35, 1.15),
               mats["belly"], segments=16, rings=8),
    ]
    return join_parts(parts, "Torso")


def build_forearm(side, mats):
    # side: +1 = character's right (+X), -1 = character's left (-X)
    shoulder = Vector((side * 0.128, 0.0, 0.695))
    wrist = Vector((side * 0.24, -0.03, 0.395))
    direction = wrist - shoulder
    parts = [
        sphere("shoulder", 0.055, shoulder, (1, 1, 1), mats["fur"], segments=14, rings=7),
        cone("arm", 0.048, 0.034, direction.length, (shoulder + wrist) / 2.0,
             direction, mats["fur"], vertices=14),
        sphere("wrist", 0.036, wrist, (1, 1, 1), mats["fur"], segments=12, rings=6),
    ]
    name = "RightForearm" if side > 0 else "LeftForearm"
    return join_parts(parts, name)


def build_hand(side, mats):
    wrist = Vector((side * 0.24, -0.03, 0.395))
    direction = Vector((side * 0.112, -0.03, -0.30)).normalized()
    h = wrist + direction * 0.045  # palm centre

    parts = [
        sphere("palm", 0.048, h, (1.0, 0.62, 1.15), mats["fur"], segments=16, rings=8),
        sphere("palm_patch", 0.036, h + Vector((0, -0.026, -0.004)),
               (0.9, 0.35, 1.05), mats["palm"], segments=12, rings=6),
    ]
    # Four stubby fingers.
    for i, off in enumerate((-0.025, -0.0085, 0.0085, 0.025)):
        length_scale = 1.65 if i in (1, 2) else 1.45
        parts.append(sphere(
            "finger", 0.0155,
            (h.x + off, h.y - 0.008, h.z - 0.055),
            (0.85, 0.8, length_scale), mats["palm"], segments=8, rings=6,
        ))
    # Thumb on the body-facing side.
    parts.append(sphere("thumb", 0.016, h + Vector((-side * 0.042, -0.012, -0.012)),
                        (0.8, 0.8, 1.3), mats["palm"], segments=8, rings=6))

    hand = join_parts(parts, "Hand")
    hand.rotation_mode = "QUATERNION"
    hand.rotation_quaternion = Vector((0, 0, -1)).rotation_difference(direction)
    hand.name = "RightHand" if side > 0 else "LeftHand"
    hand.data.name = hand.name
    return hand


def build_tail(mats):
    points = [
        (0.000, 0.085, 0.500), (0.004, 0.120, 0.487), (0.008, 0.155, 0.483),
        (0.013, 0.188, 0.489), (0.018, 0.216, 0.504), (0.022, 0.238, 0.526),
        (0.024, 0.252, 0.553), (0.023, 0.258, 0.581), (0.019, 0.255, 0.607),
        (0.013, 0.245, 0.628), (0.006, 0.232, 0.642),
    ]
    radii = [1.0 - 0.65 * i / (len(points) - 1) for i in range(len(points))]
    tail = tube("tail_mesh", points, 0.014, mats["fur"], radii=radii)
    return join_parts([tail], "Tail")


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------
def main():
    reset_scene()
    mats = build_materials()

    build_head(mats)
    build_torso(mats)
    build_forearm(-1, mats)
    build_forearm(1, mats)
    build_hand(-1, mats)
    build_hand(1, mats)
    build_tail(mats)

    # Bake rotation/scale so every exported node is clean.
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    print("\n=== Part statistics ===")
    total = 0
    for ob in sorted(bpy.context.scene.objects, key=lambda o: o.name):
        if ob.type == "MESH":
            ob.data.calc_loop_triangles()
            tris = len(ob.data.loop_triangles)
            total += tris
            print(f"{ob.name}: {tris} tris")
    print(f"TOTAL: {total} tris")

    bpy.ops.export_scene.gltf(filepath=GLB_PATH, export_format="GLB")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print(f"Exported: {GLB_PATH}")
    print(f"Saved:    {BLEND_PATH}")


if __name__ == "__main__":
    main()
