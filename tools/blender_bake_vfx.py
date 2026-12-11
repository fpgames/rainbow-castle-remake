"""
Rainbow Castle 1 HD-2D — Blender 5.3 RTX Multi-Pass Pixel-Locked VFX Baker (Route C)
====================================================================================
Sculpts and renders 7 bespoke 3D volumetric FF x HD-2D pilot effects at the exact 18-deg
battle diorama camera angle, splitting each wrapping effect cleanly along Y = 0 into:
  - <key>.png            (Front Alpha-Blended color: dark smoke, charred rocks, cel flames, steel)
  - <key>_glow.png       (Front Selective HDR Additive Glow: incandescent cores, sparks, arcs)
  - <key>_back.png       (Back Alpha-Blended color: renders BEHIND AlphaTest combatant, ZTest=LEqual)
  - <key>_back_glow.png  (Back Selective HDR Additive Glow behind combatant)
  - <key>.json           (Exact Unity HD2DBattleVfxSystem flipbook metadata)

Usage:
  "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b -P tools/blender_bake_vfx.py -- --out unity/Assets/Resources/VFX/Flipbooks_Blender
"""

import os
import sys
import json
import math
import random
import tempfile
import shutil
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

# ---------------------------------------------------------------------------
# Parse CLI arguments after `--`
# ---------------------------------------------------------------------------
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = "unity/Assets/Resources/VFX/Flipbooks_Blender"
ONLY_KEYS = None
for i, a in enumerate(argv):
    if a == "--out" and i + 1 < len(argv):
        OUT_DIR = argv[i + 1]
    elif a == "--only" and i + 1 < len(argv):
        ONLY_KEYS = set(k.strip().lower() for k in argv[i + 1].split(",") if k.strip())

OUT_DIR = os.path.abspath(OUT_DIR)
os.makedirs(OUT_DIR, exist_ok=True)
TEMP_ROOT = tempfile.mkdtemp(prefix="rc1_blender_vfx_")

# ---------------------------------------------------------------------------
# Scene & Camera Helpers
# ---------------------------------------------------------------------------
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 16
    scene.eevee.use_raytracing = False
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'
    scene.render.image_settings.compression = 15
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.view_settings.exposure = 0.0

    # Clean dark world with subtle neutral fill so dark rocks & smoke show sculpted volume
    world = bpy.data.worlds.new("VfxWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.05, 0.08, 1.0)
        bg.inputs["Strength"].default_value = 0.25

    # Crisp stylized key + cool rim lights for opaque dark smoke & charred asteroid shading
    key_data = bpy.data.lights.new("KeyLight", type='SUN')
    key_data.energy = 2.6
    key_data.color = (1.0, 0.90, 0.78)
    key_obj = bpy.data.objects.new("KeyLight", key_data)
    scene.collection.objects.link(key_obj)
    key_obj.rotation_euler = Euler((math.radians(48), math.radians(-22), math.radians(28)), 'XYZ')

    rim_data = bpy.data.lights.new("RimLight", type='SUN')
    rim_data.energy = 1.4
    rim_data.color = (0.55, 0.78, 1.0)
    rim_obj = bpy.data.objects.new("RimLight", rim_data)
    scene.collection.objects.link(rim_obj)
    rim_obj.rotation_euler = Euler((math.radians(-35), math.radians(15), math.radians(150)), 'XYZ')
    return scene


def setup_diorama_camera(scene, res_w, res_h, ortho_scale, look_z, tilt_deg=18.0):
    """Exact 18-deg battle diorama orthographic camera looking from -Y toward +Y."""
    cam_data = bpy.data.cameras.new("VfxCam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.1
    cam_data.clip_end = 100.0
    cam_obj = bpy.data.objects.new("VfxCam", cam_data)
    scene.collection.objects.link(cam_obj)

    dist = 14.0
    tilt_rad = math.radians(tilt_deg)
    cam_obj.location = Vector((0.0, -dist * math.cos(tilt_rad), look_z + dist * math.sin(tilt_rad)))
    cam_obj.rotation_euler = Euler((math.radians(90.0 - tilt_deg), 0.0, 0.0), 'XYZ')
    scene.camera = cam_obj

    scene.render.resolution_x = res_w
    scene.render.resolution_y = res_h
    scene.render.resolution_percentage = 100
    return cam_obj


# ---------------------------------------------------------------------------
# Shader Material Builders with Live Y=0 Depth-Split Masking (BACK vs FRONT)
# ---------------------------------------------------------------------------
DEPTH_MASK_NODES = []  # List of (Value node for mode: 0=ALL, 1=FRONT(Y<=0), 2=BACK(Y>0))


def add_depth_clip_alpha(nt, raw_alpha_socket):
    """Wraps any material alpha socket with a world-Y plane split:
       mode == 0 -> full alpha
       mode == 1 -> FRONT pass (World Y <= 0.01)
       mode == 2 -> BACK pass  (World Y >  0.01)
    """
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geom.outputs["Position"], sep.inputs["Vector"])

    # front_mask = 1 if Y <= 0.01 else 0
    lt = nt.nodes.new("ShaderNodeMath")
    lt.operation = 'LESS_THAN'
    lt.inputs[1].default_value = 0.01
    nt.links.new(sep.outputs["Y"], lt.inputs[0])

    # back_mask = 1 - front_mask
    sub = nt.nodes.new("ShaderNodeMath")
    sub.operation = 'SUBTRACT'
    sub.inputs[0].default_value = 1.0
    nt.links.new(lt.outputs["Value"], sub.inputs[1])

    mode_node = nt.nodes.new("ShaderNodeValue")
    mode_node.outputs[0].default_value = 0.0
    DEPTH_MASK_NODES.append(mode_node)

    # is_front = (mode == 1)
    eq_f = nt.nodes.new("ShaderNodeMath")
    eq_f.operation = 'COMPARE'
    eq_f.inputs[1].default_value = 1.0
    eq_f.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_f.inputs[0])

    # is_back = (mode == 2)
    eq_b = nt.nodes.new("ShaderNodeMath")
    eq_b.operation = 'COMPARE'
    eq_b.inputs[1].default_value = 2.0
    eq_b.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_b.inputs[0])

    # is_all = (mode == 0)
    eq_a = nt.nodes.new("ShaderNodeMath")
    eq_a.operation = 'COMPARE'
    eq_a.inputs[1].default_value = 0.0
    eq_a.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_a.inputs[0])

    # mask = is_all*1 + is_front*front_mask + is_back*back_mask
    mf = nt.nodes.new("ShaderNodeMath")
    mf.operation = 'MULTIPLY'
    nt.links.new(eq_f.outputs["Value"], mf.inputs[0])
    nt.links.new(lt.outputs["Value"], mf.inputs[1])

    mb = nt.nodes.new("ShaderNodeMath")
    mb.operation = 'MULTIPLY'
    nt.links.new(eq_b.outputs["Value"], mb.inputs[0])
    nt.links.new(sub.outputs["Value"], mb.inputs[1])

    add1 = nt.nodes.new("ShaderNodeMath")
    add1.operation = 'ADD'
    nt.links.new(eq_a.outputs["Value"], add1.inputs[0])
    nt.links.new(mf.outputs["Value"], add1.inputs[1])

    add2 = nt.nodes.new("ShaderNodeMath")
    add2.operation = 'ADD'
    nt.links.new(add1.outputs["Value"], add2.inputs[0])
    nt.links.new(mb.outputs["Value"], add2.inputs[1])

    final_alpha = nt.nodes.new("ShaderNodeMath")
    final_alpha.operation = 'MULTIPLY'
    final_alpha.use_clamp = True
    nt.links.new(raw_alpha_socket, final_alpha.inputs[0])
    nt.links.new(add2.outputs["Value"], final_alpha.inputs[1])
    return final_alpha.outputs["Value"]


def set_depth_mode(mode_int):
    for node in DEPTH_MASK_NODES:
        try:
            node.outputs[0].default_value = float(mode_int)
        except ReferenceError:
            pass


def make_emissive_cel_mat(name, base_rgba, emit_rgba, emit_strength=2.2, alpha=1.0,
                          roughness=0.65, blended=True, fresnel_fade=0.0):
    """Stylized HD-2D material combining opaque/translucent Principled body + crisp emission."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED' if blended else 'DITHERED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = base_rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Emission Color"].default_value = emit_rgba
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    raw_a = alpha_val.outputs[0]

    if fresnel_fade > 0.01:
        lw = nt.nodes.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.45
        inv = nt.nodes.new("ShaderNodeMath")
        inv.operation = 'SUBTRACT'
        inv.inputs[0].default_value = 1.0
        nt.links.new(lw.outputs["Facing"], inv.inputs[1])
        pw = nt.nodes.new("ShaderNodeMath")
        pw.operation = 'POWER'
        pw.inputs[1].default_value = fresnel_fade
        nt.links.new(inv.outputs["Value"], pw.inputs[0])
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = 'MULTIPLY'
        nt.links.new(raw_a, mul.inputs[0])
        nt.links.new(pw.outputs["Value"], mul.inputs[1])
        raw_a = mul.outputs["Value"]

    clipped_a = add_depth_clip_alpha(nt, raw_a)
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


def make_volcanic_rock_mat(name):
    """Menacing dark obsidian/basalt asteroid with crisp deep crimson-orange molten magma fissures (zero clipped sponge!)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'DITHERED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.90

    tex_coord = nt.nodes.new("ShaderNodeTexCoord")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs["Scale"].default_value = 3.2
    nt.links.new(tex_coord.outputs["Object"], vor.inputs["Vector"])

    # Razor-thin glowing lava fissures strictly inside deepest crevices (Distance < 0.085)
    ramp_emit = nt.nodes.new("ShaderNodeValToRGB")
    ramp_emit.color_ramp.elements[0].position = 0.0
    ramp_emit.color_ramp.elements[0].color = (1.0, 0.72, 0.14, 1.0)
    e1 = ramp_emit.color_ramp.elements.new(0.035)
    e1.color = (1.0, 0.24, 0.02, 1.0)
    ramp_emit.color_ramp.elements[1].position = 0.095
    ramp_emit.color_ramp.elements[1].color = (0.0, 0.0, 0.0, 1.0)
    nt.links.new(vor.outputs["Distance"], ramp_emit.inputs["Fac"])

    # Deep volcanic charcoal-obsidian crust with faint heated rim around cracks
    ramp_base = nt.nodes.new("ShaderNodeValToRGB")
    ramp_base.color_ramp.elements[0].position = 0.0
    ramp_base.color_ramp.elements[0].color = (0.38, 0.06, 0.02, 1.0)
    ramp_base.color_ramp.elements[1].position = 0.14
    ramp_base.color_ramp.elements[1].color = (0.045, 0.035, 0.055, 1.0)
    nt.links.new(vor.outputs["Distance"], ramp_base.inputs["Fac"])

    ramp_str = nt.nodes.new("ShaderNodeMapRange")
    ramp_str.inputs["From Min"].default_value = 0.0
    ramp_str.inputs["From Max"].default_value = 0.095
    ramp_str.inputs["To Min"].default_value = 1.45
    ramp_str.inputs["To Max"].default_value = 0.0
    ramp_str.clamp = True
    nt.links.new(vor.outputs["Distance"], ramp_str.inputs["Value"])

    nt.links.new(ramp_base.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ramp_emit.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(ramp_str.outputs["Result"], bsdf.inputs["Emission Strength"])

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = 1.0
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, alpha_val


def make_cel_fire_smoke_mat(name, is_smoke=False, seed=0.0):
    """Smooth billowing anime/HD-2D cel-shaded fire & deep charcoal-violet volcanic smoke (zero clay boulders!)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0

    tc = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 2.4 if is_smoke else 3.2
    noise.inputs["Detail"].default_value = 3.0
    noise.inputs["Roughness"].default_value = 0.55
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.44

    # Invert Facing so center is hottest (1.0) and rim cools down (0.0)!
    inv_f = nt.nodes.new("ShaderNodeMath")
    inv_f.operation = 'SUBTRACT'
    inv_f.inputs[0].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], inv_f.inputs[1])

    mix = nt.nodes.new("ShaderNodeMath")
    mix.operation = 'MULTIPLY_ADD'
    mix.inputs[1].default_value = 0.45
    nt.links.new(noise.outputs["Fac"], mix.inputs[0])
    nt.links.new(inv_f.outputs["Value"], mix.inputs[2])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'CONSTANT' if not is_smoke else 'B_SPLINE'
    if is_smoke:
        # Pure unlit anime/HD-2D cel-shaded volcanic ash smoke (immune to Sun light whiteout!):
        # Dark charcoal-plum billowing tops + subtle fiery ember underbelly where Normal.Z points down at the blast!
        geom_s = nt.nodes.new("ShaderNodeNewGeometry")
        sep_n = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(geom_s.outputs["Normal"], sep_n.inputs["Vector"])

        # Combine downward normal (-Normal.Z) + subtle noise -> warm ember glow ONLY on underside of smoke puffs!
        neg_nz = nt.nodes.new("ShaderNodeMath")
        neg_nz.operation = 'MULTIPLY'
        neg_nz.inputs[1].default_value = -0.55
        nt.links.new(sep_n.outputs["Z"], neg_nz.inputs[0])

        smoke_fac = nt.nodes.new("ShaderNodeMath")
        smoke_fac.operation = 'MULTIPLY_ADD'
        smoke_fac.inputs[1].default_value = 0.45
        nt.links.new(noise.outputs["Fac"], smoke_fac.inputs[0])
        nt.links.new(neg_nz.outputs["Value"], smoke_fac.inputs[2])

        smoke_shift = nt.nodes.new("ShaderNodeMath")
        smoke_shift.operation = 'ADD'
        smoke_shift.inputs[1].default_value = 0.25
        smoke_shift.use_clamp = True
        nt.links.new(smoke_fac.outputs["Value"], smoke_shift.inputs[0])

        ramp.color_ramp.elements[0].position = 0.0
        ramp.color_ramp.elements[0].color = (0.008, 0.008, 0.018, 1.0)   # deep midnight charcoal-indigo soot crown
        e1 = ramp.color_ramp.elements.new(0.56)
        e1.color = (0.022, 0.019, 0.042, 1.0)                            # cool slate-indigo anime smoke body
        e2 = ramp.color_ramp.elements.new(0.84)
        e2.color = (0.10, 0.022, 0.032, 1.0)                             # crisp plum-crimson heat transition
        ramp.color_ramp.elements[1].position = 0.97
        ramp.color_ramp.elements[1].color = (0.48, 0.095, 0.016, 1.0)    # sharp fiery ember underbelly ONLY at bottom rim
        nt.links.new(smoke_shift.outputs["Value"], ramp.inputs["Fac"])

        # Kill diffuse response to Sun lights completely so smoke NEVER turns white-grey!
        bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
        nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.92
    else:
        # Vibrant 4-tier Studio Ghibli / FF cel-fire: rich crimson edge -> vivid vermilion -> tangerine -> golden heart!
        ramp.color_ramp.elements[0].position = 0.0
        ramp.color_ramp.elements[0].color = (0.62, 0.04, 0.01, 1.0)
        e1 = ramp.color_ramp.elements.new(0.28)
        e1.color = (0.96, 0.20, 0.02, 1.0)
        e2 = ramp.color_ramp.elements.new(0.56)
        e2.color = (1.0, 0.50, 0.04, 1.0)
        ramp.color_ramp.elements[1].position = 0.84
        ramp.color_ramp.elements[1].color = (1.0, 0.88, 0.28, 1.0)
        nt.links.new(mix.outputs["Value"], ramp.inputs["Fac"])
        bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
        nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.06

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = 0.86 if is_smoke else 0.96
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


# ---------------------------------------------------------------------------
# Procedural 3D Geometry Builders (NO raw cylinders/donuts!)
# ---------------------------------------------------------------------------
def create_displaced_rock_mesh(name, radius=0.6, subdivisions=3, jagged=0.34, seed=1, smooth=False):
    rng = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=radius)
    dirs = [Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized() for _ in range(9)]
    freqs = [rng.uniform(1.6, 3.6) for _ in range(9)]
    for v in bm.verts:
        p = v.co.normalized()
        disp = 0.0
        for d, f in zip(dirs, freqs):
            disp += math.sin(p.dot(d) * f * math.pi) * (jagged / 4.5)
        if not smooth:
            disp += rng.uniform(-jagged * 0.16, jagged * 0.16)
        v.co *= (1.0 + disp)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        for p in mesh.polygons:
            p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def create_tapered_curve_obj(name, points, radii, mat, bevel_res=3, extrude=0.0):
    """Creates a smooth or jagged 3D beveled curve with per-vertex radius tapering (lightning, ribbons, trails)."""
    cu = bpy.data.curves.new(name + "_Curve", type='CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = 1.0
    cu.bevel_resolution = bevel_res
    cu.extrude = extrude
    cu.use_fill_caps = True
    sp = cu.splines.new('POLY')
    sp.points.add(len(points) - 1)
    for idx, (pt, rad) in enumerate(zip(points, radii)):
        sp.points[idx].co = (pt[0], pt[1], pt[2], 1.0)
        sp.points[idx].radius = max(0.001, rad)
    obj = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def create_tapered_crescent_blade(name, radius_outer, thickness, arc_deg, segs=36, mat=None):
    """Sculpted razor-thin crescent sword slash mesh (tapers to needle tips at both ends!)."""
    bm = bmesh.new()
    start_a = -math.radians(arc_deg * 0.5)
    end_a = math.radians(arc_deg * 0.5)
    verts_out = []
    verts_in = []
    for i in range(segs + 1):
        u = i / float(segs)
        ang = start_a + (end_a - start_a) * u
        # Asymmetric whip profile: razor sharp leading tip, sweeping tapered tail!
        taper = math.pow(math.sin(u * math.pi), 0.72)
        r_out = radius_outer
        r_in = radius_outer - thickness * taper
        # Slight Z bevel depth for 3D sheen
        vo = bm.verts.new((math.cos(ang) * r_out, 0.0, math.sin(ang) * r_out))
        vi = bm.verts.new((math.cos(ang) * r_in, 0.05 * taper, math.sin(ang) * r_in))
        verts_out.append(vo)
        verts_in.append(vi)
    for i in range(segs):
        bm.faces.new((verts_out[i], verts_out[i + 1], verts_in[i + 1], verts_in[i]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_star_spark_obj(name, size, mat):
    """Crisp 4-point diamond star shard (not blurry orb!)."""
    bm = bmesh.new()
    s = size
    w = size * 0.24
    c = bm.verts.new((0, -0.02, 0))
    pts = [
        bm.verts.new((0, 0, s)),
        bm.verts.new((w, 0, w)),
        bm.verts.new((s, 0, 0)),
        bm.verts.new((w, 0, -w)),
        bm.verts.new((0, 0, -s)),
        bm.verts.new((-w, 0, -w)),
        bm.verts.new((-s, 0, 0)),
        bm.verts.new((-w, 0, w)),
    ]
    for i in range(8):
        bm.faces.new((c, pts[i], pts[(i + 1) % 8]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def create_floor_ring_mesh(name, r_inner, r_outer, segs=48, mat=None, z=0.03):
    """Broken tapered dynamic energy/wind/shockwave crescent streaks (ZERO flat solid geometric oval!)."""
    bm = bmesh.new()
    r_mid = 0.5 * (r_inner + r_outer)
    max_w = max(0.025, (r_outer - r_inner) * 0.62)
    # 4 asymmetric sweeping tapered crescent wisps with crisp gaps & subtle organic radial ripple
    rng = random.Random(sum(ord(c) for c in name) + int(r_outer * 100))
    num_arcs = 4
    arc_steps = 12
    for a_idx in range(num_arcs):
        a0 = (a_idx / float(num_arcs)) * math.tau + rng.uniform(-0.14, 0.14)
        span = rng.uniform(0.95, 1.28)
        r_bias = rng.uniform(0.93, 1.07)
        vo, vi = [], []
        for s in range(arc_steps + 1):
            t = s / float(arc_steps)
            ang = a0 + t * span
            # Taper smoothly to razor-sharp tips at both ends + subtle organic wobble
            taper = math.sin(t * math.pi) ** 0.72
            wob = 1.0 + 0.045 * math.sin(t * math.tau * 2.0 + a_idx)
            rc = r_mid * r_bias * wob
            hw = 0.5 * max_w * taper
            dz = 0.012 * math.sin(t * math.pi)
            vi.append(bm.verts.new((math.cos(ang) * max(0.02, rc - hw), math.sin(ang) * max(0.02, rc - hw), z + dz)))
            vo.append(bm.verts.new((math.cos(ang) * (rc + hw), math.sin(ang) * (rc + hw), z + dz)))
        for s in range(arc_steps):
            bm.faces.new((vi[s], vo[s], vo[s + 1], vi[s + 1]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_ground_cracks_mesh(name, radius, count=9, mat=None, z=0.04, seed=1, branch=True):
    """Organic jagged branching ground fissures / molten lava cracks (ZERO flat circle or oval!)."""
    bm = bmesh.new()
    rng = random.Random(seed + sum(ord(c) for c in name))

    def add_crack_strip(pts, w_start, w_end):
        left_v, right_v = [], []
        n = len(pts)
        for i, p in enumerate(pts):
            t = i / float(max(1, n - 1))
            # Taper width unevenly from glowing epicenter out to razor tip
            w = (w_start * (1.0 - t) + w_end * t) * (1.0 - 0.35 * (t ** 1.5))
            if i == 0:
                tang = (pts[1] - pts[0])
            elif i == n - 1:
                tang = (pts[-1] - pts[-2])
            else:
                tang = (pts[i + 1] - pts[i - 1])
            tang.z = 0.0
            if tang.length < 1e-4:
                tang = Vector((1.0, 0.0, 0.0))
            else:
                tang.normalize()
            perp = Vector((-tang.y, tang.x, 0.0))
            left_v.append(bm.verts.new(p - perp * (w * 0.5)))
            right_v.append(bm.verts.new(p + perp * (w * 0.5)))
        for i in range(n - 1):
            bm.faces.new((left_v[i], right_v[i], right_v[i + 1], left_v[i + 1]))

    for i in range(count):
        base_ang = (i / float(count)) * math.tau + rng.uniform(-0.24, 0.24)
        length = radius * rng.uniform(0.68, 1.12)
        segs = 7
        pts = []
        r0 = radius * rng.uniform(0.06, 0.16)
        for s in range(segs + 1):
            t = s / float(segs)
            r_now = r0 + (length - r0) * t
            jitter_ang = rng.uniform(-0.22, 0.22) * math.sin(t * math.pi)
            ang = base_ang + jitter_ang
            pts.append(Vector((math.cos(ang) * r_now, math.sin(ang) * r_now * 0.92, z + 0.008 * (1.0 - t))))
        add_crack_strip(pts, w_start=radius * 0.072, w_end=0.010)

        # Jagged secondary fracture branch splitting outward
        if branch and len(pts) >= 5:
            b_idx = rng.randint(2, 4)
            p_start = pts[b_idx]
            b_ang = base_ang + rng.choice([-1, 1]) * rng.uniform(0.45, 0.85)
            b_len = length * rng.uniform(0.32, 0.52)
            b_pts = [p_start]
            for bs in range(1, 5):
                bt = bs / 4.0
                ba = b_ang + rng.uniform(-0.25, 0.25)
                b_pts.append(p_start + Vector((math.cos(ba) * b_len * bt, math.sin(ba) * b_len * bt * 0.92, 0.0)))
            add_crack_strip(b_pts, w_start=radius * 0.042, w_end=0.008)

        # Tiny glowing fractured earth chip near crack tip
        chip_ang = base_ang + rng.uniform(-0.25, 0.25)
        chip_r = length * rng.uniform(0.82, 1.15)
        cx, cy = math.cos(chip_ang) * chip_r, math.sin(chip_ang) * chip_r * 0.92
        cs = rng.uniform(0.032, 0.062)
        v0 = bm.verts.new((cx - cs, cy, z + 0.01))
        v1 = bm.verts.new((cx, cy + cs * 0.85, z + 0.01))
        v2 = bm.verts.new((cx + cs, cy - cs * 0.2, z + 0.01))
        v3 = bm.verts.new((cx - cs * 0.2, cy - cs * 0.8, z + 0.01))
        bm.faces.new((v0, v1, v2, v3))

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_feather_obj(name, length, width, mat):
    """Delicate curved pixel light-feather mesh for Holy Revive."""
    bm = bmesh.new()
    pts = [
        (0.0, 0.0, -length * 0.5),
        (width * 0.45, 0.02, -length * 0.15),
        (width * 0.50, 0.03, length * 0.22),
        (0.0, 0.0, length * 0.55),
        (-width * 0.50, 0.03, length * 0.22),
        (-width * 0.45, 0.02, -length * 0.15),
    ]
    vs = [bm.verts.new(p) for p in pts]
    bm.faces.new(vs)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


# ---------------------------------------------------------------------------
# Extended Reusable Cel Shaders & Sculpted 3D Geometry Helpers (Full 26-VFX Catalog)
# ---------------------------------------------------------------------------
def make_unlit_cel_mat(name, emit_rgba, emit_strength=1.0, alpha=1.0, fresnel_fade=0.0):
    """Pure unlit stylized cel material (Base Color=0, immune to Sun glare/whiteout)."""
    return make_emissive_cel_mat(
        name, (0.0, 0.0, 0.0, 1.0), emit_rgba,
        emit_strength=emit_strength, alpha=alpha, roughness=1.0, blended=True, fresnel_fade=fresnel_fade
    )


def make_elemental_smoke_mat(name, c_dark, c_mid, c_rim, c_under, alpha=0.88, emit_strength=0.92):
    """Pure unlit cel smoke/miasma with sculpted dark crown + downward-normal elemental underbelly bounce."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0

    tc = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 2.6
    noise.inputs["Detail"].default_value = 3.0
    noise.inputs["Roughness"].default_value = 0.55
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])

    geom_s = nt.nodes.new("ShaderNodeNewGeometry")
    sep_n = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geom_s.outputs["Normal"], sep_n.inputs["Vector"])

    neg_nz = nt.nodes.new("ShaderNodeMath")
    neg_nz.operation = 'MULTIPLY'
    neg_nz.inputs[1].default_value = -0.55
    nt.links.new(sep_n.outputs["Z"], neg_nz.inputs[0])

    sfac = nt.nodes.new("ShaderNodeMath")
    sfac.operation = 'MULTIPLY_ADD'
    sfac.inputs[1].default_value = 0.45
    nt.links.new(noise.outputs["Fac"], sfac.inputs[0])
    nt.links.new(neg_nz.outputs["Value"], sfac.inputs[2])

    shift = nt.nodes.new("ShaderNodeMath")
    shift.operation = 'ADD'
    shift.inputs[1].default_value = 0.25
    shift.use_clamp = True
    nt.links.new(sfac.outputs["Value"], shift.inputs[0])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'B_SPLINE'
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = c_dark
    e1 = ramp.color_ramp.elements.new(0.56)
    e1.color = c_mid
    e2 = ramp.color_ramp.elements.new(0.84)
    e2.color = c_rim
    ramp.color_ramp.elements[1].position = 0.97
    ramp.color_ramp.elements[1].color = c_under
    nt.links.new(shift.outputs["Value"], ramp.inputs["Fac"])

    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


def make_elemental_flame_mat(name, c_edge, c_mid1, c_mid2, c_core, emit_strength=1.06, alpha=0.96):
    """4-tier stepped Studio-Ghibli/FF anime cel-flame shader (zero sun glare, rich jewel tones)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0

    tc = nt.nodes.new("ShaderNodeTexCoord")
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 3.2
    noise.inputs["Detail"].default_value = 3.0
    nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.44
    inv_f = nt.nodes.new("ShaderNodeMath")
    inv_f.operation = 'SUBTRACT'
    inv_f.inputs[0].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], inv_f.inputs[1])

    mix = nt.nodes.new("ShaderNodeMath")
    mix.operation = 'MULTIPLY_ADD'
    mix.inputs[1].default_value = 0.45
    nt.links.new(noise.outputs["Fac"], mix.inputs[0])
    nt.links.new(inv_f.outputs["Value"], mix.inputs[2])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'CONSTANT'
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = c_edge
    e1 = ramp.color_ramp.elements.new(0.28)
    e1.color = c_mid1
    e2 = ramp.color_ramp.elements.new(0.56)
    e2.color = c_mid2
    ramp.color_ramp.elements[1].position = 0.84
    ramp.color_ramp.elements[1].color = c_core
    nt.links.new(mix.outputs["Value"], ramp.inputs["Fac"])

    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


def make_void_corona_mat(name, core_rgba, rim_rgba, emit_strength=1.55, alpha=1.0):
    """Pitch-dark void core ringed by a razor-bright Fresnel spectral corona."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0

    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.36
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = core_rgba
    e1 = ramp.color_ramp.elements.new(0.58)
    e1.color = core_rgba
    ramp.color_ramp.elements[1].position = 0.84
    ramp.color_ramp.elements[1].color = rim_rgba
    nt.links.new(lw.outputs["Facing"], ramp.inputs["Fac"])

    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


def make_cel_crystal_mat(name, c_shadow, c_mid, c_lit, c_rim, emit_strength=0.96, alpha=0.95):
    """Crisp faceted Japanese anime/HD-2D crystal & gemstone shader (unlit directional facet shading + jewel rim; ZERO flat crayons!)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0

    geom = nt.nodes.new("ShaderNodeNewGeometry")
    dot_n = nt.nodes.new("ShaderNodeVectorMath")
    dot_n.operation = 'DOT_PRODUCT'
    # Classic upper-left key light direction so adjacent crystal facets step crisply in dark/mid/bright jewel tones
    dot_n.inputs[1].default_value = (-0.52, -0.58, 0.62)
    nt.links.new(geom.outputs["Normal"], dot_n.inputs[0])

    # Remap [-1..1] -> [0..1]
    remap = nt.nodes.new("ShaderNodeMath")
    remap.operation = 'MULTIPLY_ADD'
    remap.inputs[1].default_value = 0.45
    remap.inputs[2].default_value = 0.50
    remap.use_clamp = True
    nt.links.new(dot_n.outputs["Value"], remap.inputs[0])

    # Add subtle Fresnel jewel edge sparkle
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.28
    add_rim = nt.nodes.new("ShaderNodeMath")
    add_rim.operation = 'MULTIPLY_ADD'
    add_rim.inputs[1].default_value = 0.28
    add_rim.use_clamp = True
    nt.links.new(lw.outputs["Facing"], add_rim.inputs[0])
    nt.links.new(remap.outputs["Value"], add_rim.inputs[2])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = 'CONSTANT'
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = c_shadow
    e1 = ramp.color_ramp.elements.new(0.36)
    e1.color = c_mid
    e2 = ramp.color_ramp.elements.new(0.68)
    e2.color = c_lit
    ramp.color_ramp.elements[1].position = 0.88
    ramp.color_ramp.elements[1].color = c_rim
    nt.links.new(add_rim.outputs["Value"], ramp.inputs["Fac"])

    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    clipped_a = add_depth_clip_alpha(nt, alpha_val.outputs[0])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val


def make_volumetric_caustic_beam_mat(name, c_outer, c_core, emit_strength=1.18, alpha=0.54, noise_xy=3.0, noise_z=0.45):
    """Volumetric HD-2D flowing aurora/sunbeam shader:
       - Smooth grazing Fresnel feathering (edges dissolve to EXACT 0, zero hard fence-post lines!)
       - Animated scrolling stretched vertical caustics carving organic light-wisps
       - Soft top & bottom vertical feathering (blooms cleanly at base, wisps away into ethereal air!)
    """
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0

    # 1. Soft grazing Fresnel falloff: (1 - Facing)^2.1 -> zero hard silhouette edge!
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.45
    inv_f = nt.nodes.new("ShaderNodeMath")
    inv_f.operation = 'SUBTRACT'
    inv_f.inputs[0].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], inv_f.inputs[1])
    edge_soft = nt.nodes.new("ShaderNodeMath")
    edge_soft.operation = 'POWER'
    edge_soft.inputs[1].default_value = 2.0
    edge_soft.use_clamp = True
    nt.links.new(inv_f.outputs["Value"], edge_soft.inputs[0])

    # 2. Vertical taper envelope from Generated Z in [0..1]: bright bloom near base -> silky feathery dissolve toward top!
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep_g = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep_g.inputs["Vector"])

    # Bottom fade-in: clamp(Z * 7.0)
    bot_in = nt.nodes.new("ShaderNodeMath")
    bot_in.operation = 'MULTIPLY'
    bot_in.inputs[1].default_value = 7.0
    bot_in.use_clamp = True
    nt.links.new(sep_g.outputs["Z"], bot_in.inputs[0])

    # Top organic fade-out: (1 - Z)^1.22 (luminous tall aurora wisps!)
    inv_z = nt.nodes.new("ShaderNodeMath")
    inv_z.operation = 'SUBTRACT'
    inv_z.inputs[0].default_value = 1.0
    inv_z.use_clamp = True
    nt.links.new(sep_g.outputs["Z"], inv_z.inputs[1])
    top_out = nt.nodes.new("ShaderNodeMath")
    top_out.operation = 'POWER'
    top_out.inputs[1].default_value = 1.22
    top_out.use_clamp = True
    nt.links.new(inv_z.outputs["Value"], top_out.inputs[0])

    v_env = nt.nodes.new("ShaderNodeMath")
    v_env.operation = 'MULTIPLY'
    nt.links.new(bot_in.outputs["Value"], v_env.inputs[0])
    nt.links.new(top_out.outputs["Value"], v_env.inputs[1])

    # 3. Animated scrolling stretched vertical caustic noise carving flowing aurora light-wisps!
    sep_o = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep_o.inputs["Vector"])

    scroll_val = nt.nodes.new("ShaderNodeValue")
    scroll_val.outputs[0].default_value = 0.0

    sx = nt.nodes.new("ShaderNodeMath"); sx.operation = 'MULTIPLY'; sx.inputs[1].default_value = noise_xy
    sy = nt.nodes.new("ShaderNodeMath"); sy.operation = 'MULTIPLY'; sy.inputs[1].default_value = noise_xy
    sz_m = nt.nodes.new("ShaderNodeMath"); sz_m.operation = 'MULTIPLY'; sz_m.inputs[1].default_value = noise_z
    sz_s = nt.nodes.new("ShaderNodeMath"); sz_s.operation = 'ADD'
    nt.links.new(sep_o.outputs["X"], sx.inputs[0])
    nt.links.new(sep_o.outputs["Y"], sy.inputs[0])
    nt.links.new(sep_o.outputs["Z"], sz_m.inputs[0])
    nt.links.new(sz_m.outputs["Value"], sz_s.inputs[0])
    nt.links.new(scroll_val.outputs[0], sz_s.inputs[1])

    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(sx.outputs["Value"], comb.inputs["X"])
    nt.links.new(sy.outputs["Value"], comb.inputs["Y"])
    nt.links.new(sz_s.outputs["Value"], comb.inputs["Z"])

    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.45
    noise.inputs["Detail"].default_value = 3.0
    noise.inputs["Roughness"].default_value = 0.55
    nt.links.new(comb.outputs["Vector"], noise.inputs["Vector"])

    # Caustic alpha mask: carves wispy translucent silk gaps & bright flowing ribbons!
    caustic_ramp = nt.nodes.new("ShaderNodeValToRGB")
    caustic_ramp.color_ramp.interpolation = 'B_SPLINE'
    caustic_ramp.color_ramp.elements[0].position = 0.34
    caustic_ramp.color_ramp.elements[0].color = (0.04, 0.04, 0.04, 1.0)
    e_mid = caustic_ramp.color_ramp.elements.new(0.56)
    e_mid.color = (0.42, 0.42, 0.42, 1.0)
    caustic_ramp.color_ramp.elements[1].position = 0.80
    caustic_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(noise.outputs["Fac"], caustic_ramp.inputs["Fac"])

    # Color gradient: warm amber-gold outer wisp -> bright luminous champagne-gold core vein
    col_ramp = nt.nodes.new("ShaderNodeValToRGB")
    col_ramp.color_ramp.elements[0].position = 0.32
    col_ramp.color_ramp.elements[0].color = c_outer
    col_ramp.color_ramp.elements[1].position = 0.78
    col_ramp.color_ramp.elements[1].color = c_core
    nt.links.new(noise.outputs["Fac"], col_ramp.inputs["Fac"])

    nt.links.new(col_ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    # Final Alpha = alpha_val * edge_soft * v_env * caustic_mask
    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    m1 = nt.nodes.new("ShaderNodeMath"); m1.operation = 'MULTIPLY'
    nt.links.new(alpha_val.outputs[0], m1.inputs[0]); nt.links.new(edge_soft.outputs["Value"], m1.inputs[1])
    m2 = nt.nodes.new("ShaderNodeMath"); m2.operation = 'MULTIPLY'
    nt.links.new(m1.outputs["Value"], m2.inputs[0]); nt.links.new(v_env.outputs["Value"], m2.inputs[1])
    m3 = nt.nodes.new("ShaderNodeMath"); m3.operation = 'MULTIPLY'
    nt.links.new(m2.outputs["Value"], m3.inputs[0]); nt.links.new(caustic_ramp.outputs["Color"], m3.inputs[1])

    clipped_a = add_depth_clip_alpha(nt, m3.outputs["Value"])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val, scroll_val


def make_magic_energy_ribbon_mat(name, c_edge, c_core, emit_strength=1.35, alpha=0.80, noise_scale=2.6):
    """Ethereal translucent shimmering JRPG magic-energy ribbon/wing shader:
       - Replaces solid opaque plastic/cardboard ribbons with luminous energy streams!
       - Scrolling procedural magic filaments carve airy translucent shimmer + bright inner magic spine!
    """
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.surface_render_method = 'BLENDED'
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    bsdf.inputs["Roughness"].default_value = 1.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.0

    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep_o = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Object"], sep_o.inputs["Vector"])

    scroll_val = nt.nodes.new("ShaderNodeValue")
    scroll_val.outputs[0].default_value = 0.0

    sx = nt.nodes.new("ShaderNodeMath"); sx.operation = 'MULTIPLY'; sx.inputs[1].default_value = noise_scale * 1.35
    sy = nt.nodes.new("ShaderNodeMath"); sy.operation = 'MULTIPLY'; sy.inputs[1].default_value = noise_scale * 1.35
    sz_m = nt.nodes.new("ShaderNodeMath"); sz_m.operation = 'MULTIPLY'; sz_m.inputs[1].default_value = 0.72
    sz_a = nt.nodes.new("ShaderNodeMath"); sz_a.operation = 'ADD'
    nt.links.new(sep_o.outputs["X"], sx.inputs[0])
    nt.links.new(sep_o.outputs["Y"], sy.inputs[0])
    nt.links.new(sep_o.outputs["Z"], sz_m.inputs[0])
    nt.links.new(sz_m.outputs["Value"], sz_a.inputs[0])
    nt.links.new(scroll_val.outputs[0], sz_a.inputs[1])

    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(sx.outputs["Value"], comb.inputs["X"])
    nt.links.new(sy.outputs["Value"], comb.inputs["Y"])
    nt.links.new(sz_a.outputs["Value"], comb.inputs["Z"])

    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 1.75
    noise.inputs["Detail"].default_value = 3.5
    noise.inputs["Roughness"].default_value = 0.62
    nt.links.new(comb.outputs["Vector"], noise.inputs["Vector"])

    # Delicate gossamer magic filament opacity: true transparent gaps + shimmering luminous energy threads (ZERO solid plastic tape!)
    a_ramp = nt.nodes.new("ShaderNodeValToRGB")
    a_ramp.color_ramp.interpolation = 'B_SPLINE'
    a_ramp.color_ramp.elements[0].position = 0.26
    a_ramp.color_ramp.elements[0].color = (0.00, 0.00, 0.00, 1.0)
    e_m1 = a_ramp.color_ramp.elements.new(0.47)
    e_m1.color = (0.34, 0.34, 0.34, 1.0)
    e_m2 = a_ramp.color_ramp.elements.new(0.68)
    e_m2.color = (0.86, 0.86, 0.86, 1.0)
    a_ramp.color_ramp.elements[1].position = 0.86
    a_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(noise.outputs["Fac"], a_ramp.inputs["Fac"])

    # Color: jewel-saturated ethereal edge -> incandescent luminous magic core!
    c_ramp = nt.nodes.new("ShaderNodeValToRGB")
    c_ramp.color_ramp.elements[0].position = 0.34
    c_ramp.color_ramp.elements[0].color = c_edge
    c_ramp.color_ramp.elements[1].position = 0.78
    c_ramp.color_ramp.elements[1].color = c_core
    nt.links.new(noise.outputs["Fac"], c_ramp.inputs["Fac"])

    nt.links.new(c_ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit_strength

    alpha_val = nt.nodes.new("ShaderNodeValue")
    alpha_val.outputs[0].default_value = alpha
    mul_a = nt.nodes.new("ShaderNodeMath"); mul_a.operation = 'MULTIPLY'
    nt.links.new(alpha_val.outputs[0], mul_a.inputs[0])
    nt.links.new(a_ramp.outputs["Color"], mul_a.inputs[1])

    clipped_a = add_depth_clip_alpha(nt, mul_a.outputs["Value"])
    nt.links.new(clipped_a, bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, bsdf, alpha_val, scroll_val


def create_flared_light_veil(name, r_bot=1.15, r_waist=0.68, r_top=1.55, height=4.8,
                             waist_t=0.32, flute_amp=0.14, flutes=6, twist=1.4,
                             segs_r=40, segs_z=20, mat=None):
    """Sculpted organic fluted chalice / hourglass light-veil mesh (ZERO stiff ruler bars!)."""
    bm = bmesh.new()
    rings = []
    for iz in range(segs_z + 1):
        vz = iz / float(segs_z)
        z = vz * height
        # Smooth organic chalice/hourglass profile via 2-segment cubic interpolation
        if vz <= waist_t:
            t = vz / max(0.01, waist_t)
            s = t * t * (3.0 - 2.0 * t)
            r_base = r_bot * (1.0 - s) + r_waist * s
        else:
            t = (vz - waist_t) / max(0.01, 1.0 - waist_t)
            s = t * t * (3.0 - 2.0 * t)
            r_base = r_waist * (1.0 - s) + r_top * s
        row = []
        for ir in range(segs_r):
            ang = (ir / float(segs_r)) * math.tau
            # Organic scalloped fluted folds spiraling gently along height
            flute = 1.0 + flute_amp * math.sin(ang * flutes + vz * twist) * math.sin(vz * math.pi)
            r = r_base * flute
            row.append(bm.verts.new((math.cos(ang) * r, math.sin(ang) * r * 0.82, z)))
        rings.append(row)
    for iz in range(segs_z):
        for ir in range(segs_r):
            jn = (ir + 1) % segs_r
            bm.faces.new((rings[iz][ir], rings[iz][jn], rings[iz + 1][jn], rings[iz + 1][ir]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_sheer_light_ribbon(name, width_bot=0.22, width_top=0.11, height=5.8, mat=None):
    """Slender gently curved vertical sheer light curtain shaft (for cathedral holy / sunbeam rays; ZERO opaque paper cone!)."""
    bm = bmesh.new()
    segs_x = 6
    segs_z = 8
    grid = []
    for iz in range(segs_z + 1):
        vz = iz / float(segs_z)
        z = vz * height
        w = width_bot * (1.0 - vz) + width_top * vz
        row = []
        for ix in range(segs_x + 1):
            vx = (ix / float(segs_x)) * 2.0 - 1.0  # -1 .. +1
            # Slight concave curve facing camera so LayerWeight/Fresnel softly feathers left & right edges!
            x = vx * (w * 0.5)
            y = (vx * vx) * (w * 0.28)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for iz in range(segs_z):
        for ix in range(segs_x):
            bm.faces.new((grid[iz][ix], grid[iz][ix + 1], grid[iz + 1][ix + 1], grid[iz + 1][ix]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_faceted_crystal_mesh(name, height=0.85, radius=0.22, sides=6, mat=None, double_ended=False):
    """Sharp sculpted hexagonal/octagonal quartz crystal spire or floating mana shard."""
    bm = bmesh.new()
    top = bm.verts.new((0.0, 0.0, height))
    mid_z = height * (0.50 if double_ended else 0.24)
    bot_z = -height * 0.50 if double_ended else 0.0
    ring = [bm.verts.new((math.cos(i * math.tau / sides) * radius,
                          math.sin(i * math.tau / sides) * radius, mid_z)) for i in range(sides)]
    if double_ended:
        bot = bm.verts.new((0.0, 0.0, bot_z))
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((ring[i], ring[j], top))
            bm.faces.new((ring[j], ring[i], bot))
    else:
        base_r = radius * 1.18
        base = [bm.verts.new((math.cos(i * math.tau / sides) * base_r,
                              math.sin(i * math.tau / sides) * base_r, 0.0)) for i in range(sides)]
        for i in range(sides):
            j = (i + 1) % sides
            bm.faces.new((ring[i], ring[j], top))
            bm.faces.new((base[i], base[j], ring[j], ring[i]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_hex_shield_plate(name, radius=0.42, rim_width=0.075, mat_face=None, mat_rim=None):
    """Faceted crystal hexagonal aegis plate (translucent sapphire center + gleaming golden hex rim)."""
    bm = bmesh.new()
    c_vert = bm.verts.new((0.0, -0.04, 0.0))
    inner = []
    outer = []
    for i in range(6):
        a = i * math.tau / 6.0 + math.pi / 6.0
        inner.append(bm.verts.new((math.cos(a) * (radius - rim_width), 0.0, math.sin(a) * (radius - rim_width))))
        outer.append(bm.verts.new((math.cos(a) * radius, 0.02, math.sin(a) * radius)))
    for i in range(6):
        j = (i + 1) % 6
        f_in = bm.faces.new((c_vert, inner[i], inner[j]))
        f_in.material_index = 0
        f_rim = bm.faces.new((inner[i], outer[i], outer[j], inner[j]))
        f_rim.material_index = 1
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat_face:
        obj.data.materials.append(mat_face)
    if mat_rim:
        obj.data.materials.append(mat_rim)
    return obj


def create_curved_petal_mesh(name, length=0.22, width=0.12, mat=None):
    """Graceful gently cupped 3D blossom petal (for Rainbow Castle all-ally petal blessing!)."""
    bm = bmesh.new()
    v0 = bm.verts.new((0.0, 0.0, 0.0))
    v1 = bm.verts.new((length * 0.35, -width * 0.48, 0.025))
    v2 = bm.verts.new((length * 0.35,  width * 0.48, 0.025))
    v3 = bm.verts.new((length * 0.78, -width * 0.38, 0.015))
    v4 = bm.verts.new((length * 0.78,  width * 0.38, 0.015))
    v5 = bm.verts.new((length, 0.0, -0.02))
    bm.faces.new((v0, v1, v2))
    bm.faces.new((v1, v3, v4, v2))
    bm.faces.new((v3, v5, v4))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_notched_rune_ring(name, r_inner, r_outer, teeth=12, mat=None, z=0.04):
    """Intricate razor-thin engraved JRPG filigree star-sigil (hairline circles + dashed runes + inscribed star + diamond pips; ZERO clunky cog-wheel!)."""
    bm = bmesh.new()
    r_mid = 0.5 * (r_inner + r_outer)

    def add_hairline_circle(r, thick, segs=56, zz=z):
        vi, vo = [], []
        for i in range(segs):
            a = (i / float(segs)) * math.tau
            vi.append(bm.verts.new((math.cos(a) * (r - thick * 0.5), math.sin(a) * (r - thick * 0.5), zz)))
            vo.append(bm.verts.new((math.cos(a) * (r + thick * 0.5), math.sin(a) * (r + thick * 0.5), zz)))
        for i in range(segs):
            j = (i + 1) % segs
            bm.faces.new((vi[i], vo[i], vo[j], vi[j]))

    def add_line_seg(p0, p1, thick, zz=z):
        d = Vector((p1.x - p0.x, p1.y - p0.y, 0.0))
        if d.length < 1e-4:
            return
        d.normalize()
        n = Vector((-d.y, d.x, 0.0)) * (thick * 0.5)
        v0 = bm.verts.new((p0.x - n.x, p0.y - n.y, zz))
        v1 = bm.verts.new((p0.x + n.x, p0.y + n.y, zz))
        v2 = bm.verts.new((p1.x + n.x, p1.y + n.y, zz))
        v3 = bm.verts.new((p1.x - n.x, p1.y - n.y, zz))
        bm.faces.new((v0, v1, v2, v3))

    # 1. Razor-thin double concentric hairline frames (NO thick flat band!)
    add_hairline_circle(r_outer, 0.032, 60, z)
    add_hairline_circle(r_inner * 0.94, 0.022, 52, z + 0.002)

    # 2. Delicate broken runic dash ring between outer & inner hairlines
    n_dashes = max(14, teeth * 2)
    for i in range(n_dashes):
        a0 = (i / float(n_dashes)) * math.tau
        a1 = a0 + (math.tau / float(n_dashes)) * 0.44
        p0 = Vector((math.cos(a0) * r_mid, math.sin(a0) * r_mid, 0))
        p1 = Vector((math.cos(a1) * r_mid, math.sin(a1) * r_mid, 0))
        add_line_seg(p0, p1, 0.026, z + 0.003)

    # 3. Inscribed geometric star-polygon (5/6/7/8-point sacred/occult star!)
    star_n = 6 if teeth in (6, 12) else (7 if teeth == 7 else (5 if teeth == 10 else 8))
    step = 2 if star_n >= 5 else 1
    r_star = r_inner * 0.93
    star_pts = [Vector((math.cos(i * math.tau / star_n) * r_star, math.sin(i * math.tau / star_n) * r_star, 0)) for i in range(star_n)]
    for i in range(star_n):
        add_line_seg(star_pts[i], star_pts[(i + step) % star_n], 0.024, z + 0.004)

    # 4. Tiny detached luminous diamond rune pips floating outside the outer hairline
    for i in range(star_n):
        a = (i / float(star_n)) * math.tau
        rp = r_outer + 0.095
        cx, cy = math.cos(a) * rp, math.sin(a) * rp
        rx, ry = math.cos(a), math.sin(a)
        tx, ty = -ry, rx
        ds = 0.052
        v0 = bm.verts.new((cx + rx * ds, cy + ry * ds, z + 0.005))
        v1 = bm.verts.new((cx + tx * ds * 0.55, cy + ty * ds * 0.55, z + 0.005))
        v2 = bm.verts.new((cx - rx * ds, cy - ry * ds, z + 0.005))
        v3 = bm.verts.new((cx - tx * ds * 0.55, cy - ty * ds * 0.55, z + 0.005))
        bm.faces.new((v0, v1, v2, v3))

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


def create_helical_ribbon_obj(name, r_bot, r_top, height, turns, width, segs=36, phase=0.0, mat=None):
    """Sculpted tapered 3D helical wind/fire/aura ribbon mesh (zero raw cylinders!)."""
    bm = bmesh.new()
    left_v, right_v = [], []
    for i in range(segs + 1):
        t = i / float(segs)
        ang = phase + t * turns * math.tau
        r = r_bot + (r_top - r_bot) * (t ** 0.9)
        z = 0.08 + t * height
        taper = math.sin(t * math.pi) ** 0.55
        hw = width * 0.5 * taper
        cx, cy = math.cos(ang) * r, math.sin(ang) * r
        rx, ry = math.cos(ang) * hw * 0.42, math.sin(ang) * hw * 0.42
        left_v.append(bm.verts.new((cx - rx, cy - ry, z - hw * 0.85)))
        right_v.append(bm.verts.new((cx + rx, cy + ry, z + hw * 0.85)))
    for i in range(segs):
        bm.faces.new((left_v[i], right_v[i], right_v[i + 1], left_v[i + 1]))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for p in mesh.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    if mat:
        obj.data.materials.append(mat)
    return obj


# ---------------------------------------------------------------------------
# Render Frame Sequence -> Crisp 2x Pixel-Locked Sprite Sheet + Glow + JSON
# ---------------------------------------------------------------------------
def pack_frames_to_pixel_sheet(frame_paths, out_color_path, out_glow_path, target_w, target_h, cols, rows,
                               glow_thresh=0.66, cel_levels=14):
    """Uses Pillow (loaded inside external python or Blender's bundled python if available, else writes manifest)."""
    # We run Pillow packing in a tiny post-step or directly if PIL is available in Blender python.
    pass


def render_frames(scene, frames, has_back, work_dir, key):
    front_paths = []
    back_paths = []
    for f in range(frames):
        scene.frame_set(f)
        if has_back:
            set_depth_mode(1)  # FRONT (Y <= 0.01)
            fp = os.path.join(work_dir, f"{key}_front_{f:03d}.png")
            scene.render.filepath = fp
            bpy.ops.render.render(write_still=True)
            front_paths.append(fp)

            set_depth_mode(2)  # BACK (Y > 0.01)
            bp = os.path.join(work_dir, f"{key}_back_{f:03d}.png")
            scene.render.filepath = bp
            bpy.ops.render.render(write_still=True)
            back_paths.append(bp)
        else:
            set_depth_mode(0)  # ALL -> Front
            fp = os.path.join(work_dir, f"{key}_front_{f:03d}.png")
            scene.render.filepath = fp
            bpy.ops.render.render(write_still=True)
            front_paths.append(fp)
    return front_paths, back_paths


# ---------------------------------------------------------------------------
# 1A. SLASH (普攻剑弧 — Crisp Tapered Sapphire-Silver Blade Cut, Zero Floor Clip!)
# ---------------------------------------------------------------------------
def bake_slash(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 12
    setup_diorama_camera(scene, 288, 288, ortho_scale=3.4, look_z=0.0, tilt_deg=18.0)

    # Outer sapphire-steel crescent + thin razor ice-white leading core
    outer_mat, _, outer_a = make_emissive_cel_mat(
        "SlashOuter", (0.08, 0.28, 0.65, 1), (0.16, 0.72, 1.0, 1), emit_strength=2.1, alpha=0.95)
    core_mat, _, core_a = make_emissive_cel_mat(
        "SlashCore", (0.85, 0.95, 1.0, 1), (0.90, 0.97, 1.0, 1), emit_strength=4.2, alpha=1.0)
    spark_mat, _, spark_a = make_emissive_cel_mat(
        "SlashSpark", (0.65, 0.92, 1.0, 1), (0.85, 0.96, 1.0, 1), emit_strength=3.8, alpha=1.0)
    dark_mat, _, dark_a = make_emissive_cel_mat(
        "SlashSteelRim", (0.04, 0.08, 0.18, 1), (0.05, 0.14, 0.36, 1), emit_strength=0.45, alpha=0.88)

    # Sweeping crescent pivot centered strictly at torso (0,0,0), compact radius 1.05
    pivot = bpy.data.objects.new("SlashPivot", None)
    scene.collection.objects.link(pivot)
    pivot.rotation_euler = Euler((0, math.radians(-28), 0), 'XYZ')

    rim_blade = create_tapered_crescent_blade("SlashDark", 1.02, 0.34, 118, 32, dark_mat)
    outer_blade = create_tapered_crescent_blade("SlashOuter", 1.08, 0.28, 114, 32, outer_mat)
    core_blade = create_tapered_crescent_blade("SlashCore", 1.11, 0.095, 102, 32, core_mat)
    for o in (rim_blade, outer_blade, core_blade):
        o.parent = pivot
    rim_blade.location = Vector((-0.03, 0.06, -0.02))
    outer_blade.location = Vector((0.0, 0.02, 0.0))
    core_blade.location = Vector((0.0, -0.02, 0.0))

    # Crisp brief diagonal impact glint + 12 sharp metallic spark shards
    glint = create_star_spark_obj("ImpactGlint", 0.34, core_mat)
    glint.location = Vector((0.0, -0.10, 0.04))

    rng = random.Random(101)
    sparks = []
    for i in range(12):
        ang = rng.uniform(-math.pi * 0.85, math.pi * 0.35)
        spd = rng.uniform(0.95, 1.85)
        sh = create_star_spark_obj(f"Sp_{i}", rng.uniform(0.08, 0.15), spark_mat)
        sparks.append((sh, Vector((math.cos(ang) * spd, rng.uniform(-0.15, 0.05), math.sin(ang) * spd)), rng.uniform(0.6, 1.4)))

    # Animate across 12 frames (fast whip sweep frames 0..6, spark follow-through 6..11)
    for f in range(frames):
        u = f / float(frames - 1)
        sweep_u = min(1.0, u / 0.58)
        ease = 1.0 - (1.0 - sweep_u) ** 3
        rot_y = math.radians(-115.0 + 165.0 * ease)
        pivot.rotation_euler = Euler((math.radians(8.0), rot_y, math.radians(-12.0)), 'XYZ')
        pivot.keyframe_insert("rotation_euler", frame=f)

        sc = 0.65 + 0.48 * ease if u < 0.65 else 1.13 + (u - 0.65) * 0.25
        pivot.scale = (sc, sc, sc)
        pivot.keyframe_insert("scale", frame=f)

        blade_alpha = 1.0 if u < 0.42 else max(0.0, 1.0 - (u - 0.42) / 0.36)
        for av, base_v in ((outer_a, 0.94), (core_a, 1.0), (dark_a, 0.82)):
            av.outputs[0].default_value = base_v * blade_alpha
            av.outputs[0].keyframe_insert("default_value", frame=f)

        # Crisp 3-frame contact star glint at center (frames 2..5)
        g_sc = math.sin(max(0.0, min(1.0, (u - 0.10) / 0.32)) * math.pi) if 0.10 <= u <= 0.42 else 0.001
        glint.scale = (g_sc * 1.45, g_sc, g_sc * 0.55)
        glint.rotation_euler = Euler((0, math.radians(38), 0), 'XYZ')
        glint.keyframe_insert("scale", frame=f)
        glint.keyframe_insert("rotation_euler", frame=f)

        sp_u = max(0.0, (u - 0.14) / 0.86)
        sp_alpha = max(0.0, 1.0 - sp_u * sp_u) if u >= 0.14 else 0.0
        spark_a.outputs[0].default_value = sp_alpha
        spark_a.outputs[0].keyframe_insert("default_value", frame=f)
        for sh, vel, stretch in sparks:
            pos = vel * (sp_u ** 0.72) + Vector((0, 0, -0.35 * sp_u * sp_u))
            sh.location = pos
            s_sz = max(0.001, (1.0 - sp_u) * 1.1)
            sh.scale = (s_sz * stretch, s_sz, s_sz * 0.48)
            ang = math.atan2(vel.z, vel.x)
            sh.rotation_euler = Euler((0, -ang, 0), 'XYZ')
            sh.keyframe_insert("location", frame=f)
            sh.keyframe_insert("scale", frame=f)
            sh.keyframe_insert("rotation_euler", frame=f)

    fp, bp = render_frames(scene, frames, False, work_dir, "slash")
    return {
        "key": "slash", "frames": frames, "cols": 4, "rows": 3, "fps": 24,
        "target_w": 144, "target_h": 144, "has_back": False,
        "pivotX": 0.5, "pivotY": 0.5, "worldHeight": 1.92, "anchorMode": "center",
        "targetFitStrength": 0.30, "minFitScale": 0.88, "maxFitScale": 1.22,
        "lightColor": [0.42, 0.84, 1.0], "lightIntensity": 6.8, "hdrGlowBoost": 1.68,
        "sparkCount": 12, "sparkShape": "Sphere",
        "front_paths": fp, "back_paths": bp,
    }


# ---------------------------------------------------------------------------
# 1B. CRIT SLASH (暴击双斩 / 追魂一击 — Dual Whip X-Cross Crimson-Gold Cuts, ZERO Donut!)
# ---------------------------------------------------------------------------
def bake_crit_slash(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 16
    setup_diorama_camera(scene, 352, 352, ortho_scale=4.2, look_z=0.0, tilt_deg=18.0)

    dark1_mat, _, dark1_a = make_emissive_cel_mat("CritDark1", (0.14, 0.02, 0.02, 1), (0.35, 0.04, 0.02, 1), 0.7, 0.90)
    trail1_mat, _, trail1_a = make_emissive_cel_mat("CritTrail1", (0.85, 0.24, 0.04, 1), (1.0, 0.42, 0.08, 1), 2.5, 0.96)
    core1_mat, _, core1_a = make_emissive_cel_mat("CritCore1", (1.0, 0.92, 0.55, 1), (1.0, 0.95, 0.72, 1), 4.6, 1.0)

    dark2_mat, _, dark2_a = make_emissive_cel_mat("CritDark2", (0.18, 0.02, 0.04, 1), (0.45, 0.04, 0.06, 1), 0.8, 0.90)
    trail2_mat, _, trail2_a = make_emissive_cel_mat("CritTrail2", (0.95, 0.14, 0.08, 1), (1.0, 0.28, 0.08, 1), 2.7, 0.96)
    core2_mat, _, core2_a = make_emissive_cel_mat("CritCore2", (1.0, 0.90, 0.52, 1), (1.0, 0.96, 0.76, 1), 4.8, 1.0)

    spark_mat, _, spark_a = make_emissive_cel_mat("CritSparks", (1.0, 0.82, 0.25, 1), (1.0, 0.88, 0.42, 1), 4.0, 1.0)

    # Cut 1 (diagonal slash upper-right -> lower-left)
    piv1 = bpy.data.objects.new("CritPiv1", None)
    scene.collection.objects.link(piv1)
    for nm, r, th, ang, mt, yoff in [
        ("C1D", 1.32, 0.40, 128, dark1_mat, 0.08),
        ("C1T", 1.38, 0.30, 122, trail1_mat, 0.03),
        ("C1C", 1.42, 0.10, 110, core1_mat, -0.02),
    ]:
        o = create_tapered_crescent_blade(nm, r, th, ang, 36, mt)
        o.parent = piv1
        o.location = Vector((0, yoff, 0))

    # Cut 2 (heavier cross-slash upper-left -> lower-right, offset 3 frames later!)
    piv2 = bpy.data.objects.new("CritPiv2", None)
    scene.collection.objects.link(piv2)
    for nm, r, th, ang, mt, yoff in [
        ("C2D", 1.44, 0.44, 134, dark2_mat, 0.06),
        ("C2T", 1.50, 0.32, 126, trail2_mat, 0.01),
        ("C2C", 1.54, 0.11, 114, core2_mat, -0.04),
    ]:
        o = create_tapered_crescent_blade(nm, r, th, ang, 36, mt)
        o.parent = piv2
        o.location = Vector((0, yoff, 0))

    # Sharp crisp X-intersection glint + 18 directional flying spark needles
    xglint1 = create_star_spark_obj("XGlint1", 0.55, core1_mat)
    xglint2 = create_star_spark_obj("XGlint2", 0.62, core2_mat)

    rng = random.Random(202)
    shards = []
    for i in range(18):
        ang = (i / 18.0) * math.tau + rng.uniform(-0.14, 0.14)
        spd = rng.uniform(1.1, 2.3)
        sh = create_star_spark_obj(f"CShard_{i}", rng.uniform(0.09, 0.18), spark_mat)
        shards.append((sh, Vector((math.cos(ang) * spd, rng.uniform(-0.2, 0.05), math.sin(ang) * spd)), rng.uniform(1.1, 2.4)))

    for f in range(frames):
        u = f / float(frames - 1)
        # Cut 1 sweeps frames 0..8
        u1 = min(1.0, u / 0.52)
        e1 = 1.0 - (1.0 - u1) ** 3
        piv1.rotation_euler = Euler((math.radians(12), math.radians(-125 + 175 * e1), math.radians(-22)), 'XYZ')
        piv1.scale = (0.75 + 0.35 * e1,) * 3
        piv1.keyframe_insert("rotation_euler", frame=f)
        piv1.keyframe_insert("scale", frame=f)
        a1 = 1.0 if u < 0.36 else max(0.0, 1.0 - (u - 0.36) / 0.34)
        for av, bv in ((dark1_a, 0.86), (trail1_a, 0.96), (core1_a, 1.0)):
            av.outputs[0].default_value = bv * a1
            av.outputs[0].keyframe_insert("default_value", frame=f)

        # Cut 2 sweeps frames 3..13 (mirrored cross cut!)
        u2 = max(0.0, min(1.0, (u - 0.18) / 0.56))
        e2 = 1.0 - (1.0 - u2) ** 3
        piv2.rotation_euler = Euler((math.radians(-14), math.radians(130 - 180 * e2), math.radians(156)), 'XYZ')
        sc2 = 0.001 if u < 0.18 else (0.78 + 0.38 * e2)
        piv2.scale = (sc2, sc2, sc2)
        piv2.keyframe_insert("rotation_euler", frame=f)
        piv2.keyframe_insert("scale", frame=f)
        a2 = 0.0 if u < 0.18 else (1.0 if u < 0.58 else max(0.0, 1.0 - (u - 0.58) / 0.34))
        for av, bv in ((dark2_a, 0.88), (trail2_a, 0.96), (core2_a, 1.0)):
            av.outputs[0].default_value = bv * a2
            av.outputs[0].keyframe_insert("default_value", frame=f)

        # Razor thin angled cross-flash lines (NOT big round blob!)
        g1 = math.sin(min(1.0, max(0.0, (u - 0.12) / 0.28)) * math.pi) if 0.12 <= u <= 0.40 else 0.001
        xglint1.location = Vector((0, -0.15, 0.05))
        xglint1.scale = (g1 * 2.2, g1 * 0.4, g1 * 0.26)
        xglint1.rotation_euler = Euler((0, math.radians(-38), 0), 'XYZ')
        xglint1.keyframe_insert("scale", frame=f)
        xglint1.keyframe_insert("rotation_euler", frame=f)

        g2 = math.sin(min(1.0, max(0.0, (u - 0.32) / 0.30)) * math.pi) if 0.32 <= u <= 0.62 else 0.001
        xglint2.location = Vector((0, -0.18, 0.05))
        xglint2.scale = (g2 * 2.5, g2 * 0.4, g2 * 0.28)
        xglint2.rotation_euler = Euler((0, math.radians(42), 0), 'XYZ')
        xglint2.keyframe_insert("scale", frame=f)
        xglint2.keyframe_insert("rotation_euler", frame=f)

        sp_u = max(0.0, (u - 0.22) / 0.78)
        spark_a.outputs[0].default_value = max(0.0, 1.0 - sp_u * sp_u) if u >= 0.22 else 0.0
        spark_a.outputs[0].keyframe_insert("default_value", frame=f)
        for sh, vel, stretch in shards:
            sh.location = vel * (sp_u ** 0.68) + Vector((0, 0, -0.28 * sp_u * sp_u))
            sz = max(0.001, (1.0 - sp_u) * 1.15)
            sh.scale = (sz * stretch, sz, sz * 0.36)
            ang = math.atan2(vel.z, vel.x)
            sh.rotation_euler = Euler((0, -ang, 0), 'XYZ')
            sh.keyframe_insert("location", frame=f)
            sh.keyframe_insert("scale", frame=f)
            sh.keyframe_insert("rotation_euler", frame=f)

    fp, bp = render_frames(scene, frames, False, work_dir, "crit_slash")
    return {
        "key": "crit_slash", "frames": frames, "cols": 4, "rows": 4, "fps": 24,
        "target_w": 176, "target_h": 176, "has_back": False,
        "pivotX": 0.5, "pivotY": 0.5, "worldHeight": 2.15, "anchorMode": "center",
        "targetFitStrength": 0.32, "minFitScale": 0.88, "maxFitScale": 1.24,
        "lightColor": [1.0, 0.72, 0.22], "lightIntensity": 9.8, "hdrGlowBoost": 1.75,
        "sparkCount": 18, "sparkShape": "Sphere",
        "front_paths": fp, "back_paths": bp,
    }


# ---------------------------------------------------------------------------
# 2A. FIRE RING (二级火焰 — Organic Ring of Sculpted Flame Tongues + Soot Smoke, BACK+FRONT Wrap!)
# ---------------------------------------------------------------------------
def bake_fire_ring(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 20
    setup_diorama_camera(scene, 352, 352, ortho_scale=4.2, look_z=1.15, tilt_deg=18.0)

    fire_mat, _, fire_a = make_cel_fire_smoke_mat("FR_Fire", is_smoke=False)
    smoke_mat, _, smoke_a = make_cel_fire_smoke_mat("FR_Smoke", is_smoke=True)
    ring_mat, _, ring_a = make_emissive_cel_mat("FR_MagmaRing", (0.72, 0.12, 0.02, 1), (0.98, 0.34, 0.04, 1), 1.05, 0.82)
    ember_mat, _, ember_a = make_emissive_cel_mat("FR_Ember", (1.0, 0.62, 0.08, 1), (1.0, 0.72, 0.16, 1), 1.35, 1.0)

    floor_ring = create_ground_cracks_mesh("FloorRing", 1.18, count=7, mat=ring_mat, z=0.04, seed=41)

    rng = random.Random(303)
    flames = []
    for i in range(18):
        ang = (i / 18.0) * math.tau + rng.uniform(-0.12, 0.12)
        rad = rng.uniform(0.70, 1.02)
        obj = create_displaced_rock_mesh(f"Flame_{i}", radius=rng.uniform(0.24, 0.38), subdivisions=3, jagged=0.22, seed=300 + i, smooth=True)
        obj.data.materials.append(fire_mat)
        flames.append((obj, ang, rad, rng.uniform(0.0, 0.16), rng.uniform(1.15, 1.95), rng.uniform(1.15, 1.85)))

    smokes = []
    for i in range(10):
        ang = (i / 10.0) * math.tau + 0.2
        rad = rng.uniform(0.98, 1.32)
        obj = create_displaced_rock_mesh(f"Smoke_{i}", radius=rng.uniform(0.26, 0.38), subdivisions=3, jagged=0.20, seed=400 + i, smooth=True)
        obj.data.materials.append(smoke_mat)
        smokes.append((obj, ang, rad, rng.uniform(0.14, 0.30), rng.uniform(1.4, 2.2)))

    embers = []
    for i in range(20):
        ang = rng.uniform(0, math.tau)
        rad = rng.uniform(0.4, 1.15)
        obj = create_star_spark_obj(f"Ember_{i}", rng.uniform(0.06, 0.11), ember_mat)
        embers.append((obj, ang, rad, rng.uniform(1.4, 2.6), rng.uniform(0.0, 0.25)))

    for f in range(frames):
        u = f / float(frames - 1)
        # Ground lava ring expands fast then dissolves
        r_sc = 0.25 + 1.15 * (1.0 - (1.0 - min(1.0, u / 0.55)) ** 3)
        floor_ring.scale = (r_sc, r_sc, 1.0)
        floor_ring.keyframe_insert("scale", frame=f)
        ring_a.outputs[0].default_value = 0.92 * (1.0 if u < 0.55 else max(0.0, 1.0 - (u - 0.55) / 0.42))
        ring_a.outputs[0].keyframe_insert("default_value", frame=f)

        fire_a.outputs[0].default_value = 0.96 * (1.0 if u < 0.62 else max(0.0, 1.0 - (u - 0.62) / 0.38))
        fire_a.outputs[0].keyframe_insert("default_value", frame=f)
        smoke_a.outputs[0].default_value = 0.84 * math.sin(min(1.0, u) * math.pi)
        smoke_a.outputs[0].keyframe_insert("default_value", frame=f)
        ember_a.outputs[0].default_value = max(0.0, 1.0 - u * u)
        ember_a.outputs[0].keyframe_insert("default_value", frame=f)

        for obj, ang, rad, delay, h_max, stretch_z in flames:
            lu = max(0.0, min(1.0, (u - delay) / max(0.25, 0.82 - delay)))
            env = math.sin(lu * math.pi) ** 0.65
            cur_r = rad * (0.45 + 0.72 * (lu ** 0.55))
            swirl = ang + lu * 0.55
            obj.location = Vector((math.cos(swirl) * cur_r, math.sin(swirl) * cur_r, 0.14 + lu * h_max * 0.82))
            sc = max(0.001, env * (1.15 - lu * 0.35))
            obj.scale = (sc, sc, sc * stretch_z)
            obj.rotation_euler = Euler((lu * 1.4, lu * 0.9, swirl), 'XYZ')
            obj.keyframe_insert("location", frame=f)
            obj.keyframe_insert("scale", frame=f)
            obj.keyframe_insert("rotation_euler", frame=f)

        for obj, ang, rad, delay, h_max in smokes:
            lu = max(0.0, min(1.0, (u - delay) / max(0.25, 0.96 - delay)))
            env = math.sin(lu * math.pi) ** 0.7
            cur_r = rad * (0.65 + 0.65 * lu)
            obj.location = Vector((math.cos(ang) * cur_r, math.sin(ang) * cur_r, 0.25 + lu * h_max))
            sc = max(0.001, env * (0.75 + lu * 0.65))
            obj.scale = (sc, sc, sc * 0.95)
            obj.rotation_euler = Euler((lu * 0.9, -lu * 0.7, ang), 'XYZ')
            obj.keyframe_insert("location", frame=f)
            obj.keyframe_insert("scale", frame=f)
            obj.keyframe_insert("rotation_euler", frame=f)

        for obj, ang, rad, h_max, delay in embers:
            lu = max(0.0, min(1.0, (u - delay) / max(0.2, 1.0 - delay)))
            cur_r = rad * (0.5 + 0.85 * lu)
            swirl = ang + lu * 1.2
            obj.location = Vector((math.cos(swirl) * cur_r, math.sin(swirl) * cur_r, 0.10 + lu * h_max))
            sc = max(0.001, (1.0 - lu) * 1.1)
            obj.scale = (sc, sc, sc)
            obj.keyframe_insert("location", frame=f)
            obj.keyframe_insert("scale", frame=f)

    fp, bp = render_frames(scene, frames, True, work_dir, "fire_ring")
    return {
        "key": "fire_ring", "frames": frames, "cols": 5, "rows": 4, "fps": 20,
        "target_w": 176, "target_h": 176, "has_back": True,
        "pivotX": 0.5, "pivotY": 0.80, "worldHeight": 2.30, "anchorMode": "feet",
        "targetFitStrength": 0.45, "minFitScale": 0.85, "maxFitScale": 1.38,
        "lightColor": [1.0, 0.44, 0.10], "lightIntensity": 10.5, "hdrGlowBoost": 1.70,
        "sparkCount": 16, "sparkShape": "Circle",
        "front_paths": fp, "back_paths": bp,
    }


# ---------------------------------------------------------------------------
# 2B. METEOR ULTIMATE (四级火焰·天降陨石 — Jagged Basalt Asteroid + Billowing Volcanic Mushroom & Dark Smoke!)
#     ZERO smooth ball+cone, ZERO vertical laser pipe!
# ---------------------------------------------------------------------------
def bake_meteor(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 28
    # Wide vertical framing so diagonal asteroid descent + billowing mushroom cloud + flying debris never clip!
    setup_diorama_camera(scene, 448, 448, ortho_scale=7.0, look_z=2.30, tilt_deg=18.0)

    rock_mat, rock_a = make_volcanic_rock_mat("MeteorBasalt")
    fire_mat, _, fire_a = make_cel_fire_smoke_mat("MeteorFire", is_smoke=False)
    smoke_mat, _, smoke_a = make_cel_fire_smoke_mat("MeteorSmoke", is_smoke=True)
    crater_mat, _, crater_a = make_emissive_cel_mat("MeteorCrater", (0.78, 0.14, 0.02, 1), (1.0, 0.38, 0.04, 1), 1.10, 0.88)
    flash_mat, _, flash_a = make_emissive_cel_mat("MeteorFlash", (0.0, 0.0, 0.0, 1), (1.0, 0.74, 0.18, 1), 1.05, 0.92)
    shard_mat, _, shard_a = make_emissive_cel_mat("MeteorEmber", (1.0, 0.56, 0.08, 1), (1.0, 0.70, 0.16, 1), 1.35, 1.0)

    # 1. Sculpted jagged volcanic basalt asteroid (Phase 1: frames 0..9)
    asteroid = create_displaced_rock_mesh("MeteorAsteroid", radius=0.78, subdivisions=3, jagged=0.38, seed=77, smooth=False)
    asteroid.data.materials.append(rock_mat)

    # Billowing fiery wake behind asteroid (12 smooth fire/soot billows, NOT a geometric cone!)
    rng = random.Random(505)
    wake = []
    for i in range(12):
        is_sm = (i >= 8)
        obj = create_displaced_rock_mesh(f"Wake_{i}", radius=rng.uniform(0.24, 0.44), subdivisions=3, jagged=0.20, seed=510 + i, smooth=True)
        obj.data.materials.append(smoke_mat if is_sm else fire_mat)
        wake.append((obj, i / 11.0, Vector((rng.uniform(-0.22, 0.22), rng.uniform(-0.18, 0.18), rng.uniform(-0.18, 0.18)))))

    # 2. Jagged branching volcanic ground magma fissures (ZERO flat yellow oval!)
    crater_outer = create_ground_cracks_mesh("CraterOuter", 1.95, count=10, mat=crater_mat, z=0.04, seed=43)
    crater_inner = create_ground_cracks_mesh("CraterInner", 1.18, count=7, mat=fire_mat, z=0.06, seed=44)

    # Brief searing 2-frame impact starburst (frames 10..12 ONLY!)
    impact_star = create_star_spark_obj("ImpactStar", 1.35, flash_mat)
    impact_star.location = Vector((0, -0.35, 0.55))

    # 3. Colossal Billowing Volcanic Mushroom Fireball + Outer Dark Charcoal Ash Crown (32 smooth billowing puffs!)
    blast_fire = []
    for i in range(20):
        ang = (i / 20.0) * math.tau + rng.uniform(-0.18, 0.18)
        tier = i % 3  # 0=base eruption, 1=mid billowing flame plume, 2=fiery mushroom dome
        base_r = (0.62, 0.44, 0.92)[tier] * rng.uniform(0.75, 1.20)
        target_z = (0.52, 1.50, 2.35)[tier] + rng.uniform(-0.22, 0.35)
        rad = rng.uniform(0.46, 0.78)
        obj = create_displaced_rock_mesh(f"BFire_{i}", radius=rad, subdivisions=3, jagged=0.20, seed=600 + i, smooth=True)
        obj.data.materials.append(fire_mat)
        blast_fire.append((obj, ang, base_r, target_z, tier, rng.uniform(0.0, 0.10)))

    blast_smoke = []
    for i in range(12):
        ang = (i / 12.0) * math.tau + 0.15
        tier = i % 2  # 0=outer soot skirt pushed behind midplane, 1=upper volcanic ash crown!
        base_r = (1.62, 1.38)[tier] * rng.uniform(0.85, 1.18)
        target_z = (0.78, 3.15)[tier] + rng.uniform(-0.18, 0.35)
        rad = rng.uniform(0.42, 0.68)
        obj = create_displaced_rock_mesh(f"BSmoke_{i}", radius=rad, subdivisions=3, jagged=0.22, seed=700 + i, smooth=True)
        obj.data.materials.append(smoke_mat)
        blast_smoke.append((obj, ang, base_r, target_z, rng.uniform(0.14, 0.28)))

    # 4. 16 Jagged Charred Lava Rock Shrapnel Boulders blasting outward on ballistic arcs!
    shrapnel = []
    for i in range(16):
        ang = (i / 16.0) * math.tau + rng.uniform(-0.2, 0.2)
        v_xy = rng.uniform(1.6, 3.2)
        v_z = rng.uniform(2.8, 5.2)
        obj = create_displaced_rock_mesh(f"Debris_{i}", radius=rng.uniform(0.11, 0.22), subdivisions=1, jagged=0.45, seed=800 + i)
        obj.data.materials.append(rock_mat if i % 2 == 0 else shard_mat)
        shrapnel.append((obj, Vector((math.cos(ang) * v_xy, math.sin(ang) * v_xy * 0.8, v_z)), rng.uniform(2.5, 6.0)))

    # 5. 56 Multi-Scale Blazing Volcanic Ember Star-Sparks (18 meteor wake sparks + 38 eruption shower sparks!)
    ember_gold_mat, _, emb_a = make_unlit_cel_mat("MeteorGoldSpark", (1.0, 0.88, 0.34, 1), 1.42, 1.0)
    ember_orng_mat, _, embo_a = make_unlit_cel_mat("MeteorOrngSpark", (1.0, 0.44, 0.06, 1), 1.32, 1.0)
    wake_sparks = []
    for i in range(18):
        obj = create_star_spark_obj(f"MWakeSp_{i}", rng.uniform(0.055, 0.13), ember_gold_mat if i % 2 == 0 else ember_orng_mat)
        wake_sparks.append((obj, rng.uniform(0.08, 1.0), Vector((rng.uniform(-0.85, 0.85), rng.uniform(-0.55, 0.55), rng.uniform(-0.55, 0.75))), rng.uniform(0, math.tau)))

    blast_embers = []
    for i in range(38):
        ang = (i / 38.0) * math.tau + rng.uniform(-0.18, 0.18)
        v_xy = rng.uniform(1.1, 3.6)
        v_z = rng.uniform(2.2, 5.6)
        obj = create_star_spark_obj(f"MBlastEmb_{i}", rng.uniform(0.048, 0.145), ember_gold_mat if i % 3 != 0 else ember_orng_mat)
        blast_embers.append((obj, Vector((math.cos(ang) * v_xy, math.sin(ang) * v_xy * 0.82, v_z)), rng.uniform(0.0, 0.18), rng.uniform(0, math.tau)))

    start_pos = Vector((2.65, -0.25, 5.35))
    hit_pos = Vector((0.0, -0.05, 0.48))
    impact_frame = 10

    for f in range(frames):
        if f < impact_frame:
            # Phase 1: Tumbling jagged basalt meteor plunging diagonally!
            u = f / float(impact_frame - 1)
            accel = u ** 1.65
            cur = start_pos.lerp(hit_pos, accel)
            asteroid.location = cur
            asteroid.scale = (1.05, 1.05, 1.05)
            asteroid.rotation_euler = Euler((u * 4.2, u * 3.1, u * 2.4), 'XYZ')
            asteroid.keyframe_insert("location", frame=f)
            asteroid.keyframe_insert("scale", frame=f)
            asteroid.keyframe_insert("rotation_euler", frame=f)

            tail_dir = (start_pos - hit_pos).normalized()
            for obj, frac, jitter in wake:
                wpos = cur + tail_dir * (0.42 + frac * 2.85) + jitter * (0.4 + frac)
                obj.location = wpos
                wsc = max(0.001, (1.15 - frac * 0.72) * min(1.0, u * 2.4))
                obj.scale = (wsc, wsc, wsc)
                obj.rotation_euler = Euler((f * 0.35 + frac * 3, f * 0.25, frac * 4), 'XYZ')
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)
                obj.keyframe_insert("rotation_euler", frame=f)

            for obj, frac, jitter, ph in wake_sparks:
                obj.location = cur + tail_dir * (0.35 + frac * 3.4) + jitter * (0.45 + frac * 0.9)
                tw = 0.65 + 0.45 * math.sin(f * 1.9 + ph)
                wsc = max(0.001, tw * (1.2 - frac * 0.6) * min(1.0, u * 3.0))
                obj.scale = (wsc, wsc, wsc)
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)

            # Hide Phase 2 objects cleanly
            for o in (crater_outer, crater_inner, impact_star):
                o.scale = (0.001, 0.001, 0.001)
                o.keyframe_insert("scale", frame=f)
            for item in blast_fire:
                item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
            for item in blast_smoke:
                item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
            for item in shrapnel:
                item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
            for item in blast_embers:
                item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)

            fire_a.outputs[0].default_value = 0.94
            smoke_a.outputs[0].default_value = 0.85
            crater_a.outputs[0].default_value = 0.0
            flash_a.outputs[0].default_value = 0.0
            shard_a.outputs[0].default_value = 1.0
            emb_a.outputs[0].default_value = 1.0
            embo_a.outputs[0].default_value = 0.96
        else:
            # Phase 2: Cataclysmic Volcanic Mushroom Explosion + Dark Smoke + Ballistic Shrapnel!
            bu = (f - impact_frame) / float(frames - 1 - impact_frame)
            ease = 1.0 - (1.0 - min(1.0, bu * 1.45)) ** 3

            asteroid.scale = (0.001, 0.001, 0.001)
            asteroid.keyframe_insert("scale", frame=f)
            for obj, _, _ in wake:
                obj.scale = (0.001, 0.001, 0.001)
                obj.keyframe_insert("scale", frame=f)
            for obj, _, _, _ in wake_sparks:
                obj.scale = (0.001, 0.001, 0.001)
                obj.keyframe_insert("scale", frame=f)

            # Expanding scorched lava shockwave ring
            co_sc = 0.30 + 1.55 * ease
            crater_outer.scale = (co_sc, co_sc, 1.0)
            crater_outer.keyframe_insert("scale", frame=f)
            ci_sc = 0.40 + 1.10 * ease
            crater_inner.scale = (ci_sc, ci_sc, 1.0)
            crater_inner.keyframe_insert("scale", frame=f)
            crater_a.outputs[0].default_value = 0.95 * max(0.0, 1.0 - bu ** 1.5)

            # Brief 3-frame contact starburst flash (compact fiery gold, never giant grey diamond)
            fl_sc = max(0.001, (1.0 - bu * 4.5) * 0.96) if bu < 0.22 else 0.001
            impact_star.scale = (fl_sc, fl_sc, fl_sc * 0.72)
            impact_star.rotation_euler = Euler((0, bu * 2.0, 0), 'XYZ')
            impact_star.keyframe_insert("scale", frame=f)
            impact_star.keyframe_insert("rotation_euler", frame=f)
            flash_a.outputs[0].default_value = max(0.0, 1.0 - bu * 4.5)

            # Billowing fire mushroom (rich crimson/orange/gold core fading naturally before dark smoke!)
            fire_a.outputs[0].default_value = 0.96 * (1.0 if bu < 0.45 else max(0.0, 1.0 - (bu - 0.45) / 0.50))
            for obj, ang, base_r, target_z, tier, delay in blast_fire:
                lu = max(0.0, min(1.0, (bu - delay) / max(0.25, 0.92 - delay)))
                e = 1.0 - (1.0 - lu) ** 2.4
                r_now = base_r * (0.28 + 0.98 * e)
                z_now = 0.22 + target_z * e + lu * 0.42
                obj.location = Vector((math.cos(ang) * r_now, math.sin(ang) * r_now * 0.85, z_now))
                env = math.sin(min(1.0, lu * 1.05) * math.pi) ** 0.55 if lu < 0.95 else 0.0
                sc = max(0.001, env * (0.85 + 0.65 * e))
                obj.scale = (sc, sc, sc * (1.05 if tier == 1 else 0.90))
                obj.rotation_euler = Euler((lu * 1.6, -lu * 1.2, ang), 'XYZ')
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)
                obj.keyframe_insert("rotation_euler", frame=f)

            # Dense dark volcanic ash/smoke billows lingering around & above the blast for authentic mass!
            smoke_a.outputs[0].default_value = 0.90 * (min(1.0, bu * 3.5) if bu < 0.65 else max(0.0, 1.0 - (bu - 0.65) / 0.35))
            for obj, ang, base_r, target_z, delay in blast_smoke:
                lu = max(0.0, min(1.0, (bu - delay) / max(0.25, 1.0 - delay)))
                e = 1.0 - (1.0 - lu) ** 2.0
                r_now = base_r * (0.35 + 1.02 * e)
                z_now = 0.32 + target_z * e + lu * 0.65
                obj.location = Vector((math.cos(ang) * r_now, math.sin(ang) * r_now * 0.85, z_now))
                sc = max(0.001, (0.55 + 0.95 * e) * (1.0 if lu < 0.72 else max(0.0, 1.0 - (lu - 0.72) / 0.28)))
                obj.scale = (sc, sc, sc * 0.88)
                obj.rotation_euler = Euler((lu * 1.1, lu * 0.8, ang), 'XYZ')
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)
                obj.keyframe_insert("rotation_euler", frame=f)

            # Ballistic jagged lava rocks flying outward under gravity
            shard_a.outputs[0].default_value = max(0.0, 1.0 - bu * 1.1)
            for obj, vel, spin in shrapnel:
                t_sec = bu * 0.82
                pos = Vector((vel.x * t_sec, vel.y * t_sec, max(0.06, 0.35 + vel.z * t_sec - 5.2 * t_sec * t_sec)))
                obj.location = pos
                sc = max(0.001, 1.0 - bu * 0.85)
                obj.scale = (sc, sc, sc)
                obj.rotation_euler = Euler((t_sec * spin, t_sec * spin * 0.7, t_sec * spin * 1.3), 'XYZ')
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)
                obj.keyframe_insert("rotation_euler", frame=f)

            # High-arcing twinkling incandescent ember shower rising through volcanic ash!
            emb_a.outputs[0].default_value = max(0.0, 1.0 - bu ** 1.65)
            embo_a.outputs[0].default_value = max(0.0, 1.0 - bu ** 1.55)
            for obj, vel, dly, ph in blast_embers:
                lu = max(0.0, min(1.0, (bu - dly) / max(0.25, 1.0 - dly)))
                t_sec = lu * 0.96
                swirl_x = math.sin(lu * 5.0 + ph) * 0.18
                pos = Vector((vel.x * t_sec + swirl_x, vel.y * t_sec, max(0.10, 0.38 + vel.z * t_sec - 2.6 * t_sec * t_sec)))
                obj.location = pos
                tw = 0.62 + 0.48 * math.sin(f * 2.1 + ph)
                sc = max(0.001, tw * (1.0 - lu * 0.82) * (1.0 if bu >= dly else 0.0))
                obj.scale = (sc, sc, sc)
                obj.keyframe_insert("location", frame=f)
                obj.keyframe_insert("scale", frame=f)

        for av in (fire_a, smoke_a, crater_a, flash_a, shard_a, emb_a, embo_a):
            av.outputs[0].keyframe_insert("default_value", frame=f)

    fp, bp = render_frames(scene, frames, True, work_dir, "meteor")
    return {
        "key": "meteor", "frames": frames, "cols": 7, "rows": 4, "fps": 22,
        "target_w": 224, "target_h": 224, "has_back": True,
        "pivotX": 0.5, "pivotY": 0.83, "worldHeight": 3.85, "anchorMode": "feet",
        "targetFitStrength": 0.36, "minFitScale": 0.90, "maxFitScale": 1.36,
        "lightColor": [1.0, 0.42, 0.08], "lightIntensity": 14.5, "hdrGlowBoost": 1.85,
        "sparkCount": 24, "sparkShape": "Sphere",
        "front_paths": fp, "back_paths": bp,
    }


# ---------------------------------------------------------------------------
# 3. THUNDER (三级雷电 — True Tapering Forked 3D Lightning + Dark Indigo Contrast + Ground Tendrils!)
# ---------------------------------------------------------------------------
def build_jagged_pts(p0, p1, segs, jitter, rng):
    pts = []
    for i in range(segs + 1):
        u = i / float(segs)
        p = p0.lerp(p1, u)
        if 0 < i < segs:
            env = math.sin(u * math.pi)
            p.x += rng.uniform(-jitter, jitter) * env
            p.y += rng.uniform(-jitter * 0.45, jitter * 0.45) * env
            p.z += rng.uniform(-jitter * 0.25, jitter * 0.25) * env
        pts.append(p)
    return pts


def bake_thunder(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 16
    setup_diorama_camera(scene, 384, 480, ortho_scale=6.4, look_z=2.55, tilt_deg=18.0)

    core_mat, _, core_a = make_unlit_cel_mat("ThCore", (0.94, 0.99, 1.0, 1), 1.32, 1.0)
    aura_mat, _, aura_a = make_unlit_cel_mat("ThAura", (0.06, 0.44, 1.0, 1), 1.08, 0.88)
    shadow_mat, _, shadow_a = make_unlit_cel_mat("ThDarkEdge", (0.03, 0.08, 0.34, 1), 0.72, 0.90)
    scorch_mat, _, scorch_a = make_unlit_cel_mat("ThScorch", (0.08, 0.34, 0.82, 1), 0.92, 0.88)
    spark_mat, _, spark_a = make_unlit_cel_mat("ThSpark", (0.58, 0.92, 1.0, 1), 1.28, 1.0)

    # Jagged electric scorch cracks + broken crackling static arcs (ZERO flat circle!)
    scorch = create_ground_cracks_mesh("ThScorchRing", 1.05, count=7, mat=scorch_mat, z=0.04, seed=49)
    ring_elec = create_floor_ring_mesh("ThElecRing", 0.65, 0.84, 36, aura_mat, z=0.06)

    rng = random.Random(909)
    sparks = []
    for i in range(56):
        ang = rng.uniform(0, math.tau)
        spd = rng.uniform(0.95, 2.85)
        z0 = rng.uniform(0.18, 4.45) if i >= 30 else rng.uniform(0.14, 0.42)
        obj = create_star_spark_obj(f"TSp_{i}", rng.uniform(0.05, 0.145), spark_mat if i % 3 != 0 else core_mat)
        sparks.append((obj, Vector((math.cos(ang) * spd, math.sin(ang) * spd * 0.72, rng.uniform(0.6, 2.8))), z0, rng.uniform(0, math.tau)))

    # Render frame-by-frame with fresh re-forking tapering 3D lightning trees every 2 frames!
    front_paths, back_paths = [], []
    bolt_objs = []

    def rebuild_bolts(seed_val, intensity_scale, progress):
        nonlocal bolt_objs
        for o in bolt_objs:
            bpy.data.objects.remove(o, do_unlink=True)
        bolt_objs = []
        if intensity_scale <= 0.02:
            return
        r = random.Random(seed_val)
        top_p = Vector((r.uniform(-0.35, 0.35), 0.0, 5.8))
        bot_p = Vector((0.0, -0.04, 0.08))
        main_pts = build_jagged_pts(top_p, bot_p, 14, 0.42, r)

        # Tapering radius: thick upper jagged trunk (0.085) -> razor sharp ground impact tip (0.035)!
        main_r_core = [max(0.015, (0.058 - 0.024 * (i / 14.0)) * intensity_scale) for i in range(15)]
        main_r_aura = [rad * 2.25 for rad in main_r_core]
        main_r_dark = [rad * 3.15 for rad in main_r_core]

        # Dark indigo contrast silhouette behind + vivid cyan aura + razor ice-white core
        pts_dark = [p + Vector((0.02, 0.09, 0.0)) for p in main_pts]
        pts_aura = [p + Vector((0.0, 0.04, 0.0)) for p in main_pts]
        bolt_objs.append(create_tapered_curve_obj("MainDark", pts_dark, main_r_dark, shadow_mat, 2))
        bolt_objs.append(create_tapered_curve_obj("MainAura", pts_aura, main_r_aura, aura_mat, 2))
        bolt_objs.append(create_tapered_curve_obj("MainCore", main_pts, main_r_core, core_mat, 2))

        # 2 staggered flanking secondary storm bolts (makes Tier-2/3 Thunder Storm dramatically grander than Tier-1 Thunder Bolt!)
        if progress > 0.14:
            for side_idx, sx in enumerate((-0.78, 0.82)):
                if (side_idx == 0 and progress < 0.72) or (side_idx == 1 and progress > 0.24):
                    ft = Vector((sx + r.uniform(-0.22, 0.22), 0.16, 5.75))
                    fb = Vector((sx * 0.62, 0.08, 0.10))
                    f_pts = build_jagged_pts(ft, fb, 11, 0.30, r)
                    f_r_core = [max(0.010, (0.032 - 0.012 * (i / 11.0)) * intensity_scale) for i in range(12)]
                    f_r_aura = [rad * 2.35 for rad in f_r_core]
                    bolt_objs.append(create_tapered_curve_obj(f"FlankA_{side_idx}", [p + Vector((0, 0.04, 0)) for p in f_pts], f_r_aura, aura_mat, 2))
                    bolt_objs.append(create_tapered_curve_obj(f"FlankC_{side_idx}", f_pts, f_r_core, core_mat, 2))

        # 5 organic forked hairline branches splitting off the main trunk!
        for b in range(5):
            idx = r.randint(2, 10)
            p_start = main_pts[idx]
            side = -1.0 if (b % 2 == 0) else 1.0
            p_end = p_start + Vector((side * r.uniform(0.55, 1.35), r.uniform(-0.45, 0.45), -r.uniform(0.85, 1.85)))
            p_end.z = max(0.08, p_end.z)
            b_pts = build_jagged_pts(p_start, p_end, 7, 0.24, r)
            b_r_core = [max(0.006, (0.026 * (1.0 - i / 7.0)) * intensity_scale) for i in range(8)]
            b_r_aura = [rad * 2.3 for rad in b_r_core]
            bolt_objs.append(create_tapered_curve_obj(f"BrA_{b}", [p + Vector((0, 0.03, 0)) for p in b_pts], b_r_aura, aura_mat, 2))
            bolt_objs.append(create_tapered_curve_obj(f"BrC_{b}", b_pts, b_r_core, core_mat, 2))

        # 4 crackling horizontal ground tendrils radiating outward along the floor!
        reach = 0.55 + 1.05 * min(1.0, progress * 2.2)
        for g in range(4):
            gang = (g / 4.0) * math.tau + r.uniform(-0.35, 0.35)
            g_end = Vector((math.cos(gang) * reach, math.sin(gang) * reach * 0.78, 0.08))
            g_pts = build_jagged_pts(Vector((0.0, -0.02, 0.10)), g_end, 6, 0.16, r)
            g_r_core = [max(0.007, (0.028 * (1.0 - i / 6.0)) * intensity_scale) for i in range(7)]
            g_r_aura = [rad * 2.4 for rad in g_r_core]
            bolt_objs.append(create_tapered_curve_obj(f"GrA_{g}", g_pts, g_r_aura, aura_mat, 2))
            bolt_objs.append(create_tapered_curve_obj(f"GrC_{g}", g_pts, g_r_core, core_mat, 2))

    for f in range(frames):
        u = f / float(frames - 1)
        # Authentic rapid electric strobe: violent strike frames 0..3, secondary re-strike frames 5..9, rapid decay 10..15!
        if f in (0, 1, 2):
            bolt_str = 1.15
        elif f == 3:
            bolt_str = 0.55
        elif f in (4, 5, 6):
            bolt_str = 1.0
        elif f in (7, 8, 9):
            bolt_str = 0.72
        elif f in (10, 11):
            bolt_str = 0.35
        else:
            bolt_str = 0.0

        rebuild_bolts(900 + (f // 2) * 37, bolt_str, u)
        core_a.outputs[0].default_value = min(1.0, bolt_str)
        aura_a.outputs[0].default_value = 0.78 * min(1.0, bolt_str)
        shadow_a.outputs[0].default_value = 0.85 * min(1.0, bolt_str)

        sc_r = 0.35 + 1.05 * (1.0 - (1.0 - min(1.0, u * 1.8)) ** 2.5)
        scorch.scale = (sc_r, sc_r, 1.0)
        scorch_a.outputs[0].default_value = 0.82 * max(0.0, 1.0 - u * 1.05)

        er_sc = 0.25 + 1.35 * (u ** 0.65)
        ring_elec.scale = (er_sc, er_sc, 1.0)

        spark_a.outputs[0].default_value = max(0.0, 1.0 - u * u)
        for obj, vel, z0, ph in sparks:
            t_s = u * 0.82
            obj.location = Vector((vel.x * t_s, vel.y * t_s, max(0.06, z0 + vel.z * t_s - 3.2 * t_s * t_s)))
            tw = 0.65 + 0.45 * math.sin(f * 2.7 + ph)
            sz = max(0.001, (1.0 - u * 0.92) * 1.15 * tw)
            obj.scale = (sz * 1.35, sz, sz * 0.55)

        set_depth_mode(1)
        fp = os.path.join(work_dir, f"thunder_front_{f:03d}.png")
        scene.render.filepath = fp
        bpy.ops.render.render(write_still=True)
        front_paths.append(fp)

        set_depth_mode(2)
        bp = os.path.join(work_dir, f"thunder_back_{f:03d}.png")
        scene.render.filepath = bp
        bpy.ops.render.render(write_still=True)
        back_paths.append(bp)

    return {
        "key": "thunder", "frames": frames, "cols": 4, "rows": 4, "fps": 22,
        "target_w": 192, "target_h": 240, "has_back": True,
        "pivotX": 0.5, "pivotY": 0.88, "worldHeight": 3.95, "anchorMode": "feet",
        "targetFitStrength": 0.35, "minFitScale": 0.90, "maxFitScale": 1.35,
        "lightColor": [0.34, 0.78, 1.0], "lightIntensity": 12.2, "hdrGlowBoost": 1.78,
        "sparkCount": 18, "sparkShape": "Sphere",
        "front_paths": front_paths, "back_paths": back_paths,
    }


# ---------------------------------------------------------------------------
# 4A. HEAL (二级治疗 — Graceful 3D Spiraling Vivid Emerald-Gold Silk Ribbons + Pixel Stars, ZERO Whiteout!)
# ---------------------------------------------------------------------------
def bake_heal(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 20
    setup_diorama_camera(scene, 320, 384, ortho_scale=4.2, look_z=1.35, tilt_deg=18.0)

    rib1_mat, _, rib1_a = make_unlit_cel_mat("HealRib1", (0.04, 0.76, 0.30, 1), 0.96, 0.88)
    rib2_mat, _, rib2_a = make_unlit_cel_mat("HealRib2", (0.56, 0.88, 0.16, 1), 0.98, 0.88)
    ring_mat, _, ring_a = make_unlit_cel_mat("HealRing", (0.08, 0.82, 0.36, 1), 0.96, 0.86)
    star_mat, _, star_a = make_unlit_cel_mat("HealStar", (0.72, 1.0, 0.44, 1), 1.15, 1.0)

    floor_ring = create_floor_ring_mesh("HealFloorRing", 0.78, 0.92, 48, ring_mat, z=0.04)
    floor_inner = create_floor_ring_mesh("HealFloorInner", 0.46, 0.52, 40, rib2_mat, z=0.05)

    rng = random.Random(404)
    stars = []
    for i in range(22):
        ang = (i / 22.0) * math.tau + rng.uniform(-0.2, 0.2)
        rad = rng.uniform(0.55, 1.08)
        obj = create_star_spark_obj(f"HStar_{i}", rng.uniform(0.06, 0.13), star_mat)
        stars.append((obj, ang, rad, rng.uniform(0.0, 0.35), rng.uniform(1.6, 2.75)))

    front_paths, back_paths = [], []
    ribbon_objs = []

    def rebuild_ribbons(u):
        nonlocal ribbon_objs
        for o in ribbon_objs:
            bpy.data.objects.remove(o, do_unlink=True)
        ribbon_objs = []
        env = math.sin(u * math.pi) ** 0.55
        if env <= 0.02:
            return
        # 3 graceful double-helix tapered ribbons spiraling around hero (NEVER blocking face!)
        for r_idx in range(3):
            base_ang = r_idx * (math.tau / 3.0) + u * 4.4
            pts = []
            rads = []
            segs = 28
            z_start = max(0.06, (u - 0.32) * 2.5)
            z_end = min(2.65, 0.35 + u * 3.1)
            if z_end <= z_start + 0.08:
                continue
            for s in range(segs + 1):
                su = s / float(segs)
                ang = base_ang + su * 3.4
                z = z_start + (z_end - z_start) * su
                radius_xy = 0.86 - 0.18 * su + 0.08 * math.sin(su * math.pi * 2)
                pts.append(Vector((math.cos(ang) * radius_xy, math.sin(ang) * radius_xy, z)))
                taper = math.sin(su * math.pi) ** 0.8
                rads.append(max(0.008, (0.062 if r_idx < 2 else 0.042) * taper * env))
            mat = rib1_mat if r_idx < 2 else rib2_mat
            ribbon_objs.append(create_tapered_curve_obj(f"HRib_{r_idx}", pts, rads, mat, 3))

    for f in range(frames):
        u = f / float(frames - 1)
        env = math.sin(u * math.pi) ** 0.65
        rebuild_ribbons(u)
        rib1_a.outputs[0].default_value = 0.82 * env
        rib2_a.outputs[0].default_value = 0.86 * env
        ring_a.outputs[0].default_value = 0.86 * env
        star_a.outputs[0].default_value = env

        rs = 0.45 + 0.72 * (1.0 - (1.0 - min(1.0, u * 2.2)) ** 2)
        floor_ring.scale = (rs, rs, 1.0)
        floor_inner.scale = (rs * 0.95, rs * 0.95, 1.0)

        for obj, ang, rad, delay, h_max in stars:
            lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
            s_env = math.sin(lu * math.pi)
            swirl = ang + lu * 1.4
            obj.location = Vector((math.cos(swirl) * rad, math.sin(swirl) * rad, 0.14 + lu * h_max))
            sc = max(0.001, s_env * 1.15)
            obj.scale = (sc, sc, sc)

        set_depth_mode(1)
        fp = os.path.join(work_dir, f"heal_front_{f:03d}.png")
        scene.render.filepath = fp
        bpy.ops.render.render(write_still=True)
        front_paths.append(fp)

        set_depth_mode(2)
        bp = os.path.join(work_dir, f"heal_back_{f:03d}.png")
        scene.render.filepath = bp
        bpy.ops.render.render(write_still=True)
        back_paths.append(bp)

    return {
        "key": "heal", "frames": frames, "cols": 5, "rows": 4, "fps": 18,
        "target_w": 160, "target_h": 192, "has_back": True,
        "pivotX": 0.5, "pivotY": 0.86, "worldHeight": 2.25, "anchorMode": "feet",
        "targetFitStrength": 0.40, "minFitScale": 0.88, "maxFitScale": 1.25,
        "lightColor": [0.28, 0.94, 0.52], "lightIntensity": 5.8, "hdrGlowBoost": 1.24,
        "sparkCount": 14, "sparkShape": "Circle",
        "front_paths": front_paths, "back_paths": back_paths,
    }


# ---------------------------------------------------------------------------
# 4B. HOLY REVIVE (灵魂召唤 — Sculpted Cathedral Hourglass Aurora Veil + Seraphic Silk Ribbons + Golden Feathers!)
#     ZERO straight fence-post bars, ZERO opaque white cone covering hero!
# ---------------------------------------------------------------------------
def bake_holy(work_dir):
    DEPTH_MASK_NODES.clear()
    scene = clear_scene()
    frames = 26
    setup_diorama_camera(scene, 416, 480, ortho_scale=6.4, look_z=2.45, tilt_deg=18.0)

    # Sculpted volumetric caustic aurora cathedral light veil (feathered edges + warm sunlit golden light-streams!)
    veil_mat, _, veil_a, veil_scroll = make_volumetric_caustic_beam_mat(
        "HolyVeil", (1.0, 0.72, 0.14, 1), (1.0, 0.96, 0.62, 1), emit_strength=1.45, alpha=0.84, noise_xy=2.5, noise_z=0.38)
    inner_mat, _, inner_a, inner_scroll = make_volumetric_caustic_beam_mat(
        "HolyInnerVeil", (1.0, 0.82, 0.26, 1), (1.0, 0.98, 0.78, 1), emit_strength=1.52, alpha=0.64, noise_xy=3.3, noise_z=0.44)
    ribbon_mat, _, rib_a, rib_scroll = make_magic_energy_ribbon_mat(
        "HolyRibbon", (1.0, 0.72, 0.14, 1), (1.0, 0.96, 0.68, 1), emit_strength=1.42, alpha=0.82, noise_scale=2.4)
    halo_mat, _, halo_a, halo_scroll = make_magic_energy_ribbon_mat(
        "HolyHalo", (1.0, 0.78, 0.22, 1), (1.0, 0.98, 0.78, 1), emit_strength=1.45, alpha=0.84, noise_scale=2.8)
    ring_mat, _, ring_a = make_unlit_cel_mat("HolySigil", (1.0, 0.78, 0.22, 1), emit_strength=0.98, alpha=0.92)
    feather_mat, _, feather_a = make_unlit_cel_mat("HolyFeather", (1.0, 0.88, 0.38, 1), emit_strength=1.04, alpha=0.96)
    star_mat, _, star_a = make_unlit_cel_mat("HolyStar", (1.0, 0.96, 0.68, 1), emit_strength=1.32, alpha=1.0)

    # Intricate filigree cathedral floor sigil
    sigil_out = create_notched_rune_ring("HolyOutRing", 1.02, 1.24, 8, ring_mat, z=0.04)
    sigil_mid = create_floor_ring_mesh("HolyMidRing", 0.72, 0.80, 48, ring_mat, z=0.05)

    # Sculpted cathedral hourglass aurora veils (bell flare at ground halo -> slender waist -> gentle heavenly flare!)
    veil_outer = create_flared_light_veil(
        "HolyVeilOut", r_bot=1.32, r_waist=0.74, r_top=1.18, height=5.15,
        waist_t=0.38, flute_amp=0.16, flutes=6, twist=1.6, mat=veil_mat)
    veil_outer.location = Vector((0.0, 0.18, 0.04))
    veil_inner = create_flared_light_veil(
        "HolyVeilIn", r_bot=0.86, r_waist=0.46, r_top=0.72, height=4.45,
        waist_t=0.34, flute_amp=0.12, flutes=5, twist=-1.4, mat=inner_mat)
    veil_inner.location = Vector((0.0, 0.24, 0.04))

    # 2 graceful opposing seraphic golden magic-energy streams spiraling heavenward around the hero
    seraph_ribs = [
        create_helical_ribbon_obj("HolySeraph_0", 0.92, 0.64, 3.65, 1.15, 0.13, 36, 0.0, ribbon_mat),
        create_helical_ribbon_obj("HolySeraph_1", 0.92, 0.64, 3.65, 1.15, 0.09, 36, math.pi, halo_mat),
    ]
    # Expanding delicate ascending angelic halo ring rising gently above the hero
    ascend_halo = create_floor_ring_mesh("HolyAscHalo", 0.78, 0.88, 48, halo_mat, z=0.0)

    # 26 sculpted golden-ivory light feathers spiraling gracefully heavenward (BOTH front & back!)
    rng = random.Random(707)
    feathers = []
    for i in range(26):
        ang = (i / 26.0) * math.tau + rng.uniform(-0.2, 0.2)
        rad = rng.uniform(0.45, 1.28)
        obj = create_feather_obj(f"Feather_{i}", rng.uniform(0.22, 0.35), rng.uniform(0.09, 0.14), feather_mat)
        feathers.append((obj, ang, rad, rng.uniform(0.0, 0.32), rng.uniform(2.6, 4.6), rng.uniform(1.0, 2.5)))

    # 76 multi-scale twinkling 4-point celestial sparkles rising through the golden aurora!
    star_gold_mat, _, starg_a = make_unlit_cel_mat("HolyGoldStar", (1.0, 0.80, 0.22, 1), 1.36, 1.0)
    stars = []
    for i in range(76):
        ang = rng.uniform(0, math.tau)
        rad = rng.uniform(0.24, 1.56)
        obj = create_star_spark_obj(f"CStar_{i}", rng.uniform(0.045, 0.15), star_mat if i % 2 == 0 else star_gold_mat)
        stars.append((obj, ang, rad, rng.uniform(0.0, 0.42), rng.uniform(2.1, 4.9), rng.uniform(0, math.tau)))

    for f in range(frames):
        u = f / float(frames - 1)
        rise = min(1.0, u / 0.24)
        rise_e = 1.0 - (1.0 - rise) ** 3
        fade = 1.0 if u < 0.64 else max(0.0, 1.0 - (u - 0.64) / 0.36)
        env = rise_e * fade

        veil_a.outputs[0].default_value = 0.84 * env
        inner_a.outputs[0].default_value = 0.64 * env
        # Gentle downward cathedral light-stream flow + shimmering upward ribbon mana!
        veil_scroll.outputs[0].default_value = u * 1.9
        inner_scroll.outputs[0].default_value = u * 2.5 + 1.2
        rib_scroll.outputs[0].default_value = -u * 3.2
        halo_scroll.outputs[0].default_value = u * 2.6 + 0.5
        rib_a.outputs[0].default_value = 0.82 * env
        halo_a.outputs[0].default_value = 0.86 * math.sin(u * math.pi) ** 0.65
        ring_a.outputs[0].default_value = 0.92 * env
        feather_a.outputs[0].default_value = 0.96 * (1.0 if u < 0.72 else max(0.0, 1.0 - (u - 0.72) / 0.28))
        star_a.outputs[0].default_value = env
        starg_a.outputs[0].default_value = env
        for av in (veil_a, inner_a, veil_scroll, inner_scroll, rib_a, rib_scroll, halo_a, halo_scroll, ring_a, feather_a, star_a, starg_a):
            av.outputs[0].keyframe_insert("default_value", frame=f)

        sigil_out.scale = (rise_e * 1.08, rise_e * 1.08, 1.0)
        sigil_out.rotation_euler = Euler((0, 0, u * 1.8), 'XYZ')
        sigil_out.keyframe_insert("scale", frame=f)
        sigil_out.keyframe_insert("rotation_euler", frame=f)

        sigil_mid.scale = (rise_e * 1.02, rise_e * 1.02, 1.0)
        sigil_mid.rotation_euler = Euler((0, 0, -u * 2.4), 'XYZ')
        sigil_mid.keyframe_insert("scale", frame=f)
        sigil_mid.keyframe_insert("rotation_euler", frame=f)

        breathe = 1.0 + 0.06 * math.sin(u * math.tau * 1.5)
        veil_outer.scale = (max(0.001, rise_e * breathe), max(0.001, rise_e * breathe), max(0.001, rise_e))
        veil_outer.rotation_euler = Euler((0, 0, u * 0.75), 'XYZ')
        veil_outer.keyframe_insert("scale", frame=f); veil_outer.keyframe_insert("rotation_euler", frame=f)

        veil_inner.scale = (max(0.001, rise_e * (1.04 - 0.06 * u)), max(0.001, rise_e * (1.04 - 0.06 * u)), max(0.001, rise_e))
        veil_inner.rotation_euler = Euler((0, 0, -u * 1.05), 'XYZ')
        veil_inner.keyframe_insert("scale", frame=f); veil_inner.keyframe_insert("rotation_euler", frame=f)

        for idx_r, r_obj in enumerate(seraph_ribs):
            r_xy = 0.001 if rise_e < 0.05 else (0.82 + 0.22 * rise_e)
            r_obj.scale = (r_xy, r_xy, max(0.001, rise_e * (0.85 + 0.25 * u)))
            r_obj.rotation_euler = Euler((0, 0, u * (2.6 if idx_r == 0 else -2.2)), 'XYZ')
            r_obj.keyframe_insert("scale", frame=f); r_obj.keyframe_insert("rotation_euler", frame=f)

        ascend_halo.location = Vector((0.0, 0.0, 0.28 + u * 2.95))
        hsc = 0.65 + 0.58 * rise_e
        ascend_halo.scale = (hsc, hsc, 1.0)
        ascend_halo.rotation_euler = Euler((math.radians(8), 0, -u * 2.5), 'XYZ')
        ascend_halo.keyframe_insert("location", frame=f); ascend_halo.keyframe_insert("scale", frame=f); ascend_halo.keyframe_insert("rotation_euler", frame=f)

        for obj, ang, rad, delay, h_max, flutter in feathers:
            lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
            f_env = math.sin(lu * math.pi) ** 0.55
            swirl = ang + lu * 1.5
            r_now = rad * (0.78 + 0.28 * math.sin(lu * math.pi))
            obj.location = Vector((math.cos(swirl) * r_now, math.sin(swirl) * r_now, 0.14 + lu * h_max))
            sc = max(0.001, f_env * 1.15)
            obj.scale = (sc, sc, sc)
            obj.rotation_euler = Euler((math.sin(lu * 6.0 * flutter) * 0.65, math.cos(lu * 5.0 * flutter) * 0.55, swirl), 'XYZ')
            obj.keyframe_insert("location", frame=f)
            obj.keyframe_insert("scale", frame=f)
            obj.keyframe_insert("rotation_euler", frame=f)

        for obj, ang, rad, delay, h_max, ph in stars:
            lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
            s_env = math.sin(lu * math.pi)
            swirl = ang - lu * 1.35
            r_now = rad * (0.85 + 0.25 * math.sin(lu * math.pi))
            obj.location = Vector((math.cos(swirl) * r_now, math.sin(swirl) * r_now, 0.16 + lu * h_max))
            tw = 0.60 + 0.48 * math.sin(f * 1.85 + ph)
            sc = max(0.001, s_env * 1.15 * tw)
            obj.scale = (sc, sc, sc)
            obj.keyframe_insert("location", frame=f)
            obj.keyframe_insert("scale", frame=f)

    fp, bp = render_frames(scene, frames, True, work_dir, "holy")
    return {
        "key": "holy", "frames": frames, "cols": 6, "rows": 5, "fps": 20,
        "target_w": 208, "target_h": 240, "has_back": True,
        "pivotX": 0.5, "pivotY": 0.87, "worldHeight": 4.05, "anchorMode": "feet",
        "targetFitStrength": 0.35, "minFitScale": 0.90, "maxFitScale": 1.25,
        "lightColor": [1.0, 0.86, 0.40], "lightIntensity": 7.5, "hdrGlowBoost": 1.26,
        "sparkCount": 22, "sparkShape": "Circle",
        "front_paths": fp, "back_paths": bp,
    }


# ---------------------------------------------------------------------------
# Main Bake Runner -> Writes manifest.json for crisp Pillow 2x pixel packing
# ---------------------------------------------------------------------------
BAKERS = [
    ("slash", bake_slash),
    ("crit_slash", bake_crit_slash),
    ("fire_ring", bake_fire_ring),
    ("meteor", bake_meteor),
    ("thunder", bake_thunder),
    ("heal", bake_heal),
    ("holy", bake_holy),
]

if __name__ == "__main__":
    # Dynamically register full 19-skill extended catalog from tools/blender_bake_vfx_catalog.py
    script_dir = os.path.dirname(os.path.abspath(__file__))
    if script_dir not in sys.path:
        sys.path.insert(0, script_dir)
    try:
        import blender_bake_vfx_catalog as _ext_cat
        BAKERS.extend(_ext_cat.get_catalog_bakers(globals()))
    except Exception as _exc:
        print(f"[BlenderVfxBaker] WARN: could not load blender_bake_vfx_catalog: {_exc}")

    results = []
    for key, fn in BAKERS:
        if ONLY_KEYS and key not in ONLY_KEYS:
            continue
        print(f"[BlenderVfxBaker] Rendering 3D multi-pass '{key}'...")
        wdir = os.path.join(TEMP_ROOT, key)
        os.makedirs(wdir, exist_ok=True)
        res = fn(wdir)
        results.append(res)
        print(f"[BlenderVfxBaker] Done '{key}': {len(res['front_paths'])} front, {len(res['back_paths'])} back frames.")

    manifest_path = os.path.join(OUT_DIR, "_blender_bake_manifest.json")
    with open(manifest_path, "w", encoding="utf-8") as f:
        json.dump({"tempRoot": TEMP_ROOT, "outDir": OUT_DIR, "effects": results}, f, indent=2)
    print("[BlenderVfxBaker] Wrote manifest:", manifest_path)
