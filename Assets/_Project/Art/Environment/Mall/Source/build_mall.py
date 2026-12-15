"""HOLLOW MALL - procedural blockout builder (Blender 5.x, headless).

    blender -b -P build_mall.py

Builds a two-storey 90 x 60 m abandoned-mall blockout out of primitives,
organises the objects into per-zone collections, assigns flat zone materials
and exports mall_blockout.glb (GLB) next to this script.

Blender is Z-up, 1 unit = 1 metre, world origin = mall centre.
"""
import bpy
import bmesh
import json
import math
import os
import struct
import sys

OUT_DIR = os.path.dirname(os.path.abspath(__file__))
GLB_PATH = os.path.join(OUT_DIR, "mall_blockout.glb")

# Mall envelope (half extents) / heights.
MALL_HX, MALL_HY = 45.0, 30.0
FLOOR_H = 4.5          # L2 walking surface
CEIL_H = 9.0           # atrium / roof height
WALL_T = 0.4
ATR_X, ATR_Y = 15.0, 12.0   # atrium half extents (L1 floor)
OPEN_X, OPEN_Y = 11.0, 8.0  # L2 atrium opening half extents

COLLECTIONS = {}
MATS = {}

TAU = math.tau
R = math.radians


# --------------------------------------------------------------------------- scene reset
def reset_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for coll_ in list(bpy.data.collections):
        bpy.data.collections.remove(coll_)
    for datablocks in (bpy.data.meshes, bpy.data.materials, bpy.data.curves,
                       bpy.data.cameras, bpy.data.lights, bpy.data.images):
        for block in list(datablocks):
            if block.users == 0:
                datablocks.remove(block)


def coll(name):
    if name not in COLLECTIONS:
        c = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(c)
        COLLECTIONS[name] = c
    return COLLECTIONS[name]


def mat(name, color, alpha=1.0, metallic=0.0, roughness=0.6, emission=None):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")

    def setin(key, val):
        if bsdf is not None and key in bsdf.inputs:
            bsdf.inputs[key].default_value = val

    setin("Base Color", (*color, 1.0))
    setin("Metallic", metallic)
    setin("Roughness", roughness)
    if alpha < 1.0:
        setin("Alpha", alpha)
        if hasattr(m, "blend_method"):
            m.blend_method = 'BLEND'
        if hasattr(m, "surface_render_method"):
            m.surface_render_method = 'DITHERED'
    if emission is not None:
        setin("Emission Color", (*emission, 1.0))
        setin("Emission Strength", 2.0)
    m.diffuse_color = (*color, alpha)
    MATS[name] = m
    return m


# --------------------------------------------------------------------------- primitives
def _obj(name, mesh, collection, material):
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    if material is not None:
        obj.data.materials.append(material)
    return obj


def box(name, collection, material, size, loc=(0, 0, 0), rot=(0, 0, 0)):
    sx, sy, sz = size
    hx, hy, hz = sx / 2.0, sy / 2.0, sz / 2.0
    verts = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
             (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
    faces = [(0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1),
             (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate()
    me.update()
    o = _obj(name, me, collection, material)
    o.location = loc
    o.rotation_euler = rot
    return o


def cyl(name, collection, material, radius, depth, loc=(0, 0, 0), rot=(0, 0, 0),
        segs=12, r2=None):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs,
                          radius1=radius, radius2=(radius if r2 is None else r2),
                          depth=depth)
    bm.to_mesh(me)
    bm.free()
    me.validate()
    me.update()
    o = _obj(name, me, collection, material)
    o.location = loc
    o.rotation_euler = rot
    return o


def cone(name, collection, material, radius, depth, loc=(0, 0, 0), rot=(0, 0, 0), segs=8):
    return cyl(name, collection, material, radius, depth, loc, rot, segs, r2=0.02)


def sphere(name, collection, material, radius, loc=(0, 0, 0), u=8, v=6):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=radius)
    bm.to_mesh(me)
    bm.free()
    me.validate()
    me.update()
    o = _obj(name, me, collection, material)
    o.location = loc
    return o


def plane(name, collection, material, size, loc, rot=(0, 0, 0)):
    sx, sy = size
    verts = [(-sx / 2, -sy / 2, 0), (sx / 2, -sy / 2, 0),
             (sx / 2, sy / 2, 0), (-sx / 2, sy / 2, 0)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], [(0, 1, 2, 3)])
    me.validate()
    me.update()
    o = _obj(name, me, collection, material)
    o.location = loc
    o.rotation_euler = rot
    return o


# --------------------------------------------------------------------------- structural helpers
def wall_x(prefix, C, m, x, y0, y1, z0=0.0, z1=4.2, t=0.3, gap=None):
    """Wall running along Y at fixed X (optionally with a door gap)."""
    if gap is None:
        box(prefix, C, m, (t, y1 - y0, z1 - z0), (x, (y0 + y1) / 2, (z0 + z1) / 2))
        return
    a, b = gap
    if a > y0:
        box(prefix + "_A", C, m, (t, a - y0, z1 - z0), (x, (y0 + a) / 2, (z0 + z1) / 2))
    if b < y1:
        box(prefix + "_B", C, m, (t, y1 - b, z1 - z0), (x, (b + y1) / 2, (z0 + z1) / 2))
    box(prefix + "_Header", C, m, (t, b - a, z1 - 3.0), (x, (a + b) / 2, (3.0 + z1) / 2))


def wall_y(prefix, C, m, y, x0, x1, z0=0.0, z1=4.2, t=0.3, gap=None):
    """Wall running along X at fixed Y (optionally with a door gap)."""
    if gap is None:
        box(prefix, C, m, (x1 - x0, t, z1 - z0), ((x0 + x1) / 2, y, (z0 + z1) / 2))
        return
    a, b = gap
    if a > x0:
        box(prefix + "_A", C, m, (a - x0, t, z1 - z0), ((x0 + a) / 2, y, (z0 + z1) / 2))
    if b < x1:
        box(prefix + "_B", C, m, (x1 - b, t, z1 - z0), ((b + x1) / 2, y, (z0 + z1) / 2))
    box(prefix + "_Header", C, m, (b - a, t, z1 - 3.0), ((a + b) / 2, y, (3.0 + z1) / 2))


def railing(prefix, C, m, x0, y0, x1, y1, z, h=1.1, gaps=()):
    """Axis-aligned L2 railing (climbable): top rail, kick plate and posts."""
    if x0 == x1:
        axis, fixed = 'y', x0
        a, b = sorted((y0, y1))
    else:
        axis, fixed = 'x', y0
        a, b = sorted((x0, x1))
    segs = [(a, b)]
    for g0, g1 in gaps:
        new = []
        for s0, s1 in segs:
            if g1 <= s0 or g0 >= s1:
                new.append((s0, s1))
                continue
            if g0 > s0:
                new.append((s0, g0))
            if g1 < s1:
                new.append((g1, s1))
        segs = new
    for idx, (s0, s1) in enumerate(segs, 1):
        L = s1 - s0
        if L < 0.3:
            continue
        mid = (s0 + s1) / 2.0
        if axis == 'x':
            box(f"{prefix}_Rail_{idx}", C, m, (L, 0.09, 0.09), (mid, fixed, z + h))
            box(f"{prefix}_Kick_{idx}", C, m, (L, 0.06, 0.10), (mid, fixed, z + 0.12))
        else:
            box(f"{prefix}_Rail_{idx}", C, m, (0.09, L, 0.09), (fixed, mid, z + h))
            box(f"{prefix}_Kick_{idx}", C, m, (0.06, L, 0.10), (fixed, mid, z + 0.12))
        n = max(1, int(L // 2.0))
        for i in range(n + 1):
            p = s0 + L * i / n
            if axis == 'x':
                box(f"{prefix}_Post_{idx}_{i}", C, m, (0.06, 0.06, h), (p, fixed, z + h / 2))
            else:
                box(f"{prefix}_Post_{idx}_{i}", C, m, (0.06, 0.06, h), (fixed, p, z + h / 2))


def shop(prefix, C, rect, front, wall_m, sign_m, glass_m=None, accent_m=None,
         shutter=False, shutter_m=None, shutter_frac=0.5, interior=None, floor_m=None,
         h=4.2, t=0.25):
    """One storefront unit. `front` is the side facing the mall ('S','N','E','W')."""
    x0, y0, x1, y1 = rect
    cx, cy = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    if front in ('S', 'N'):
        W, D = x1 - x0, y1 - y0
    else:
        W, D = y1 - y0, x1 - x0
    rot = {'S': 0.0, 'N': math.pi, 'W': -math.pi / 2, 'E': math.pi / 2}[front]
    cr, sr = math.cos(rot), math.sin(rot)

    def place(lx, ly, lz):
        return (cx + lx * cr - ly * sr, cy + lx * sr + ly * cr, lz)

    def lbox(name, m, size, lloc, lrot=(0.0, 0.0, 0.0)):
        box(name, C, m, size, place(*lloc), (lrot[0], lrot[1], lrot[2] + rot))

    hw, hd = W / 2.0, D / 2.0
    if floor_m is not None:
        lbox(prefix + "_Floor", floor_m, (W - 0.5, D - 0.5, 0.03), (0, 0, 0.015))
    lbox(prefix + "_Wall_Back", wall_m, (W, t, h), (0, hd - t / 2, h / 2))
    lbox(prefix + "_Wall_L", wall_m, (t, D, h), (-hw + t / 2, 0, h / 2))
    lbox(prefix + "_Wall_R", wall_m, (t, D, h), (hw - t / 2, 0, h / 2))
    lbox(prefix + "_Front_L", wall_m, (0.7, t, h), (-hw + 0.35, -hd + t / 2, h / 2))
    lbox(prefix + "_Front_R", wall_m, (0.7, t, h), (hw - 0.35, -hd + t / 2, h / 2))
    lbox(prefix + "_Header", wall_m, (W - 1.4, t, h - 3.0), (0, -hd + t / 2, (3.0 + h) / 2))
    lbox(prefix + "_Sign", sign_m, (min(7.0, W - 2.0), 0.18, 0.8), (0, -hd - 0.06, 3.55))
    if glass_m is not None:
        plane(prefix + "_Glass", C, glass_m, (W - 1.5, 3.0),
              place(0, -hd + 0.03, 1.5), (math.pi / 2, 0, rot))
    if shutter and shutter_m is not None:
        sh = 3.0 * shutter_frac
        lbox(prefix + "_Shutter", shutter_m, (W - 1.4, 0.07, sh), (0, -hd - 0.06, 3.0 - sh / 2))
        nribs = max(2, int(sh / 0.3))
        for i in range(nribs):
            zz = 3.0 - sh + (i + 0.5) * sh / nribs
            lbox(prefix + f"_ShutterRib_{i + 1:02d}", shutter_m,
                 (W - 1.4, 0.11, 0.07), (0, -hd - 0.09, zz))
        lbox(prefix + "_ShutterBox", shutter_m, (W - 1.2, 0.3, 0.25), (0, -hd - 0.05, 3.05))
    if interior == 'shelves' and accent_m is not None:
        lbox(prefix + "_Shelf_A", accent_m, (0.6, 2.6, 1.9), (-hw + 1.0, 0.6, 0.95))
        lbox(prefix + "_Shelf_B", accent_m, (0.6, 2.0, 1.9), (hw - 1.0, -0.8, 0.95))
        lbox(prefix + "_Counter", wall_m, (2.2, 0.9, 1.05), (0.5, -hd + 2.4, 0.525))


def escalator(prefix, C, m_step, m_steel, m_rubber, x, y0, z0, y1, z1,
              step_skip=(), rail_gap_side=None, rail_gap=None):
    """Angled escalator ramp with step ridges and handrails, broken on purpose."""
    dy, dz = y1 - y0, z1 - z0
    L = math.hypot(dy, dz)
    ang = math.atan2(dz, dy)
    my, mz = (y0 + y1) / 2.0, (z0 + z1) / 2.0

    def along(t):
        return (y0 + dy * t, z0 + dz * t)

    for s, side in ((-1, "L"), (1, "R")):
        box(f"{prefix}_Truss_{side}", C, m_steel, (0.22, L, 0.9),
            (x + 1.05 * s, my, mz - 0.20), (ang, 0, 0))
    box(f"{prefix}_Underside", C, m_steel, (2.05, L, 0.12), (x, my, mz - 0.60), (ang, 0, 0))
    n = max(4, int(abs(dy) / 0.8))
    for i in range(n + 1):
        if i in step_skip:
            continue
        yy, zz = along(i / n)
        box(f"{prefix}_Step_{i:02d}", C, m_step, (2.0, 0.34, 0.12), (x, yy, zz + 0.10))
    for s, side in ((-1, "L"), (1, "R")):
        hx = x + 1.20 * s
        if side == rail_gap_side and rail_gap:
            t0, t1 = rail_gap
            for k, (a, b) in enumerate(((0.0, t0), (t1, 1.0)), 1):
                if b - a < 0.05:
                    continue
                yy, zz = along((a + b) / 2)
                box(f"{prefix}_Handrail_{side}_{k}", C, m_rubber,
                    (0.10, L * (b - a), 0.10), (hx, yy, zz + 0.95), (ang, 0, 0))
            yy, zz = along(t1)
            box(f"{prefix}_Handrail_{side}_Snapped", C, m_rubber, (0.10, 1.8, 0.10),
                (hx, yy - 0.8, zz + 0.55), (ang + 0.6, 0, 0.2))
        else:
            box(f"{prefix}_Handrail_{side}", C, m_rubber, (0.10, L, 0.10),
                (hx, my, mz + 0.95), (ang, 0, 0))
        box(f"{prefix}_Balustrade_{side}", C, m_steel, (0.05, L, 0.65),
            (hx, my, mz + 0.42), (ang, 0, 0))
    if z0 < 1.0:
        box(f"{prefix}_Landing_Bottom", C, m_steel, (2.4, 1.6, 0.12),
            (x, y0 - math.copysign(0.8, dy), z0 + 0.06))
    yy, zz = along(0.45)
    box(f"{prefix}_Debris_A", C, m_step, (1.2, 0.5, 0.1), (x - 0.4, yy, zz - 0.2), (0.4, 0.2, 0.3))


def vent_tube(prefix, C, m, x0, y0, x1, y1, z0, h=1.2, w=0.9):
    """Open-ended crawl tube (1.2 m high) running along X or Y."""
    L = math.hypot(x1 - x0, y1 - y0)
    mx, my = (x0 + x1) / 2.0, (y0 + y1) / 2.0
    along_y = abs(y1 - y0) > abs(x1 - x0)
    if along_y:
        box(f"{prefix}_Floor", C, m, (w, L, 0.08), (mx, my, z0))
        box(f"{prefix}_Top", C, m, (w, L, 0.08), (mx, my, z0 + h))
        for s in (-1, 1):
            box(f"{prefix}_Side_{'L' if s < 0 else 'R'}", C, m, (0.08, L, h),
                (mx + s * (w / 2 - 0.04), my, z0 + h / 2))
        for end, yy in (("A", y0), ("B", y1)):
            for s in (-1, 1):
                box(f"{prefix}_Frame_{end}_{'L' if s < 0 else 'R'}", C, m, (0.08, 0.12, h + 0.2),
                    (mx + s * (w / 2 + 0.02), yy, z0 + h / 2))
            box(f"{prefix}_Frame_{end}_Top", C, m, (w + 0.12, 0.12, 0.08), (mx, yy, z0 + h + 0.08))
    else:
        box(f"{prefix}_Floor", C, m, (L, w, 0.08), (mx, my, z0))
        box(f"{prefix}_Top", C, m, (L, w, 0.08), (mx, my, z0 + h))
        for s in (-1, 1):
            box(f"{prefix}_Side_{'L' if s < 0 else 'R'}", C, m, (L, 0.08, h),
                (mx, my + s * (w / 2 - 0.04), z0 + h / 2))
        for end, xx in (("A", x0), ("B", x1)):
            for s in (-1, 1):
                box(f"{prefix}_Frame_{end}_{'L' if s < 0 else 'R'}", C, m, (0.12, 0.08, h + 0.2),
                    (xx, my + s * (w / 2 + 0.02), z0 + h / 2))
            box(f"{prefix}_Frame_{end}_Top", C, m, (0.12, w + 0.12, 0.08), (xx, my, z0 + h + 0.08))


# --------------------------------------------------------------------------- ATRIUM
def build_atrium():
    C = coll("Atrium")
    m_conc = mat("M_Concrete", (0.42, 0.40, 0.37), roughness=0.95)
    m_tile = mat("M_Atrium_Tile", (0.62, 0.58, 0.52), roughness=0.6)
    m_rail = mat("M_Rail_Metal", (0.05, 0.06, 0.07), metallic=0.9, roughness=0.35)
    m_steel = mat("M_Steel", (0.50, 0.51, 0.53), metallic=0.9, roughness=0.4)
    m_glass = mat("M_Glass", (0.60, 0.80, 0.90), alpha=0.30, metallic=0.2, roughness=0.1)
    m_wood = mat("M_Planter_Wood", (0.32, 0.21, 0.12), roughness=0.85)
    m_fern = mat("M_Fern", (0.10, 0.36, 0.13), roughness=0.85)
    m_soil = mat("M_Soil", (0.12, 0.09, 0.06), roughness=1.0)
    m_duct = mat("M_Duct", (0.55, 0.55, 0.57), metallic=0.75, roughness=0.45)
    m_sign = mat("M_Sign_Dark", (0.08, 0.08, 0.09), roughness=0.6)
    m_sign_red = mat("M_Sign_Red", (0.75, 0.10, 0.08), roughness=0.5, emission=(0.75, 0.1, 0.08))
    m_rubber = mat("M_Handrail_Rubber", (0.04, 0.04, 0.04), roughness=0.9)
    m_step = mat("M_Escalator_Step", (0.35, 0.36, 0.38), metallic=0.85, roughness=0.45)

    # ---- shell: floors, walls, roof with skylight
    box("Mall_Floor_L1", C, m_conc, (90, 60, 0.2), (0, 0, -0.1))
    box("Atrium_Floor_G", C, m_tile, (30, 24, 0.04), (0, 0, 0.02))
    box("Mall_Wall_N", C, m_conc, (90.8, WALL_T, 9), (0, 30, 4.5))
    box("Mall_Wall_S", C, m_conc, (90.8, WALL_T, 9), (0, -30, 4.5))
    box("Mall_Wall_E", C, m_conc, (WALL_T, 60, 9), (45, 0, 4.5))
    box("Mall_Wall_W", C, m_conc, (WALL_T, 60, 9), (-45, 0, 4.5))
    box("Mall_Roof_N", C, m_conc, (90.8, 23, 0.3), (0, 18.5, 9.15))
    box("Mall_Roof_S", C, m_conc, (90.8, 23, 0.3), (0, -18.5, 9.15))
    box("Mall_Roof_W", C, m_conc, (35, 14, 0.3), (-27.5, 0, 9.15))
    box("Mall_Roof_E", C, m_conc, (35, 14, 0.3), (27.5, 0, 9.15))
    plane("Atrium_Skylight_Glass", C, m_glass, (20, 14), (0, 0, 9.3))

    # ---- second floor slab (walkway ring + upper floors)
    box("Walkway_L2_N", C, m_conc, (90, 22, 0.3), (0, 19, 4.35))
    box("Walkway_L2_S", C, m_conc, (90, 22, 0.3), (0, -19, 4.35))
    box("Walkway_L2_W", C, m_conc, (34, 16, 0.3), (-28, 0, 4.35))
    box("Walkway_L2_E", C, m_conc, (34, 16, 0.3), (28, 0, 4.35))

    # ---- upper L2 facades around the atrium (broken, with openings)
    box("Atrium_L2_Facade_N_A", C, m_conc, (12, 0.3, 4.5), (-9, 12, 6.75))
    box("Atrium_L2_Facade_N_B", C, m_conc, (12, 0.3, 4.5), (9, 12, 6.75))
    box("Atrium_L2_Facade_S_A", C, m_conc, (12, 0.3, 4.5), (-9, -12, 6.75))
    box("Atrium_L2_Facade_S_B", C, m_conc, (12, 0.3, 4.5), (9, -12, 6.75))
    box("Atrium_L2_Facade_E_A", C, m_conc, (0.3, 9, 4.5), (15, -7.5, 6.75))
    box("Atrium_L2_Facade_E_B", C, m_conc, (0.3, 9, 4.5), (15, 7.5, 6.75))
    box("Atrium_L2_Facade_W_A", C, m_conc, (0.3, 9, 4.5), (-15, -7.5, 6.75))
    box("Atrium_L2_Facade_W_B", C, m_conc, (0.3, 9, 4.5), (-15, 7.5, 6.75))

    # ---- L2 railings around the opening (gaps where the escalators land)
    railing("Atrium_L2_Rail_S", C, m_rail, -OPEN_X, -OPEN_Y, OPEN_X, -OPEN_Y, FLOOR_H)
    railing("Atrium_L2_Rail_N", C, m_rail, -OPEN_X, OPEN_Y, OPEN_X, OPEN_Y, FLOOR_H,
            gaps=[(-7.5, -4.5), (4.5, 7.5)])
    railing("Atrium_L2_Rail_W", C, m_rail, -OPEN_X, -OPEN_Y, -OPEN_X, OPEN_Y, FLOOR_H)
    railing("Atrium_L2_Rail_E", C, m_rail, OPEN_X, -OPEN_Y, OPEN_X, OPEN_Y, FLOOR_H)

    # ---- broken escalators
    escalator("Escalator_A", C, m_step, m_steel, m_rubber,
              x=-6.0, y0=-8.0, z0=0.0, y1=8.0, z1=FLOOR_H,
              step_skip={8, 9, 10}, rail_gap_side="R", rail_gap=(0.40, 0.60))
    escalator("Escalator_B", C, m_step, m_steel, m_rubber,
              x=6.0, y0=8.0, z0=FLOOR_H, y1=-8.0, z1=0.0,
              step_skip={5, 6, 7}, rail_gap_side="L", rail_gap=(0.50, 0.65))
    # escalator support columns
    cyl("Atrium_Escalator_Support_A", C, m_steel, 0.25, 1.8, (-6, 0, 0.9), segs=8)
    cyl("Atrium_Escalator_Support_B", C, m_steel, 0.25, 1.8, (6, 0, 0.9), segs=8)

    # ---- dead kiosk island
    cyl("Atrium_Kiosk_Base", C, m_sign, 2.0, 1.1, (0, 0, 0.55), segs=12)
    cyl("Atrium_Kiosk_Counter", C, m_wood, 2.15, 0.12, (0, 0, 1.16), segs=12)
    cyl("Atrium_Kiosk_Column", C, m_steel, 0.22, 3.4, (0.2, 0.3, 1.7), (R(4), 0, 0), segs=8)
    box("Atrium_Kiosk_Sign", C, m_sign_red, (3.4, 0.18, 0.9), (0.2, 0.3, 3.35),
        (0, R(-12), R(28)))
    box("Atrium_Kiosk_Debris_A", C, m_conc, (1.1, 0.7, 0.2), (1.8, -0.6, 0.1), (0, 0, 0.5))

    # ---- 3 planters with ferns
    for i, (px, py) in enumerate(((-9.0, 0.0), (9.0, 0.0), (0.0, -6.5)), 1):
        box(f"Atrium_Planter_{i}", C, m_wood, (1.8, 1.8, 0.9), (px, py, 0.45))
        box(f"Atrium_Planter_{i}_Rim", C, m_wood, (2.0, 2.0, 0.12), (px, py, 0.92))
        box(f"Atrium_Planter_{i}_Soil", C, m_soil, (1.6, 1.6, 0.08), (px, py, 0.86))
        for k in range(6):
            a = k * TAU / 6 + i
            ox, oy = math.cos(a) * 0.45, math.sin(a) * 0.45
            tilt = 0.35 + 0.15 * ((k + i) % 3)
            depth = 1.1 + 0.25 * (k % 3)
            cone(f"Atrium_Planter_{i}_Fern_{k + 1}", C, m_fern, 0.28, depth,
                 (px + ox, py + oy, 0.9 + depth / 2),
                 (tilt * math.cos(a), tilt * math.sin(a), 0), segs=7)
        sphere(f"Atrium_Planter_{i}_Bush", C, m_fern, 0.30, (px - 0.2, py + 0.25, 1.0), u=7, v=5)

    # ---- hanging signs (climbable)
    for i, (sx, sy, sz, tilt) in enumerate(((0.0, 5.5, 6.0, 0.0), (0.0, -6.0, 6.4, 0.18)), 1):
        box(f"Atrium_HangingSign_{i}", C, m_sign, (5.0, 0.16, 1.2), (sx, sy, sz), (tilt, 0, 0))
        rod = 9.0 - (sz + 0.6)
        cyl(f"Atrium_HangingSign_{i}_Rod_A", C, m_steel, 0.035, rod,
            (sx - 2.0, sy, sz + 0.6 + rod / 2), segs=6)
        if i == 1:
            cyl(f"Atrium_HangingSign_{i}_Rod_B", C, m_steel, 0.035, rod,
                (sx + 2.0, sy, sz + 0.6 + rod / 2), segs=6)
        else:
            cyl(f"Atrium_HangingSign_{i}_Rod_B", C, m_steel, 0.035, 1.0,
                (sx + 2.0, sy + 0.3, sz + 0.9), (0.5, 0, 0), segs=6)

    # ---- ceiling ducts (climbable)
    cyl("Atrium_CeilingDuct_A", C, m_duct, 0.45, 30, (0, -4.8, 7.6), (0, R(90), 0), segs=10)
    box("Atrium_CeilingDuct_B", C, m_duct, (0.9, 20, 0.9), (8, 0, 7.2))
    box("Atrium_CeilingDuct_C", C, m_duct, (0.8, 0.8, 2.9), (12.5, 6, 5.95))
    box("Atrium_CeilingDuct_D", C, m_duct, (8, 0.8, 0.8), (8, 8, 6.0))

    # ---- L1 furniture / props (climbable)
    for i, (bx, by, rz) in enumerate(((-11, -8, 0), (11, 8, 0), (0, 9.5, math.pi / 2)), 1):
        box(f"Atrium_Bench_{i}_Seat", C, m_wood, (2.2, 0.6, 0.12), (bx, by, 0.5), (0, 0, rz))
        box(f"Atrium_Bench_{i}_Leg_A", C, m_steel, (0.12, 0.5, 0.44),
            (bx - 0.9 * math.cos(rz), by - 0.9 * math.sin(rz), 0.22), (0, 0, rz))
        box(f"Atrium_Bench_{i}_Leg_B", C, m_steel, (0.12, 0.5, 0.44),
            (bx + 0.9 * math.cos(rz), by + 0.9 * math.sin(rz), 0.22), (0, 0, rz))
    box("Atrium_Directory_Sign", C, m_sign, (3.0, 0.25, 3.4), (-13, -10.5, 1.7))
    box("Atrium_Directory_Sign_Header", C, m_sign_red, (3.2, 0.3, 0.5), (-13, -10.5, 3.0))
    for i, (dx, dy, dz, rx, rz) in enumerate(((3.5, 2.5, 0.12, 0, 0.6), (-4.2, 3.8, 0.15, 0.3, -0.4),
                                             (5.2, -2.8, 0.10, 0.2, 1.2), (-2.5, -3.2, 0.18, 0, 0.2),
                                             (7.5, 3.5, 0.14, 0.5, -0.8)), 1):
        box(f"Atrium_Debris_{i}", C, m_conc, (1.2 + i * 0.15, 0.6, dz * 2), (dx, dy, dz), (rx, 0, rz))
    # L2 junk near the railing (climbable)
    box("Atrium_L2_Junk_A", C, m_wood, (1.4, 0.8, 0.7), (-9.5, 9.0, FLOOR_H + 0.35), (0, 0, 0.3))
    box("Atrium_L2_Junk_B", C, m_conc, (1.0, 0.7, 0.5), (9.0, 9.2, FLOOR_H + 0.25), (0, R(16), 0))


# --------------------------------------------------------------------------- KB TOYZ
def build_kb_toyz():
    C = coll("KB_Toyz")
    m_wall = mat("M_Toyz_Wall", (0.72, 0.16, 0.18), roughness=0.8)
    m_acc = mat("M_Toyz_Accent", (0.95, 0.75, 0.10), roughness=0.5)
    m_shelf = mat("M_Toyz_Shelf", (0.90, 0.90, 0.92), roughness=0.5)
    m_sign = mat("M_Toyz_Sign", (0.95, 0.75, 0.10), roughness=0.4, emission=(0.9, 0.7, 0.1))
    m_floor = mat("M_Toyz_Floor", (0.35, 0.55, 0.75), roughness=0.7)
    m_toy_r = mat("M_Toy_Red", (0.85, 0.15, 0.12), roughness=0.5)
    m_toy_b = mat("M_Toy_Blue", (0.15, 0.35, 0.85), roughness=0.5)
    m_toy_g = mat("M_Toy_Green", (0.2, 0.75, 0.25), roughness=0.5)
    glass = MATS["M_Glass"]

    shop("KB_Toyz", C, (-21, 18, -4, 26), 'S', m_wall, m_sign, glass_m=glass,
         accent_m=m_acc, interior='shelves', floor_m=m_floor)

    # toppled shelves
    box("KB_Toyz_Shelf_01_Upright", C, m_shelf, (0.6, 2.8, 2.1), (-19.5, 22.0, 1.05))
    box("KB_Toyz_Shelf_02_Toppled", C, m_shelf, (0.6, 2.8, 2.1), (-15.0, 21.5, 0.4),
        (0, R(90), R(25)))
    box("KB_Toyz_Shelf_03_Toppled", C, m_shelf, (0.6, 2.4, 2.1), (-9.5, 23.0, 0.5),
        (0, R(-85), R(-15)))
    box("KB_Toyz_Shelf_04_Fallen", C, m_shelf, (0.6, 2.8, 2.1), (-12.5, 24.0, 0.3),
        (R(88), 0, R(40)))
    box("KB_Toyz_Checkout", C, m_acc, (3.0, 1.0, 1.05), (-7.0, 24.5, 0.52))
    box("KB_Toyz_Register", C, MATS["M_Sign_Dark"], (0.5, 0.4, 0.3), (-7.0, 24.5, 1.2))

    # scattered toys
    toys = (m_toy_r, m_toy_b, m_toy_g)
    for i in range(9):
        a = i * TAU / 9
        rr = 0.14 + 0.05 * (i % 3)
        sphere(f"KB_Toyz_ToyBall_{i + 1:02d}", C, toys[i % 3], rr,
               (-16.5 + math.cos(a) * 3.2, 21.8 + math.sin(a) * 2.6, rr), u=7, v=5)
    for i in range(5):
        box(f"KB_Toyz_ToyBox_{i + 1:02d}", C, toys[i % 3], (0.35, 0.35, 0.28),
            (-14.5 + math.sin(i * 2.1) * 3.0, 22.5 + math.cos(i * 1.7) * 2.0, 0.14),
            (0, 0, i * 0.5))


# --------------------------------------------------------------------------- STORES
def build_stores():
    C = coll("Stores")
    m_wall = mat("M_Store_Wall", (0.58, 0.57, 0.55), roughness=0.85)
    m_shutter = mat("M_Shutter", (0.42, 0.44, 0.46), metallic=0.85, roughness=0.5)
    glass = MATS["M_Glass"]
    m_blue = mat("M_Store_Blue", (0.15, 0.30, 0.62), roughness=0.6)
    m_green = mat("M_Store_Green", (0.15, 0.50, 0.30), roughness=0.6)
    m_orange = mat("M_Store_Orange", (0.80, 0.40, 0.10), roughness=0.6)
    m_cyan = mat("M_Store_Cyan", (0.10, 0.55, 0.60), roughness=0.6)
    m_pink = mat("M_Store_Pink", (0.75, 0.25, 0.55), roughness=0.6)
    m_violet = mat("M_Store_Violet", (0.40, 0.20, 0.65), roughness=0.6)
    m_floor = mat("M_Store_Floor", (0.70, 0.68, 0.62), roughness=0.7)

    # 7 storefronts around the atrium (4 with half-open roller shutters)
    shop("Stores_N2", C, (-4, 18, 8, 26), 'S', m_wall, m_blue, glass_m=glass,
         accent_m=m_blue, shutter=True, shutter_m=m_shutter, interior='shelves', floor_m=m_floor)
    shop("Stores_N3", C, (8, 18, 21, 26), 'S', m_wall, m_green, glass_m=glass,
         accent_m=m_green, interior='shelves', floor_m=m_floor)
    shop("Stores_S1", C, (-21, -26, -8, -18), 'N', m_wall, m_orange, glass_m=glass,
         accent_m=m_orange, interior='shelves', floor_m=m_floor)
    shop("Stores_S2", C, (-8, -26, 5, -18), 'N', m_wall, m_cyan, glass_m=glass,
         accent_m=m_cyan, shutter=True, shutter_m=m_shutter, interior='shelves', floor_m=m_floor)
    shop("Stores_S3", C, (5, -26, 21, -18), 'N', m_wall, m_pink, glass_m=glass,
         accent_m=m_pink, shutter=True, shutter_m=m_shutter, interior='shelves', floor_m=m_floor)
    shop("Stores_E1", C, (21, -9, 30, 9), 'W', m_wall, m_violet, glass_m=glass,
         accent_m=m_violet, shutter=True, shutter_m=m_shutter, interior='shelves', floor_m=m_floor)
    shop("Stores_W1", C, (-30, -9, -21, 9), 'E', m_wall, m_orange, glass_m=glass,
         accent_m=m_orange, interior='shelves', floor_m=m_floor)

    # service walls behind the north / south shops
    wall_y("Stores_BackWall_N", C, m_wall, 26.15, -21, 21, gap=(-6, -3))
    wall_y("Stores_BackWall_S", C, m_wall, -26.15, -21, 21, gap=(11, 14))


# --------------------------------------------------------------------------- FOOD COURT
def build_foodcourt():
    C = coll("FoodCourt")
    m_wall = mat("M_Food_Wall", (0.78, 0.45, 0.18), roughness=0.8)
    m_table = mat("M_Food_Table", (0.92, 0.92, 0.90), roughness=0.4)
    m_chair = mat("M_Food_Chair", (0.62, 0.12, 0.10), roughness=0.6)
    m_counter = mat("M_Food_Counter", (0.55, 0.35, 0.15), roughness=0.7)
    m_floor = mat("M_Food_Floor", (0.70, 0.62, 0.50), roughness=0.7)
    m_menu = mat("M_Menu_Board", (0.10, 0.10, 0.12), roughness=0.5, emission=(0.9, 0.6, 0.2))
    m_bin = mat("M_Bin", (0.15, 0.35, 0.20), roughness=0.7)

    box("FoodCourt_Floor", C, m_floor, (23.4, 11.4, 0.03), (33, 24, 0.015))
    wall_y("FoodCourt_Wall_S", C, m_wall, 18.15, 21, 45, gap=(22, 28))
    wall_x("FoodCourt_Wall_W", C, m_wall, 21.15, 18, 30)

    box("FoodCourt_Counter", C, m_counter, (16, 1.2, 1.1), (33, 28.9, 0.55))
    box("FoodCourt_BackBar", C, m_wall, (16, 0.5, 3.2), (33, 29.4, 1.6))
    box("FoodCourt_MenuBoard", C, m_menu, (10, 0.15, 1.4), (33, 29.2, 3.0))

    for i in range(6):
        tx = 25.5 + (i % 3) * 6.0
        ty = 20.5 + (i // 3) * 4.5
        cyl(f"FoodCourt_Table_{i + 1}_Top", C, m_table, 0.75, 0.08, (tx, ty, 0.76), segs=10)
        cyl(f"FoodCourt_Table_{i + 1}_Leg", C, m_table, 0.06, 0.74, (tx, ty, 0.37), segs=6)
        for j, (dx, dy) in enumerate(((1.25, 0), (-1.25, 0), (0, 1.25), (0, -1.25))):
            tag = "ABCD"[j]
            box(f"FoodCourt_Chair_{i + 1}{tag}_Seat", C, m_chair,
                (0.48, 0.48, 0.10), (tx + dx, ty + dy, 0.45))
            if dx != 0:
                box(f"FoodCourt_Chair_{i + 1}{tag}_Back", C, m_chair,
                    (0.10, 0.48, 0.55), (tx + dx + 0.19 * (1 if dx > 0 else -1), ty + dy, 0.73))
            else:
                box(f"FoodCourt_Chair_{i + 1}{tag}_Back", C, m_chair,
                    (0.48, 0.10, 0.55), (tx + dx, ty + dy + 0.19 * (1 if dy > 0 else -1), 0.73))
    for i, (bx, by) in enumerate(((23, 27), (43, 27)), 1):
        cyl(f"FoodCourt_Bin_{i}", C, m_bin, 0.3, 0.9, (bx, by, 0.45), segs=8)
    # tray stack on the counter (climbable step)
    box("FoodCourt_TrayStack", C, m_table, (1.2, 0.8, 0.4), (38, 28.6, 1.3), (0, 0, 0.2))


# --------------------------------------------------------------------------- CINEMA
def build_cinema():
    C = coll("Cinema")
    m_wall = mat("M_Cinema_Wall", (0.35, 0.10, 0.12), roughness=0.85)
    m_seat = mat("M_Cinema_Seat", (0.55, 0.08, 0.10), roughness=0.7)
    m_screen = mat("M_Cinema_Screen", (0.90, 0.90, 0.88), roughness=0.3, emission=(0.6, 0.6, 0.6))
    m_sign = mat("M_Cinema_Sign", (0.95, 0.75, 0.15), roughness=0.4, emission=(0.95, 0.75, 0.15))
    m_counter = mat("M_Cinema_Counter", (0.25, 0.12, 0.08), roughness=0.6)
    m_poster = mat("M_Cinema_Poster", (0.15, 0.20, 0.45), roughness=0.5)

    wall_x("Cinema_Wall_Entrance", C, m_wall, -21.15, 18, 30, gap=(23, 27))
    wall_y("Cinema_Wall_RoomsDiv", C, m_wall, 24, -45, -31)
    wall_x("Cinema_Wall_Room1", C, m_wall, -31, 18, 24, gap=(19.5, 21.5))
    wall_x("Cinema_Wall_Room2", C, m_wall, -31, 24, 30, gap=(26.5, 28.5))

    box("Cinema_Sign", C, m_sign, (0.2, 4.5, 1.0), (-21.35, 25, 3.6))
    box("Cinema_TicketCounter", C, m_counter, (3.5, 1.0, 1.05), (-28, 20, 0.52))
    box("Cinema_TicketBoard", C, m_wall, (4.0, 0.2, 1.6), (-28, 20.6, 2.4))
    box("Cinema_Poster_1", C, m_poster, (0.15, 2.2, 3.0), (-22.0, 19.5, 2.2))
    box("Cinema_Poster_2", C, m_poster, (0.15, 2.2, 3.0), (-22.0, 28.5, 2.2))
    # rope stanchions
    for i, (sx, sy) in enumerate(((-24.5, 22.6), (-24.5, 27.4)), 1):
        cyl(f"Cinema_Stanchion_{i}", C, MATS["M_Steel"], 0.05, 0.95, (sx, sy, 0.48), segs=6)
        cyl(f"Cinema_Stanchion_{i}_Base", C, MATS["M_Steel"], 0.2, 0.04, (sx, sy, 0.02), segs=8)

    for r, (yc, y0, y1) in enumerate(((21, 18, 24), (27, 24, 30)), 1):
        box(f"Cinema_Room{r}_Screen", C, m_screen, (0.25, 5.0, 3.0), (-44.7, yc, 2.2))
        box(f"Cinema_Room{r}_ScreenFrame", C, m_wall, (0.15, 6.0, 4.0), (-44.85, yc, 2.4))
        for row in range(4):
            rx = -43.0 + row * 2.0
            for seat in range(4):
                sy = yc - 1.5 + seat
                box(f"Cinema_R{r}_Seat_{row + 1}{seat + 1}_Base", C, m_seat,
                    (0.7, 0.6, 0.5), (rx, sy, 0.25))
                box(f"Cinema_R{r}_Seat_{row + 1}{seat + 1}_Back", C, m_seat,
                    (0.2, 0.6, 0.7), (rx + 0.32, sy, 0.75))


# --------------------------------------------------------------------------- ARCADE
def build_arcade():
    C = coll("Arcade")
    m_wall = mat("M_Arcade_Wall", (0.16, 0.10, 0.28), roughness=0.85)
    m_cab_a = mat("M_Arcade_Cab_A", (0.55, 0.10, 0.55), roughness=0.5)
    m_cab_b = mat("M_Arcade_Cab_B", (0.10, 0.45, 0.55), roughness=0.5)
    m_screen = mat("M_Arcade_Screen", (0.05, 0.05, 0.08), roughness=0.2, emission=(0.2, 0.8, 0.9))
    m_marquee = mat("M_Arcade_Marquee", (0.95, 0.15, 0.60), roughness=0.4, emission=(0.95, 0.15, 0.6))
    m_floor = mat("M_Arcade_Floor", (0.12, 0.12, 0.16), roughness=0.7)

    wall_y("Arcade_Wall_N", C, m_wall, -18.15, 21, 45, gap=(24, 30))
    wall_x("Arcade_Wall_W", C, m_wall, 21.15, -30, -18)
    box("Arcade_Floor", C, m_floor, (23.4, 11.4, 0.03), (33, -24, 0.015))
    box("Arcade_Sign", C, m_marquee, (4, 0.2, 0.8), (27, -17.95, 3.6))

    for i in range(6):
        x = 24.5 + i * 3.2
        for row, (yy, face, cab) in enumerate(((-28.0, 1, m_cab_a), (-23.2, -1, m_cab_b))):
            tag = "AB"[row]
            box(f"Arcade_Cabinet_{tag}{i + 1}", C, cab, (0.85, 0.95, 1.9), (x, yy, 0.95))
            box(f"Arcade_Cabinet_{tag}{i + 1}_Screen", C, m_screen, (0.6, 0.1, 0.5),
                (x, yy + 0.5 * face, 1.45))
            box(f"Arcade_Cabinet_{tag}{i + 1}_Marquee", C, m_marquee, (0.7, 0.12, 0.25),
                (x, yy + 0.52 * face, 2.05))
            box(f"Arcade_Cabinet_{tag}{i + 1}_Panel", C, MATS["M_Sign_Dark"],
                (0.7, 0.3, 0.12), (x, yy + 0.55 * face, 1.05), (R(-20 * face), 0, 0))
    box("Arcade_Counter", C, m_cab_a, (5, 1.2, 1.1), (40, -20, 0.55))
    box("Arcade_CoinMachine", C, m_cab_b, (0.9, 0.9, 1.7), (32.5, -19.2, 0.85))
    box("Arcade_Carpet", C, m_floor, (18, 3.0, 0.02), (33, -25.6, 0.025))


# --------------------------------------------------------------------------- SECURITY
def build_security():
    C = coll("Security")
    m_wall = mat("M_Sec_Wall", (0.35, 0.42, 0.50), roughness=0.85)
    m_desk = mat("M_Sec_Desk", (0.35, 0.22, 0.12), roughness=0.6)
    m_screen = mat("M_Sec_Screen", (0.05, 0.08, 0.05), roughness=0.2, emission=(0.3, 0.9, 0.4))
    m_locker = mat("M_Sec_Locker", (0.20, 0.28, 0.22), roughness=0.6)
    m_floor = mat("M_Sec_Floor", (0.30, 0.30, 0.32), roughness=0.7)

    wall_x("Security_Wall_W", C, m_wall, 33, 3, 15, gap=(8, 10))
    wall_y("Security_Wall_S", C, m_wall, 3, 33, 45)
    wall_y("Security_Wall_N", C, m_wall, 15, 33, 45)
    box("Security_Floor", C, m_floor, (11.7, 11.7, 0.03), (39, 9, 0.015))
    box("Security_Desk", C, m_desk, (3.2, 1.3, 0.95), (38, 9, 0.48))
    for i, (mx, my, mrz) in enumerate(((37.2, 9.0, 0.3), (38.0, 8.85, -0.2), (38.8, 9.0, 0.15)), 1):
        box(f"Security_Desk_Monitor_{i}", C, m_screen, (0.55, 0.12, 0.38),
            (mx, my, 1.12), (R(-10), 0, mrz))
    box("Security_Chair_Seat", C, MATS["M_Sign_Dark"], (0.55, 0.55, 0.1), (38, 10.3, 0.48))
    box("Security_Chair_Back", C, MATS["M_Sign_Dark"], (0.55, 0.1, 0.6), (38, 10.55, 0.8))
    cyl("Security_Chair_Pole", C, MATS["M_Steel"], 0.05, 0.45, (38, 10.3, 0.22), segs=6)
    for i in range(4):
        box(f"Security_WallMonitor_{i + 1}", C, m_screen, (0.9, 0.1, 0.6),
            (36 + i * 1.1, 14.8, 1.8))
    box("Security_Locker", C, m_locker, (2.0, 0.6, 2.0), (43.5, 4.5, 1.0))
    box("Security_GunRack", C, m_locker, (0.4, 2.0, 1.5), (44.5, 11.0, 0.75))
    box("Security_Sign", C, MATS["M_Sign_Red"], (0.15, 1.6, 0.4), (32.9, 9.0, 2.9))


# --------------------------------------------------------------------------- BACK HALL
def build_backhall():
    C = coll("BackHall")
    m_wall = mat("M_Service_Wall", (0.38, 0.37, 0.33), roughness=0.95)
    m_pipe = mat("M_Pipe_Rust", (0.45, 0.25, 0.12), metallic=0.6, roughness=0.7)
    m_crate = mat("M_Crate", (0.42, 0.30, 0.16), roughness=0.85)

    # east boundary walls (with two exits to the mall)
    wall_x("BackHall_Wall_E_N", C, m_wall, -30.15, 9, 18, gap=(14, 17))
    wall_x("BackHall_Wall_E_S", C, m_wall, -30.15, -18, -9, gap=(-16, -14))
    # south wall to the loading dock (vent/door gap)
    wall_y("BackHall_Wall_S", C, m_wall, -17.85, -45, -30, gap=(-40, -38))

    # maze-like 2 m service corridor (walls offset +-1.15 m from the path)
    path = [(-38.0, -16.0), (-43.5, -16.0), (-43.5, -6.0), (-33.5, -6.0),
            (-33.5, 4.0), (-43.5, 4.0), (-43.5, 16.0), (-31.5, 16.0)]
    wi = 0
    for (x0, y0), (x1, y1) in zip(path, path[1:]):
        if abs(y1 - y0) < 1e-6:
            xa, xb = sorted((x0, x1))
            for s in (-1, 1):
                wi += 1
                box(f"BackHall_MazeWall_{wi:02d}", C, m_wall, (xb - xa + 2.3, 0.25, 3.0),
                    ((xa + xb) / 2, y0 + 1.15 * s, 1.5))
        else:
            ya, yb = sorted((y0, y1))
            for s in (-1, 1):
                wi += 1
                box(f"BackHall_MazeWall_{wi:02d}", C, m_wall, (0.25, yb - ya + 2.3, 3.0),
                    (x0 + 1.15 * s, (ya + yb) / 2, 1.5))

    # pipes along the ceiling
    for i, z in enumerate((3.4, 3.7), 1):
        cyl(f"BackHall_Pipe_{i}", C, m_pipe, 0.11, 34, (-43.8, 0, z), (0, R(90), 0), segs=8)
    # clutter
    for i, (cx, cy, cz) in enumerate(((-27, -12, 0.5), (-28.5, -10.5, 0.35), (-26, 12, 0.6)), 1):
        box(f"BackHall_Crate_{i}", C, m_crate, (1.0, 1.0, 1.0), (cx, cy, cz), (0, 0, i * 0.4))
    cyl("BackHall_Barrel_1", C, m_pipe, 0.35, 0.95, (-42.0, 8.5, 0.48), segs=10)


# --------------------------------------------------------------------------- LOADING DOCK
def build_loadingdock():
    C = coll("LoadingDock")
    m_conc = mat("M_Dock_Concrete", (0.45, 0.44, 0.40), roughness=0.95)
    m_crate = mat("M_Crate", (0.42, 0.30, 0.16), roughness=0.85)
    m_door = mat("M_Dock_Door", (0.50, 0.48, 0.42), metallic=0.7, roughness=0.55)
    m_yellow = mat("M_Safety_Yellow", (0.85, 0.65, 0.05), roughness=0.6)
    m_floor = mat("M_Dock_Floor", (0.35, 0.34, 0.32), roughness=0.9)

    box("LoadingDock_Floor", C, m_floor, (23.4, 11.4, 0.03), (-33, -24, 0.015))
    box("LoadingDock_Platform", C, m_conc, (20, 5, 1.1), (-31, -27.2, 0.55))
    box("LoadingDock_Platform_Edge", C, m_yellow, (20, 0.25, 0.12), (-31, -24.75, 1.16))
    wall_x("LoadingDock_Wall_E", C, m_conc, -21.15, -30, -18)
    wall_y("LoadingDock_Wall_N", C, m_conc, -18.15, -45, -21, gap=(-32, -30))

    # two half-open roller dock doors on the south exterior wall
    for i, dx in enumerate((-38, -26), 1):
        box(f"LoadingDock_DoorFrame_{i}_L", C, m_yellow, (0.3, 0.4, 4.2), (dx - 2.85, -29.6, 2.1))
        box(f"LoadingDock_DoorFrame_{i}_R", C, m_yellow, (0.3, 0.4, 4.2), (dx + 2.85, -29.6, 2.1))
        box(f"LoadingDock_DoorFrame_{i}_Top", C, m_yellow, (6.0, 0.4, 0.3), (dx, -29.6, 4.05))
        box(f"LoadingDock_RollerDoor_{i}", C, m_door, (5.4, 0.12, 2.2), (dx, -29.55, 3.1))
        for k in range(4):
            box(f"LoadingDock_RollerDoor_{i}_Rib_{k + 1}", C, m_door, (5.4, 0.16, 0.08),
                (dx, -29.5, 2.25 + k * 0.55))
    # stacked crates (climbable)
    stacks = ((-43, -22, 4), (-25, -21, 3), (-24.5, -25.5, 2), (-41.5, -19.5, 2))
    for si, (sx, sy, n) in enumerate(stacks, 1):
        for k in range(n):
            box(f"LoadingDock_Crate_{si}_{k + 1}", C, m_crate, (1.2, 1.2, 1.2),
                (sx, sy, 0.6 + k * 1.2), (0, 0, (k * 0.15) if k else 0))
    # forklift
    box("LoadingDock_Forklift_Body", C, m_yellow, (2.2, 1.2, 1.0), (-34, -20, 0.7))
    box("LoadingDock_Forklift_Mast", C, m_door, (0.2, 1.4, 2.6), (-33, -20, 1.3))
    box("LoadingDock_Forklift_Seat", C, MATS["M_Sign_Dark"], (0.6, 0.6, 0.4), (-34.4, -20, 1.4))
    for i, dy in enumerate((-0.45, 0.45), 1):
        box(f"LoadingDock_Forklift_Fork_{i}", C, m_door, (1.2, 0.12, 0.08), (-32.2, -20 + dy, 0.12))
    # pallets
    box("LoadingDock_Pallet_1", C, m_crate, (1.4, 1.4, 0.15), (-29, -22.5, 0.08), (0, 0, 0.3))
    box("LoadingDock_Pallet_2", C, m_crate, (1.4, 1.4, 0.15), (-28, -25, 0.08), (0, 0, -0.2))


# --------------------------------------------------------------------------- VENTS
def build_vents():
    C = coll("Vents")
    m = mat("M_Vent_Metal", (0.55, 0.56, 0.58), metallic=0.8, roughness=0.5)
    m_dark = mat("M_Vent_Dark", (0.06, 0.06, 0.07), roughness=0.9)

    # A: LoadingDock <-> BackHall
    vent_tube("Vent_Tube_A", C, m, -35, -22, -35, -12, 2.3)
    cyl("Vent_Tube_A_Fan", C, m_dark, 0.38, 0.06, (-35, -17, 2.9), (R(90), 0, 0), segs=10)
    # B: Restrooms <-> Security wing
    vent_tube("Vent_Tube_B", C, m, 40, -6, 40, 2, 2.3)
    # C: Cinema <-> KB_Toyz
    vent_tube("Vent_Tube_C", C, m, -28, 24, -14, 24, 2.6)
    # loose grills lying around
    box("Vent_Grill_Loose_1", C, m, (1.1, 0.05, 0.8), (-34.2, -13.5, 2.35), (0, R(25), 0))
    box("Vent_Grill_Loose_2", C, m, (1.1, 0.05, 0.8), (38.6, 3.4, 0.05), (0, 0, 0.4))


# --------------------------------------------------------------------------- RESTROOMS
def build_restrooms():
    C = coll("Restrooms")
    m_tile = mat("M_Rest_Tile", (0.80, 0.82, 0.80), roughness=0.4)
    m_teal = mat("M_Rest_Teal", (0.10, 0.45, 0.42), roughness=0.5)
    m_porcelain = mat("M_Porcelain", (0.92, 0.94, 0.94), roughness=0.2)
    m_mirror = mat("M_Mirror", (0.75, 0.85, 0.90), metallic=1.0, roughness=0.05)
    m_floor = mat("M_Rest_Floor", (0.45, 0.50, 0.48), roughness=0.8)

    wall_y("Restrooms_Wall_N", C, m_tile, -0.15, 30, 45, gap=(31, 33))
    wall_y("Restrooms_Wall_S", C, m_tile, -17.85, 30, 45)
    wall_x("Restrooms_Wall_W", C, m_tile, 30.15, -18, 0)
    box("Restrooms_Floor", C, m_floor, (14.4, 17.4, 0.03), (37.5, -9, 0.015))
    box("Restrooms_Sign", C, m_teal, (1.4, 0.15, 0.5), (32, -0.35, 2.6))

    # stalls along the south wall
    for i in range(4):
        sx = 33 + i * 3.0
        box(f"Restrooms_StallPartition_{i + 1}", C, m_teal, (0.08, 1.6, 2.0), (sx, -17.0, 1.0))
        box(f"Restrooms_StallDoor_{i + 1}", C, m_tile, (0.9, 0.06, 1.7), (sx + 1.0, -16.2, 0.85))
    box("Restrooms_StallEnd", C, m_teal, (0.08, 1.6, 2.0), (45.0, -17.0, 1.0))
    for i in range(4):
        tx = 34.5 + i * 3.0
        box(f"Restrooms_Toilet_{i + 1}_Bowl", C, m_porcelain, (0.45, 0.6, 0.4), (tx, -17.1, 0.2))
        box(f"Restrooms_Toilet_{i + 1}_Tank", C, m_porcelain, (0.45, 0.2, 0.5), (tx, -17.35, 0.6))

    # sink counter along the north wall
    box("Restrooms_SinkCounter", C, m_teal, (8.0, 0.6, 0.85), (37, -0.8, 0.42))
    for i in range(3):
        sx = 34.5 + i * 2.5
        cyl(f"Restrooms_Basin_{i + 1}", C, m_porcelain, 0.28, 0.12, (sx, -0.8, 0.9), segs=10)
        cyl(f"Restrooms_Tap_{i + 1}", C, MATS["M_Steel"], 0.03, 0.25, (sx, -1.0, 1.0),
            (R(90), 0, 0), segs=6)
        plane(f"Restrooms_Mirror_{i + 1}", C, m_mirror, (1.2, 0.9), (sx, -0.32, 1.6),
              (R(90), 0, 0))
    # urinals on the east wall
    for i in range(3):
        box(f"Restrooms_Urinal_{i + 1}", C, m_porcelain, (0.3, 0.5, 0.6), (44.6, -6 - i * 1.0, 0.9))
    cyl("Restrooms_MopBucket", C, m_teal, 0.25, 0.4, (31.5, -15.5, 0.2), segs=8)


# --------------------------------------------------------------------------- report / export
def mesh_tri_count(me):
    if hasattr(me, "calc_loop_triangles"):
        me.calc_loop_triangles()
        return len(me.loop_triangles)
    return sum(len(p.vertices) - 2 for p in me.polygons)


def glb_stats(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, total = struct.unpack_from("<III", data, 0)
    if magic != 0x46546C67:
        raise RuntimeError("Not a GLB file: " + path)
    off = 12
    gltf = None
    while off < len(data):
        clen, ctype = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + clen]
        if ctype == 0x4E4F534A:
            gltf = json.loads(chunk.decode("utf-8"))
        off += 8 + clen
    if gltf is None:
        raise RuntimeError("GLB has no JSON chunk")
    tris = 0
    for mesh in gltf.get("meshes", []):
        for prim in mesh.get("primitives", []):
            if prim.get("mode", 4) != 4:
                continue
            if "indices" in prim:
                count = gltf["accessors"][prim["indices"]]["count"]
            else:
                count = gltf["accessors"][prim["attributes"]["POSITION"]]["count"]
            tris += count // 3
    return tris, gltf


def report():
    objs = [o for o in bpy.data.objects if o.type == 'MESH']
    tris = sum(mesh_tri_count(o.data) for o in objs)
    if not os.path.isfile(GLB_PATH):
        raise RuntimeError("GLB was not written: " + GLB_PATH)
    size = os.path.getsize(GLB_PATH)
    glb_tris, gltf = glb_stats(GLB_PATH)
    print("=" * 78)
    print("HOLLOW MALL BLOCKOUT REPORT")
    print("=" * 78)
    print(f"GLB path        : {GLB_PATH}")
    print(f"GLB file size   : {size:,} bytes ({size / 1024 / 1024:.2f} MB)")
    print(f"Mesh objects    : {len(objs)}")
    print(f"Triangle count  : {tris:,} (Blender)  /  {glb_tris:,} (GLB)")
    print(f"Materials       : {len(bpy.data.materials)}")
    print(f"GLB nodes/meshes: {len(gltf.get('nodes', []))} nodes / {len(gltf.get('meshes', []))} meshes")
    print("Collections:")
    for c in bpy.context.scene.collection.children:
        n = len([o for o in c.objects if o.type == 'MESH'])
        ct = sum(mesh_tri_count(o.data) for o in c.objects if o.type == 'MESH')
        print(f"  {c.name:12s} objects: {n:4d}   triangles: {ct:,}")
    print("=" * 78)


def main():
    reset_scene()
    builders = (build_atrium, build_kb_toyz, build_stores, build_foodcourt, build_cinema,
                build_arcade, build_security, build_backhall, build_loadingdock,
                build_vents, build_restrooms)
    for fn in builders:
        print(f"[build_mall] {fn.__name__}")
        fn()
    print("[build_mall] exporting GLB ...")
    if not hasattr(bpy.ops.export_scene, "gltf"):
        raise RuntimeError("glTF exporter is not available in this Blender build")
    bpy.ops.export_scene.gltf(filepath=GLB_PATH, export_format='GLB')
    report()


if __name__ == "__main__":
    main()
