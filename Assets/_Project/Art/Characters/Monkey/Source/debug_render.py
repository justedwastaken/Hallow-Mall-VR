"""Quick debug: why do Workbench previews look empty? (temporary helper)"""
import math
import os

import bpy
from mathutils import Vector

BASE_DIR = os.path.dirname(os.path.abspath(__file__))

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=os.path.join(BASE_DIR, "monkey_parts.glb"))

# Bright test cube that must be visible if rendering works at all.
bpy.ops.mesh.primitive_cube_add(size=0.3, location=(0.45, 0.0, 1.2))
cube = bpy.context.active_object
cube_mat = bpy.data.materials.new("DebugRed")
cube_mat.use_nodes = True
cube_mat.diffuse_color = (1.0, 0.1, 0.1, 1.0)
cube.data.materials.append(cube_mat)

scene = bpy.context.scene
scene.render.engine = "BLENDER_WORKBENCH"
shading = scene.display.shading
shading.light = "STUDIO"
shading.color_type = "MATERIAL"
shading.show_shadows = False
shading.background_type = "VIEWPORT"
shading.background_color = (0.82, 0.84, 0.88)

scene.render.resolution_x = 480
scene.render.resolution_y = 480

cam_data = bpy.data.cameras.new("DebugCam")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 1.6
cam = bpy.data.objects.new("DebugCam", cam_data)
scene.collection.objects.link(cam)
cam.location = (0.0, -2.6, 0.58)
direction = Vector((0.0, 0.0, 0.58)) - cam.location
cam.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

out = os.path.join(BASE_DIR, "debug_render.png")
scene.render.filepath = out
bpy.ops.render.render(write_still=True)

img = bpy.data.images.load(out)
px = list(img.pixels)
w, h = img.size
print(f"DEBUG: size={w}x{h} min={min(px):.4f} max={max(px):.4f}")

dark = red = 0
min_x, max_x, min_y, max_y = w, -1, h, -1
for i in range(w * h):
    r, g, b, a = px[i * 4:i * 4 + 4]
    if r < 0.3 and g < 0.3 and b < 0.3:
        dark += 1
    if r > 0.6 and g < 0.4 and b < 0.4:
        red += 1
    # non-background = anything far from the viewport background colour
    if abs(r - 0.82) > 0.08 or abs(g - 0.84) > 0.08 or abs(b - 0.88) > 0.08:
        x, y = i % w, i // w
        min_x, max_x = min(min_x, x), max(max_x, x)
        min_y, max_y = min(min_y, y), max(max_y, y)
print(f"DEBUG: dark_pixels={dark} red_pixels={red} content_bbox=({min_x},{min_y})-({max_x},{max_y})")
bpy.data.images.remove(img)
