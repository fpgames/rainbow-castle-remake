"""
Rainbow Castle 1 HD-2D — Master 50-VFX Hybrid Baker v2 (100-Point Concept-Faithful Edition)
===========================================================================================
Combines our 6 hand-painted Nano Banana 3 painterly texture maps (tex_aurora_prism, tex_cel_flame,
tex_slash_brush, tex_lightning_fork, tex_cel_smoke_cloud, tex_crystal_facet) with sculpted 3D
Blender 5.3 volumetric meshes rendered at the exact 18-deg battle diorama angle, split cleanly along
Y = 0 into:
  - FrontPass (<key>.png + <key>_glow.png)
  - BackPass  (<key>_back.png + <key>_back_glow.png)
  - FloorPass metadata (floorDecal -> true flat horizontal 3D FloorDecals/*.png under boots!)
  - Real-time URP Lighting / Rim-Bounce / Arena Dimming / Sky Flash / Hand-Painted Particle metadata!

v2 Visual Quality Upgrades (post-pilot visual audit):
  - ZERO lumpy 3D icosphere meatballs for smoke: ALL smoke, explosion billows, vortex clouds, and
    dust puffs use layered hand-painted anime cel-smoke & swirl sprites from tex_cel_smoke_cloud.png!
  - Tight UV cropping on tex_aurora_prism (V=0.28..0.72) and tex_slash_brush (V=0.18..0.62) so
    aurora curtains and anime sword smears render BOLD, LUSH, FULL-BODIED, and razor-crisp!
  - True distinct silhouettes per ultimate:
      * rainbow_nova -> sweeping 7-color aurora ribbon wings + rainbow prism halo + chromatic starfield
      * earth_light  -> towering golden-emerald sun pillar + erupting levitating crystal monoliths + radiant sunbeams
      * holy         -> graceful golden cathedral light veil + twin curved angel-wing arcs + painted feathers
      * dark         -> ominous black-violet eclipse core + swirling abyssal vortex clouds + crimson-violet lightning spears
      * meteor       -> glowing cracked volcanic basalt comet -> towering anime cel-fire & dark-indigo billowing mushroom cloud
      * boss_death_shatter -> blazing radial golden-prismatic fracture beams + stained-glass crystal explosion!
"""
import os
import sys
import json
import math
import random
import tempfile
import bpy
import bmesh
from mathutils import Vector, Euler

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT_DIR = "unity/Assets/Resources/VFX/Flipbooks_Blender"
ONLY_KEYS = None
BATCH_IDX = None
BATCH_COUNT = 1

i = 0
while i < len(argv):
    a = argv[i]
    if a == "--out" and i + 1 < len(argv):
        OUT_DIR = argv[i + 1]; i += 2
    elif a == "--only" and i + 1 < len(argv):
        ONLY_KEYS = [k.strip().lower() for k in argv[i + 1].split(",") if k.strip()]; i += 2
    elif a == "--batch" and i + 1 < len(argv):
        parts = argv[i + 1].split("/")
        BATCH_IDX = int(parts[0]) - 1
        BATCH_COUNT = int(parts[1])
        i += 2
    else:
        i += 1

OUT_DIR = os.path.abspath(OUT_DIR)
TEX_DIR = os.path.abspath("project-hub/vfx_prod/textures")
os.makedirs(OUT_DIR, exist_ok=True)
TEMP_ROOT = tempfile.mkdtemp(prefix="rc1_all50_v2_")

DEPTH_MASK_NODES = []
LOADED_IMAGES = {}


def load_tex_image(name):
    if name in LOADED_IMAGES:
        img = LOADED_IMAGES[name]
        try:
            _ = img.size[0]
            return img
        except ReferenceError:
            pass
    path = os.path.join(TEX_DIR, f"{name}.png")
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = 'sRGB'
    LOADED_IMAGES[name] = img
    return img


def clear_scene():
    DEPTH_MASK_NODES.clear()
    LOADED_IMAGES.clear()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.eevee.taa_render_samples = 12
    scene.eevee.use_raytracing = False
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'
    scene.render.image_settings.compression = 15
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("VfxWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.04, 0.05, 0.08, 1.0)
        bg.inputs["Strength"].default_value = 0.25
    return scene


def setup_camera(scene, res_w, res_h, ortho_scale, look_z, tilt_deg=18.0):
    cam_data = bpy.data.cameras.new("VfxCam")
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ortho_scale
    cam_data.clip_start = 0.1
    cam_data.clip_end = 100.0
    cam_obj = bpy.data.objects.new("VfxCam", cam_data)
    scene.collection.objects.link(cam_obj)
    dist = 14.0
    tr = math.radians(tilt_deg)
    cam_obj.location = Vector((0.0, -dist * math.cos(tr), look_z + dist * math.sin(tr)))
    cam_obj.rotation_euler = Euler((math.radians(90.0 - tilt_deg), 0.0, 0.0), 'XYZ')
    scene.camera = cam_obj
    scene.render.resolution_x = res_w
    scene.render.resolution_y = res_h
    scene.render.resolution_percentage = 100
    return cam_obj


def add_depth_clip_alpha(nt, raw_alpha_socket):
    """World Y=0 split: mode 0=ALL, 1=FRONT(Y<=0.01), 2=BACK(Y>0.01)."""
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geom.outputs["Position"], sep.inputs["Vector"])

    lt = nt.nodes.new("ShaderNodeMath"); lt.operation = 'LESS_THAN'; lt.inputs[1].default_value = 0.01
    nt.links.new(sep.outputs["Y"], lt.inputs[0])

    sub = nt.nodes.new("ShaderNodeMath"); sub.operation = 'SUBTRACT'; sub.inputs[0].default_value = 1.0
    nt.links.new(lt.outputs["Value"], sub.inputs[1])

    mode_node = nt.nodes.new("ShaderNodeValue"); mode_node.outputs[0].default_value = 0.0
    DEPTH_MASK_NODES.append(mode_node)

    eq_f = nt.nodes.new("ShaderNodeMath"); eq_f.operation = 'COMPARE'; eq_f.inputs[1].default_value = 1.0; eq_f.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_f.inputs[0])
    eq_b = nt.nodes.new("ShaderNodeMath"); eq_b.operation = 'COMPARE'; eq_b.inputs[1].default_value = 2.0; eq_b.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_b.inputs[0])
    eq_a = nt.nodes.new("ShaderNodeMath"); eq_a.operation = 'COMPARE'; eq_a.inputs[1].default_value = 0.0; eq_a.inputs[2].default_value = 0.25
    nt.links.new(mode_node.outputs[0], eq_a.inputs[0])

    mf = nt.nodes.new("ShaderNodeMath"); mf.operation = 'MULTIPLY'
    nt.links.new(eq_f.outputs["Value"], mf.inputs[0]); nt.links.new(lt.outputs["Value"], mf.inputs[1])
    mb = nt.nodes.new("ShaderNodeMath"); mb.operation = 'MULTIPLY'
    nt.links.new(eq_b.outputs["Value"], mb.inputs[0]); nt.links.new(sub.outputs["Value"], mb.inputs[1])
    add1 = nt.nodes.new("ShaderNodeMath"); add1.operation = 'ADD'
    nt.links.new(mf.outputs["Value"], add1.inputs[0]); nt.links.new(mb.outputs["Value"], add1.inputs[1])
    add2 = nt.nodes.new("ShaderNodeMath"); add2.operation = 'ADD'; add2.use_clamp = True
    nt.links.new(add1.outputs["Value"], add2.inputs[0]); nt.links.new(eq_a.outputs["Value"], add2.inputs[1])

    final_a = nt.nodes.new("ShaderNodeMath"); final_a.operation = 'MULTIPLY'; final_a.use_clamp = True
    nt.links.new(raw_alpha_socket, final_a.inputs[0]); nt.links.new(add2.outputs["Value"], final_a.inputs[1])
    return final_a.outputs["Value"]


def set_depth_mode(mode):
    for n in DEPTH_MASK_NODES:
        n.outputs[0].default_value = float(mode)


# ---------------------------------------------------------------------------
# High-Craft Nano Banana 3 Painterly-Textured Materials (v2 Tight UV & Rich Color!)
# ---------------------------------------------------------------------------
def make_painterly_mat(name, tex_name, tint=(1, 1, 1), emit_strength=1.75, opacity=0.95,
                       uv_scale=(1.0, 1.0), uv_off=(0.0, 0.0), edge_fade_u=False, edge_fade_v=False,
                       tint_mix=0.70, sub_rect=None, dark_tint=None, alpha_gamma=0.78):
    """Samples our Nano Banana 3 painterly RGBA textures with tight sub-rect cropping,
       3-tone shadow->midtone->hot-core chromatic ramp, alpha boost, and Y=0 depth split."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = False
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    emit = nt.nodes.new("ShaderNodeEmission")

    uv = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    if sub_rect is not None:
        u0, v0, du, dv = sub_rect
        mapping.inputs["Location"].default_value = (u0, v0, 0.0)
        mapping.inputs["Scale"].default_value = (du, dv, 1.0)
    else:
        mapping.inputs["Location"].default_value = (uv_off[0], uv_off[1], 0.0)
        mapping.inputs["Scale"].default_value = (uv_scale[0], uv_scale[1], 1.0)
    nt.links.new(uv.outputs["UV"], mapping.inputs["Vector"])

    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = load_tex_image(tex_name)
    tex.extension = 'REPEAT' if tex_name in ("tex_aurora_prism", "tex_cel_flame") else 'CLIP'
    nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])

    if tint_mix > 0.01:
        bw = nt.nodes.new("ShaderNodeRGBToBW")
        nt.links.new(tex.outputs["Color"], bw.inputs["Color"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr = ramp.color_ramp
        dc = dark_tint if dark_tint is not None else (tint[0] * 0.36, tint[1] * 0.36, tint[2] * 0.36)
        cr.elements[0].position = 0.08; cr.elements[0].color = (*dc, 1.0)
        e_mid = cr.elements.new(0.52); e_mid.color = (tint[0], tint[1], tint[2], 1.0)
        cr.elements[-1].position = 0.90; cr.elements[-1].color = (
            min(1.0, tint[0] * 0.55 + 0.45), min(1.0, tint[1] * 0.55 + 0.45), min(1.0, tint[2] * 0.55 + 0.45), 1.0
        )
        nt.links.new(bw.outputs["Val"], ramp.inputs["Fac"])

        cmix = nt.nodes.new("ShaderNodeMix")
        cmix.data_type = 'RGBA'
        cmix.inputs["Factor"].default_value = tint_mix
        nt.links.new(tex.outputs["Color"], cmix.inputs["A"])
        nt.links.new(ramp.outputs["Color"], cmix.inputs["B"])
        col_sock = cmix.outputs["Result"]
    else:
        col_sock = tex.outputs["Color"]

    nt.links.new(col_sock, emit.inputs["Color"])
    emit.inputs["Strength"].default_value = emit_strength

    # Boost painted brush visibility with gentle alpha gamma (< 1 makes wispy strokes lush & crisp!)
    ag = nt.nodes.new("ShaderNodeMath"); ag.operation = 'POWER'; ag.inputs[1].default_value = alpha_gamma; ag.use_clamp = True
    nt.links.new(tex.outputs["Alpha"], ag.inputs[0])
    a_sock = ag.outputs["Value"]

    sep_uv = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv.outputs["UV"], sep_uv.inputs["Vector"])

    def build_soft_cap(coord_sock):
        pi_mul = nt.nodes.new("ShaderNodeMath"); pi_mul.operation = 'MULTIPLY'; pi_mul.inputs[1].default_value = math.pi
        nt.links.new(coord_sock, pi_mul.inputs[0])
        sn = nt.nodes.new("ShaderNodeMath"); sn.operation = 'SINE'; sn.use_clamp = True
        nt.links.new(pi_mul.outputs["Value"], sn.inputs[0])
        pw = nt.nodes.new("ShaderNodeMath"); pw.operation = 'POWER'; pw.inputs[1].default_value = 0.55; pw.use_clamp = True
        nt.links.new(sn.outputs["Value"], pw.inputs[0])
        return pw.outputs["Value"]

    if edge_fade_u:
        m = nt.nodes.new("ShaderNodeMath"); m.operation = 'MULTIPLY'
        nt.links.new(a_sock, m.inputs[0]); nt.links.new(build_soft_cap(sep_uv.outputs["X"]), m.inputs[1])
        a_sock = m.outputs["Value"]
    if edge_fade_v:
        m = nt.nodes.new("ShaderNodeMath"); m.operation = 'MULTIPLY'
        nt.links.new(a_sock, m.inputs[0]); nt.links.new(build_soft_cap(sep_uv.outputs["Y"]), m.inputs[1])
        a_sock = m.outputs["Value"]

    op_mul = nt.nodes.new("ShaderNodeMath"); op_mul.operation = 'MULTIPLY'; op_mul.use_clamp = True
    op_mul.inputs[1].default_value = opacity
    nt.links.new(a_sock, op_mul.inputs[0])

    clipped_a = add_depth_clip_alpha(nt, op_mul.outputs["Value"])
    nt.links.new(clipped_a, mix_sh.inputs["Fac"])
    nt.links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])
    return mat, mapping, op_mul.inputs[1]


def make_sprite_cell_mat(name, tex_name, col, row, dark_col, mid_col, hi_col, emit_strength=1.45, opacity=0.95):
    """Samples one clean cell (col, row from top-left) of our 5x5 hand-painted smoke/crystal sheets
       with crisp 3-tone anime cel color ramp (shadow -> mid -> luminous rim) + Y=0 depth split!"""
    u0 = col * 0.20 + 0.012
    v0 = (4 - row) * 0.20 + 0.012
    du = 0.176
    dv = 0.176
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = False
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    emit = nt.nodes.new("ShaderNodeEmission")

    uv = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Location"].default_value = (u0, v0, 0.0)
    mapping.inputs["Scale"].default_value = (du, dv, 1.0)
    nt.links.new(uv.outputs["UV"], mapping.inputs["Vector"])

    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = load_tex_image(tex_name)
    tex.extension = 'CLIP'
    nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])

    if dark_col is not None:
        bw = nt.nodes.new("ShaderNodeRGBToBW")
        nt.links.new(tex.outputs["Color"], bw.inputs["Color"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr = ramp.color_ramp
        cr.elements[0].position = 0.12; cr.elements[0].color = (*dark_col, 1.0)
        e1 = cr.elements.new(0.55); e1.color = (*mid_col, 1.0)
        cr.elements[-1].position = 0.88; cr.elements[-1].color = (*hi_col, 1.0)
        nt.links.new(bw.outputs["Val"], ramp.inputs["Fac"])
        nt.links.new(ramp.outputs["Color"], emit.inputs["Color"])
    else:
        nt.links.new(tex.outputs["Color"], emit.inputs["Color"])

    emit.inputs["Strength"].default_value = emit_strength

    ag = nt.nodes.new("ShaderNodeMath"); ag.operation = 'POWER'; ag.inputs[1].default_value = 0.65; ag.use_clamp = True
    nt.links.new(tex.outputs["Alpha"], ag.inputs[0])
    op_mul = nt.nodes.new("ShaderNodeMath"); op_mul.operation = 'MULTIPLY'; op_mul.use_clamp = True
    op_mul.inputs[1].default_value = opacity
    nt.links.new(ag.outputs["Value"], op_mul.inputs[0])

    clipped_a = add_depth_clip_alpha(nt, op_mul.outputs["Value"])
    nt.links.new(clipped_a, mix_sh.inputs["Fac"])
    nt.links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])
    return mat, op_mul.inputs[1]


def make_crystal_mat(name, core_col, edge_col, opacity=0.88, strength=1.95):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.use_backface_culling = False
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    emit = nt.nodes.new("ShaderNodeEmission")

    lw = nt.nodes.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = 0.36
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position = 0.0; cr.elements[0].color = (*core_col, 1.0)
    cr.elements[-1].position = 0.72; cr.elements[-1].color = (*edge_col, 1.0)
    nt.links.new(lw.outputs["Fresnel"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], emit.inputs["Color"])
    emit.inputs["Strength"].default_value = strength

    op_val = nt.nodes.new("ShaderNodeValue"); op_val.outputs[0].default_value = opacity
    clipped_a = add_depth_clip_alpha(nt, op_val.outputs[0])
    nt.links.new(clipped_a, mix_sh.inputs["Fac"])
    nt.links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])
    return mat, op_val.outputs[0]


def make_molten_rock_mat(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    mix_sh = nt.nodes.new("ShaderNodeMixShader")
    transp = nt.nodes.new("ShaderNodeBsdfTransparent")
    emit = nt.nodes.new("ShaderNodeEmission")

    geom = nt.nodes.new("ShaderNodeNewGeometry")
    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs["Scale"].default_value = 4.2
    nt.links.new(geom.outputs["Position"], vor.inputs["Vector"])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.elements[0].position = 0.0; cr.elements[0].color = (1.0, 0.94, 0.58, 1.0)
    e1 = cr.elements.new(0.08); e1.color = (1.0, 0.38, 0.04, 1.0)
    e2 = cr.elements.new(0.18); e2.color = (0.14, 0.09, 0.14, 1.0)
    cr.elements[-1].position = 1.0; cr.elements[-1].color = (0.24, 0.16, 0.22, 1.0)
    nt.links.new(vor.outputs["Distance"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], emit.inputs["Color"])
    emit.inputs["Strength"].default_value = 1.95

    op_val = nt.nodes.new("ShaderNodeValue"); op_val.outputs[0].default_value = 1.0
    clipped_a = add_depth_clip_alpha(nt, op_val.outputs[0])
    nt.links.new(clipped_a, mix_sh.inputs["Fac"])
    nt.links.new(transp.outputs["BSDF"], mix_sh.inputs[1])
    nt.links.new(emit.outputs["Emission"], mix_sh.inputs[2])
    nt.links.new(mix_sh.outputs["Shader"], out.inputs["Surface"])
    return mat, op_val.outputs[0]


# ---------------------------------------------------------------------------
# Sculpted 3D UV-Mapped Mesh Primitives
# ---------------------------------------------------------------------------
def create_uv_ribbon(name, pts, widths, mat, twist_angle=0.0):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    n = len(pts)
    verts_L, verts_R = [], []
    for i, p in enumerate(pts):
        u = i / float(max(1, n - 1))
        if i == 0: tan = (pts[1] - pts[0]).normalized()
        elif i == n - 1: tan = (pts[-1] - pts[-2]).normalized()
        else: tan = (pts[i + 1] - pts[i - 1]).normalized()
        ref = Vector((0, -1, 0.3)).normalized()
        side = tan.cross(ref)
        if side.length < 0.01: side = Vector((1, 0, 0))
        side.normalize()
        ang = twist_angle * u
        if abs(ang) > 0.001:
            up_n = side.cross(tan).normalized()
            side = side * math.cos(ang) + up_n * math.sin(ang)
        hw = widths[i] * 0.5
        verts_L.append(bm.verts.new(p - side * hw))
        verts_R.append(bm.verts.new(p + side * hw))

    for i in range(n - 1):
        u0 = i / float(n - 1); u1 = (i + 1) / float(n - 1)
        f = bm.faces.new((verts_L[i], verts_R[i], verts_R[i + 1], verts_L[i + 1]))
        for loop, uv_c in zip(f.loops, [(u0, 0.0), (u0, 1.0), (u1, 1.0), (u1, 0.0)]):
            loop[uv_layer].uv = uv_c

    bm.to_mesh(mesh)
    bm.free()
    obj.data.materials.append(mat)
    return obj


def create_flared_curtain(name, r_bot, r_mid, r_top, z0, z1, mat, segs=32, rings=12, flare_wave=0.0):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    grid = []
    for ri in range(rings + 1):
        v = ri / float(rings)
        z = z0 + (z1 - z0) * v
        r_base = (1 - v) ** 2 * r_bot + 2 * (1 - v) * v * r_mid + (v ** 2) * r_top
        row = []
        for si in range(segs + 1):
            u = si / float(segs)
            th = u * math.tau
            r = r_base * (1.0 + flare_wave * math.sin(th * 5.0 + v * 3.0))
            row.append(bm.verts.new((r * math.cos(th), r * math.sin(th), z)))
        grid.append(row)

    for ri in range(rings):
        v0 = ri / float(rings); v1 = (ri + 1) / float(rings)
        for si in range(segs):
            u0 = si / float(segs); u1 = (si + 1) / float(segs)
            f = bm.faces.new((grid[ri][si], grid[ri][si + 1], grid[ri + 1][si + 1], grid[ri + 1][si]))
            for loop, uv_c in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                loop[uv_layer].uv = uv_c

    bm.to_mesh(mesh)
    bm.free()
    obj.data.materials.append(mat)
    return obj


def create_uv_quad(name, w, h, loc, rot_deg, mat):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    v0 = bm.verts.new((-w * 0.5, 0, -h * 0.5))
    v1 = bm.verts.new(( w * 0.5, 0, -h * 0.5))
    v2 = bm.verts.new(( w * 0.5, 0,  h * 0.5))
    v3 = bm.verts.new((-w * 0.5, 0,  h * 0.5))
    f = bm.faces.new((v0, v1, v2, v3))
    for loop, uv_c in zip(f.loops, [(0, 0), (1, 0), (1, 1), (0, 1)]):
        loop[uv_layer].uv = uv_c
    bm.to_mesh(mesh)
    bm.free()
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    return obj


def create_crystal_prism(name, rad, height, loc, rot_deg, mat):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    top = bm.verts.new((0, 0, height * 0.5))
    bot = bm.verts.new((0, 0, -height * 0.5))
    mid = [bm.verts.new((rad * math.cos(k * math.tau / 6.0), rad * math.sin(k * math.tau / 6.0), 0)) for k in range(6)]
    for k in range(6):
        bm.faces.new((top, mid[k], mid[(k + 1) % 6]))
        bm.faces.new((bot, mid[(k + 1) % 6], mid[k]))
    bm.to_mesh(mesh)
    bm.free()
    obj.location = Vector(loc)
    obj.rotation_euler = Euler([math.radians(a) for a in rot_deg], 'XYZ')
    obj.data.materials.append(mat)
    return obj


def create_jagged_asteroid(name, rad, loc, mat, seed=1):
    mesh = bpy.data.meshes.new(name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=rad)
    rng = random.Random(seed)
    for v in bm.verts:
        n = 1.0 + 0.24 * math.sin(v.co.x * 5.1 + seed) * math.cos(v.co.y * 4.7 - seed) + rng.uniform(-0.10, 0.10)
        v.co *= n
    bm.to_mesh(mesh)
    bm.free()
    obj.location = Vector(loc)
    obj.data.materials.append(mat)
    return obj


def render_passes(scene, key, frames, has_back, frame_updater):
    fx_dir = os.path.join(TEMP_ROOT, key)
    os.makedirs(fx_dir, exist_ok=True)
    front_paths, back_paths = [], []
    for f in range(frames):
        u = f / float(max(1, frames - 1))
        frame_updater(u, f)
        bpy.context.view_layer.update()
        if has_back:
            set_depth_mode(1)
            fp = os.path.join(fx_dir, f"f_{f:02d}.png")
            scene.render.filepath = fp
            bpy.ops.render.render(write_still=True)
            front_paths.append(fp)

            set_depth_mode(2)
            bp = os.path.join(fx_dir, f"b_{f:02d}.png")
            scene.render.filepath = bp
            bpy.ops.render.render(write_still=True)
            back_paths.append(bp)
        else:
            set_depth_mode(0)
            fp = os.path.join(fx_dir, f"f_{f:02d}.png")
            scene.render.filepath = fp
            bpy.ops.render.render(write_still=True)
            front_paths.append(fp)
    return front_paths, back_paths


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / max(1e-5, e1 - e0)))
    return t * t * (3.0 - 2.0 * t)


# ===========================================================================
# 5 MASTER CONCEPT-FAITHFUL ARCHETYPE BAKERS (v2 — ZERO MEATBALLS, BOLD ART!)
# ===========================================================================

def bake_cathedral_aurora(cfg):
    """Handles: rainbow_nova, earth_light, holy, heal, heal_all, mp_restore, blessing_aura,
       revive_sacred_fruit, victory_levelup_beam, cast_sigil, ultimate_charge_aura, status_buff_loop."""
    scene = clear_scene()
    tw, th = cfg["tw"], cfg["th"]
    frames = cfg["frames"]
    setup_camera(scene, tw * 2, th * 2, cfg["ortho"], cfg["look_z"])

    tint = cfg["tint"]
    tint2 = cfg.get("tint2", tint)
    is_rainbow = cfg.get("is_rainbow", False)
    style = cfg.get("cathedral_style", "aurora")  # aurora | sunpillar | angel | support
    z_max = cfg.get("z_max", 3.55)

    # 1. Sculpted Flared Cathedral Veil (tight UV crop V=0.28..0.72 on tex_aurora_prism -> LUSH & FULL!)
    curtain_mat, c_map, c_op = make_painterly_mat(
        "CathedralVeil", "tex_aurora_prism", tint=tint,
        emit_strength=cfg.get("emit", 1.38), opacity=cfg.get("curtain_op", 0.78),
        sub_rect=(0.0, 0.28, 1.0, 0.44), edge_fade_v=True,
        tint_mix=0.05 if is_rainbow else 0.85, alpha_gamma=0.68,
    )
    curtain = create_flared_curtain(
        "Veil", cfg["r_base"], cfg["r_waist"], cfg["r_top"],
        0.05, z_max, curtain_mat, segs=32, rings=14, flare_wave=0.18,
    )

    # 2. Inner contrasting cathedral ray plume
    inner_mat, i_map, i_op = make_painterly_mat(
        "InnerVeil", "tex_aurora_prism", tint=tint2,
        emit_strength=cfg.get("emit", 1.38) * 1.12, opacity=cfg.get("inner_op", 0.58),
        sub_rect=(0.0, 0.30, 1.0, 0.40), edge_fade_v=True,
        tint_mix=0.08 if is_rainbow else 0.88, alpha_gamma=0.72,
    )
    inner = create_flared_curtain(
        "InnerVeil", cfg["r_base"] * 0.56, cfg["r_waist"] * 0.48, cfg["r_top"] * 0.74,
        0.08, z_max * 1.05, inner_mat, segs=24, rings=12, flare_wave=0.22,
    )

    # 3. Bold Wide 3D Sweeping Magic Ribbons (tight V=0.28..0.72 -> SILKY & WIDE, NOT THIN WIRES!)
    ribbons = []
    ribbon_count = cfg.get("ribbons", 5)
    for k in range(ribbon_count):
        r_mat, r_map, r_op = make_painterly_mat(
            f"Rib_{k}", "tex_aurora_prism",
            tint=tint if k % 2 == 0 else tint2,
            emit_strength=2.15, opacity=0.96,
            sub_rect=(0.0, 0.28, 1.0, 0.44),
            edge_fade_u=True, edge_fade_v=True,
            tint_mix=0.04 if is_rainbow else 0.76, alpha_gamma=0.65,
        )
        pts, ws = [], []
        ph0 = k * math.tau / max(1, ribbon_count)
        turns = 0.85 if style == "angel" else (1.10 if style == "sunpillar" else 1.40)
        for s in range(28):
            t = s / 27.0
            if style == "angel":
                # Sweeping ascending cathedral angel-wing twin curves!
                side_s = 1.0 if k % 2 == 0 else -1.0
                x = side_s * (0.35 + 1.45 * math.sin(t * math.pi * 0.88)) * (0.8 + 0.25 * (k // 2))
                y = -0.25 * math.cos(t * math.pi) + (0.28 if k >= 2 else -0.22)
                z = 0.25 + t * z_max * 0.92
                pts.append(Vector((x, y, z)))
                ws.append(cfg.get("rib_w", 0.82) * (math.sin(t * math.pi) ** 0.50))
            else:
                ang = ph0 + t * turns * math.tau
                rad = cfg["r_base"] * (0.72 + 0.58 * math.sin(t * math.pi)) * (0.86 + 0.16 * (k % 3))
                zz = 0.10 + t * (z_max * 0.94)
                pts.append(Vector((rad * math.cos(ang), rad * math.sin(ang), zz)))
                ws.append(cfg.get("rib_w", 0.82) * (math.sin(t * math.pi) ** 0.52))
        ribbons.append((create_uv_ribbon(f"Ribbon_{k}", pts, ws, r_mat, twist_angle=0.85), r_map, r_op, k))

    # 4. Distinct Hand-Painted Sprites Orbiting (Painted Feathers for Holy/Heal, Stained-Glass Prisms for Rainbow/Earth!)
    spr_objs = []
    rng = random.Random(cfg["seed"])
    spr_count = cfg.get("crystals", 10)
    if style == "angel" or cfg.get("particleStyle") == "feather":
        # Sample real painted luminous angel feathers from tex_crystal_facet col 3!
        s_mats = [make_sprite_cell_mat(f"Feather_{r}", "tex_crystal_facet", 3, r, None, None, None, emit_strength=1.95, opacity=0.95) for r in (0, 1, 2)]
    else:
        # Sample real painted stained-glass prism crystals & 4-point stars from tex_crystal_facet!
        cells = [(0, 0), (1, 0), (2, 2), (4, 0)] if is_rainbow else [(1, 0), (4, 0), (0, 1)]
        s_mats = [make_sprite_cell_mat(f"PrismSpr_{idx}", "tex_crystal_facet", c, r,
                                       None if is_rainbow else (tint[0]*0.3, tint[1]*0.3, tint[2]*0.3),
                                       None if is_rainbow else tint,
                                       None if is_rainbow else (1.0, 0.98, 0.90),
                                       emit_strength=2.1, opacity=0.96)
                  for idx, (c, r) in enumerate(cells)]

    for k in range(spr_count):
        ang = k * math.tau / max(1, spr_count) + rng.uniform(-0.22, 0.22)
        rad = cfg["r_base"] * rng.uniform(0.55, 1.38)
        zz = rng.uniform(0.25, z_max * 0.82)
        sz = rng.uniform(0.36, 0.62) * cfg.get("crys_scale", 1.0)
        sm, sop = s_mats[k % len(s_mats)]
        qo = create_uv_quad(f"Spr_{k}", sz, sz * 1.15, (rad * math.cos(ang), rad * math.sin(ang), zz),
                            (18, 0, rng.uniform(-28, 28)), sm)
        spr_objs.append((qo, sop, ang, rad, zz, sz, rng.uniform(0.65, 1.45)))

    # 5. For Earth Light / Sunpillar: Dramatic Soaring Golden-Emerald Crystal Monoliths erupting from earth!
    monoliths = []
    mon_op = None
    if style == "sunpillar":
        m_mat, mon_op = make_crystal_mat("EarthMonolith", (0.28, 0.88, 0.52), (1.0, 0.92, 0.42), opacity=0.92, strength=2.1)
        for k in range(8):
            a = k * math.tau / 8.0 + 0.25
            r = cfg["r_base"] * (0.78 + 0.35 * (k % 2))
            mo = create_crystal_prism(f"Spire_{k}", 0.16, 1.05 + 0.35 * (k % 3),
                                      (r * math.cos(a), r * math.sin(a), 0.35),
                                      (rng.uniform(-16, 16), rng.uniform(-16, 16), math.degrees(a)), m_mat)
            monoliths.append((mo, a, r, 0.45 + 0.25 * (k % 3)))

    # 6. Radiant central 4-point celestial starburst crown (painted star from tex_crystal_facet col 4 row 0!)
    crown = crown_op = None
    if cfg.get("has_crown", False):
        cr_mat, crown_op = make_sprite_cell_mat(
            "CrownStar", "tex_crystal_facet", 4, 0,
            None if is_rainbow else (tint[0]*0.4, tint[1]*0.4, tint[2]*0.4),
            None if is_rainbow else tint2,
            None if is_rainbow else (1.0, 1.0, 0.94),
            emit_strength=2.35, opacity=0.96,
        )
        crown = create_uv_quad("Crown", cfg["r_top"] * 1.55, cfg["r_top"] * 1.55, (0, -0.06, z_max * 0.48), (18, 0, 0), cr_mat)

    def update(u, f):
        fin = smoothstep(0.0, 0.18, u)
        fout = 1.0 - smoothstep(0.72, 1.0, u)
        env = fin * fout
        expand = 0.38 + 0.68 * smoothstep(0.0, 0.28, u)

        curtain.scale = (expand, expand, 0.28 + 0.78 * smoothstep(0.0, 0.24, u))
        curtain.rotation_euler = Euler((0, 0, u * math.radians(cfg.get("spin", 105.0))), 'XYZ')
        c_map.inputs["Location"].default_value = (u * 0.85, 0.28, 0.0)
        c_op.default_value = cfg.get("curtain_op", 0.80) * env

        inner.scale = (expand * (0.92 + 0.12 * math.sin(u * math.pi * 3)), expand, 0.30 + 0.75 * smoothstep(0.0, 0.22, u))
        inner.rotation_euler = Euler((0, 0, -u * math.radians(cfg.get("spin", 105.0) * 1.3)), 'XYZ')
        i_map.inputs["Location"].default_value = (-u * 1.05, 0.30, 0.0)
        i_op.default_value = cfg.get("inner_op", 0.62) * env

        for robj, r_map, r_op, k in ribbons:
            if style == "angel":
                robj.scale = (0.45 + 0.65 * smoothstep(0.0, 0.30, u), 1.0, 0.35 + 0.75 * smoothstep(0.0, 0.32, u))
            else:
                dir_s = 1.0 if k % 2 == 0 else -1.0
                robj.rotation_euler = Euler((0, 0, u * math.radians(155.0) * dir_s), 'XYZ')
                rs = (0.38 + 0.72 * smoothstep(0.0, 0.28, u)) * (1.0 + 0.10 * u)
                robj.scale = (rs, rs, 0.28 + 0.82 * smoothstep(0.0, 0.32, u))
            r_map.inputs["Location"].default_value = (-u * 1.35, 0.28, 0.0)
            r_op.default_value = 0.96 * env

        for sm, sop in s_mats:
            sop.default_value = 0.96 * env
        for qo, sop, ang0, rad0, zz0, sz, spd in spr_objs:
            a = ang0 + u * math.tau * 0.55 * spd
            r = rad0 * (0.48 + 0.72 * smoothstep(0.0, 0.30, u)) * (1.0 + 0.18 * u)
            z = zz0 + u * cfg.get("crys_rise", 1.15) * spd
            qo.location = Vector((r * math.cos(a), r * math.sin(a), z))
            qo.rotation_euler = Euler((math.radians(18), 0.0, math.sin(u * 5.0 + ang0) * 0.35), 'XYZ')
            sc = smoothstep(0.0, 0.16, u) * (1.0 - smoothstep(0.76, 1.0, u))
            qo.scale = (sc, sc, sc)

        if mon_op is not None:
            me = smoothstep(0.08, 0.28, u) * (1.0 - smoothstep(0.74, 1.0, u))
            mon_op.default_value = 0.94 * me
            for mo, a0, r0, z0 in monoliths:
                mo.location = Vector((r0 * math.cos(a0), r0 * math.sin(a0), z0 + smoothstep(0.08, 0.52, u) * 1.55))
                mo.scale = (me, me, 0.3 + 0.9 * me)

        if crown is not None:
            ce = smoothstep(0.14, 0.38, u) * (1.0 - smoothstep(0.58, 0.88, u))
            crown.scale = (0.40 + 1.15 * ce, 0.40 + 1.15 * ce, 1.0)
            crown.rotation_euler = Euler((math.radians(18), 0.0, u * 0.85), 'XYZ')
            crown_op.default_value = 0.98 * ce

    return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)


def bake_slash_family(cfg):
    """Handles: slash, crit_slash, double_slash, thunder_slash, heavy_cleave, hit_spark,
       elf_arrow, staff_bolt, monster_ranged_bolt, dodge_evade_miss."""
    scene = clear_scene()
    tw, th = cfg["tw"], cfg["th"]
    frames = cfg["frames"]
    setup_camera(scene, tw * 2, th * 2, cfg["ortho"], cfg["look_z"])

    arcs = []
    for idx, arc in enumerate(cfg["arcs"]):
        tex_n = arc.get("tex", "tex_slash_brush")
        sub_r = (0.0, 0.28, 1.0, 0.44) if tex_n == "tex_aurora_prism" else (0.02, 0.18, 0.96, 0.44)
        mat, mp, op = make_painterly_mat(
            f"Arc_{idx}", tex_n, tint=arc["tint"],
            emit_strength=arc.get("emit", 2.35), opacity=0.98,
            sub_rect=sub_r, edge_fade_u=True, edge_fade_v=False,
            tint_mix=arc.get("tint_mix", 0.90), alpha_gamma=0.58,
        )
        pts, ws = [], []
        rad = arc["rad"]
        a0, a1 = math.radians(arc["a0"]), math.radians(arc["a1"])
        cz = arc.get("cz", 0.0)
        cx = arc.get("cx", 0.0)
        for s in range(28):
            t = s / 27.0
            a = a0 + (a1 - a0) * t
            p = Vector((cx + rad * math.cos(a), -0.35 * math.sin(t * math.pi), cz + rad * math.sin(a) * arc.get("y_squash", 0.82)))
            pts.append(p)
            ws.append(arc["width"] * 1.48 * (math.sin(t * math.pi) ** 0.38))
        obj = create_uv_ribbon(f"SlashArc_{idx}", pts, ws, mat, twist_angle=0.25)
        arcs.append((obj, mp, op, arc, sub_r[1]))

    # Companion bold lightning bolt (for thunder_slash)
    bolt_obj = bolt_op = None
    if cfg.get("with_lightning", False):
        b_mat, _, bolt_op = make_painterly_mat(
            "SlashBolt", "tex_lightning_fork", tint=(0.45, 0.88, 1.0),
            emit_strength=2.65, opacity=0.98, sub_rect=(0.24, 0.0, 0.52, 1.0),
            edge_fade_v=True, tint_mix=0.45, alpha_gamma=0.60,
        )
        bolt_obj = create_uv_quad("Bolt", 2.35, 3.85, (0.0, -0.10, 0.72), (18, 0, -12), b_mat)

    # Impact flash starburst + painted spark flares (zero sterile white diamonds!)
    st_col = cfg["star_tint"]
    star_mat, star_op = make_sprite_cell_mat(
        "HitStar", "tex_crystal_facet", 4, 0,
        (st_col[0]*0.35, st_col[1]*0.35, st_col[2]*0.35), st_col, (1.0, 1.0, 0.94),
        emit_strength=2.5, opacity=0.98,
    )
    star_obj = create_uv_quad("HitStar", cfg.get("star_sz", 1.75), cfg.get("star_sz", 1.75), (0, -0.18, 0.0), (18, 0, 0), star_mat)

    flares = []
    rng = random.Random(cfg["seed"])
    fl_mat, fl_op = make_sprite_cell_mat(
        "SparkFlare", "tex_crystal_facet", 4, 1,
        (st_col[0]*0.4, st_col[1]*0.4, st_col[2]*0.4), st_col, (1.0, 1.0, 0.95),
        emit_strength=2.3, opacity=0.95,
    )
    for k in range(cfg.get("shards", 8)):
        ang = k * math.tau / max(1, cfg.get("shards", 8)) + rng.uniform(-0.25, 0.25)
        s = rng.uniform(0.32, 0.56)
        fo = create_uv_quad(f"Flare_{k}", s, s, (0, -0.12, 0), (18, 0, math.degrees(ang)), fl_mat)
        flares.append((fo, ang, rng.uniform(0.95, 1.95)))

    def update(u, f):
        for obj, mp, op, arc, v_base in arcs:
            t0 = arc.get("t0", 0.0)
            t1 = arc.get("t1", 0.85)
            au = max(0.0, min(1.0, (u - t0) / max(0.05, t1 - t0)))
            if u < t0 or u > min(1.0, t1 + 0.15):
                op.default_value = 0.0
                obj.scale = (0.01, 0.01, 0.01)
                continue
            vis = smoothstep(0.0, 0.16, au) * (1.0 - smoothstep(0.56, 1.0, au))
            sc = 0.58 + 0.58 * smoothstep(0.0, 0.42, au)
            obj.scale = (sc, sc, sc)
            mp.inputs["Location"].default_value = (0.28 - au * 0.62, v_base, 0.0)
            op.default_value = 0.98 * vis

        peak_u = cfg.get("peak_u", 0.24)
        st_e = math.exp(-((u - peak_u) / 0.16) ** 2)
        star_obj.scale = (0.38 + 1.15 * st_e, 0.38 + 1.15 * st_e, 1.0)
        star_obj.rotation_euler = Euler((math.radians(18), 0.0, u * 1.4), 'XYZ')
        star_op.default_value = 0.98 * st_e

        if bolt_obj is not None:
            be = math.exp(-((u - 0.24) / 0.15) ** 2) + 0.72 * math.exp(-((u - 0.52) / 0.11) ** 2)
            bolt_obj.scale = (0.80 + 0.40 * be, 1.0, 1.0)
            bolt_op.default_value = min(1.0, be)

        sh_u = max(0.0, (u - peak_u * 0.55) / max(0.1, 1.0 - peak_u * 0.55))
        sh_vis = smoothstep(0.0, 0.14, sh_u) * (1.0 - smoothstep(0.56, 1.0, sh_u))
        fl_op.default_value = 0.95 * sh_vis
        for fo, ang, spd in flares:
            r = 0.18 + sh_u * spd
            fo.location = Vector((r * math.cos(ang), -0.15, r * math.sin(ang) * 0.82))
            fo.scale = (sh_vis, sh_vis, 1.0)

    return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)


def bake_fire_explosion_meteor(cfg):
    """Handles: meteor, fire_ball, fire_ring, fire_pillar, dark_fire, demon_flame,
       explosion_lv1, explosion, mega_explosion, buff_atk, buff_atk_ult.
       v2: Hand-painted billowing anime cel-smoke sprites from tex_cel_smoke_cloud.png (ZERO meatballs!)."""
    scene = clear_scene()
    tw, th = cfg["tw"], cfg["th"]
    frames = cfg["frames"]
    setup_camera(scene, tw * 2, th * 2, cfg["ortho"], cfg["look_z"])

    mode = cfg["mode"]
    tint = cfg["tint"]
    smoke_dark = cfg.get("smoke_dark", (0.10, 0.07, 0.15))
    smoke_mid = cfg.get("smoke_mid", (0.42, 0.16, 0.18))
    smoke_rim = cfg.get("smoke_rim", (1.0, 0.56, 0.14))
    tint_mix = cfg.get("tint_mix", 0.25)

    # 1. Roaring anime cel-flame curtain (tex_cel_flame.png!)
    f_mat, f_map, f_op = make_painterly_mat(
        "CelFlame", "tex_cel_flame", tint=tint,
        emit_strength=2.15, opacity=0.96, uv_scale=(2.0, 1.0),
        edge_fade_v=True, tint_mix=tint_mix, alpha_gamma=0.70,
    )
    f_curtain = create_flared_curtain(
        "FlameCurtain", cfg["r_base"], cfg["r_waist"], cfg["r_top"],
        0.05, cfg["z_max"], f_mat, segs=30, rings=14, flare_wave=0.22,
    )

    # 2. Twisting roaring flame helix ribbons
    fl_ribbons = []
    for k in range(cfg.get("flame_ribbons", 4)):
        rm, rmp, rop = make_painterly_mat(
            f"FlRib_{k}", "tex_cel_flame", tint=tint,
            emit_strength=2.3, opacity=0.94, uv_scale=(1.4, 1.0),
            edge_fade_u=True, edge_fade_v=True, tint_mix=tint_mix, alpha_gamma=0.68,
        )
        pts, ws = [], []
        ph0 = k * math.tau / max(1, cfg.get("flame_ribbons", 4))
        for s in range(24):
            t = s / 23.0
            a = ph0 + t * math.tau * 1.25
            r = cfg["r_base"] * (0.65 + 0.55 * math.sin(t * math.pi))
            pts.append(Vector((r * math.cos(a), r * math.sin(a), 0.08 + t * cfg["z_max"] * 0.95)))
            ws.append(cfg.get("rib_w", 0.68) * (math.sin(t * math.pi) ** 0.52))
        fl_ribbons.append((create_uv_ribbon(f"FlameRib_{k}", pts, ws, rm, twist_angle=1.0), rmp, rop, k))

    # 3. Hand-Painted Anime Billowing Cel-Smoke Clouds (cells from row 0-1 of tex_cel_smoke_cloud.png!)
    smoke_cells = [(0, 0), (1, 0), (2, 0), (0, 1), (1, 1)]
    sm_mats = [make_sprite_cell_mat(f"AniSmoke_{idx}", "tex_cel_smoke_cloud", c, r,
                                    smoke_dark, smoke_mid, smoke_rim, emit_strength=1.35, opacity=0.92)
               for idx, (c, r) in enumerate(smoke_cells)]
    clouds = []
    rng = random.Random(cfg["seed"])
    for k in range(cfg.get("cloud_count", 10)):
        ang = k * math.tau / max(1, cfg.get("cloud_count", 10)) + rng.uniform(-0.22, 0.22)
        r = cfg["r_base"] * rng.uniform(0.32, 1.22)
        z = rng.uniform(0.28, cfg["z_max"] * 0.78)
        sz = rng.uniform(0.95, 1.65) * cfg.get("cloud_scale", 1.0)
        sm, sop = sm_mats[k % len(sm_mats)]
        co = create_uv_quad(f"SmokeQuad_{k}", sz, sz, (r * math.cos(ang), r * math.sin(ang), z),
                            (18, 0, rng.uniform(-22, 22)), sm)
        clouds.append((co, ang, r, z, sz))

    # 4. Plunging cracked molten basalt asteroid (for meteor & fire_ball!)
    rock = rock_op = tail = tail_op = None
    if mode in ("meteor", "fireball"):
        r_mat, rock_op = make_molten_rock_mat("BasaltRock")
        rock = create_jagged_asteroid("Asteroid", 0.62 if mode == "meteor" else 0.34, (2.2, 0.0, 3.6), r_mat, seed=cfg["seed"] + 99)
        t_mat, _, tail_op = make_painterly_mat("CometTail", "tex_cel_flame", tint=tint, emit_strength=2.35, opacity=0.96, edge_fade_u=True, edge_fade_v=True, tint_mix=tint_mix, alpha_gamma=0.65)
        tail = create_uv_quad("Tail", 1.45 if mode == "meteor" else 0.85, 2.9 if mode == "meteor" else 1.6, (2.8, 0.0, 4.3), (18, 0, 34), t_mat)

    impact_u = cfg.get("impact_u", 0.36 if mode == "meteor" else (0.28 if mode == "fireball" else 0.14))

    def update(u, f):
        if mode in ("meteor", "fireball") and rock is not None:
            if u <= impact_u:
                du = u / max(0.01, impact_u)
                sx, sz = (2.2, 3.7) if mode == "meteor" else (2.0, 2.3)
                pos = Vector((sx * (1 - du * du), -0.1, 0.45 + (sz - 0.45) * (1 - du * du)))
                rock.location = pos
                rock.rotation_euler = Euler((u * 4.5, u * 3.2, 0), 'XYZ')
                sc = 0.78 + 0.35 * du
                rock.scale = (sc, sc, sc)
                rock_op.default_value = 1.0
                tail.location = pos + Vector((0.68, 0.04, 1.05))
                tail_op.default_value = 0.96 * smoothstep(0.0, 0.15, du)
            else:
                rock.scale = (0.01, 0.01, 0.01)
                rock_op.default_value = 0.0
                tail_op.default_value = 0.0

        bu = max(0.0, (u - impact_u * 0.82) / max(0.05, 1.0 - impact_u * 0.82))
        if bu <= 0.001:
            f_op.default_value = 0.0
            for _, sop in sm_mats: sop.default_value = 0.0
            for _, _, rop, _ in fl_ribbons: rop.default_value = 0.0
            return

        fin = smoothstep(0.0, 0.16, bu)
        fout = 1.0 - smoothstep(0.66, 1.0, bu)
        env = fin * fout
        ex = 0.38 + 0.85 * smoothstep(0.0, 0.30, bu)
        ez = 0.28 + 0.86 * smoothstep(0.0, 0.26, bu)

        f_curtain.scale = (ex, ex, ez)
        f_curtain.rotation_euler = Euler((0, 0, bu * math.radians(110)), 'XYZ')
        f_map.inputs["Location"].default_value = (bu * 0.45, -bu * 1.65, 0.0)
        f_op.default_value = 0.96 * env

        for robj, rmp, rop, k in fl_ribbons:
            robj.scale = (ex * 1.05, ex * 1.05, ez)
            robj.rotation_euler = Euler((0, 0, bu * math.radians(150) * (1 if k % 2 == 0 else -1)), 'XYZ')
            rmp.inputs["Location"].default_value = (0.0, -bu * 1.85, 0.0)
            rop.default_value = 0.94 * env

        sm_env = smoothstep(0.04, 0.22, bu) * (1.0 - smoothstep(0.70, 1.0, bu))
        for _, sop in sm_mats:
            sop.default_value = 0.90 * sm_env
        for co, ang, r0, z0, sz in clouds:
            rr = r0 * (0.45 + 0.92 * smoothstep(0.0, 0.55, bu))
            zz = z0 * (0.55 + 0.60 * bu) + (0.72 * bu if mode in ("meteor", "blast") else 0.38 * bu)
            co.location = Vector((rr * math.cos(ang + bu * 0.35), rr * math.sin(ang + bu * 0.35), zz))
            cs = smoothstep(0.0, 0.20, bu) * (1.0 - 0.30 * smoothstep(0.72, 1.0, bu))
            co.scale = (cs, cs, 1.0)

    return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)


def bake_wind_thunder_dark(cfg):
    """Handles: wind_cutter, storm_lv2, storm, dark_storm, thunder_bolt, thunder_lv2, thunder,
       dark, boss_entrance_aura.
       v2: Hand-painted anime vortex swirls (tex_cel_smoke_cloud row 2-3) + bold branching lightning!"""
    scene = clear_scene()
    tw, th = cfg["tw"], cfg["th"]
    frames = cfg["frames"]
    setup_camera(scene, tw * 2, th * 2, cfg["ortho"], cfg["look_z"])

    mode = cfg["mode"]  # thunder | storm | dark
    tint = cfg["tint"]
    tint2 = cfg.get("tint2", tint)

    # 1. Bold jagged branching lightning curtains (tight crop X=0.22..0.78 on tex_lightning_fork -> WIDE & FIERCE!)
    bolts = []
    if mode in ("thunder", "dark") or cfg.get("bolt_count", 0) > 0:
        bc = cfg.get("bolt_count", 3)
        for k in range(bc):
            bm_mat, bm_map, bm_op = make_painterly_mat(
                f"Bolt_{k}", "tex_lightning_fork", tint=tint if k == 0 else tint2,
                emit_strength=2.65, opacity=0.98, sub_rect=(0.22, 0.0, 0.56, 1.0),
                edge_fade_v=True, tint_mix=0.72 if mode == "dark" else 0.32, alpha_gamma=0.58,
            )
            ox = (k - (bc - 1) * 0.5) * 0.78
            oy = -0.15 if k % 2 == 0 else 0.18
            bo = create_uv_quad(f"Bolt_{k}", cfg.get("bolt_w", 2.15), cfg.get("z_max", 3.8),
                                (ox, oy, cfg.get("z_max", 3.8) * 0.50), (18, 0, (k - 1) * 9), bm_mat)
            bolts.append((bo, bm_map, bm_op, k))

    # 2. Bold spiraling cyclone / dark-abyss energy ribbons (zero comb stripes, smooth continuous flow!)
    swirls = []
    sw_count = cfg.get("swirls", 5 if mode in ("storm", "dark") else 2)
    for k in range(sw_count):
        if mode == "dark":
            sm_tex = "tex_cel_flame"
            sub_r = None
            t_mix = 0.85
            dc = (0.04, 0.01, 0.12)
        else:
            sm_tex = "tex_slash_brush"
            sub_r = (0.02, 0.18, 0.96, 0.44)
            t_mix = 0.90
            dc = None
        sm, smp, sop = make_painterly_mat(
            f"Swirl_{k}", sm_tex, tint=tint if k % 2 == 0 else tint2,
            emit_strength=1.85, opacity=0.92, uv_scale=(1.4, 1.0), sub_rect=sub_r,
            edge_fade_u=True, edge_fade_v=True, tint_mix=t_mix, dark_tint=dc, alpha_gamma=0.62,
        )
        pts, ws = [], []
        ph0 = k * math.tau / max(1, sw_count)
        for s in range(28):
            t = s / 27.0
            a = ph0 + t * math.tau * (1.55 if mode == "storm" else 1.10)
            r = cfg["r_base"] * (0.48 + 1.02 * t) if mode == "storm" else cfg["r_base"] * (0.68 + 0.52 * math.sin(t * math.pi))
            pts.append(Vector((r * math.cos(a), r * math.sin(a), 0.10 + t * cfg["z_max"] * 0.90)))
            ws.append(cfg.get("rib_w", 0.68) * (0.42 + 0.68 * math.sin(t * math.pi)))
        swirls.append((create_uv_ribbon(f"Swirl_{k}", pts, ws, sm, twist_angle=0.8), smp, sop, k, sub_r[1] if sub_r else 0.0, sm_tex))

    # 3. Hand-Painted Swirling Vortex / Abyssal Eclipse Clouds (swirl cells from tex_cel_smoke_cloud rows 1-3!)
    vortex_cells = [(3, 1), (1, 2), (2, 2), (3, 2), (2, 3), (3, 3)]
    v_mats = []
    v_quads = []
    if cfg.get("cloud_count", 0) > 0:
        d_col = cfg.get("smoke_dark", (0.05, 0.02, 0.12))
        m_col = cfg.get("smoke_mid", (0.28, 0.08, 0.48))
        v_mats = [make_sprite_cell_mat(f"Vort_{idx}", "tex_cel_smoke_cloud", c, r,
                                       d_col, m_col, tint, emit_strength=1.55, opacity=0.90)
                  for idx, (c, r) in enumerate(vortex_cells)]
        rng = random.Random(cfg["seed"])
        # Central dark abyssal eclipse swirl for `dark` & `boss_entrance_aura`!
        if mode == "dark":
            ec_mat, ec_op = make_sprite_cell_mat("DarkEclipse", "tex_cel_smoke_cloud", 2, 2,
                                                 (0.03, 0.01, 0.08), (0.34, 0.06, 0.56), tint2, emit_strength=1.85, opacity=0.94)
            v_mats.append((ec_mat, ec_op))
            eq = create_uv_quad("EclipseCore", cfg["r_base"] * 2.15, cfg["r_base"] * 2.15, (0, -0.05, cfg["z_max"] * 0.42), (18, 0, 0), ec_mat)
            v_quads.append((eq, 0.0, 0.0, cfg["z_max"] * 0.42, True))

        for k in range(cfg["cloud_count"]):
            a = k * math.tau / cfg["cloud_count"]
            r = cfg["r_base"] * rng.uniform(0.38, 1.15)
            z = rng.uniform(0.30, cfg["z_max"] * 0.78)
            sz = rng.uniform(0.88, 1.45)
            vm, _ = v_mats[k % len(vortex_cells)]
            vo = create_uv_quad(f"VQuad_{k}", sz, sz, (r * math.cos(a), r * math.sin(a), z), (18, 0, rng.uniform(-30, 30)), vm)
            v_quads.append((vo, a, r, z, False))

    def update(u, f):
        fin = smoothstep(0.0, 0.14, u)
        fout = 1.0 - smoothstep(0.72, 1.0, u)
        env = fin * fout

        for bo, bmap, bop, k in bolts:
            peak = 0.18 + k * 0.14
            pulse = math.exp(-((u - peak) / 0.11) ** 2) + 0.74 * math.exp(-((u - min(0.86, peak + 0.24)) / 0.09) ** 2)
            bop.default_value = min(1.0, pulse)
            bo.scale = (0.78 + 0.35 * pulse, 1.0, 1.0)
            bmap.inputs["Location"].default_value = (0.22, (f % 3) * 0.10, 0.0)

        for obj, smp, sop, k, vb, stex in swirls:
            spin = 240.0 if mode == "storm" else 155.0
            dir_s = -1.0 if mode == "dark" else 1.0
            obj.rotation_euler = Euler((0, 0, u * math.radians(spin) * dir_s), 'XYZ')
            sc = 0.42 + 0.70 * smoothstep(0.0, 0.26, u)
            obj.scale = (sc, sc, 0.32 + 0.76 * smoothstep(0.0, 0.28, u))
            if stex == "tex_cel_flame":
                smp.inputs["Location"].default_value = (u * 0.35, -u * 1.45, 0.0)
            else:
                smp.inputs["Location"].default_value = (0.14 - u * 0.38, vb, 0.0)
            sop.default_value = 0.94 * env

        for _, sop in v_mats:
            sop.default_value = 0.92 * env
        for vo, a0, r0, z0, is_core in v_quads:
            if is_core:
                sc = 0.45 + 0.85 * smoothstep(0.0, 0.36, u)
                vo.scale = (sc, sc, 1.0)
                vo.rotation_euler = Euler((math.radians(18), 0.0, -u * 3.2), 'XYZ')
            else:
                a = a0 + u * math.tau * 0.75 * (-1 if mode == "dark" else 1)
                vo.location = Vector((r0 * math.cos(a), r0 * math.sin(a), z0 + u * 0.55))
                vo.rotation_euler = Euler((math.radians(18), 0.0, u * 2.4 * (-1 if mode == "dark" else 1)), 'XYZ')
                vo.scale = (env, env, 1.0)

    return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)


def bake_shield_shatter_dust(cfg):
    """Handles: defend, guard_all, guard_block_impact, enemy_death_dissolve, boss_death_shatter,
       hero_ko_collapse, dash_dust_shockwave, escape_smoke_dash.
       v2: Painted anime smoke puffs, painted prism shards, and radial golden boss shatter beams!"""
    scene = clear_scene()
    tw, th = cfg["tw"], cfg["th"]
    frames = cfg["frames"]
    setup_camera(scene, tw * 2, th * 2, cfg["ortho"], cfg["look_z"])

    mode = cfg["mode"]
    tint = cfg["tint"]
    tint2 = cfg.get("tint2", (1.0, 0.96, 0.85))
    rng = random.Random(cfg["seed"])

    if mode == "shield":
        # Jewel-like airy hexagonal crystalline barrier: glowing energy ribbon rings + painted diamond prism facets!
        # ZERO solid opaque bucket/lampshade!
        ring_mat, r_map, r_op = make_painterly_mat(
            "ShieldVeil", "tex_aurora_prism", tint=tint,
            emit_strength=1.55, opacity=0.58, sub_rect=(0.0, 0.28, 1.0, 0.44),
            edge_fade_v=True, tint_mix=0.88, alpha_gamma=0.72,
        )
        shell = create_flared_curtain("BarrierVeil", cfg["r_base"] * 1.05, cfg["r_base"] * 1.15, cfg["r_base"] * 0.78,
                                      0.12, cfg["z_max"], ring_mat, segs=6, rings=6, flare_wave=0.0)
        # 2 crisp counter-rotating crystalline energy arcs wrapping the character
        arcs = []
        for k in range(3):
            am, amp, aop = make_painterly_mat(
                f"ShieldArc_{k}", "tex_slash_brush", tint=tint if k != 1 else tint2,
                emit_strength=2.0, opacity=0.92, sub_rect=(0.02, 0.18, 0.96, 0.44),
                edge_fade_u=True, tint_mix=0.86, alpha_gamma=0.62,
            )
            pts, ws = [], []
            zz = cfg["z_max"] * (0.24 + k * 0.26)
            rad = cfg["r_base"] * (1.06 if k == 1 else 0.92)
            for s in range(25):
                t = s / 24.0
                a = k * 2.1 + t * math.tau * 0.85
                pts.append(Vector((rad * math.cos(a), rad * math.sin(a), zz + 0.14 * math.sin(t * math.pi * 2))))
                ws.append(0.36 * (math.sin(t * math.pi) ** 0.5))
            arcs.append((create_uv_ribbon(f"SArc_{k}", pts, ws, am), aop, k))

        # Orbiting hand-painted diamond prism shields & star sparkles from tex_crystal_facet!
        f_mats = [
            make_sprite_cell_mat(f"CrystalShield_{c}", "tex_crystal_facet", c, 0,
                                 (tint[0]*0.25, tint[1]*0.25, tint[2]*0.25), tint, tint2,
                                 emit_strength=1.95, opacity=0.96)
            for c in (1, 2, 4)
        ]
        facets = []
        n_fac = cfg.get("facets", 6)
        for k in range(n_fac):
            a = k * math.tau / n_fac
            fm, _ = f_mats[k % len(f_mats)]
            sz = 0.68 if k % 2 == 0 else 0.52
            fq = create_uv_quad(f"Facet_{k}", sz, sz * 1.15,
                                (cfg["r_base"] * 1.08 * math.cos(a), cfg["r_base"] * 1.08 * math.sin(a), cfg["z_max"] * (0.38 + 0.24 * (k % 2))),
                                (18, 0, 0), fm)
            facets.append((fq, a, cfg["z_max"] * (0.38 + 0.24 * (k % 2))))

        def update(u, f):
            env = smoothstep(0.0, 0.14, u) * (1.0 - smoothstep(0.74, 1.0, u))
            sc = 0.55 + 0.52 * smoothstep(0.0, 0.24, u)
            shell.scale = (sc, sc, sc)
            shell.rotation_euler = Euler((0, 0, u * math.radians(75)), 'XYZ')
            r_map.inputs["Location"].default_value = (u * 0.9, 0.28, 0.0)
            r_op.default_value = 0.54 * env
            for ao, aop, k in arcs:
                ao.scale = (sc, sc, 1.0)
                ao.rotation_euler = Euler((0, 0, u * math.radians(140) * (1 if k % 2 == 0 else -1)), 'XYZ')
                aop.default_value = 0.92 * env
            for _, fop in f_mats: fop.default_value = 0.96 * env
            for fq, a0, z0 in facets:
                a = a0 + u * math.tau * 0.42
                fq.location = Vector((cfg["r_base"] * sc * 1.12 * math.cos(a), cfg["r_base"] * sc * 1.12 * math.sin(a), z0 + 0.12 * math.sin(u * math.tau + a0)))
                fq.scale = (env, env, 1.0)
        return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)

    if mode == "shatter":
        # Boss death golden-prismatic supernova + 8 radial cathedral fracture beams + painted stained-glass crystal shards!
        nova_mat, nova_op = make_sprite_cell_mat("Supernova", "tex_crystal_facet", 4, 0,
                                                 (0.85, 0.55, 0.10), tint, (1.0, 1.0, 0.94), emit_strength=2.7, opacity=0.98)
        nova = create_uv_quad("Nova", 3.8, 3.8, (0, -0.12, 1.25), (18, 0, 0), nova_mat)

        # 8 dramatic radial golden-rainbow fracture light rays bursting out of boss!
        beam_mat, _, beam_op = make_painterly_mat("ShatterBeams", "tex_aurora_prism", tint=tint,
                                                  emit_strength=1.55, opacity=0.95, sub_rect=(0.0, 0.28, 1.0, 0.44),
                                                  edge_fade_u=True, edge_fade_v=True, tint_mix=0.58, alpha_gamma=0.62)
        beams = []
        for k in range(8):
            a = k * math.tau / 8.0 + 0.2
            pts = [Vector((0.15 * math.cos(a), -0.05, 1.25 + 0.15 * math.sin(a))),
                   Vector((1.35 * math.cos(a), -0.05, 1.25 + 1.35 * math.sin(a))),
                   Vector((2.75 * math.cos(a), -0.05, 1.25 + 2.75 * math.sin(a)))]
            beams.append(create_uv_ribbon(f"Beam_{k}", pts, [0.18, 0.58, 0.08], beam_mat))

        # Painted iridescent prism shards from tex_crystal_facet!
        sh_mats = [make_sprite_cell_mat(f"BShard_{c}", "tex_crystal_facet", c, 0, None, None, None, emit_strength=2.25, opacity=0.96)
                   for c in (0, 1, 2)]
        shards = []
        for k in range(18):
            ang = k * math.tau / 18.0 + rng.uniform(-0.15, 0.15)
            el = rng.uniform(-0.35, 0.85)
            sz = rng.uniform(0.34, 0.64)
            sm, _ = sh_mats[k % len(sh_mats)]
            so = create_uv_quad(f"BossShard_{k}", sz, sz * 1.15, (0, 0, 1.15), (18, 0, math.degrees(ang)), sm)
            shards.append((so, ang, el, rng.uniform(1.4, 2.9)))

        def update(u, f):
            ne = math.exp(-((u - 0.28) / 0.18) ** 2)
            nova.scale = (0.35 + 1.35 * ne, 0.35 + 1.35 * ne, 1.0)
            nova.rotation_euler = Euler((math.radians(18), 0, u * 0.9), 'XYZ')
            nova_op.default_value = min(1.0, ne * 1.2)

            be = smoothstep(0.06, 0.28, u) * (1.0 - smoothstep(0.55, 0.92, u))
            beam_op.default_value = 0.96 * be
            for b in beams:
                b.scale = (0.4 + 0.95 * smoothstep(0.06, 0.45, u), 1.0, 0.4 + 0.95 * smoothstep(0.06, 0.45, u))

            se = smoothstep(0.08, 0.24, u) * (1.0 - smoothstep(0.72, 1.0, u))
            for _, sop in sh_mats: sop.default_value = 0.96 * se
            for so, ang, el, spd in shards:
                r = 0.18 + max(0.0, u - 0.08) * spd
                so.location = Vector((r * math.cos(ang), r * math.sin(ang) * 0.5, 1.15 + r * math.sin(el)))
                so.rotation_euler = Euler((math.radians(18), 0, ang + u * 2.5), 'XYZ')
                so.scale = (se, se, 1.0)
        return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)

    if mode == "dissolve":
        m_mat, m_op = make_sprite_cell_mat("SoulStar", "tex_crystal_facet", 4, 0,
                                           (tint[0]*0.35, tint[1]*0.35, tint[2]*0.35), tint, tint2, emit_strength=2.2, opacity=0.96)
        motes = []
        for k in range(22):
            ox = rng.uniform(-0.78, 0.78); oy = rng.uniform(-0.30, 0.30); oz = rng.uniform(0.08, 1.20)
            sz = rng.uniform(0.24, 0.46)
            mo = create_uv_quad(f"Mote_{k}", sz, sz, (ox, oy, oz), (18, 0, 0), m_mat)
            motes.append((mo, ox, oy, oz, rng.uniform(0.85, 1.95), rng.uniform(0.0, 0.28)))

        def update(u, f):
            m_op.default_value = 0.96 * (1.0 - smoothstep(0.72, 1.0, u))
            for mo, ox, oy, oz, rise, d0 in motes:
                mu = max(0.0, (u - d0) / max(0.1, 1.0 - d0))
                sc = smoothstep(0.0, 0.18, mu) * (1.0 - smoothstep(0.68, 1.0, mu))
                mo.location = Vector((ox + math.sin(mu * 6.0 + ox * 5) * 0.16, oy, oz + mu * rise))
                mo.scale = (sc, sc, 1.0)
        return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)

    # mode == "dust" -> Hand-painted anime dust/smoke bomb puffs!
    dust_cells = [(0, 0), (1, 0), (2, 0), (0, 1)]
    d_dark = cfg.get("smoke_dark", (0.34, 0.28, 0.22))
    d_mid = cfg.get("smoke_mid", (0.68, 0.60, 0.48))
    d_mats = [make_sprite_cell_mat(f"DustSpr_{idx}", "tex_cel_smoke_cloud", c, r,
                                   d_dark, d_mid, tint, emit_strength=1.22, opacity=0.90)
              for idx, (c, r) in enumerate(dust_cells)]
    clouds = []
    for k in range(cfg.get("cloud_count", 9)):
        a = k * math.tau / cfg.get("cloud_count", 9) + rng.uniform(-0.2, 0.2)
        r = cfg["r_base"] * rng.uniform(0.25, 0.92)
        sz = rng.uniform(0.75, 1.35) * cfg.get("cloud_scale", 1.0)
        dm, _ = d_mats[k % len(d_mats)]
        clouds.append((create_uv_quad(f"Dust_{k}", sz, sz, (r * math.cos(a), r * math.sin(a), 0.35), (18, 0, rng.uniform(-20, 20)), dm),
                       a, r, rng.uniform(0.35, 1.1)))

    def update(u, f):
        env = smoothstep(0.0, 0.16, u) * (1.0 - smoothstep(0.58, 1.0, u))
        for _, sop in d_mats: sop.default_value = 0.90 * env
        for co, a0, r0, rise in clouds:
            r = r0 * (0.35 + 1.05 * smoothstep(0.0, 0.65, u))
            co.location = Vector((r * math.cos(a0), r * math.sin(a0) * 0.65, 0.25 + u * rise))
            sc = smoothstep(0.0, 0.20, u) * (1.0 - 0.35 * smoothstep(0.65, 1.0, u))
            co.scale = (sc, sc, 1.0)
    return render_passes(scene, cfg["key"], frames, cfg["has_back"], update)


# ===========================================================================
# COMPLETE 50-VFX MASTER SPECIFICATION TABLE (1:1 MATCHED TO NANO BANANA 3)
# ===========================================================================
def build_all50_specs():
    return [
        # ---- Ultimates (5) ----
        dict(key="rainbow_nova", arch="cathedral", cathedral_style="aurora", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.2, look_z=1.55,
             has_back=True, is_rainbow=True, tint=(1.0, 0.72, 0.92), tint2=(0.45, 0.92, 1.0),
             r_base=1.18, r_waist=0.82, r_top=1.58, z_max=3.45, ribbons=6, rib_w=0.92, crystals=14, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.85, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.55, anchorMode="feet",
             lightColor=[1.0, 0.75, 0.95], lightIntensity=14.5, lightRange=11.0, lightCurve="RainbowCycle",
             arenaDimAmount=0.68, targetRimIntensity=2.1, targetRimRadius=6.0, skyFlashIntensity=1.2,
             hdrGlowBoost=2.3, hitTime=0.38, sparkCount=38, sparkShape="Circle", particleStyle="prism7",
             floorDecal="floor_rune_celestial", floorScale=3.2, floorSpinSpeed=34.0, floorIntensity=1.75, floorColor=[1.0, 0.88, 0.72],
             glowThresh=194, glowGain=0.40, chromaKeep=0.65, seed=101),

        dict(key="earth_light", arch="cathedral", cathedral_style="sunpillar", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.2, look_z=1.55,
             has_back=True, is_rainbow=False, tint=(1.0, 0.82, 0.24), tint2=(0.34, 0.96, 0.58),
             r_base=1.15, r_waist=0.78, r_top=1.62, z_max=3.55, ribbons=4, rib_w=0.84, crystals=10, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.80, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.55, anchorMode="feet",
             lightColor=[1.0, 0.84, 0.34], lightIntensity=14.0, lightRange=11.0, lightCurve="ImpactSpike",
             arenaDimAmount=0.66, targetRimIntensity=2.0, targetRimRadius=6.0, skyFlashIntensity=1.2,
             hdrGlowBoost=2.25, hitTime=0.34, sparkCount=34, sparkShape="Circle", particleStyle="crystal",
             floorDecal="floor_rune_celestial", floorScale=3.1, floorSpinSpeed=24.0, floorIntensity=1.75, floorColor=[1.0, 0.84, 0.34],
             glowThresh=194, glowGain=0.40, chromaKeep=0.62, seed=102),

        dict(key="holy", arch="cathedral", cathedral_style="angel", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.0, look_z=1.50,
             has_back=True, is_rainbow=False, tint=(1.0, 0.90, 0.52), tint2=(0.75, 0.94, 1.0),
             r_base=1.08, r_waist=0.72, r_top=1.48, z_max=3.50, ribbons=4, rib_w=0.88, crystals=12, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.65, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[1.0, 0.92, 0.66], lightIntensity=12.5, lightRange=10.0, lightCurve="SustainedAura",
             arenaDimAmount=0.58, targetRimIntensity=1.9, targetRimRadius=5.6, skyFlashIntensity=0.8,
             hdrGlowBoost=2.15, hitTime=0.32, sparkCount=30, sparkShape="Circle", particleStyle="feather",
             floorDecal="floor_rune_celestial", floorScale=2.9, floorSpinSpeed=26.0, floorIntensity=1.65, floorColor=[1.0, 0.90, 0.56],
             glowThresh=196, glowGain=0.36, chromaKeep=0.58, seed=103),

        dict(key="dark", arch="wind_thunder_dark", mode="dark", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.2, look_z=1.50,
             has_back=True, tint=(0.74, 0.20, 1.0), tint2=(1.0, 0.16, 0.52),
             r_base=1.18, z_max=3.45, bolt_count=2, bolt_w=2.15, swirls=5, rib_w=0.78, cloud_count=8,
             smoke_dark=(0.04, 0.01, 0.10), smoke_mid=(0.24, 0.06, 0.44),
             pivotX=0.5, pivotY=0.82, worldHeight=3.75, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.55, anchorMode="feet",
             lightColor=[0.74, 0.22, 1.0], lightIntensity=14.0, lightRange=10.5, lightCurve="ImpactSpike",
             arenaDimAmount=0.74, targetRimIntensity=2.1, targetRimRadius=5.8, skyFlashIntensity=0.9,
             hdrGlowBoost=2.3, hitTime=0.36, sparkCount=34, sparkShape="Sphere", particleStyle="soul",
             floorDecal="floor_rune_abyss", floorScale=3.1, floorSpinSpeed=-36.0, floorIntensity=1.75, floorColor=[0.84, 0.22, 1.0],
             glowThresh=188, glowGain=0.46, chromaKeep=0.60, seed=104),

        dict(key="meteor", arch="fire", mode="meteor", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.4, look_z=1.65,
             has_back=True, tint=(1.0, 0.48, 0.12), tint_mix=0.22,
             r_base=1.35, r_waist=0.95, r_top=1.75, z_max=3.50, flame_ribbons=4, cloud_count=11, cloud_scale=1.08,
             smoke_dark=(0.10, 0.06, 0.14), smoke_mid=(0.42, 0.16, 0.16), smoke_rim=(1.0, 0.56, 0.12),
             pivotX=0.5, pivotY=0.82, worldHeight=3.95, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.55, anchorMode="feet",
             lightColor=[1.0, 0.46, 0.12], lightIntensity=16.5, lightRange=12.0, lightCurve="MeteorDescent",
             arenaDimAmount=0.72, targetRimIntensity=2.2, targetRimRadius=6.2, skyFlashIntensity=1.8,
             hdrGlowBoost=2.4, hitTime=0.42, sparkCount=42, sparkShape="Sphere", particleStyle="smoke",
             floorDecal="floor_cracks_magma", floorScale=3.3, floorSpinSpeed=0.0, floorIntensity=1.85, floorColor=[1.0, 0.48, 0.12],
             glowThresh=180, glowGain=0.58, chromaKeep=0.40, seed=105),

        # ---- A_Melee (5) ----
        dict(key="hit_spark", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=2.8, look_z=0.0, has_back=False,
             star_tint=(1.0, 0.48, 0.14), star_sz=1.45, shards=8, peak_u=0.22,
             arcs=[
                 dict(rad=0.95, a0=145, a1=-25, width=0.38, tint=(1.0, 0.40, 0.10), cz=0.26, t0=0.0, t1=0.75, tint_mix=0.94),
                 dict(rad=1.02, a0=148, a1=-28, width=0.42, tint=(1.0, 0.72, 0.18), cz=0.00, t0=0.05, t1=0.80, tint_mix=0.94),
                 dict(rad=0.92, a0=140, a1=-30, width=0.36, tint=(1.0, 0.28, 0.08), cz=-0.26, t0=0.10, t1=0.85, tint_mix=0.94),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.05, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.40, anchorMode="center",
             lightColor=[1.0, 0.46, 0.14], lightIntensity=8.0, lightRange=6.0, lightCurve="ImpactSpike",
             targetRimIntensity=1.3, sparkCount=14, sparkShape="Sphere", particleStyle="ember", hdrGlowBoost=2.3, hitTime=0.08, seed=201),

        dict(key="slash", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=2.9, look_z=0.0, has_back=False,
             star_tint=(0.62, 0.94, 1.0), star_sz=1.55, shards=8, peak_u=0.24,
             arcs=[dict(rad=1.08, a0=155, a1=-35, width=0.64, tint=(0.45, 0.88, 1.0), cz=0.05, t0=0.0, t1=0.82, tint_mix=0.40)],
             pivotX=0.5, pivotY=0.5, worldHeight=2.15, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.40, anchorMode="center",
             lightColor=[0.52, 0.88, 1.0], lightIntensity=8.5, lightRange=6.2, lightCurve="ImpactSpike",
             targetRimIntensity=1.35, sparkCount=14, sparkShape="Sphere", particleStyle="star4", hdrGlowBoost=2.35, hitTime=0.08, seed=202),

        dict(key="crit_slash", arch="slash", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.3, look_z=0.0, has_back=False,
             star_tint=(1.0, 0.84, 0.24), star_sz=2.15, shards=12, peak_u=0.26,
             arcs=[
                 dict(rad=1.22, a0=155, a1=-35, width=0.68, tint=(1.0, 0.26, 0.12), cz=0.05, t0=0.0, t1=0.80, tint_mix=0.94),
                 dict(rad=1.22, a0=25, a1=215, width=0.66, tint=(1.0, 0.84, 0.20), cz=-0.05, t0=0.08, t1=0.86, tint_mix=0.94),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.55, targetFitStrength=0.55, minFitScale=0.85, maxFitScale=1.50, anchorMode="center",
             lightColor=[1.0, 0.72, 0.22], lightIntensity=12.5, lightRange=8.2, lightCurve="ImpactSpike",
             arenaDimAmount=0.28, targetRimIntensity=1.85, skyFlashIntensity=0.9,
             sparkCount=24, sparkShape="Sphere", particleStyle="star4", hdrGlowBoost=2.5, hitTime=0.10, seed=203),

        dict(key="double_slash", arch="slash", frames=14, cols=7, rows=2, fps=22, tw=112, th=112, ortho=3.2, look_z=0.0, has_back=False,
             star_tint=(0.30, 1.0, 0.82), star_sz=1.75, shards=10, peak_u=0.30,
             arcs=[
                 dict(rad=1.14, a0=165, a1=-25, width=0.58, tint=(0.20, 0.96, 0.82), cz=0.18, t0=0.0, t1=0.62, tint_mix=0.88),
                 dict(rad=1.18, a0=-20, a1=170, width=0.60, tint=(0.42, 0.92, 1.0), cz=-0.16, t0=0.22, t1=0.88, tint_mix=0.82),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.35, targetFitStrength=0.55, minFitScale=0.85, maxFitScale=1.45, anchorMode="center",
             lightColor=[0.32, 0.96, 0.84], lightIntensity=10.0, lightRange=7.0, lightCurve="ImpactSpike",
             targetRimIntensity=1.5, sparkCount=18, sparkShape="Sphere", particleStyle="wind", hdrGlowBoost=2.4, hitTime=0.12, seed=204),

        dict(key="thunder_slash", arch="slash", frames=16, cols=4, rows=4, fps=20, tw=128, th=128, ortho=3.6, look_z=0.25, has_back=False,
             star_tint=(0.55, 0.90, 1.0), star_sz=2.20, shards=12, peak_u=0.24, with_lightning=True,
             arcs=[
                 dict(rad=1.28, a0=155, a1=-35, width=0.72, tint=(0.35, 0.84, 1.0), cz=0.12, t0=0.0, t1=0.84, tint_mix=0.45),
                 dict(rad=1.18, a0=162, a1=-25, width=0.48, tint=(1.0, 0.94, 0.40), cz=-0.08, t0=0.10, t1=0.86, tint_mix=0.92),
             ],
             pivotX=0.5, pivotY=0.58, worldHeight=2.95, targetFitStrength=0.50, minFitScale=0.85, maxFitScale=1.50, anchorMode="center",
             lightColor=[0.48, 0.86, 1.0], lightIntensity=13.5, lightRange=9.0, lightCurve="TripleStrobe",
             arenaDimAmount=0.38, targetRimIntensity=1.95, skyFlashIntensity=1.4,
             floorDecal="floor_cracks_shock", floorScale=2.4, floorIntensity=1.65, floorColor=[0.48, 0.88, 1.0],
             sparkCount=26, sparkShape="Sphere", particleStyle="lightning", hdrGlowBoost=2.5, hitTime=0.12, seed=205),

        # ---- B_FireExplosion (6) ----
        dict(key="fire_ball", arch="fire", mode="fireball", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.2, look_z=0.95,
             has_back=False, tint=(1.0, 0.48, 0.12), tint_mix=0.20, r_base=0.78, r_waist=0.62, r_top=0.92, z_max=1.85,
             flame_ribbons=2, cloud_count=6, cloud_scale=0.72,
             pivotX=0.5, pivotY=0.78, worldHeight=2.45, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.40, anchorMode="feet",
             lightColor=[1.0, 0.48, 0.12], lightIntensity=10.5, lightRange=7.4, lightCurve="ImpactSpike",
             targetRimIntensity=1.55, floorDecal="floor_cracks_magma", floorScale=1.75, floorIntensity=1.45,
             sparkCount=18, sparkShape="Sphere", particleStyle="ember", hdrGlowBoost=2.35, hitTime=0.18, seed=301),

        dict(key="fire_ring", arch="fire", mode="ring", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.5, look_z=1.10,
             has_back=True, tint=(1.0, 0.46, 0.12), tint_mix=0.20, r_base=1.18, r_waist=1.05, r_top=1.22, z_max=2.15,
             flame_ribbons=4, cloud_count=8, cloud_scale=0.80,
             pivotX=0.5, pivotY=0.80, worldHeight=2.75, targetFitStrength=0.52, minFitScale=0.85, maxFitScale=1.45, anchorMode="feet",
             lightColor=[1.0, 0.46, 0.12], lightIntensity=11.5, lightRange=8.2, lightCurve="ImpactSpike",
             arenaDimAmount=0.22, targetRimIntensity=1.65, floorDecal="floor_cracks_magma", floorScale=2.35, floorIntensity=1.55,
             sparkCount=22, sparkShape="Circle", particleStyle="ember", hdrGlowBoost=2.35, hitTime=0.22, seed=302),

        dict(key="fire_pillar", arch="fire", mode="pillar", frames=18, cols=6, rows=3, fps=18, tw=128, th=128, ortho=4.0, look_z=1.55,
             has_back=True, tint=(1.0, 0.45, 0.10), tint_mix=0.18, r_base=1.05, r_waist=0.82, r_top=1.42, z_max=3.55,
             flame_ribbons=5, cloud_count=9, cloud_scale=0.92,
             pivotX=0.5, pivotY=0.82, worldHeight=3.55, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[1.0, 0.44, 0.10], lightIntensity=13.5, lightRange=9.5, lightCurve="ImpactSpike",
             arenaDimAmount=0.42, targetRimIntensity=1.85, skyFlashIntensity=0.8,
             floorDecal="floor_cracks_magma", floorScale=2.75, floorIntensity=1.70,
             sparkCount=30, sparkShape="Circle", particleStyle="smoke", hdrGlowBoost=2.4, hitTime=0.24, seed=303),

        dict(key="dark_fire", arch="fire", mode="pillar", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.0, look_z=1.50,
             has_back=True, tint=(0.88, 0.18, 0.96), tint_mix=0.82, r_base=1.18, r_waist=0.88, r_top=1.48, z_max=3.40,
             flame_ribbons=5, cloud_count=9, cloud_scale=0.96,
             smoke_dark=(0.06, 0.02, 0.12), smoke_mid=(0.30, 0.06, 0.36), smoke_rim=(0.96, 0.22, 0.88),
             pivotX=0.5, pivotY=0.82, worldHeight=3.45, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[0.86, 0.20, 0.96], lightIntensity=13.5, lightRange=9.5, lightCurve="ImpactSpike",
             arenaDimAmount=0.52, targetRimIntensity=1.95, skyFlashIntensity=0.8,
             floorDecal="floor_rune_abyss", floorScale=2.85, floorSpinSpeed=-24.0, floorIntensity=1.65, floorColor=[0.88, 0.22, 0.96],
             sparkCount=28, sparkShape="Circle", particleStyle="smoke", hdrGlowBoost=2.35, hitTime=0.26, seed=304),

        dict(key="explosion", arch="fire", mode="blast", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.6, look_z=1.15,
             has_back=True, tint=(1.0, 0.50, 0.14), tint_mix=0.22, r_base=1.15, r_waist=1.22, r_top=1.05, z_max=2.45,
             flame_ribbons=3, cloud_count=10, cloud_scale=0.92,
             pivotX=0.5, pivotY=0.80, worldHeight=2.85, targetFitStrength=0.52, minFitScale=0.85, maxFitScale=1.45, anchorMode="feet",
             lightColor=[1.0, 0.50, 0.14], lightIntensity=12.5, lightRange=8.8, lightCurve="ImpactSpike",
             arenaDimAmount=0.36, targetRimIntensity=1.75, skyFlashIntensity=0.8,
             floorDecal="floor_cracks_magma", floorScale=2.55, floorIntensity=1.65,
             sparkCount=24, sparkShape="Sphere", particleStyle="smoke", hdrGlowBoost=2.4, hitTime=0.16, seed=305),

        dict(key="mega_explosion", arch="fire", mode="blast", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.3, look_z=1.55,
             has_back=True, tint=(1.0, 0.54, 0.14), tint_mix=0.20, r_base=1.42, r_waist=1.35, r_top=1.72, z_max=3.55,
             flame_ribbons=5, cloud_count=12, cloud_scale=1.15,
             pivotX=0.5, pivotY=0.82, worldHeight=3.85, targetFitStrength=0.45, minFitScale=0.88, maxFitScale=1.55, anchorMode="feet",
             lightColor=[1.0, 0.54, 0.14], lightIntensity=16.5, lightRange=12.0, lightCurve="ImpactSpike",
             arenaDimAmount=0.68, targetRimIntensity=2.2, targetRimRadius=6.2, skyFlashIntensity=1.9,
             floorDecal="floor_cracks_magma", floorScale=3.35, floorIntensity=1.85,
             sparkCount=40, sparkShape="Sphere", particleStyle="smoke", hdrGlowBoost=2.45, hitTime=0.18, seed=306),

        # ---- C_WindThunder (5) ----
        dict(key="wind_cutter", arch="wind_thunder_dark", mode="storm", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.2, look_z=1.0,
             has_back=True, tint=(0.24, 0.98, 0.74), tint2=(0.72, 1.0, 0.90), r_base=0.85, z_max=2.15, swirls=3, cloud_count=3,
             smoke_dark=(0.06, 0.22, 0.18), smoke_mid=(0.18, 0.62, 0.48),
             pivotX=0.5, pivotY=0.78, worldHeight=2.45, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.40, anchorMode="feet",
             lightColor=[0.30, 0.96, 0.80], lightIntensity=9.0, lightRange=6.8, lightCurve="Bell",
             targetRimIntensity=1.35, floorDecal="floor_cracks_shock", floorScale=1.9, floorSpinSpeed=58.0, floorIntensity=1.40, floorColor=[0.30, 0.96, 0.78],
             sparkCount=16, sparkShape="Circle", particleStyle="wind", hdrGlowBoost=2.25, hitTime=0.14, seed=401),

        dict(key="storm", arch="wind_thunder_dark", mode="storm", frames=18, cols=6, rows=3, fps=18, tw=128, th=128, ortho=4.0, look_z=1.50,
             has_back=True, tint=(0.24, 0.98, 0.68), tint2=(0.68, 1.0, 0.88), r_base=1.15, z_max=3.45, swirls=6, cloud_count=7,
             smoke_dark=(0.06, 0.24, 0.20), smoke_mid=(0.18, 0.58, 0.46),
             pivotX=0.5, pivotY=0.82, worldHeight=3.45, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[0.30, 0.96, 0.68], lightIntensity=12.0, lightRange=9.0, lightCurve="SustainedAura",
             arenaDimAmount=0.38, targetRimIntensity=1.70, floorDecal="floor_cracks_shock", floorScale=2.85, floorSpinSpeed=68.0, floorIntensity=1.55, floorColor=[0.32, 0.96, 0.70],
             sparkCount=28, sparkShape="Circle", particleStyle="wind", hdrGlowBoost=2.25, hitTime=0.22, seed=402),

        dict(key="dark_storm", arch="wind_thunder_dark", mode="dark", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.0, look_z=1.50,
             has_back=True, tint=(0.66, 0.20, 1.0), tint2=(0.98, 0.22, 0.62), r_base=1.18, z_max=3.45, bolt_count=2, swirls=6, cloud_count=8,
             pivotX=0.5, pivotY=0.82, worldHeight=3.55, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[0.66, 0.22, 1.0], lightIntensity=13.5, lightRange=9.5, lightCurve="TripleStrobe",
             arenaDimAmount=0.56, targetRimIntensity=1.95, skyFlashIntensity=1.0,
             floorDecal="floor_rune_abyss", floorScale=2.95, floorSpinSpeed=-72.0, floorIntensity=1.65, floorColor=[0.74, 0.24, 1.0],
             sparkCount=30, sparkShape="Circle", particleStyle="wind", hdrGlowBoost=2.3, hitTime=0.22, seed=403),

        dict(key="thunder_bolt", arch="wind_thunder_dark", mode="thunder", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.6, look_z=1.45,
             has_back=False, tint=(0.48, 0.88, 1.0), tint2=(0.85, 0.96, 1.0), r_base=0.72, z_max=3.45, bolt_count=1, bolt_w=2.15, swirls=2, cloud_count=0,
             pivotX=0.5, pivotY=0.82, worldHeight=3.20, targetFitStrength=0.48, minFitScale=0.82, maxFitScale=1.42, anchorMode="feet",
             lightColor=[0.48, 0.86, 1.0], lightIntensity=12.5, lightRange=8.5, lightCurve="TripleStrobe",
             targetRimIntensity=1.75, skyFlashIntensity=0.9, floorDecal="floor_cracks_shock", floorScale=2.0, floorIntensity=1.65, floorColor=[0.48, 0.88, 1.0],
             sparkCount=20, sparkShape="Sphere", particleStyle="lightning", hdrGlowBoost=2.45, hitTime=0.14, seed=404),

        dict(key="thunder", arch="wind_thunder_dark", mode="thunder", frames=18, cols=6, rows=3, fps=18, tw=128, th=128, ortho=4.2, look_z=1.60,
             has_back=True, tint=(0.44, 0.86, 1.0), tint2=(0.94, 0.96, 0.55), r_base=1.18, z_max=3.85, bolt_count=3, bolt_w=2.35, swirls=3, cloud_count=0,
             pivotX=0.5, pivotY=0.82, worldHeight=3.75, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.52, anchorMode="feet",
             lightColor=[0.48, 0.88, 1.0], lightIntensity=15.5, lightRange=11.0, lightCurve="TripleStrobe",
             arenaDimAmount=0.50, targetRimIntensity=2.05, skyFlashIntensity=1.7,
             floorDecal="floor_cracks_shock", floorScale=2.95, floorIntensity=1.80, floorColor=[0.52, 0.90, 1.0],
             sparkCount=34, sparkShape="Sphere", particleStyle="lightning", hdrGlowBoost=2.5, hitTime=0.16, seed=405),

        # ---- D_Support (5) ----
        dict(key="heal", arch="cathedral", cathedral_style="support", frames=16, cols=4, rows=4, fps=16, tw=112, th=112, ortho=3.5, look_z=1.25,
             has_back=True, tint=(0.28, 0.98, 0.60), tint2=(1.0, 0.92, 0.52),
             r_base=0.92, r_waist=0.72, r_top=1.12, z_max=2.75, ribbons=4, rib_w=0.68, crystals=8, crys_scale=0.8,
             pivotX=0.5, pivotY=0.82, worldHeight=2.85, targetFitStrength=0.52, minFitScale=0.82, maxFitScale=1.42, anchorMode="feet",
             lightColor=[0.32, 0.96, 0.64], lightIntensity=10.5, lightRange=7.8, lightCurve="SustainedAura",
             targetRimIntensity=1.55, floorDecal="floor_rune_nature", floorScale=2.25, floorSpinSpeed=26.0, floorIntensity=1.55, floorColor=[0.34, 0.98, 0.66],
             sparkCount=20, sparkShape="Circle", particleStyle="feather", hdrGlowBoost=2.1, hitTime=0.22, glowThresh=196, glowGain=0.38, seed=501),

        dict(key="heal_all", arch="cathedral", cathedral_style="angel", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=3.9, look_z=1.40,
             has_back=True, tint=(0.36, 1.0, 0.70), tint2=(1.0, 0.92, 0.50),
             r_base=1.14, r_waist=0.86, r_top=1.42, z_max=3.20, ribbons=4, rib_w=0.82, crystals=12, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.35, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[0.44, 1.0, 0.76], lightIntensity=12.0, lightRange=9.5, lightCurve="SustainedAura",
             arenaDimAmount=0.22, targetRimIntensity=1.70, floorDecal="floor_rune_nature", floorScale=2.85, floorSpinSpeed=28.0, floorIntensity=1.65, floorColor=[0.44, 1.0, 0.74],
             sparkCount=28, sparkShape="Circle", particleStyle="feather", hdrGlowBoost=2.15, hitTime=0.24, glowThresh=196, glowGain=0.38, seed=502),

        dict(key="mp_restore", arch="cathedral", cathedral_style="support", frames=16, cols=4, rows=4, fps=16, tw=112, th=112, ortho=3.5, look_z=1.25,
             has_back=True, tint=(0.24, 0.68, 1.0), tint2=(0.68, 0.94, 1.0),
             r_base=0.90, r_waist=0.68, r_top=1.10, z_max=2.75, ribbons=4, rib_w=0.68, crystals=10, crys_scale=0.85,
             pivotX=0.5, pivotY=0.82, worldHeight=2.85, targetFitStrength=0.52, minFitScale=0.82, maxFitScale=1.42, anchorMode="feet",
             lightColor=[0.28, 0.66, 1.0], lightIntensity=10.5, lightRange=7.8, lightCurve="SustainedAura",
             targetRimIntensity=1.55, floorDecal="floor_rune_arcane", floorScale=2.25, floorSpinSpeed=34.0, floorIntensity=1.55, floorColor=[0.32, 0.72, 1.0],
             sparkCount=22, sparkShape="Circle", particleStyle="crystal", hdrGlowBoost=2.15, hitTime=0.22, glowThresh=196, glowGain=0.38, seed=503),

        dict(key="buff_atk", arch="fire", mode="pillar", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.5, look_z=1.25,
             has_back=True, tint=(1.0, 0.36, 0.14), tint_mix=0.22, r_base=0.95, r_waist=0.78, r_top=1.18, z_max=2.65,
             flame_ribbons=4, cloud_count=4, cloud_scale=0.62,
             pivotX=0.5, pivotY=0.82, worldHeight=2.85, targetFitStrength=0.52, minFitScale=0.82, maxFitScale=1.42, anchorMode="feet",
             lightColor=[1.0, 0.38, 0.14], lightIntensity=11.0, lightRange=8.0, lightCurve="ImpactSpike",
             targetRimIntensity=1.70, floorDecal="floor_cracks_magma", floorScale=2.15, floorIntensity=1.50, floorColor=[1.0, 0.44, 0.14],
             sparkCount=22, sparkShape="Circle", particleStyle="ember", hdrGlowBoost=2.3, hitTime=0.18, seed=504),

        dict(key="defend", arch="shield_shatter_dust", mode="shield", frames=16, cols=4, rows=4, fps=16, tw=112, th=112, ortho=3.3, look_z=1.05,
             has_back=True, tint=(0.30, 0.78, 1.0), tint2=(0.82, 0.96, 1.0), r_base=0.98, z_max=2.25, facets=6,
             pivotX=0.5, pivotY=0.80, worldHeight=2.55, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.40, anchorMode="feet",
             lightColor=[0.36, 0.80, 1.0], lightIntensity=9.5, lightRange=7.2, lightCurve="SustainedAura",
             targetRimIntensity=1.50, floorDecal="floor_rune_arcane", floorScale=2.10, floorSpinSpeed=20.0, floorIntensity=1.50, floorColor=[0.36, 0.82, 1.0],
             sparkCount=16, sparkShape="Circle", particleStyle="crystal", hdrGlowBoost=2.1, hitTime=0.18, glowThresh=198, glowGain=0.36, seed=505),

        # ---- E_HeroMonsterAttacks (5) ----
        dict(key="heavy_cleave", arch="slash", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.4, look_z=0.0, has_back=False,
             star_tint=(1.0, 0.68, 0.18), star_sz=2.05, shards=12, peak_u=0.26,
             arcs=[
                 dict(rad=1.24, a0=115, a1=-75, width=0.86, tint=(1.0, 0.40, 0.08), cz=0.05, t0=0.0, t1=0.82, tint_mix=0.94),
                 dict(rad=1.08, a0=110, a1=-70, width=0.48, tint=(1.0, 0.92, 0.40), cz=0.0, t0=0.04, t1=0.78, tint_mix=0.94),
             ],
             pivotX=0.5, pivotY=0.52, worldHeight=2.65, targetFitStrength=0.52, minFitScale=0.85, maxFitScale=1.48, anchorMode="center",
             lightColor=[1.0, 0.58, 0.16], lightIntensity=11.5, lightRange=7.8, lightCurve="ImpactSpike",
             arenaDimAmount=0.18, targetRimIntensity=1.70, floorDecal="floor_cracks_magma", floorScale=2.05, floorIntensity=1.55,
             sparkCount=22, sparkShape="Sphere", particleStyle="ember", hdrGlowBoost=2.4, hitTime=0.10, seed=601),

        dict(key="staff_bolt", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=3.0, look_z=0.0, has_back=False,
             star_tint=(0.45, 0.84, 1.0), star_sz=1.95, shards=10, peak_u=0.22,
             arcs=[
                 dict(rad=0.92, a0=0, a1=260, width=0.56, tint=(0.35, 0.78, 1.0), cz=0.0, t0=0.0, t1=0.80, tex="tex_aurora_prism", tint_mix=0.45),
                 dict(rad=0.72, a0=180, a1=420, width=0.46, tint=(1.0, 0.88, 0.45), cz=0.0, t0=0.06, t1=0.84, tex="tex_aurora_prism", tint_mix=0.65),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.15, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.40, anchorMode="center",
             lightColor=[0.42, 0.78, 1.0], lightIntensity=9.5, lightRange=6.8, lightCurve="ImpactSpike",
             targetRimIntensity=1.50, sparkCount=18, sparkShape="Sphere", particleStyle="star4", hdrGlowBoost=2.35, hitTime=0.08, seed=602),

        dict(key="elf_arrow", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=3.0, look_z=0.0, has_back=False,
             star_tint=(0.24, 1.0, 0.64), star_sz=1.90, shards=10, peak_u=0.20,
             arcs=[
                 dict(rad=1.18, a0=195, a1=15, width=0.54, tint=(0.18, 1.0, 0.62), cz=0.0, t0=0.0, t1=0.78, y_squash=0.34, tint_mix=0.96),
                 dict(rad=0.94, a0=150, a1=-30, width=0.42, tint=(0.82, 1.0, 0.48), cz=0.0, t0=0.05, t1=0.82, tint_mix=0.96),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.15, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.40, anchorMode="center",
             lightColor=[0.32, 1.0, 0.72], lightIntensity=9.5, lightRange=6.8, lightCurve="ImpactSpike",
             targetRimIntensity=1.45, sparkCount=18, sparkShape="Sphere", particleStyle="wind", hdrGlowBoost=2.35, hitTime=0.08, seed=603),

        dict(key="monster_ranged_bolt", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=3.0, look_z=0.0, has_back=False,
             star_tint=(0.88, 0.22, 1.0), star_sz=1.80, shards=10, peak_u=0.22,
             arcs=[
                 dict(rad=0.98, a0=170, a1=-20, width=0.52, tint=(0.78, 0.18, 0.98), cz=0.05, t0=0.0, t1=0.80, tint_mix=0.96),
                 dict(rad=0.88, a0=-25, a1=165, width=0.44, tint=(1.0, 0.22, 0.45), cz=-0.05, t0=0.06, t1=0.84, tint_mix=0.96),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.10, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.40, anchorMode="center",
             lightColor=[0.84, 0.22, 0.98], lightIntensity=9.0, lightRange=6.5, lightCurve="ImpactSpike",
             targetRimIntensity=1.45, sparkCount=16, sparkShape="Sphere", particleStyle="soul", hdrGlowBoost=2.35, hitTime=0.08, seed=604),

        dict(key="cast_sigil", arch="cathedral", cathedral_style="support", frames=14, cols=7, rows=2, fps=16, tw=112, th=112, ortho=3.3, look_z=1.10,
             has_back=True, tint=(0.38, 0.84, 1.0), tint2=(1.0, 0.90, 0.55),
             r_base=0.95, r_waist=0.82, r_top=1.05, z_max=2.15, ribbons=4, rib_w=0.62, crystals=6, crys_scale=0.65, curtain_op=0.45, inner_op=0.35,
             pivotX=0.5, pivotY=0.82, worldHeight=2.45, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.35, anchorMode="feet",
             lightColor=[0.42, 0.86, 1.0], lightIntensity=9.0, lightRange=7.0, lightCurve="SustainedAura",
             targetRimIntensity=1.40, floorDecal="floor_rune_arcane", floorScale=2.30, floorSpinSpeed=46.0, floorIntensity=1.70, floorColor=[0.42, 0.86, 1.0],
             sparkCount=18, sparkShape="Circle", particleStyle="star4", hdrGlowBoost=2.1, hitTime=0.18, glowThresh=196, glowGain=0.38, seed=605),

        # ---- F_TieredAndSpecials (7) ----
        dict(key="explosion_lv1", arch="fire", mode="blast", frames=14, cols=7, rows=2, fps=20, tw=96, th=96, ortho=3.2, look_z=0.95,
             has_back=False, tint=(1.0, 0.56, 0.16), tint_mix=0.22, r_base=0.88, r_waist=0.92, r_top=0.85, z_max=1.90,
             flame_ribbons=2, cloud_count=7, cloud_scale=0.74,
             pivotX=0.5, pivotY=0.78, worldHeight=2.35, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.40, anchorMode="feet",
             lightColor=[1.0, 0.54, 0.16], lightIntensity=10.5, lightRange=7.5, lightCurve="ImpactSpike",
             targetRimIntensity=1.55, floorDecal="floor_cracks_magma", floorScale=1.95, floorIntensity=1.50,
             sparkCount=18, sparkShape="Sphere", particleStyle="smoke", hdrGlowBoost=2.35, hitTime=0.14, seed=701),

        dict(key="storm_lv2", arch="wind_thunder_dark", mode="storm", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.6, look_z=1.25,
             has_back=True, tint=(0.24, 0.98, 0.72), tint2=(0.70, 1.0, 0.90), r_base=0.98, z_max=2.85, swirls=4, cloud_count=5,
             smoke_dark=(0.06, 0.24, 0.20), smoke_mid=(0.18, 0.58, 0.46),
             pivotX=0.5, pivotY=0.80, worldHeight=2.95, targetFitStrength=0.52, minFitScale=0.82, maxFitScale=1.45, anchorMode="feet",
             lightColor=[0.30, 0.96, 0.74], lightIntensity=10.5, lightRange=8.0, lightCurve="Bell",
             arenaDimAmount=0.20, targetRimIntensity=1.55, floorDecal="floor_cracks_shock", floorScale=2.35, floorSpinSpeed=58.0, floorIntensity=1.50, floorColor=[0.30, 0.96, 0.76],
             sparkCount=22, sparkShape="Circle", particleStyle="wind", hdrGlowBoost=2.25, hitTime=0.18, seed=702),

        dict(key="thunder_lv2", arch="wind_thunder_dark", mode="thunder", frames=16, cols=4, rows=4, fps=18, tw=128, th=128, ortho=3.9, look_z=1.50,
             has_back=True, tint=(0.46, 0.88, 1.0), tint2=(0.90, 0.96, 0.62), r_base=0.96, z_max=3.60, bolt_count=2, bolt_w=2.20, swirls=2, cloud_count=0,
             pivotX=0.5, pivotY=0.82, worldHeight=3.45, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[0.48, 0.88, 1.0], lightIntensity=14.0, lightRange=9.8, lightCurve="TripleStrobe",
             arenaDimAmount=0.30, targetRimIntensity=1.85, skyFlashIntensity=1.2,
             floorDecal="floor_cracks_shock", floorScale=2.50, floorIntensity=1.70, floorColor=[0.50, 0.90, 1.0],
             sparkCount=26, sparkShape="Sphere", particleStyle="lightning", hdrGlowBoost=2.45, hitTime=0.16, seed=703),

        dict(key="buff_atk_ult", arch="fire", mode="pillar", frames=18, cols=6, rows=3, fps=18, tw=128, th=128, ortho=3.9, look_z=1.45,
             has_back=True, tint=(1.0, 0.34, 0.12), tint_mix=0.22, r_base=1.18, r_waist=0.88, r_top=1.48, z_max=3.25,
             flame_ribbons=6, cloud_count=6, cloud_scale=0.76,
             pivotX=0.5, pivotY=0.82, worldHeight=3.35, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.50, anchorMode="feet",
             lightColor=[1.0, 0.42, 0.14], lightIntensity=13.5, lightRange=9.5, lightCurve="ImpactSpike",
             arenaDimAmount=0.36, targetRimIntensity=1.95, floorDecal="floor_cracks_magma", floorScale=2.65, floorIntensity=1.70, floorColor=[1.0, 0.62, 0.18],
             sparkCount=30, sparkShape="Circle", particleStyle="ember", hdrGlowBoost=2.4, hitTime=0.22, seed=704),

        dict(key="guard_all", arch="shield_shatter_dust", mode="shield", frames=16, cols=4, rows=4, fps=16, tw=128, th=128, ortho=3.8, look_z=1.25,
             has_back=True, tint=(0.36, 0.82, 1.0), tint2=(1.0, 0.90, 0.56), r_base=1.22, z_max=2.75, facets=8,
             pivotX=0.5, pivotY=0.80, worldHeight=3.05, targetFitStrength=0.50, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[0.42, 0.84, 1.0], lightIntensity=11.5, lightRange=9.0, lightCurve="SustainedAura",
             arenaDimAmount=0.22, targetRimIntensity=1.65, floorDecal="floor_rune_arcane", floorScale=2.75, floorSpinSpeed=24.0, floorIntensity=1.60, floorColor=[0.44, 0.88, 1.0],
             sparkCount=24, sparkShape="Circle", particleStyle="crystal", hdrGlowBoost=2.15, hitTime=0.20, glowThresh=198, glowGain=0.36, seed=705),

        dict(key="demon_flame", arch="fire", mode="pillar", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.5, look_z=1.25,
             has_back=True, tint=(0.94, 0.18, 0.72), tint_mix=0.78, r_base=0.92, r_waist=0.72, r_top=1.12, z_max=2.65,
             flame_ribbons=4, cloud_count=6, cloud_scale=0.76,
             smoke_dark=(0.06, 0.02, 0.12), smoke_mid=(0.34, 0.06, 0.30), smoke_rim=(1.0, 0.24, 0.62),
             pivotX=0.5, pivotY=0.80, worldHeight=2.85, targetFitStrength=0.52, minFitScale=0.82, maxFitScale=1.42, anchorMode="feet",
             lightColor=[0.94, 0.20, 0.74], lightIntensity=11.5, lightRange=8.2, lightCurve="ImpactSpike",
             arenaDimAmount=0.28, targetRimIntensity=1.70, floorDecal="floor_rune_abyss", floorScale=2.15, floorSpinSpeed=-22.0, floorIntensity=1.55, floorColor=[0.94, 0.20, 0.72],
             sparkCount=22, sparkShape="Circle", particleStyle="ember", hdrGlowBoost=2.3, hitTime=0.20, seed=706),

        dict(key="blessing_aura", arch="cathedral", cathedral_style="aurora", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=3.9, look_z=1.45,
             has_back=True, is_rainbow=True, tint=(1.0, 0.88, 0.56), tint2=(0.68, 0.94, 1.0),
             r_base=1.10, r_waist=0.82, r_top=1.42, z_max=3.25, ribbons=5, rib_w=0.82, crystals=12, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.45, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[1.0, 0.88, 0.68], lightIntensity=12.5, lightRange=9.8, lightCurve="RainbowCycle",
             arenaDimAmount=0.40, targetRimIntensity=1.80, floorDecal="floor_rune_celestial", floorScale=2.85, floorSpinSpeed=30.0, floorIntensity=1.65, floorColor=[1.0, 0.88, 0.60],
             sparkCount=30, sparkShape="Circle", particleStyle="prism7", hdrGlowBoost=2.2, hitTime=0.24, glowThresh=196, glowGain=0.38, seed=707),

        # ---- G_LifecycleDeathStates (12) ----
        dict(key="enemy_death_dissolve", arch="shield_shatter_dust", mode="dissolve", frames=14, cols=7, rows=2, fps=18, tw=96, th=96, ortho=3.1, look_z=1.0,
             has_back=False, tint=(1.0, 0.72, 0.34), tint2=(1.0, 0.96, 0.82),
             pivotX=0.5, pivotY=0.80, worldHeight=2.45, targetFitStrength=0.65, minFitScale=0.82, maxFitScale=1.55, anchorMode="feet",
             lightColor=[1.0, 0.76, 0.40], lightIntensity=8.5, lightRange=6.4, lightCurve="Bell",
             targetRimIntensity=1.40, sparkCount=24, sparkShape="Sphere", particleStyle="soul", hdrGlowBoost=2.2, hitTime=0.14, seed=801),

        dict(key="boss_death_shatter", arch="shield_shatter_dust", mode="shatter", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.4, look_z=1.35,
             has_back=True, tint=(1.0, 0.86, 0.42), tint2=(0.75, 0.94, 1.0),
             pivotX=0.5, pivotY=0.78, worldHeight=3.95, targetFitStrength=0.55, minFitScale=0.90, maxFitScale=1.60, anchorMode="feet",
             lightColor=[1.0, 0.90, 0.54], lightIntensity=17.0, lightRange=13.0, lightCurve="ImpactSpike",
             arenaDimAmount=0.68, targetRimIntensity=2.3, targetRimRadius=6.8, skyFlashIntensity=2.2,
             floorDecal="floor_cracks_shock", floorScale=3.45, floorIntensity=1.85, floorColor=[1.0, 0.88, 0.48],
             sparkCount=48, sparkShape="Sphere", particleStyle="crystal", hdrGlowBoost=2.55, hitTime=0.22, seed=802),

        dict(key="hero_ko_collapse", arch="shield_shatter_dust", mode="dust", frames=12, cols=4, rows=3, fps=18, tw=96, th=96, ortho=3.0, look_z=0.75,
             has_back=False, tint=(1.0, 0.54, 0.36), r_base=0.82, cloud_count=8, cloud_scale=0.82,
             pivotX=0.5, pivotY=0.82, worldHeight=1.95, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.30, anchorMode="feet",
             lightColor=[1.0, 0.44, 0.28], lightIntensity=6.5, lightRange=5.5, lightCurve="Bell",
             targetRimIntensity=1.20, sparkCount=12, sparkShape="Circle", particleStyle="dust", hdrGlowBoost=1.9, hitTime=0.10, seed=803),

        dict(key="boss_entrance_aura", arch="wind_thunder_dark", mode="dark", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.3, look_z=1.45,
             has_back=True, tint=(0.86, 0.16, 0.72), tint2=(0.58, 0.18, 1.0), r_base=1.35, z_max=3.35, bolt_count=1, swirls=5, cloud_count=8,
             pivotX=0.5, pivotY=0.82, worldHeight=3.75, targetFitStrength=0.55, minFitScale=0.88, maxFitScale=1.55, anchorMode="feet",
             lightColor=[0.84, 0.18, 0.86], lightIntensity=13.5, lightRange=10.5, lightCurve="ImpactSpike",
             arenaDimAmount=0.52, targetRimIntensity=2.0, floorDecal="floor_rune_abyss", floorScale=3.35, floorSpinSpeed=-28.0, floorIntensity=1.75, floorColor=[0.90, 0.20, 0.84],
             sparkCount=32, sparkShape="Circle", particleStyle="smoke", hdrGlowBoost=2.3, hitTime=0.22, seed=804),

        dict(key="ultimate_charge_aura", arch="cathedral", cathedral_style="aurora", frames=16, cols=4, rows=4, fps=18, tw=112, th=112, ortho=3.6, look_z=1.30,
             has_back=True, is_rainbow=False, tint=(1.0, 0.84, 0.36), tint2=(0.48, 0.90, 1.0),
             r_base=1.05, r_waist=0.68, r_top=1.25, z_max=2.85, ribbons=5, rib_w=0.76, crystals=10, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.05, targetFitStrength=0.52, minFitScale=0.85, maxFitScale=1.42, anchorMode="feet",
             lightColor=[1.0, 0.86, 0.42], lightIntensity=12.5, lightRange=9.0, lightCurve="SustainedAura",
             arenaDimAmount=0.58, targetRimIntensity=2.0, floorDecal="floor_rune_celestial", floorScale=2.75, floorSpinSpeed=54.0, floorIntensity=1.75, floorColor=[1.0, 0.86, 0.42],
             sparkCount=28, sparkShape="Circle", particleStyle="star4", hdrGlowBoost=2.25, hitTime=0.22, glowThresh=194, glowGain=0.40, seed=805),

        dict(key="dodge_evade_miss", arch="slash", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=3.0, look_z=0.0, has_back=False,
             star_tint=(0.42, 0.96, 1.0), star_sz=1.15, shards=6, peak_u=0.20,
             arcs=[
                 dict(rad=0.95, a0=195, a1=15, width=0.40, tint=(0.34, 0.96, 0.92), cz=0.22, t0=0.0, t1=0.72, y_squash=0.32, tint_mix=0.88),
                 dict(rad=0.90, a0=195, a1=15, width=0.34, tint=(0.72, 1.0, 0.96), cz=-0.18, t0=0.06, t1=0.78, y_squash=0.32, tint_mix=0.88),
             ],
             pivotX=0.5, pivotY=0.5, worldHeight=2.05, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.35, anchorMode="center",
             lightColor=[0.42, 0.96, 0.94], lightIntensity=7.5, lightRange=5.8, lightCurve="Bell",
             targetRimIntensity=1.30, sparkCount=14, sparkShape="Sphere", particleStyle="wind", hdrGlowBoost=2.15, hitTime=0.08, seed=806),

        dict(key="guard_block_impact", arch="shield_shatter_dust", mode="shield", frames=12, cols=4, rows=3, fps=22, tw=112, th=112, ortho=3.2, look_z=0.95,
             has_back=False, tint=(0.48, 0.88, 1.0), tint2=(1.0, 0.96, 0.72), r_base=0.92, z_max=2.15, facets=6,
             pivotX=0.5, pivotY=0.78, worldHeight=2.35, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.38, anchorMode="feet",
             lightColor=[0.52, 0.90, 1.0], lightIntensity=11.0, lightRange=7.4, lightCurve="ImpactSpike",
             targetRimIntensity=1.65, sparkCount=20, sparkShape="Sphere", particleStyle="crystal", hdrGlowBoost=2.35, hitTime=0.08, seed=807),

        dict(key="dash_dust_shockwave", arch="shield_shatter_dust", mode="dust", frames=12, cols=4, rows=3, fps=22, tw=96, th=96, ortho=3.0, look_z=0.65,
             has_back=False, tint=(0.95, 0.88, 0.72), r_base=0.88, cloud_count=8, cloud_scale=0.76,
             pivotX=0.5, pivotY=0.84, worldHeight=1.85, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.30, anchorMode="feet",
             lightColor=[0.96, 0.88, 0.70], lightIntensity=5.5, lightRange=5.0, lightCurve="Bell",
             targetRimIntensity=0.8, floorDecal="floor_cracks_shock", floorScale=1.75, floorIntensity=0.85, floorColor=[0.95, 0.86, 0.68],
             sparkCount=12, sparkShape="Circle", particleStyle="dust", hdrGlowBoost=1.8, hitTime=0.08, seed=808),

        dict(key="status_buff_loop", arch="cathedral", cathedral_style="support", frames=14, cols=7, rows=2, fps=14, tw=96, th=96, ortho=3.2, look_z=1.10,
             has_back=True, tint=(0.48, 1.0, 0.78), tint2=(1.0, 0.90, 0.45),
             r_base=0.85, r_waist=0.76, r_top=0.92, z_max=2.15, ribbons=3, rib_w=0.55, crystals=6, crys_scale=0.60, curtain_op=0.35, inner_op=0.25,
             pivotX=0.5, pivotY=0.82, worldHeight=2.35, targetFitStrength=0.55, minFitScale=0.80, maxFitScale=1.35, anchorMode="feet",
             lightColor=[0.52, 1.0, 0.78], lightIntensity=7.5, lightRange=6.2, lightCurve="SustainedAura", loop=True,
             targetRimIntensity=1.20, floorDecal="floor_rune_nature", floorScale=1.95, floorSpinSpeed=22.0, floorIntensity=1.25, floorColor=[0.52, 1.0, 0.76],
             sparkCount=14, sparkShape="Circle", particleStyle="star4", hdrGlowBoost=1.95, hitTime=0.18, glowThresh=198, glowGain=0.34, seed=809),

        dict(key="revive_sacred_fruit", arch="cathedral", cathedral_style="angel", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=3.8, look_z=1.40,
             has_back=True, tint=(0.42, 1.0, 0.62), tint2=(1.0, 0.90, 0.40),
             r_base=1.05, r_waist=0.76, r_top=1.38, z_max=3.25, ribbons=4, rib_w=0.82, crystals=10, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.35, targetFitStrength=0.48, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[0.78, 1.0, 0.56], lightIntensity=12.5, lightRange=9.2, lightCurve="SustainedAura",
             arenaDimAmount=0.38, targetRimIntensity=1.85, floorDecal="floor_rune_nature", floorScale=2.65, floorSpinSpeed=28.0, floorIntensity=1.65, floorColor=[0.95, 0.92, 0.48],
             sparkCount=28, sparkShape="Circle", particleStyle="feather", hdrGlowBoost=2.2, hitTime=0.26, glowThresh=196, glowGain=0.38, seed=810),

        dict(key="victory_levelup_beam", arch="cathedral", cathedral_style="sunpillar", frames=18, cols=6, rows=3, fps=16, tw=128, th=128, ortho=4.0, look_z=1.55,
             has_back=True, tint=(1.0, 0.88, 0.34), tint2=(0.68, 0.96, 1.0),
             r_base=1.05, r_waist=0.74, r_top=1.45, z_max=3.55, ribbons=5, rib_w=0.80, crystals=12, has_crown=True,
             pivotX=0.5, pivotY=0.82, worldHeight=3.55, targetFitStrength=0.45, minFitScale=0.85, maxFitScale=1.48, anchorMode="feet",
             lightColor=[1.0, 0.88, 0.40], lightIntensity=13.0, lightRange=9.5, lightCurve="SustainedAura",
             arenaDimAmount=0.22, targetRimIntensity=1.85, floorDecal="floor_rune_celestial", floorScale=2.65, floorSpinSpeed=32.0, floorIntensity=1.70, floorColor=[1.0, 0.88, 0.42],
             sparkCount=30, sparkShape="Circle", particleStyle="star4", hdrGlowBoost=2.25, hitTime=0.22, glowThresh=196, glowGain=0.38, seed=811),

        dict(key="escape_smoke_dash", arch="shield_shatter_dust", mode="dust", frames=14, cols=7, rows=2, fps=20, tw=112, th=112, ortho=3.3, look_z=0.95,
             has_back=False, tint=(0.94, 0.92, 0.84), r_base=1.08, cloud_count=10, cloud_scale=1.02,
             smoke_dark=(0.30, 0.28, 0.32), smoke_mid=(0.62, 0.60, 0.58),
             pivotX=0.5, pivotY=0.80, worldHeight=2.45, targetFitStrength=0.55, minFitScale=0.82, maxFitScale=1.40, anchorMode="feet",
             lightColor=[0.94, 0.92, 0.84], lightIntensity=7.0, lightRange=6.0, lightCurve="Bell",
             targetRimIntensity=1.0, sparkCount=16, sparkShape="Circle", particleStyle="smoke", hdrGlowBoost=1.9, hitTime=0.12, seed=812),
    ]


ARCH_DISPATCH = {
    "cathedral": bake_cathedral_aurora,
    "slash": bake_slash_family,
    "fire": bake_fire_explosion_meteor,
    "wind_thunder_dark": bake_wind_thunder_dark,
    "shield_shatter_dust": bake_shield_shatter_dust,
}


def main():
    specs = build_all50_specs()
    assert len(specs) == 50, f"Expected 50 specs, got {len(specs)}"

    if ONLY_KEYS:
        want = set(ONLY_KEYS)
        specs = [s for s in specs if s["key"] in want]
    elif BATCH_IDX is not None:
        specs = [s for idx, s in enumerate(specs) if (idx % BATCH_COUNT) == BATCH_IDX]

    manifest = {"tempRoot": TEMP_ROOT, "effects": []}
    for idx, cfg in enumerate(specs):
        key = cfg["key"]
        print(f"[All50Baker v2] ({idx + 1}/{len(specs)}) Baking {key} [{cfg['arch']}]...", flush=True)
        front_paths, back_paths = ARCH_DISPATCH[cfg["arch"]](cfg)
        entry = dict(cfg)
        entry["target_w"] = cfg["tw"]
        entry["target_h"] = cfg["th"]
        entry["front_paths"] = front_paths
        entry["back_paths"] = back_paths
        manifest["effects"].append(entry)

    mp = os.path.join(OUT_DIR, "_blender_bake_manifest.json")
    with open(mp, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
    print(f"[All50Baker v2] Rendered {len(specs)} VFX cleanly -> {mp}", flush=True)


if __name__ == "__main__":
    main()
