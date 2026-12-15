r"""Verify monkey_parts.glb by re-importing it and printing per-part stats.

Also renders Workbench preview images (front + three-quarter) next to the GLB.

Run from this folder (PowerShell):
    & "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b -P verify_monkey.py
"""

import math
import os

import bpy
from mathutils import Vector

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
GLB_PATH = os.path.join(BASE_DIR, "monkey_parts.glb")

# Clean default scene.
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)

# Import the exported GLB.
bpy.ops.import_scene.gltf(filepath=GLB_PATH)

print("\n=== GLB contents ===")
total = 0
for ob in sorted(bpy.context.scene.objects, key=lambda o: o.name):
    if ob.type != "MESH":
        print(f"{ob.name}: <{ob.type}>")
        continue
    mesh = ob.data
    mesh.calc_loop_triangles()
    tris = len(mesh.loop_triangles)
    total += tris
    mats = [m.name if m else "None" for m in mesh.materials]
    dims = tuple(round(v, 3) for v in ob.dimensions)
    print(f"{ob.name}: {tris} tris, {len(mesh.vertices)} verts, dims={dims}, "
          f"hide_render={ob.hide_render}, materials={mats}")
print(f"TOTAL TRIANGLES: {total}")


def render_preview(name, location, ortho_scale=1.5, target=(0.0, 0.0, 0.58)):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    try:
        shading = scene.display.shading
        shading.light = "STUDIO"
        shading.color_type = "MATERIAL"
        shading.show_shadows = True
        shading.show_cavity = True
        shading.background_type = "VIEWPORT"
        shading.background_color = (0.82, 0.84, 0.88)
    except Exception:
        pass
    scene.render.resolution_x = 720
    scene.render.resolution_y = 720
    scene.render.film_transparent = False

    cam_data = bpy.data.cameras.new(name)
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = ortho_scale
    cam = bpy.data.objects.new(name, cam_data)
    scene.collection.objects.link(cam)
    cam.location = location
    direction = Vector(target) - cam.location
    cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    scene.camera = cam

    scene.render.filepath = os.path.join(BASE_DIR, name + ".png")
    bpy.ops.render.render(write_still=True)
    print(f"Rendered {scene.render.filepath}")


try:
    render_preview("preview_front", (0.0, -2.6, 0.58))
    render_preview("preview_three_quarter", (1.8, -1.8, 0.95), ortho_scale=1.6)
except Exception as exc:  # rendering is a nice-to-have, never block verification
    print("Preview render skipped:", exc)
