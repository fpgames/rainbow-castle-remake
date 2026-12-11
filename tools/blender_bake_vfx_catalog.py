"""
Rainbow Castle 1 HD-2D — Full 19-Effect Extended Blender 5.3 Multi-Pass VFX Catalog
====================================================================================
Carefully art-directed per skill type, tier escalation, lore description, caster identity,
and Rainbow Castle's Japanese cel-shaded HD-2D art style (2x pixel-locked, Y=0 wrap split).

Loaded dynamically by tools/blender_bake_vfx.py via get_catalog_bakers(core_ns).
"""

import math
import random
import bpy
import bmesh
from mathutils import Vector, Euler


def get_catalog_bakers(H):
    """Receives core helper namespace from blender_bake_vfx.py and returns [(key, fn), ...]."""
    DEPTH_MASK_NODES = H["DEPTH_MASK_NODES"]
    clear_scene = H["clear_scene"]
    setup_diorama_camera = H["setup_diorama_camera"]
    make_emissive_cel_mat = H["make_emissive_cel_mat"]
    make_unlit_cel_mat = H["make_unlit_cel_mat"]
    make_elemental_smoke_mat = H["make_elemental_smoke_mat"]
    make_elemental_flame_mat = H["make_elemental_flame_mat"]
    make_void_corona_mat = H["make_void_corona_mat"]
    make_cel_crystal_mat = H["make_cel_crystal_mat"]
    make_volumetric_caustic_beam_mat = H["make_volumetric_caustic_beam_mat"]
    make_volcanic_rock_mat = H["make_volcanic_rock_mat"]
    create_displaced_rock_mesh = H["create_displaced_rock_mesh"]
    create_tapered_curve_obj = H["create_tapered_curve_obj"]
    create_tapered_crescent_blade = H["create_tapered_crescent_blade"]
    create_star_spark_obj = H["create_star_spark_obj"]
    create_floor_ring_mesh = H["create_floor_ring_mesh"]
    create_ground_cracks_mesh = H["create_ground_cracks_mesh"]
    create_flared_light_veil = H["create_flared_light_veil"]
    create_sheer_light_ribbon = H["create_sheer_light_ribbon"]
    create_feather_obj = H["create_feather_obj"]
    create_faceted_crystal_mesh = H["create_faceted_crystal_mesh"]
    create_hex_shield_plate = H["create_hex_shield_plate"]
    create_curved_petal_mesh = H["create_curved_petal_mesh"]
    create_notched_rune_ring = H["create_notched_rune_ring"]
    create_helical_ribbon_obj = H["create_helical_ribbon_obj"]
    build_jagged_pts = H["build_jagged_pts"]
    render_frames = H["render_frames"]

    # =========================================================================
    # 1. HIT_SPARK (#-10 怪物默认普攻 — Savage 3-Claw Feral Beast Rend!)
    #    Visually distinct from Hero steel slash: 3 staggered curved crimson-amber
    #    feral claw gouges + raw amber/red impact crunch sparks.
    # =========================================================================
    def bake_hit_spark(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 12
        setup_diorama_camera(scene, 288, 288, ortho_scale=3.4, look_z=0.0, tilt_deg=18.0)

        ink_mat, _, ink_a = make_unlit_cel_mat("ClawInk", (0.14, 0.008, 0.025, 1), 0.72, 0.94)
        claw_mat, _, claw_a = make_unlit_cel_mat("ClawMid", (0.94, 0.06, 0.08, 1), 1.02, 0.98)
        core_mat, _, core_a = make_unlit_cel_mat("ClawCore", (1.0, 0.86, 0.88, 1), 1.24, 1.0)
        sp_mat, _, sp_a = make_unlit_cel_mat("ClawSpark", (1.0, 0.36, 0.16, 1), 1.22, 1.0)

        # 3 clearly separated parallel curved claw marks raking top-left -> bottom-right
        claws = []
        offsets = [(0.42, 0.36, 0.0), (0.0, 0.0, 0.07), (-0.42, -0.36, 0.14)]
        for idx, (ox, oz, delay) in enumerate(offsets):
            pts = []
            rads_ink, rads_mid, rads_core = [], [], []
            segs = 14
            for s in range(segs + 1):
                t = s / float(segs)
                # Graceful arched rake curve across torso, offset PERPENDICULAR to slash line!
                x = -0.88 + t * 1.76 + ox * 0.72
                z = 0.76 - t * 1.52 + math.sin(t * math.pi) * 0.20 + oz * 0.72
                y = -0.05 - math.sin(t * math.pi) * 0.12
                pts.append(Vector((x, y, z)))
                taper = (math.sin(t * math.pi) ** 0.72) * (1.12 if idx == 1 else 0.86)
                rads_ink.append(0.105 * taper)
                rads_mid.append(0.074 * taper)
                rads_core.append(0.032 * taper)
            o_ink = create_tapered_curve_obj(f"ClawInk_{idx}", [p + Vector((0, 0.04, -0.02)) for p in pts], rads_ink, ink_mat, 3)
            o_mid = create_tapered_curve_obj(f"ClawMid_{idx}", pts, rads_mid, claw_mat, 3)
            o_cor = create_tapered_curve_obj(f"ClawCor_{idx}", [p + Vector((0, -0.03, 0)) for p in pts], rads_core, core_mat, 3)
            claws.append(((o_ink, o_mid, o_cor), delay))

        # Crunch starburst + 14 visceral sparks
        crunch = create_star_spark_obj("ClawCrunch", 0.36, core_mat)
        crunch.location = Vector((0.0, -0.10, 0.0))
        rng = random.Random(303)
        sparks = []
        for i in range(14):
            ang = rng.uniform(0, math.tau)
            spd = rng.uniform(0.75, 1.65)
            sh = create_star_spark_obj(f"CSp_{i}", rng.uniform(0.06, 0.13), sp_mat)
            sparks.append((sh, Vector((math.cos(ang) * spd, rng.uniform(-0.12, 0.04), math.sin(ang) * spd))))

        for f in range(frames):
            u = f / float(frames - 1)
            fade = 1.0 if u < 0.45 else max(0.0, 1.0 - (u - 0.45) / 0.55)
            ink_a.outputs[0].default_value = 0.90 * fade
            claw_a.outputs[0].default_value = 0.96 * fade
            core_a.outputs[0].default_value = fade
            sp_a.outputs[0].default_value = max(0.0, 1.0 - u * 1.05) if u >= 0.12 else 0.0
            for av in (ink_a, claw_a, core_a, sp_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            for objs, delay in claws:
                lu = max(0.0, min(1.0, (u - delay) / 0.42))
                ease = 1.0 - (1.0 - lu) ** 3
                sc = max(0.001, ease * (1.0 if u < 0.60 else 1.0 + (u - 0.60) * 0.25))
                for o in objs:
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("scale", frame=f)

            c_sc = math.sin(max(0.0, min(1.0, (u - 0.10) / 0.36)) * math.pi) if 0.10 <= u <= 0.46 else 0.001
            crunch.scale = (c_sc * 1.15, c_sc, c_sc * 1.15)
            crunch.rotation_euler = Euler((0, u * 1.4, 0), 'XYZ')
            crunch.keyframe_insert("scale", frame=f)
            crunch.keyframe_insert("rotation_euler", frame=f)

            sp_u = max(0.0, (u - 0.12) / 0.88)
            for sh, vel in sparks:
                sh.location = vel * (sp_u ** 0.72) + Vector((0, 0, -0.30 * sp_u * sp_u))
                s_sz = max(0.001, (1.0 - sp_u) * 1.1)
                sh.scale = (s_sz * 1.35, s_sz, s_sz * 0.55)
                sh.rotation_euler = Euler((0, -math.atan2(vel.z, vel.x), 0), 'XYZ')
                sh.keyframe_insert("location", frame=f)
                sh.keyframe_insert("scale", frame=f)
                sh.keyframe_insert("rotation_euler", frame=f)

        fp, bp = render_frames(scene, frames, False, work_dir, "hit_spark")
        return {
            "key": "hit_spark", "frames": frames, "cols": 4, "rows": 3, "fps": 24,
            "target_w": 144, "target_h": 144, "has_back": False,
            "pivotX": 0.5, "pivotY": 0.5, "worldHeight": 1.76, "anchorMode": "center",
            "targetFitStrength": 0.30, "minFitScale": 0.85, "maxFitScale": 1.24,
            "lightColor": [1.0, 0.24, 0.14], "lightIntensity": 6.5, "hdrGlowBoost": 1.58,
            "sparkCount": 10, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 2. DOUBLE_SLASH (#166 气连斩 — Boss 安多鲁将军 / 暗夜战士 AOE)
    #    Twin sweeping jade-cyan crescent sword-qi waves with trailing vacuum ribbons!
    # =========================================================================
    def bake_double_slash(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 16
        setup_diorama_camera(scene, 352, 352, ortho_scale=4.3, look_z=0.0, tilt_deg=18.0)

        ink_mat, _, ink_a = make_unlit_cel_mat("QiInk", (0.02, 0.24, 0.28, 1), 0.78, 0.88)
        wave1_mat, _, w1_a = make_unlit_cel_mat("QiWave1", (0.14, 0.86, 0.76, 1), 1.02, 0.94)
        core1_mat, _, c1_a = make_unlit_cel_mat("QiCore1", (0.86, 1.0, 0.98, 1), 1.32, 1.0)
        wave2_mat, _, w2_a = make_unlit_cel_mat("QiWave2", (0.20, 0.78, 1.0, 1), 1.06, 0.94)
        core2_mat, _, c2_a = make_unlit_cel_mat("QiCore2", (0.90, 0.98, 1.0, 1), 1.35, 1.0)
        sp_mat, _, sp_a = make_unlit_cel_mat("QiSpark", (0.58, 1.0, 0.94, 1), 1.28, 1.0)

        # Wave 1: wide horizontal-diagonal jade sword-qi crescent
        p1 = bpy.data.objects.new("QiPivot1", None)
        scene.collection.objects.link(p1)
        b1_i = create_tapered_crescent_blade("Qi1Ink", 1.36, 0.42, 138, 36, ink_mat)
        b1_m = create_tapered_crescent_blade("Qi1Mid", 1.42, 0.34, 132, 36, wave1_mat)
        b1_c = create_tapered_crescent_blade("Qi1Cor", 1.46, 0.11, 118, 36, core1_mat)
        for o, dy in ((b1_i, 0.05), (b1_m, 0.0), (b1_c, -0.04)):
            o.parent = p1; o.location = Vector((0, dy, 0))

        # Wave 2: steep counter-sweeping cyan-white crescent 3 frames later
        p2 = bpy.data.objects.new("QiPivot2", None)
        scene.collection.objects.link(p2)
        b2_i = create_tapered_crescent_blade("Qi2Ink", 1.44, 0.44, 144, 36, ink_mat)
        b2_m = create_tapered_crescent_blade("Qi2Mid", 1.50, 0.36, 138, 36, wave2_mat)
        b2_c = create_tapered_crescent_blade("Qi2Cor", 1.54, 0.12, 122, 36, core2_mat)
        for o, dy in ((b2_i, 0.04), (b2_m, -0.02), (b2_c, -0.06)):
            o.parent = p2; o.location = Vector((0, dy, 0))

        # Crisp impact cross glint + 16 directional wind-qi razor sparks
        glint = create_star_spark_obj("QiGlint", 0.42, core2_mat)
        glint.location = Vector((0, -0.14, 0.05))
        rng = random.Random(404)
        sparks = []
        for i in range(16):
            ang = rng.uniform(0, math.tau)
            spd = rng.uniform(1.1, 2.2)
            sh = create_star_spark_obj(f"QSp_{i}", rng.uniform(0.08, 0.15), sp_mat)
            sparks.append((sh, Vector((math.cos(ang) * spd, rng.uniform(-0.15, 0.05), math.sin(ang) * spd))))

        for f in range(frames):
            u = f / float(frames - 1)
            # Wave 1 active u in [0.0..0.60]
            u1 = min(1.0, u / 0.48)
            e1 = 1.0 - (1.0 - u1) ** 3
            p1.rotation_euler = Euler((math.radians(16), math.radians(-120 + 185 * e1), math.radians(-20)), 'XYZ')
            s1 = 0.62 + 0.56 * e1
            p1.scale = (s1, s1, s1)
            p1.keyframe_insert("rotation_euler", frame=f); p1.keyframe_insert("scale", frame=f)
            a1 = 1.0 if u < 0.36 else max(0.0, 1.0 - (u - 0.36) / 0.32)
            w1_a.outputs[0].default_value = 0.94 * a1
            c1_a.outputs[0].default_value = a1

            # Wave 2 active u in [0.20..0.95] — mirrored tight X-cross cleanly slicing THROUGH target center!
            u2 = max(0.0, min(1.0, (u - 0.20) / 0.48))
            e2 = 1.0 - (1.0 - u2) ** 3
            p2.rotation_euler = Euler((math.radians(-14), math.radians(130 - 180 * e2), math.radians(156)), 'XYZ')
            s2 = max(0.001, (0.68 + 0.48 * e2) if u >= 0.20 else 0.001)
            p2.scale = (s2, s2, s2)
            p2.keyframe_insert("rotation_euler", frame=f); p2.keyframe_insert("scale", frame=f)
            a2 = 0.0 if u < 0.20 else (1.0 if u < 0.62 else max(0.0, 1.0 - (u - 0.62) / 0.36))
            w2_a.outputs[0].default_value = 0.94 * a2
            c2_a.outputs[0].default_value = a2
            ink_a.outputs[0].default_value = 0.86 * max(a1, a2)

            sp_u = max(0.0, (u - 0.20) / 0.80)
            sp_a.outputs[0].default_value = max(0.0, 1.0 - sp_u * sp_u) if u >= 0.20 else 0.0
            for av in (ink_a, w1_a, c1_a, w2_a, c2_a, sp_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            g_sc = math.sin(max(0.0, min(1.0, (u - 0.22) / 0.34)) * math.pi) if 0.22 <= u <= 0.56 else 0.001
            glint.scale = (g_sc * 1.55, g_sc, g_sc * 0.55)
            glint.rotation_euler = Euler((0, math.radians(-24 + u * 50), 0), 'XYZ')
            glint.keyframe_insert("scale", frame=f); glint.keyframe_insert("rotation_euler", frame=f)

            for sh, vel in sparks:
                sh.location = vel * (sp_u ** 0.72)
                s_sz = max(0.001, (1.0 - sp_u) * 1.15)
                sh.scale = (s_sz * 1.5, s_sz, s_sz * 0.45)
                sh.rotation_euler = Euler((0, -math.atan2(vel.z, vel.x), 0), 'XYZ')
                sh.keyframe_insert("location", frame=f)
                sh.keyframe_insert("scale", frame=f)
                sh.keyframe_insert("rotation_euler", frame=f)

        fp, bp = render_frames(scene, frames, False, work_dir, "double_slash")
        return {
            "key": "double_slash", "frames": frames, "cols": 4, "rows": 4, "fps": 24,
            "target_w": 176, "target_h": 176, "has_back": False,
            "pivotX": 0.5, "pivotY": 0.5, "worldHeight": 2.18, "anchorMode": "center",
            "targetFitStrength": 0.30, "minFitScale": 0.85, "maxFitScale": 1.25,
            "lightColor": [0.22, 0.94, 0.84], "lightIntensity": 9.2, "hdrGlowBoost": 1.66,
            "sparkCount": 14, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 3. THUNDER_SLASH (#170 雷霆斩 黑暗骑士 / #176 天雷斩 黑暗魔神索蒙 AOE)
    #    Colossal electric-indigo greatsword arc wrapped in jagged 3D lightning +
    #    descending sky-bolt slamming directly into the cleave apex!
    # =========================================================================
    def bake_thunder_slash(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 18
        setup_diorama_camera(scene, 416, 448, ortho_scale=6.0, look_z=2.10, tilt_deg=18.0)

        ink_mat, _, ink_a = make_unlit_cel_mat("TSInk", (0.04, 0.06, 0.30, 1), 0.72, 0.94)
        arc_mat, _, arc_a = make_unlit_cel_mat("TSArc", (0.14, 0.48, 1.0, 1), 1.06, 0.96)
        core_mat, _, core_a = make_unlit_cel_mat("TSCore", (0.92, 0.98, 1.0, 1), 1.35, 1.0)
        bolt_out_mat, _, bo_a = make_unlit_cel_mat("TSBoltOut", (0.08, 0.44, 1.0, 1), 1.12, 0.96)
        ring_mat, _, ring_a = make_unlit_cel_mat("TSRing", (0.20, 0.72, 1.0, 1), 1.08, 0.92)
        scorch_mat, _, scorch_a = make_unlit_cel_mat("TSScorch", (0.04, 0.06, 0.14, 1), 0.55, 0.80)

        # Jagged charred lightning scorch cracks + crackling electric wisps (ZERO flat circle!)
        scorch = create_ground_cracks_mesh("TSScorchDisk", 1.35, count=8, mat=scorch_mat, z=0.02, seed=176)
        static_ring = create_ground_cracks_mesh("TSFloorRing", 1.18, count=6, mat=ring_mat, z=0.04, seed=177)

        # Giant diagonal thunder-sword sweep centered cleanly across target torso z=1.42
        piv = bpy.data.objects.new("TSPivot", None)
        scene.collection.objects.link(piv)
        piv.location = Vector((0.0, 0.0, 1.42))
        b_i = create_tapered_crescent_blade("TSBladeInk", 1.72, 0.56, 148, 38, ink_mat)
        b_m = create_tapered_crescent_blade("TSBladeMid", 1.78, 0.44, 142, 38, arc_mat)
        b_c = create_tapered_crescent_blade("TSBladeCor", 1.84, 0.14, 128, 38, core_mat)
        for o, dy in ((b_i, 0.06), (b_m, 0.0), (b_c, -0.05)):
            o.parent = piv; o.location = Vector((0, dy, 0))

        # 3 animated jagged sky-bolt strike sets slamming into the blade apex
        rng = random.Random(176)
        bolt_sets = []
        for s_idx in range(3):
            grp = []
            # Main sky-to-ground bolt passing right through torso (0, 0, 1.18) -> (0, 0, 0.06)
            pts = build_jagged_pts(Vector((rng.uniform(-0.45, 0.55), 0.06, 5.10)),
                                   Vector((0.0, -0.04, 0.06)), 14, 0.34, rng)
            r_ink = [0.16 * (1.0 - 0.35 * (k / 14.0)) for k in range(15)]
            r_out = [0.11 * (1.0 - 0.35 * (k / 14.0)) for k in range(15)]
            r_cor = [0.052 * (1.0 - 0.35 * (k / 14.0)) for k in range(15)]
            grp.append(create_tapered_curve_obj(f"TSBInk_{s_idx}", [p + Vector((0, 0.04, 0)) for p in pts], r_ink, ink_mat, 3))
            grp.append(create_tapered_curve_obj(f"TSBOut_{s_idx}", pts, r_out, bolt_out_mat, 3))
            grp.append(create_tapered_curve_obj(f"TSBCor_{s_idx}", [p + Vector((0, -0.03, 0)) for p in pts], r_cor, core_mat, 3))
            # 2 blade-wrapping horizontal lightning tendrils + 3 floor tendrils
            for k in range(2):
                a0 = Vector((-1.55, -0.10 if k == 0 else 0.12, 1.75 - k * 0.55))
                a1 = Vector((1.55, -0.10 if k == 0 else 0.12, 0.65 + k * 0.45))
                ap = build_jagged_pts(a0, a1, 10, 0.28, rng)
                grp.append(create_tapered_curve_obj(f"TSWrap_{s_idx}_{k}", ap, [0.055 * math.sin((j / 10.0) * math.pi) + 0.012 for j in range(11)], core_mat, 2))
            for k in range(3):
                ang = (k / 3.0) * math.tau + s_idx * 0.7
                gp = build_jagged_pts(Vector((0, 0, 0.08)), Vector((math.cos(ang) * 1.45, math.sin(ang) * 1.2, 0.06)), 6, 0.16, rng)
                grp.append(create_tapered_curve_obj(f"TSGnd_{s_idx}_{k}", gp, [0.055 * (1.0 - j / 6.0) + 0.008 for j in range(7)], bolt_out_mat, 2))
            bolt_sets.append(grp)

        for f in range(frames):
            u = f / float(frames - 1)
            sw = min(1.0, u / 0.52)
            ease = 1.0 - (1.0 - sw) ** 3
            piv.rotation_euler = Euler((math.radians(10), math.radians(-105 + 148 * ease), math.radians(-22)), 'XYZ')
            sc = 0.72 + 0.38 * ease
            piv.scale = (sc, sc, sc)
            piv.keyframe_insert("rotation_euler", frame=f); piv.keyframe_insert("scale", frame=f)

            blade_a = 1.0 if u < 0.48 else max(0.0, 1.0 - (u - 0.48) / 0.42)
            bolt_active = 0.16 <= u <= 0.84
            bolt_fade = 1.0 if u < 0.56 else max(0.0, 1.0 - (u - 0.56) / 0.34)
            ink_a.outputs[0].default_value = 0.92 * max(blade_a, bolt_fade if bolt_active else 0.0)
            arc_a.outputs[0].default_value = 0.96 * blade_a
            core_a.outputs[0].default_value = max(blade_a, bolt_fade if bolt_active else 0.0)
            bo_a.outputs[0].default_value = 0.96 * (bolt_fade if bolt_active else 0.0)
            ring_a.outputs[0].default_value = 0.92 * (min(1.0, u * 3.5) * (1.0 - u ** 2))
            scorch_a.outputs[0].default_value = 0.78 * (min(1.0, u * 3.0) * max(0.0, 1.0 - u ** 1.6))
            for av in (ink_a, arc_a, core_a, bo_a, ring_a, scorch_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            r_sc = 0.45 + 0.95 * (1.0 - (1.0 - u) ** 2.5)
            static_ring.scale = (r_sc, r_sc, 1.0)
            static_ring.keyframe_insert("scale", frame=f)
            scorch.scale = (r_sc * 0.92, r_sc * 0.92, 1.0)
            scorch.keyframe_insert("scale", frame=f)

            active_set = (f // 2) % 3
            for si, grp in enumerate(bolt_sets):
                s_val = 1.0 if (bolt_active and si == active_set) else 0.001
                for o in grp:
                    o.scale = (s_val, s_val, s_val)
                    o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "thunder_slash")
        return {
            "key": "thunder_slash", "frames": frames, "cols": 6, "rows": 3, "fps": 24,
            "target_w": 208, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.84, "worldHeight": 3.55, "anchorMode": "feet",
            "targetFitStrength": 0.35, "minFitScale": 0.90, "maxFitScale": 1.32,
            "lightColor": [0.34, 0.72, 1.0], "lightIntensity": 12.8, "hdrGlowBoost": 1.76,
            "sparkCount": 20, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 4. FIRE_BALL (#40 一级火焰, MP 3, -50 — Nimble Blazing Fire-Orb Dart!)
    #    Fast, crisp Lv1 fire: swooping fiery dart -> tight cel-fire burst + tiny soot wisps!
    # =========================================================================
    def bake_fire_ball(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 14
        setup_diorama_camera(scene, 320, 320, ortho_scale=4.0, look_z=1.08, tilt_deg=18.0)

        fire_mat, _, fire_a = make_elemental_flame_mat(
            "FBFire", (0.62, 0.04, 0.01, 1), (0.98, 0.20, 0.02, 1), (1.0, 0.50, 0.04, 1), (1.0, 0.90, 0.30, 1), 1.08, 0.96)
        smoke_mat, _, smoke_a = make_elemental_smoke_mat(
            "FBSmoke", (0.008, 0.008, 0.018, 1), (0.022, 0.019, 0.042, 1), (0.10, 0.022, 0.032, 1), (0.46, 0.09, 0.016, 1), 0.84, 0.90)
        ring_mat, _, ring_a = make_unlit_cel_mat("FBRing", (1.0, 0.42, 0.06, 1), 1.06, 0.88)
        sp_mat, _, sp_a = make_unlit_cel_mat("FBSpark", (1.0, 0.78, 0.22, 1), 1.24, 1.0)

        # Punchier blazing comet orb + 4 crisp trail puffs
        orb = create_displaced_rock_mesh("FBOrb", radius=0.46, subdivisions=3, jagged=0.22, seed=40, smooth=True)
        orb.data.materials.append(fire_mat)
        wake = []
        rng = random.Random(40)
        for i in range(4):
            o = create_displaced_rock_mesh(f"FBW_{i}", radius=0.34 - i * 0.055, subdivisions=2, jagged=0.24, seed=41 + i, smooth=True)
            o.data.materials.append(fire_mat if i < 2 else smoke_mat)
            wake.append((o, (i + 1) * 0.28))

        # Punchy cel-fire radial bloom (8 flame puffs + 5 rising indigo-charcoal wisps + jagged ember cracks)
        ring = create_ground_cracks_mesh("FBFloorRing", 1.02, count=7, mat=ring_mat, z=0.04, seed=40)
        burst_f = []
        for i in range(8):
            ang = (i / 8.0) * math.tau
            o = create_displaced_rock_mesh(f"FBB_{i}", radius=rng.uniform(0.34, 0.48), subdivisions=3, jagged=0.22, seed=50 + i, smooth=True)
            o.data.materials.append(fire_mat)
            burst_f.append((o, ang, rng.uniform(0.36, 0.72), rng.uniform(0.42, 1.20)))

        burst_s = []
        for i in range(5):
            ang = (i / 5.0) * math.tau + 0.35
            o = create_displaced_rock_mesh(f"FBS_{i}", radius=rng.uniform(0.24, 0.34), subdivisions=3, jagged=0.20, seed=60 + i, smooth=True)
            o.data.materials.append(smoke_mat)
            burst_s.append((o, ang, rng.uniform(0.55, 0.85), rng.uniform(0.95, 1.65)))

        sparks = []
        for i in range(10):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"FBSp_{i}", rng.uniform(0.06, 0.11), sp_mat)
            sparks.append((o, ang, rng.uniform(0.6, 1.3), rng.uniform(0.6, 1.6)))

        start_p = Vector((1.75, -0.15, 2.75))
        hit_p = Vector((0.0, -0.04, 0.82))
        imp = 5

        for f in range(frames):
            if f < imp:
                u = f / float(imp - 1)
                cur = start_p.lerp(hit_p, u ** 1.35)
                orb.location = cur; orb.scale = (1.0, 1.0, 1.0); orb.rotation_euler = Euler((u * 4, u * 3, 0), 'XYZ')
                orb.keyframe_insert("location", frame=f); orb.keyframe_insert("scale", frame=f); orb.keyframe_insert("rotation_euler", frame=f)
                tdir = (start_p - hit_p).normalized()
                for o, d in wake:
                    o.location = cur + tdir * (d * 1.45)
                    sc = max(0.001, (1.0 - d * 0.65) * min(1.0, u * 2.2))
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)
                ring.scale = (0.001, 0.001, 1.0); ring.keyframe_insert("scale", frame=f)
                for item in burst_f: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                for item in burst_s: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                for item in sparks: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                fire_a.outputs[0].default_value = 0.96
                smoke_a.outputs[0].default_value = 0.80
                ring_a.outputs[0].default_value = 0.0
                sp_a.outputs[0].default_value = 0.0
            else:
                bu = (f - imp) / float(frames - 1 - imp)
                e = 1.0 - (1.0 - bu) ** 2.4
                orb.scale = (0.001, 0.001, 0.001); orb.keyframe_insert("scale", frame=f)
                for o, _ in wake: o.scale = (0.001, 0.001, 0.001); o.keyframe_insert("scale", frame=f)

                rsc = 0.35 + 0.95 * e
                ring.scale = (rsc, rsc, 1.0); ring.keyframe_insert("scale", frame=f)
                ring_a.outputs[0].default_value = 0.88 * max(0.0, 1.0 - bu ** 1.4)
                fire_a.outputs[0].default_value = 0.96 * (1.0 if bu < 0.42 else max(0.0, 1.0 - (bu - 0.42) / 0.50))
                smoke_a.outputs[0].default_value = 0.82 * (min(1.0, bu * 3.0) * max(0.0, 1.0 - max(0.0, bu - 0.45) / 0.55))
                sp_a.outputs[0].default_value = max(0.0, 1.0 - bu * 1.1)

                for o, ang, rad, tz in burst_f:
                    o.location = Vector((math.cos(ang) * rad * (0.18 + 0.82 * e), math.sin(ang) * rad * (0.18 + 0.82 * e) * 0.85, 0.52 + tz * e))
                    env_b = math.sin(min(1.0, (0.18 + bu * 0.92)) * math.pi) ** 0.55 if bu < 0.88 else 0.0
                    sc = max(0.001, env_b * (0.78 + 0.52 * e)) if bu < 0.88 else 0.001
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)
                for o, ang, rad, tz in burst_s:
                    o.location = Vector((math.cos(ang) * rad * (0.4 + 0.8 * e), math.sin(ang) * rad * 0.85, 0.65 + tz * e))
                    sc = max(0.001, (0.5 + 0.7 * e) * (1.0 if bu < 0.65 else max(0.0, 1.0 - (bu - 0.65) / 0.35)))
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)
                for o, ang, rad, tz in sparks:
                    o.location = Vector((math.cos(ang) * rad * e, math.sin(ang) * rad * e, 0.55 + tz * e - 0.4 * bu * bu))
                    sc = max(0.001, 1.0 - bu)
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for av in (fire_a, smoke_a, ring_a, sp_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "fire_ball")
        return {
            "key": "fire_ball", "frames": frames, "cols": 5, "rows": 3, "fps": 24,
            "target_w": 160, "target_h": 160, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.78, "worldHeight": 2.25, "anchorMode": "feet",
            "targetFitStrength": 0.42, "minFitScale": 0.88, "maxFitScale": 1.32,
            "lightColor": [1.0, 0.46, 0.12], "lightIntensity": 8.8, "hdrGlowBoost": 1.66,
            "sparkCount": 12, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 5. FIRE_PILLAR (#42 / #169 三级火焰, MP 20, -365 — Towering Inferno Vortex!)
    #    3 helical flame tongues + roaring cel-flame column + dark ash crown!
    # =========================================================================
    def bake_fire_pillar(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 22
        setup_diorama_camera(scene, 384, 480, ortho_scale=6.2, look_z=2.35, tilt_deg=18.0)

        fire_mat, _, fire_a = make_elemental_flame_mat(
            "FPFire", (0.58, 0.03, 0.01, 1), (0.96, 0.18, 0.02, 1), (1.0, 0.50, 0.04, 1), (1.0, 0.88, 0.28, 1), 1.08, 0.96)
        rib_mat, _, rib_a = make_unlit_cel_mat("FPRibbon", (1.0, 0.32, 0.03, 1), 1.04, 0.84)
        smoke_mat, _, smoke_a = make_elemental_smoke_mat(
            "FPSmoke", (0.008, 0.008, 0.018, 1), (0.022, 0.019, 0.042, 1), (0.10, 0.022, 0.032, 1), (0.48, 0.095, 0.016, 1), 0.88, 0.92)
        seal_mat, _, seal_a = make_unlit_cel_mat("FPSeal", (1.0, 0.38, 0.04, 1), 1.08, 0.92)
        emb_mat, _, emb_a = make_unlit_cel_mat("FPEmber", (1.0, 0.78, 0.22, 1), 1.24, 1.0)

        # Jagged volcanic magma fissures splitting open beneath inferno pillar (ZERO flat cog-wheel!)
        seal_out = create_ground_cracks_mesh("FPSealOut", 1.52, count=9, mat=seal_mat, z=0.04, seed=42)
        seal_in = create_ground_cracks_mesh("FPSealIn", 0.88, count=6, mat=emb_mat, z=0.06, seed=43)

        # 3 tighter vermilion-orange helical flame tongues rising in sync with core (ZERO wide pale yellow tape!)
        ribbons = []
        for i in range(3):
            r_obj = create_helical_ribbon_obj(f"FPRib_{i}", 0.52, 0.96, 3.65, 1.35, 0.22, 34, i * math.tau / 3.0, rib_mat)
            ribbons.append(r_obj)

        # 14 billowing cel-fire core puffs surging vertically through the pillar
        rng = random.Random(42)
        flames = []
        for i in range(14):
            ang = (i / 14.0) * math.tau + rng.uniform(-0.2, 0.2)
            rad = rng.uniform(0.20, 0.62)
            z_end = 0.65 + (i / 13.0) * 3.55
            o = create_displaced_rock_mesh(f"FPPuff_{i}", radius=rng.uniform(0.36, 0.58), subdivisions=3, jagged=0.22, seed=420 + i, smooth=True)
            o.data.materials.append(fire_mat)
            flames.append((o, ang, rad, z_end, rng.uniform(0.0, 0.22)))

        # 8 dark volcanic charcoal soot plumes crowning the inferno top
        smokes = []
        for i in range(8):
            ang = (i / 8.0) * math.tau + 0.2
            o = create_displaced_rock_mesh(f"FPSmk_{i}", radius=rng.uniform(0.42, 0.62), subdivisions=3, jagged=0.22, seed=450 + i, smooth=True)
            o.data.materials.append(smoke_mat)
            smokes.append((o, ang, rng.uniform(0.75, 1.22), rng.uniform(3.2, 4.4), rng.uniform(0.18, 0.34)))

        embers = []
        for i in range(18):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"FPEmb_{i}", rng.uniform(0.06, 0.12), emb_mat)
            embers.append((o, ang, rng.uniform(0.55, 1.35), rng.uniform(2.5, 4.7), rng.uniform(0.05, 0.35)))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.26)
            re = 1.0 - (1.0 - rise) ** 3
            fade_f = 1.0 if u < 0.56 else max(0.0, 1.0 - (u - 0.56) / 0.38)
            fade_s = min(1.0, u * 3.0) if u < 0.68 else max(0.0, 1.0 - (u - 0.68) / 0.32)

            seal_a.outputs[0].default_value = 0.92 * min(1.0, 0.42 + u * 4.5) * (1.0 - u ** 2)
            fire_a.outputs[0].default_value = 0.96 * fade_f
            rib_a.outputs[0].default_value = 0.86 * fade_f
            smoke_a.outputs[0].default_value = 0.88 * fade_s
            emb_a.outputs[0].default_value = fade_s
            for av in (seal_a, fire_a, rib_a, smoke_a, emb_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            seal_out.scale = (max(0.32, re * 1.12), max(0.32, re * 1.12), 1.0)
            seal_in.scale = (max(0.28, re * 1.05), max(0.28, re * 1.05), 1.0)
            seal_out.keyframe_insert("scale", frame=f)
            seal_in.keyframe_insert("scale", frame=f)

            rib_rise = 1.0 - (1.0 - min(1.0, u / 0.42)) ** 2.6
            for i, r_obj in enumerate(ribbons):
                r_xy = 0.001 if rib_rise < 0.05 else (0.72 + 0.34 * rib_rise)
                r_obj.scale = (r_xy, r_xy, max(0.001, rib_rise * (0.92 + 0.14 * u)))
                r_obj.rotation_euler = Euler((0, 0, u * 4.2 + i * 0.4), 'XYZ')
                r_obj.keyframe_insert("scale", frame=f); r_obj.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, z_end, delay in flames:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 0.92 - delay)))
                e = 1.0 - (1.0 - lu) ** 2.2
                sw = ang + lu * 2.4
                o.location = Vector((math.cos(sw) * rad * (0.6 + 0.6 * e), math.sin(sw) * rad * 0.85, 0.20 + z_end * e))
                sc = max(0.001, math.sin(min(1.0, lu * 1.08) * math.pi) ** 0.5 * (0.75 + 0.55 * e)) if lu < 0.92 else 0.001
                o.scale = (sc, sc, sc * 1.15)
                o.rotation_euler = Euler((lu * 1.8, -lu * 1.2, sw), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, z_end, delay in smokes:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                e = 1.0 - (1.0 - lu) ** 1.8
                sw = ang + lu * 1.2
                o.location = Vector((math.cos(sw) * rad * (0.5 + 0.7 * e), math.sin(sw) * rad * 0.85, 0.8 + z_end * e))
                sc = max(0.001, (0.45 + 0.85 * e) * (1.0 if lu < 0.72 else max(0.0, 1.0 - (lu - 0.72) / 0.28)))
                o.scale = (sc, sc, sc * 0.85)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, h_max, delay in embers:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                sw = ang + lu * 2.6
                o.location = Vector((math.cos(sw) * rad, math.sin(sw) * rad, 0.15 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.1)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "fire_pillar")
        return {
            "key": "fire_pillar", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 192, "target_h": 240, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.86, "worldHeight": 3.55, "anchorMode": "feet",
            "targetFitStrength": 0.38, "minFitScale": 0.88, "maxFitScale": 1.32,
            "lightColor": [1.0, 0.36, 0.08], "lightIntensity": 12.2, "hdrGlowBoost": 1.74,
            "sparkCount": 20, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 6. WIND_CUTTER (#44 一级风暴, MP 7, -65 — Tri-Blade Emerald Gale Sickles!)
    #    3 razor-sharp curved jade-mint wind-crescents + spinning emerald leaves!
    # =========================================================================
    def bake_wind_cutter(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 16
        setup_diorama_camera(scene, 352, 352, ortho_scale=4.4, look_z=1.15, tilt_deg=18.0)

        ink_mat, _, ink_a = make_unlit_cel_mat("WCInk", (0.02, 0.26, 0.18, 1), 0.72, 0.84)
        blade_mat, _, bl_a = make_unlit_cel_mat("WCBlade", (0.18, 0.90, 0.64, 1), 1.02, 0.92)
        core_mat, _, cor_a = make_unlit_cel_mat("WCCore", (0.86, 1.0, 0.94, 1), 1.28, 1.0)
        leaf_mat, _, lf_a = make_unlit_cel_mat("WCLeaf", (0.28, 0.86, 0.42, 1), 0.96, 0.96)
        ring_mat, _, rg_a = make_unlit_cel_mat("WCRing", (0.34, 0.94, 0.72, 1), 0.95, 0.80)

        gale_ring = create_floor_ring_mesh("WCGaleRing", 0.78, 0.92, 40, ring_mat, z=0.04)

        # 3 staggered curved wind sickles at varied 3D tilt angles
        sickles = []
        configs = [
            (0.00, 1.05, 26, -18, 1.15),
            (0.18, 1.45, -24, 22, 1.25),
            (0.34, 0.85, 10, -8, 1.32),
        ]
        for idx, (delay, z_pos, tx, tz, rad) in enumerate(configs):
            piv = bpy.data.objects.new(f"WCPiv_{idx}", None)
            scene.collection.objects.link(piv)
            piv.location = Vector((0.0, 0.0, z_pos))
            bi = create_tapered_crescent_blade(f"WCI_{idx}", rad * 0.96, 0.30, 132, 30, ink_mat)
            bm = create_tapered_crescent_blade(f"WCM_{idx}", rad, 0.24, 128, 30, blade_mat)
            bc = create_tapered_crescent_blade(f"WCC_{idx}", rad * 1.03, 0.075, 114, 30, core_mat)
            for o, dy in ((bi, 0.04), (bm, 0.0), (bc, -0.03)):
                o.parent = piv; o.location = Vector((0, dy, 0))
            sickles.append((piv, delay, tx, tz))

        # 12 tumbling pixel wind-leaves sweeping diagonally
        rng = random.Random(44)
        leaves = []
        for i in range(12):
            ang = rng.uniform(0, math.tau)
            o = create_curved_petal_mesh(f"WCLeaf_{i}", rng.uniform(0.18, 0.28), rng.uniform(0.08, 0.13), leaf_mat)
            leaves.append((o, ang, rng.uniform(0.65, 1.45), rng.uniform(0.3, 1.9), rng.uniform(0.0, 0.28)))

        for f in range(frames):
            u = f / float(frames - 1)
            fade = 1.0 if u < 0.62 else max(0.0, 1.0 - (u - 0.62) / 0.38)
            ink_a.outputs[0].default_value = 0.82 * fade
            bl_a.outputs[0].default_value = 0.92 * fade
            cor_a.outputs[0].default_value = fade
            lf_a.outputs[0].default_value = 0.96 * fade
            rg_a.outputs[0].default_value = 0.78 * math.sin(u * math.pi)
            for av in (ink_a, bl_a, cor_a, lf_a, rg_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            rsc = 0.55 + 0.75 * u
            gale_ring.scale = (rsc, rsc, 1.0); gale_ring.rotation_euler = Euler((0, 0, u * 4.5), 'XYZ')
            gale_ring.keyframe_insert("scale", frame=f); gale_ring.keyframe_insert("rotation_euler", frame=f)

            for idx, (piv, delay, tx, tz) in enumerate(sickles):
                lu = max(0.0, min(1.0, (u - delay) / 0.50))
                active = u >= delay and lu < 0.98
                ease = 1.0 - (1.0 - lu) ** 2.6
                s_dir = 1.0 if idx % 2 == 0 else -1.0
                piv.rotation_euler = Euler((math.radians(tx), math.radians(-110 * s_dir + 220 * s_dir * ease), math.radians(tz)), 'XYZ')
                sc = max(0.001, (0.65 + 0.55 * ease) * (1.0 if lu < 0.72 else max(0.0, 1.0 - (lu - 0.72) / 0.28))) if active else 0.001
                piv.scale = (sc, sc, sc)
                piv.keyframe_insert("rotation_euler", frame=f); piv.keyframe_insert("scale", frame=f)

            for o, ang, rad, z0, delay in leaves:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                sw = ang + lu * 3.8
                o.location = Vector((math.cos(sw) * rad * (0.6 + 0.6 * lu), math.sin(sw) * rad * 0.85, z0 + lu * 0.85))
                sc = max(0.001, math.sin(lu * math.pi) * 1.15)
                o.scale = (sc, sc, sc)
                o.rotation_euler = Euler((lu * 7.0, lu * 5.0, sw), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "wind_cutter")
        return {
            "key": "wind_cutter", "frames": frames, "cols": 4, "rows": 4, "fps": 24,
            "target_w": 176, "target_h": 176, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.78, "worldHeight": 2.15, "anchorMode": "feet",
            "targetFitStrength": 0.40, "minFitScale": 0.85, "maxFitScale": 1.25,
            "lightColor": [0.22, 0.92, 0.70], "lightIntensity": 7.8, "hdrGlowBoost": 1.48,
            "sparkCount": 14, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 7. STORM (#45 二级风暴 / #46 三级风暴 — Sculpted 3D Jade-Cyan Tornado Funnel!)
    #    6 nested helical wind ribbons widening upward + orbiting emerald leaves & pressure rings!
    # =========================================================================
    def bake_storm(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 22
        setup_diorama_camera(scene, 384, 448, ortho_scale=5.8, look_z=2.10, tilt_deg=18.0)

        outer_mat, _, out_a = make_unlit_cel_mat("StmOuter", (0.04, 0.50, 0.42, 1), 0.90, 0.54, fresnel_fade=0.8)
        edge_mat, _, edg_a = make_unlit_cel_mat("StmEdge", (0.14, 0.84, 0.64, 1), 0.98, 0.86)
        core_mat, _, cor_a = make_unlit_cel_mat("StmCore", (0.68, 1.0, 0.90, 1), 1.12, 0.90)
        leaf_mat, _, lf_a = make_unlit_cel_mat("StmLeaf", (0.16, 0.82, 0.34, 1), 0.94, 0.96)
        dust_mat, _, dst_a = make_elemental_smoke_mat(
            "StmDust", (0.014, 0.045, 0.052, 1), (0.036, 0.11, 0.12, 1), (0.08, 0.24, 0.22, 1), (0.18, 0.52, 0.42, 1), 0.68, 0.86)

        gnd_ring = create_floor_ring_mesh("StmGndRing", 0.72, 0.96, 48, edge_mat, z=0.04)

        # 6 dynamic varied-width tapered emerald gale streaks (zero uniform white coiled spring!)
        ribbons = []
        for i in range(6):
            ph = (i / 6.0) * math.tau
            is_outer = (i % 2 == 0)
            r_b = 0.40 if is_outer else 0.28
            r_t = 1.62 if is_outer else 1.24
            w = 0.30 if is_outer else (0.12 if i % 3 != 1 else 0.075)
            turns = 1.45 if is_outer else 1.75
            mat = outer_mat if is_outer else (edge_mat if i % 3 != 1 else core_mat)
            obj = create_helical_ribbon_obj(f"StmRib_{i}", r_b, r_t, 3.85, turns, w, 38, ph, mat)
            ribbons.append((obj, 1.0 if is_outer else 1.38))

        # 2 tilted horizontal pressure rings riding up the funnel
        p_rings = []
        for k in range(2):
            pr = create_floor_ring_mesh(f"StmPRing_{k}", 0.85 + k * 0.35, 1.02 + k * 0.35, 42, core_mat, z=0.0)
            p_rings.append(pr)

        # 18 orbiting leaves + 8 swirling pale-teal gale dust clouds at the funnel base
        rng = random.Random(45)
        leaves = []
        for i in range(18):
            ang = (i / 18.0) * math.tau
            o = create_curved_petal_mesh(f"StmLf_{i}", rng.uniform(0.18, 0.30), rng.uniform(0.09, 0.14), leaf_mat)
            leaves.append((o, ang, rng.uniform(0.55, 1.45), rng.uniform(0.0, 0.25), rng.uniform(2.6, 4.1)))

        dusts = []
        for i in range(8):
            ang = (i / 8.0) * math.tau
            o = create_displaced_rock_mesh(f"StmDst_{i}", radius=rng.uniform(0.28, 0.42), subdivisions=2, jagged=0.22, seed=455 + i, smooth=True)
            o.data.materials.append(dust_mat)
            dusts.append((o, ang, rng.uniform(0.75, 1.25)))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.22)
            re = 1.0 - (1.0 - rise) ** 3
            fade = 1.0 if u < 0.64 else max(0.0, 1.0 - (u - 0.64) / 0.36)
            env = re * fade

            out_a.outputs[0].default_value = 0.62 * env
            edg_a.outputs[0].default_value = 0.92 * env
            cor_a.outputs[0].default_value = 0.96 * env
            lf_a.outputs[0].default_value = 0.96 * fade
            dst_a.outputs[0].default_value = 0.72 * env
            for av in (out_a, edg_a, cor_a, lf_a, dst_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            gnd_ring.scale = (0.55 + 0.75 * re, 0.55 + 0.75 * re, 1.0)
            gnd_ring.rotation_euler = Euler((0, 0, u * 5.0), 'XYZ')
            gnd_ring.keyframe_insert("scale", frame=f); gnd_ring.keyframe_insert("rotation_euler", frame=f)

            for obj, spd in ribbons:
                wob = 0.08 * math.sin(u * math.tau * 2.0)
                obj.scale = (re * (0.92 + 0.18 * u), re * (0.92 + 0.18 * u), max(0.001, re))
                obj.rotation_euler = Euler((wob, -wob * 0.7, u * 6.8 * spd), 'XYZ')
                obj.keyframe_insert("scale", frame=f); obj.keyframe_insert("rotation_euler", frame=f)

            for k, pr in enumerate(p_rings):
                lu = (u + k * 0.35) % 1.0
                pr.location = Vector((0, 0, 0.35 + lu * 3.15))
                sc = 0.52 + 0.85 * lu
                pr.scale = (sc, sc, 1.0)
                pr.rotation_euler = Euler((math.radians(8 * (1 if k == 0 else -1)), math.radians(6), u * 6.0), 'XYZ')
                pr.keyframe_insert("location", frame=f); pr.keyframe_insert("scale", frame=f); pr.keyframe_insert("rotation_euler", frame=f)

            for o, ang, r0, delay, h_max in leaves:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                sw = ang + lu * 5.8
                rn = r0 * (0.55 + 0.95 * lu)
                o.location = Vector((math.cos(sw) * rn, math.sin(sw) * rn, 0.14 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.15)
                o.scale = (sc, sc, sc)
                o.rotation_euler = Euler((lu * 9.0, lu * 6.0, sw), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad in dusts:
                sw = ang + u * 4.2
                o.location = Vector((math.cos(sw) * rad * (0.7 + 0.5 * u), math.sin(sw) * rad * 0.85, 0.25 + u * 0.65))
                sc = max(0.001, env * 0.95)
                o.scale = (sc, sc, sc * 0.75)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "storm")
        return {
            "key": "storm", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 192, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.85, "worldHeight": 3.25, "anchorMode": "feet",
            "targetFitStrength": 0.38, "minFitScale": 0.88, "maxFitScale": 1.32,
            "lightColor": [0.18, 0.88, 0.68], "lightIntensity": 8.8, "hdrGlowBoost": 1.38,
            "sparkCount": 18, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 8. DARK_STORM (#161 恶魔风暴 — Boss 女巫 / 绿袍巫师)
    #    Cursed abyssal obsidian-violet & toxic-emerald witch cyclone + dark miasma!
    # =========================================================================
    def bake_dark_storm(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 22
        setup_diorama_camera(scene, 384, 448, ortho_scale=5.8, look_z=2.10, tilt_deg=18.0)

        dark_rib_mat, _, dr_a = make_unlit_cel_mat("DSDarkRib", (0.10, 0.02, 0.22, 1), 0.86, 0.84)
        vio_rib_mat, _, vr_a = make_unlit_cel_mat("DSVioRib", (0.48, 0.08, 0.88, 1), 0.98, 0.86)
        tox_mat, _, tx_a = make_unlit_cel_mat("DSToxic", (0.20, 0.90, 0.34, 1), 1.02, 0.84)
        miasma_mat, _, mi_a = make_elemental_smoke_mat(
            "DSMiasma", (0.008, 0.004, 0.018, 1), (0.026, 0.010, 0.056, 1), (0.12, 0.024, 0.22, 1), (0.14, 0.62, 0.22, 1), 0.56, 0.88)

        occult_ring = create_notched_rune_ring("DSOccultRing", 0.88, 1.12, 10, vio_rib_mat, z=0.04)

        ribbons = []
        for i in range(6):
            ph = (i / 6.0) * math.tau
            mat = dark_rib_mat if i % 3 == 0 else (vio_rib_mat if i % 3 == 1 else tox_mat)
            w = 0.30 if i % 3 == 0 else (0.18 if i % 3 == 1 else 0.085)
            turns = 1.45 if i % 3 == 0 else 1.75
            obj = create_helical_ribbon_obj(f"DSRib_{i}", 0.42, 1.56, 3.85, turns, w, 36, ph, mat)
            ribbons.append((obj, 1.0 + 0.22 * (i % 3)))

        rng = random.Random(161)
        # Slender ghostly dark-violet & toxic-emerald miasma wisps (ZERO chunky green broccoli clumps!)
        miasma = []
        for i in range(10):
            ang = (i / 10.0) * math.tau
            o = create_displaced_rock_mesh(f"DSMia_{i}", radius=rng.uniform(0.20, 0.30), subdivisions=2, jagged=0.38, seed=1610 + i, smooth=True)
            o.data.materials.append(miasma_mat)
            miasma.append((o, ang, rng.uniform(0.55, 1.25), rng.uniform(0.7, 3.4), rng.uniform(0.0, 0.25)))

        sparks = []
        for i in range(18):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"DSSp_{i}", rng.uniform(0.07, 0.14), tox_mat if i % 2 == 0 else vio_rib_mat)
            sparks.append((o, ang, rng.uniform(0.5, 1.45), rng.uniform(2.2, 4.1), rng.uniform(0.0, 0.3)))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.24)
            re = 1.0 - (1.0 - rise) ** 3
            fade = 1.0 if u < 0.64 else max(0.0, 1.0 - (u - 0.64) / 0.36)
            env = re * fade

            dr_a.outputs[0].default_value = 0.84 * env
            vr_a.outputs[0].default_value = 0.86 * env
            tx_a.outputs[0].default_value = 0.84 * env
            mi_a.outputs[0].default_value = 0.56 * env
            for av in (dr_a, vr_a, tx_a, mi_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            occult_ring.scale = (re * 1.15, re * 1.15, 1.0); occult_ring.rotation_euler = Euler((0, 0, -u * 3.8), 'XYZ')
            occult_ring.keyframe_insert("scale", frame=f); occult_ring.keyframe_insert("rotation_euler", frame=f)

            for obj, spd in ribbons:
                obj.scale = (re * (0.9 + 0.18 * u), re * (0.9 + 0.18 * u), max(0.001, re))
                obj.rotation_euler = Euler((0.06 * math.sin(u * 12), 0, -u * 6.5 * spd), 'XYZ')
                obj.keyframe_insert("scale", frame=f); obj.keyframe_insert("rotation_euler", frame=f)

            for o, ang, r0, z_max, delay in miasma:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                sw = ang - lu * 4.2
                rn = r0 * (0.55 + 0.8 * lu)
                o.location = Vector((math.cos(sw) * rn, math.sin(sw) * rn * 0.85, 0.25 + lu * z_max))
                sc = max(0.001, math.sin(lu * math.pi) ** 0.55 * (0.65 + 0.65 * lu))
                o.scale = (sc, sc, sc * 0.85)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, h_max, delay in sparks:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                sw = ang - lu * 5.0
                o.location = Vector((math.cos(sw) * rad, math.sin(sw) * rad, 0.2 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.1)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "dark_storm")
        return {
            "key": "dark_storm", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 192, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.85, "worldHeight": 3.25, "anchorMode": "feet",
            "targetFitStrength": 0.38, "minFitScale": 0.88, "maxFitScale": 1.32,
            "lightColor": [0.52, 0.16, 0.92], "lightIntensity": 9.2, "hdrGlowBoost": 1.42,
            "sparkCount": 18, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 9. THUNDER_BOLT (#47 一级雷电, MP 12, -90 — Single Surgical Electric Lance!)
    #    Snappy single jagged golden-cyan bolt with dark indigo ink rim (lighter than Lv2/Lv3 storm!).
    # =========================================================================
    def bake_thunder_bolt(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 14
        setup_diorama_camera(scene, 320, 448, ortho_scale=5.8, look_z=2.35, tilt_deg=18.0)

        ink_mat, _, ink_a = make_unlit_cel_mat("TBInk", (0.04, 0.08, 0.34, 1), 0.72, 0.94)
        out_mat, _, out_a = make_unlit_cel_mat("TBOut", (0.10, 0.56, 1.0, 1), 1.08, 0.96)
        cor_mat, _, cor_a = make_unlit_cel_mat("TBCor", (0.96, 0.99, 1.0, 1), 1.34, 1.0)
        rng_mat, _, rng_a = make_unlit_cel_mat("TBRng", (0.18, 0.74, 1.0, 1), 1.08, 0.92)

        floor_ring = create_ground_cracks_mesh("TBFloorRing", 0.95, count=6, mat=rng_mat, z=0.04, seed=47)

        rng = random.Random(47)
        bolt_sets = []
        for si in range(3):
            grp = []
            pts = build_jagged_pts(Vector((rng.uniform(-0.22, 0.22), 0.04, 5.15)), Vector((0.0, -0.02, 0.06)), 14, 0.24, rng)
            grp.append(create_tapered_curve_obj(f"TBI_{si}", [p + Vector((0, 0.04, 0)) for p in pts], [0.135 * (1.0 - 0.3 * (k / 14.0)) for k in range(15)], ink_mat, 3))
            grp.append(create_tapered_curve_obj(f"TBO_{si}", pts, [0.092 * (1.0 - 0.3 * (k / 14.0)) for k in range(15)], out_mat, 3))
            grp.append(create_tapered_curve_obj(f"TBC_{si}", [p + Vector((0, -0.03, 0)) for p in pts], [0.044 * (1.0 - 0.3 * (k / 14.0)) for k in range(15)], cor_mat, 3))
            # 1 short side fork + 2 short ground crackles
            fk_start = pts[5]
            fk_end = fk_start + Vector((0.75 if si % 2 == 0 else -0.75, -0.04, -1.15))
            fk_pts = build_jagged_pts(fk_start, fk_end, 6, 0.14, rng)
            grp.append(create_tapered_curve_obj(f"TBF_{si}", fk_pts, [0.048 * (1.0 - k / 6.0) + 0.008 for k in range(7)], out_mat, 2))
            for k in range(2):
                ang = k * math.pi + si * 0.8 + 0.4
                gp = build_jagged_pts(Vector((0, 0, 0.07)), Vector((math.cos(ang) * 0.95, math.sin(ang) * 0.78, 0.05)), 5, 0.11, rng)
                grp.append(create_tapered_curve_obj(f"TBG_{si}_{k}", gp, [0.042 * (1.0 - j / 5.0) + 0.006 for j in range(6)], cor_mat, 2))
            bolt_sets.append(grp)

        for f in range(frames):
            u = f / float(frames - 1)
            fade = 1.0 if u < 0.52 else max(0.0, 1.0 - (u - 0.52) / 0.48)
            ink_a.outputs[0].default_value = 0.94 * fade
            out_a.outputs[0].default_value = 0.96 * fade
            cor_a.outputs[0].default_value = fade
            rng_a.outputs[0].default_value = 0.92 * min(1.0, u * 4.0) * (1.0 - u ** 1.8)
            for av in (ink_a, out_a, cor_a, rng_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            rsc = 0.45 + 0.75 * (1.0 - (1.0 - u) ** 2.4)
            floor_ring.scale = (rsc, rsc, 1.0); floor_ring.keyframe_insert("scale", frame=f)

            act = (f // 2) % 3
            for si, grp in enumerate(bolt_sets):
                sv = 1.0 if (si == act and u < 0.88) else 0.001
                for o in grp:
                    o.scale = (sv, sv, sv); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "thunder_bolt")
        return {
            "key": "thunder_bolt", "frames": frames, "cols": 5, "rows": 3, "fps": 24,
            "target_w": 160, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.87, "worldHeight": 3.35, "anchorMode": "feet",
            "targetFitStrength": 0.35, "minFitScale": 0.88, "maxFitScale": 1.25,
            "lightColor": [0.30, 0.76, 1.0], "lightIntensity": 9.8, "hdrGlowBoost": 1.72,
            "sparkCount": 14, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 10. EXPLOSION (#50 一级爆炸 / #51 二级爆炸 — Kinetic Arcane Shockwave Blast!)
    #     Horizontal concussive twin shock-halos + radial blast spikes + dark blast dust skirt!
    # =========================================================================
    def bake_explosion(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 18
        setup_diorama_camera(scene, 384, 384, ortho_scale=5.4, look_z=1.35, tilt_deg=18.0)

        fire_mat, _, fire_a = make_elemental_flame_mat(
            "ExpFire", (0.72, 0.14, 0.01, 1), (1.0, 0.38, 0.03, 1), (1.0, 0.70, 0.10, 1), (1.0, 0.95, 0.52, 1), 1.08, 0.96)
        shock_mat, _, shk_a = make_unlit_cel_mat("ExpShock", (1.0, 0.76, 0.24, 1), 1.15, 0.90)
        dust_mat, _, dst_a = make_elemental_smoke_mat(
            "ExpDust", (0.008, 0.008, 0.018, 1), (0.022, 0.019, 0.042, 1), (0.10, 0.022, 0.032, 1), (0.48, 0.095, 0.016, 1), 0.88, 0.92)

        # Jagged blasted ground fissures + twin tilted broken kinetic shockwave crescent arcs
        gnd_ring = create_ground_cracks_mesh("ExpGnd", 1.38, count=8, mat=shock_mat, z=0.04, seed=50)
        tilt_r1 = create_floor_ring_mesh("ExpTR1", 0.78, 0.96, 44, shock_mat, z=0.0)
        tilt_r2 = create_floor_ring_mesh("ExpTR2", 0.68, 0.84, 44, shock_mat, z=0.0)
        tilt_r1.location = Vector((0, 0, 0.95)); tilt_r1.rotation_euler = Euler((math.radians(32), math.radians(22), 0), 'XYZ')
        tilt_r2.location = Vector((0, 0, 0.95)); tilt_r2.rotation_euler = Euler((math.radians(-28), math.radians(-26), 0), 'XYZ')

        # 8 radial tapered concussive blast spikes shooting outward
        spikes = []
        for i in range(8):
            ang = (i / 8.0) * math.tau + 0.2
            elev = math.radians(18 if i % 2 == 0 else 44)
            o = create_faceted_crystal_mesh(f"ExpSpk_{i}", height=1.35, radius=0.14, sides=5, mat=shock_mat)
            spikes.append((o, ang, elev))

        # Compact cel blast core + 10 horizontal blast dust clouds
        rng = random.Random(50)
        cores = []
        for i in range(9):
            ang = (i / 9.0) * math.tau
            o = create_displaced_rock_mesh(f"ExpC_{i}", radius=rng.uniform(0.38, 0.56), subdivisions=3, jagged=0.20, seed=500 + i, smooth=True)
            o.data.materials.append(fire_mat)
            cores.append((o, ang, rng.uniform(0.32, 0.75), rng.uniform(0.55, 1.45)))

        dusts = []
        for i in range(10):
            ang = (i / 10.0) * math.tau + 0.3
            o = create_displaced_rock_mesh(f"ExpD_{i}", radius=rng.uniform(0.38, 0.56), subdivisions=3, jagged=0.22, seed=520 + i, smooth=True)
            o.data.materials.append(dust_mat)
            dusts.append((o, ang, rng.uniform(0.95, 1.65), rng.uniform(0.45, 1.65)))

        for f in range(frames):
            u = f / float(frames - 1)
            e = 1.0 - (1.0 - min(1.0, u * 1.35)) ** 3
            fire_a.outputs[0].default_value = 0.96 * (1.0 if u < 0.40 else max(0.0, 1.0 - (u - 0.40) / 0.48))
            shk_a.outputs[0].default_value = 0.92 * max(0.0, 1.0 - u ** 1.35)
            dst_a.outputs[0].default_value = 0.88 * (min(1.0, u * 3.5) if u < 0.62 else max(0.0, 1.0 - (u - 0.62) / 0.38))
            for av in (fire_a, shk_a, dst_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            gsc = 0.30 + 1.65 * e
            gnd_ring.scale = (gsc, gsc, 1.0); gnd_ring.keyframe_insert("scale", frame=f)
            t1 = 0.35 + 1.55 * e; tilt_r1.scale = (t1, t1, 1.0); tilt_r1.keyframe_insert("scale", frame=f)
            t2 = 0.25 + 1.38 * e; tilt_r2.scale = (t2, t2, 1.0); tilt_r2.keyframe_insert("scale", frame=f)

            for o, ang, elev in spikes:
                d = 0.25 + 1.25 * e
                o.location = Vector((math.cos(ang) * math.cos(elev) * d, math.sin(ang) * math.cos(elev) * d, 0.85 + math.sin(elev) * d))
                # Point crystal tip outward along radial direction
                dir_v = Vector((math.cos(ang) * math.cos(elev), math.sin(ang) * math.cos(elev), math.sin(elev)))
                o.rotation_euler = dir_v.to_track_quat('Z', 'Y').to_euler()
                sc = max(0.001, math.sin(min(1.0, u * 1.45) * math.pi)) if u < 0.68 else 0.001
                o.scale = (sc * 0.9, sc * 0.9, sc * 1.15)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("rotation_euler", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, tz in cores:
                o.location = Vector((math.cos(ang) * rad * e, math.sin(ang) * rad * e * 0.85, 0.50 + tz * e))
                sc = max(0.001, math.sin(min(1.0, u * 1.25) * math.pi) ** 0.5 * (0.8 + 0.6 * e)) if u < 0.82 else 0.001
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, tz in dusts:
                o.location = Vector((math.cos(ang) * rad * (0.35 + 0.9 * e), math.sin(ang) * rad * 0.85, 0.30 + tz * e + u * 0.35))
                sc = max(0.001, (0.45 + 0.85 * e) * (1.0 if u < 0.68 else max(0.0, 1.0 - (u - 0.68) / 0.32)))
                o.scale = (sc, sc, sc * 0.82)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "explosion")
        return {
            "key": "explosion", "frames": frames, "cols": 6, "rows": 3, "fps": 22,
            "target_w": 192, "target_h": 192, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.75, "worldHeight": 2.65, "anchorMode": "feet",
            "targetFitStrength": 0.38, "minFitScale": 0.88, "maxFitScale": 1.32,
            "lightColor": [1.0, 0.50, 0.14], "lightIntensity": 11.5, "hdrGlowBoost": 1.75,
            "sparkCount": 20, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 11. MEGA_EXPLOSION (#52 / #171 三级爆炸 — Hero Lv26 & Boss 黑暗将军!)
    #     Implosion pinch -> triple kinetic shock-halos + charred basalt debris + soot crown!
    # =========================================================================
    def bake_mega_explosion(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 24
        setup_diorama_camera(scene, 448, 448, ortho_scale=6.8, look_z=2.15, tilt_deg=18.0)

        fire_mat, _, fire_a = make_elemental_flame_mat(
            "MExpFire", (0.56, 0.03, 0.01, 1), (0.98, 0.22, 0.02, 1), (1.0, 0.60, 0.06, 1), (1.0, 0.94, 0.44, 1), 1.10, 0.96)
        shock_mat, _, shk_a = make_unlit_cel_mat("MExpShock", (1.0, 0.68, 0.16, 1), 1.16, 0.92)
        pinch_mat, _, pnc_a = make_unlit_cel_mat("MExpPinch", (1.0, 0.56, 0.10, 1), 1.24, 0.96)
        smoke_mat, _, smk_a = make_elemental_smoke_mat(
            "MExpSmk", (0.008, 0.008, 0.018, 1), (0.022, 0.019, 0.042, 1), (0.10, 0.022, 0.032, 1), (0.48, 0.095, 0.016, 1), 0.90, 0.92)
        rock_mat, _ = make_volcanic_rock_mat("MExpRock")

        # Implosion compression arcs (f=0..4)
        pinch_ring = create_floor_ring_mesh("MExpPinch", 1.15, 1.38, 44, pinch_mat, z=0.05)
        pinch_orb = create_displaced_rock_mesh("MExpPinchOrb", radius=0.45, subdivisions=2, jagged=0.44, seed=52, smooth=False)
        pinch_orb.data.materials.append(pinch_mat)
        pinch_orb.location = Vector((0, 0, 1.15))

        # 3 staggered kinetic shockwaves: jagged ground fracture + 2 tilted broken crescent arcs
        rings = [
            (create_ground_cracks_mesh("MExpR0", 1.75, count=10, mat=shock_mat, z=0.04, seed=52), (0, 0, 0.04), (0, 0, 0), 0.0),
            (create_floor_ring_mesh("MExpR1", 0.85, 1.06, 48, shock_mat, z=0.0), (0, 0, 1.18), (34, 24, 0), 0.06),
            (create_floor_ring_mesh("MExpR2", 0.80, 0.98, 48, shock_mat, z=0.0), (0, 0, 1.25), (-30, -28, 0), 0.12),
        ]
        for o, loc, rot, _ in rings:
            o.location = Vector(loc)
            o.rotation_euler = Euler(tuple(math.radians(a) for a in rot), 'XYZ')

        rng = random.Random(171)
        flames = []
        for i in range(16):
            ang = (i / 16.0) * math.tau + rng.uniform(-0.15, 0.15)
            tier = i % 3
            rad = (0.55, 0.95, 0.65)[tier] * rng.uniform(0.8, 1.2)
            tz = (0.65, 1.55, 2.45)[tier] + rng.uniform(-0.2, 0.35)
            o = create_displaced_rock_mesh(f"MExpF_{i}", radius=rng.uniform(0.46, 0.72), subdivisions=3, jagged=0.22, seed=1710 + i, smooth=True)
            o.data.materials.append(fire_mat)
            flames.append((o, ang, rad, tz, rng.uniform(0.0, 0.08)))

        smokes = []
        for i in range(12):
            ang = (i / 12.0) * math.tau + 0.2
            tier = i % 2
            rad = (1.65, 1.35)[tier] * rng.uniform(0.85, 1.15)
            tz = (0.95, 3.15)[tier] + rng.uniform(-0.15, 0.35)
            o = create_displaced_rock_mesh(f"MExpS_{i}", radius=rng.uniform(0.46, 0.68), subdivisions=3, jagged=0.22, seed=1740 + i, smooth=True)
            o.data.materials.append(smoke_mat)
            smokes.append((o, ang, rad, tz, rng.uniform(0.08, 0.22)))

        rocks = []
        for i in range(14):
            ang = (i / 14.0) * math.tau + rng.uniform(-0.2, 0.2)
            o = create_displaced_rock_mesh(f"MExpRk_{i}", radius=rng.uniform(0.12, 0.22), subdivisions=1, jagged=0.45, seed=1770 + i)
            o.data.materials.append(rock_mat)
            rocks.append((o, Vector((math.cos(ang) * rng.uniform(1.8, 3.3), math.sin(ang) * rng.uniform(1.4, 2.5), rng.uniform(2.6, 4.9)))))

        imp = 4
        for f in range(frames):
            if f < imp:
                u = f / float(imp - 1)
                ps = max(0.18, 1.45 - 1.25 * (u ** 1.5))
                pinch_ring.scale = (ps, ps, 1.0); pinch_ring.keyframe_insert("scale", frame=f)
                pinch_orb.scale = (ps * 0.9, ps * 0.9, ps * 0.9); pinch_orb.keyframe_insert("scale", frame=f)
                pnc_a.outputs[0].default_value = 0.96 * (0.72 + 0.28 * u)
                fire_a.outputs[0].default_value = 0.0; shk_a.outputs[0].default_value = 0.0; smk_a.outputs[0].default_value = 0.0
                for o, _, _, _ in rings: o.scale = (0.001, 0.001, 1.0); o.keyframe_insert("scale", frame=f)
                for item in flames: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                for item in smokes: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                for item in rocks: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
            else:
                bu = (f - imp) / float(frames - 1 - imp)
                e = 1.0 - (1.0 - min(1.0, bu * 1.4)) ** 3
                pinch_ring.scale = (0.001, 0.001, 1.0); pinch_ring.keyframe_insert("scale", frame=f)
                pinch_orb.scale = (0.001, 0.001, 0.001); pinch_orb.keyframe_insert("scale", frame=f)
                pnc_a.outputs[0].default_value = 0.0
                fire_a.outputs[0].default_value = 0.96 * (1.0 if bu < 0.36 else max(0.0, 1.0 - (bu - 0.36) / 0.36))
                shk_a.outputs[0].default_value = 0.94 * max(0.0, 1.0 - bu ** 1.45)
                smk_a.outputs[0].default_value = 0.90 * (min(1.0, bu * 3.5) if bu < 0.65 else max(0.0, 1.0 - (bu - 0.65) / 0.35))

                for o, _, _, dly in rings:
                    lu = max(0.0, min(1.0, (bu - dly) / max(0.2, 0.9 - dly)))
                    le = 1.0 - (1.0 - lu) ** 2.6
                    sc = max(0.001, (0.35 + 1.85 * le) if bu >= dly else 0.001)
                    o.scale = (sc, sc, 1.0); o.keyframe_insert("scale", frame=f)

                for o, ang, rad, tz, dly in flames:
                    lu = max(0.0, min(1.0, (bu - dly) / max(0.25, 0.78 - dly)))
                    le = 1.0 - (1.0 - lu) ** 2.4
                    # Keep fiery heart tightly nested inside the billowing indigo smoke (ZERO scattered popcorn balls at 80%!)
                    o.location = Vector((math.cos(ang) * rad * (0.24 + 0.54 * le), math.sin(ang) * rad * 0.68, 0.25 + tz * (0.85 * le) + lu * 0.28))
                    sc = max(0.001, math.sin(min(1.0, lu * 1.15) * math.pi) ** 0.55 * (0.88 + 0.55 * le)) if lu < 0.85 else 0.001
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

                for o, ang, rad, tz, dly in smokes:
                    lu = max(0.0, min(1.0, (bu - dly) / max(0.25, 1.0 - dly)))
                    le = 1.0 - (1.0 - lu) ** 2.0
                    o.location = Vector((math.cos(ang) * rad * (0.35 + 1.02 * le), math.sin(ang) * rad * 0.85, 0.35 + tz * le + lu * 0.6))
                    sc = max(0.001, (0.55 + 0.92 * le) * (1.0 if lu < 0.72 else max(0.0, 1.0 - (lu - 0.72) / 0.28)))
                    o.scale = (sc, sc, sc * 0.88)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

                for o, vel in rocks:
                    pos = Vector((0, 0, 0.5)) + vel * (bu * 1.15) + Vector((0, 0, -4.6 * bu * bu))
                    pos.z = max(0.08, pos.z)
                    o.location = pos
                    sc = max(0.001, 1.0 if bu < 0.75 else max(0.0, 1.0 - (bu - 0.75) / 0.25))
                    o.scale = (sc, sc, sc); o.rotation_euler = Euler((bu * 8, bu * 6, bu * 4), 'XYZ')
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for av in (pnc_a, fire_a, shk_a, smk_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "mega_explosion")
        return {
            "key": "mega_explosion", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 224, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.82, "worldHeight": 3.70, "anchorMode": "feet",
            "targetFitStrength": 0.36, "minFitScale": 0.90, "maxFitScale": 1.36,
            "lightColor": [1.0, 0.42, 0.10], "lightIntensity": 14.0, "hdrGlowBoost": 1.82,
            "sparkCount": 24, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 12. BUFF_ATK (#53~#56 愤怒/会心/致命/追魂一击 — Blazing War-Spirit Aura!)
    #     Notched scarlet-gold battle crest + 4 upward flame ribbons + rising golden diamonds!
    # =========================================================================
    def bake_buff_atk(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 20
        setup_diorama_camera(scene, 352, 416, ortho_scale=4.5, look_z=1.50, tilt_deg=18.0)

        scarlet_mat, _, sc_a = make_unlit_cel_mat("BAScarlet", (0.86, 0.06, 0.04, 1), 0.98, 0.86)
        gold_mat, _, gd_a = make_unlit_cel_mat("BAGold", (1.0, 0.62, 0.08, 1), 1.02, 0.92)
        crest_mat, _, cr_a = make_unlit_cel_mat("BACrest", (0.94, 0.22, 0.06, 1), 1.00, 0.90)
        sp_mat, _, sp_a = make_unlit_cel_mat("BASpark", (1.0, 0.78, 0.22, 1), 1.14, 1.0)

        crest_out = create_notched_rune_ring("BACrestOut", 0.86, 1.06, 8, crest_mat, z=0.04)
        crest_in = create_floor_ring_mesh("BACrestIn", 0.54, 0.62, 36, gold_mat, z=0.05)

        # 4 aggressive upward-spiralling scarlet & gold battle-aura ribbons wrapping hero
        ribbons = []
        for i in range(4):
            ph = (i / 4.0) * math.tau
            mat = scarlet_mat if i % 2 == 0 else gold_mat
            w = 0.28 if i % 2 == 0 else 0.16
            o = create_helical_ribbon_obj(f"BARib_{i}", 0.76, 0.94, 2.75, 1.15, w, 32, ph, mat)
            ribbons.append((o, 1.0 if i % 2 == 0 else 1.25))

        # 18 rising diamond power-sparks (double-ended tiny crystals pointing UP!)
        rng = random.Random(53)
        chevrons = []
        for i in range(18):
            ang = (i / 18.0) * math.tau
            o = create_faceted_crystal_mesh(f"BAChev_{i}", height=0.28, radius=0.075, sides=4, mat=sp_mat if i % 2 == 0 else scarlet_mat, double_ended=True)
            chevrons.append((o, ang, rng.uniform(0.55, 1.12), rng.uniform(0.0, 0.32), rng.uniform(1.9, 3.0)))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.24)
            re = 1.0 - (1.0 - rise) ** 3
            fade = 1.0 if u < 0.66 else max(0.0, 1.0 - (u - 0.66) / 0.34)
            env = re * fade

            sc_a.outputs[0].default_value = 0.88 * env
            gd_a.outputs[0].default_value = 0.96 * env
            cr_a.outputs[0].default_value = 0.92 * env
            sp_a.outputs[0].default_value = fade
            for av in (sc_a, gd_a, cr_a, sp_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            crest_out.scale = (re * (0.95 + 0.16 * u), re * (0.95 + 0.16 * u), 1.0)
            crest_out.rotation_euler = Euler((0, 0, u * 2.6), 'XYZ')
            crest_in.scale = (re * 1.0, re * 1.0, 1.0); crest_in.rotation_euler = Euler((0, 0, -u * 3.4), 'XYZ')
            crest_out.keyframe_insert("scale", frame=f); crest_out.keyframe_insert("rotation_euler", frame=f)
            crest_in.keyframe_insert("scale", frame=f); crest_in.keyframe_insert("rotation_euler", frame=f)

            for o, spd in ribbons:
                o.scale = (re, re, max(0.001, re * (0.85 + 0.25 * u)))
                o.rotation_euler = Euler((0, 0, u * 3.8 * spd), 'XYZ')
                o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, delay, h_max in chevrons:
                lu = max(0.0, min(1.0, (u - delay) / max(0.25, 1.0 - delay)))
                o.location = Vector((math.cos(ang) * rad, math.sin(ang) * rad, 0.15 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) ** 0.55 * 1.15)
                o.scale = (sc, sc, sc * 1.35)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "buff_atk")
        return {
            "key": "buff_atk", "frames": frames, "cols": 5, "rows": 4, "fps": 20,
            "target_w": 176, "target_h": 208, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.84, "worldHeight": 2.45, "anchorMode": "feet",
            "targetFitStrength": 0.42, "minFitScale": 0.88, "maxFitScale": 1.28,
            "lightColor": [1.0, 0.28, 0.10], "lightIntensity": 6.5, "hdrGlowBoost": 1.26,
            "sparkCount": 16, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 13. DEFEND (#-1 防御架势 & #64~#69 防御/守护 — Faceted Sapphire-Gold Hex-Aegis!)
    #     7 crystalline hexagonal shield plates with golden brass rims assembling around hero!
    # =========================================================================
    def bake_defend(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 20
        setup_diorama_camera(scene, 352, 384, ortho_scale=4.3, look_z=1.30, tilt_deg=18.0)

        face_mat, _, fc_a = make_unlit_cel_mat("DefFace", (0.08, 0.42, 0.92, 1), 0.78, 0.16)
        rim_mat, _, rm_a = make_unlit_cel_mat("DefRim", (0.98, 0.80, 0.28, 1), 1.00, 0.96)
        ring_mat, _, rg_a = make_unlit_cel_mat("DefRing", (0.20, 0.72, 1.0, 1), 0.98, 0.90)
        glint_mat, _, gl_a = make_unlit_cel_mat("DefGlint", (0.72, 0.94, 1.0, 1), 1.22, 1.0)

        fortress = create_notched_rune_ring("DefFortress", 0.86, 1.04, 6, ring_mat, z=0.04)
        inner_r = create_floor_ring_mesh("DefInner", 0.62, 0.69, 36, rim_mat, z=0.05)

        # 7 slender-framed translucent crystal hex-aegis plates forming a clean protective ward (hero 100% readable behind glass!)
        plates = []
        for i in range(6):
            ang = (i / 6.0) * math.tau + math.pi / 6.0
            pl = create_hex_shield_plate(f"DefHex_{i}", radius=0.40, rim_width=0.048, mat_face=face_mat, mat_rim=rim_mat)
            plates.append((pl, ang, 1.02, 0.96 + (0.18 if i % 2 == 0 else -0.10), i * 0.04))
        top_pl = create_hex_shield_plate("DefHexTop", radius=0.34, rim_width=0.046, mat_face=face_mat, mat_rim=rim_mat)
        plates.append((top_pl, -math.pi * 0.5, 0.92, 1.54, 0.14))

        # Crisp lock-in star glint when shields snap shut
        lock_glint = create_star_spark_obj("DefLockGlint", 0.30, glint_mat)
        lock_glint.location = Vector((0.0, -1.02, 1.15))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.28)
            re = 1.0 - (1.0 - rise) ** 3
            fade = 1.0 if u < 0.66 else max(0.0, 1.0 - (u - 0.66) / 0.34)
            env = re * fade

            # Subtle crystal shimmer right at lock-in (keeps glass gossamer <= 0.22 alpha so hero face NEVER washes out!)
            pulse = 1.0 + 0.30 * math.exp(-((u - 0.36) / 0.08) ** 2)
            fc_a.outputs[0].default_value = min(0.22, 0.16 * env * pulse)
            rm_a.outputs[0].default_value = 0.96 * env
            rg_a.outputs[0].default_value = 0.90 * env
            gl_a.outputs[0].default_value = math.exp(-((u - 0.36) / 0.09) ** 2)
            for av in (fc_a, rm_a, rg_a, gl_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            fortress.scale = (re * 1.06, re * 1.06, 1.0); fortress.rotation_euler = Euler((0, 0, u * 1.2), 'XYZ')
            inner_r.scale = (re, re, 1.0); inner_r.rotation_euler = Euler((0, 0, -u * 1.6), 'XYZ')
            fortress.keyframe_insert("scale", frame=f); fortress.keyframe_insert("rotation_euler", frame=f)
            inner_r.keyframe_insert("scale", frame=f); inner_r.keyframe_insert("rotation_euler", frame=f)

            for pl, ang, rad, z_pos, dly in plates:
                lu = max(0.0, min(1.0, (u - dly) / 0.28))
                le = 1.0 - (1.0 - lu) ** 3
                cur_a = ang + u * 0.45
                cur_r = rad * (1.35 - 0.35 * le)
                pl.location = Vector((math.cos(cur_a) * cur_r, math.sin(cur_a) * cur_r, z_pos))
                # Face outward radially
                pl.rotation_euler = Euler((0, 0, cur_a + math.pi * 0.5), 'XYZ')
                sc = max(0.001, le * (1.0 if u < 0.72 else max(0.0, 1.0 - (u - 0.72) / 0.28)))
                pl.scale = (sc, sc, sc)
                pl.keyframe_insert("location", frame=f); pl.keyframe_insert("rotation_euler", frame=f); pl.keyframe_insert("scale", frame=f)

            g_sc = max(0.001, math.exp(-((u - 0.36) / 0.09) ** 2) * 1.35)
            lock_glint.scale = (g_sc, g_sc, g_sc)
            lock_glint.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "defend")
        return {
            "key": "defend", "frames": frames, "cols": 5, "rows": 4, "fps": 20,
            "target_w": 176, "target_h": 192, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.82, "worldHeight": 2.25, "anchorMode": "feet",
            "targetFitStrength": 0.42, "minFitScale": 0.88, "maxFitScale": 1.25,
            "lightColor": [0.24, 0.72, 1.0], "lightIntensity": 5.5, "hdrGlowBoost": 1.18,
            "sparkCount": 12, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 14. HEAL_ALL (#60~#63/#172 群体回复 / 祝福光环 / 七彩花瓣 / 彩虹泉水)
    #     Spring-mint silk veil + 28 fluttering pastel-rainbow blossom petals!
    # =========================================================================
    def bake_heal_all(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 24
        setup_diorama_camera(scene, 384, 416, ortho_scale=4.6, look_z=1.55, tilt_deg=18.0)

        mint_mat, _, mn_a = make_unlit_cel_mat("HAMint", (0.08, 0.78, 0.42, 1), 0.92, 0.64)
        gold_mat, _, gd_a = make_unlit_cel_mat("HAGold", (0.98, 0.76, 0.16, 1), 0.96, 0.88)
        ring_mat, _, rg_a = make_unlit_cel_mat("HARing", (0.14, 0.86, 0.50, 1), 0.96, 0.86)

        # 6 vivid saturated Rainbow-Castle spring blossom hues (sakura rose, coral, gold, emerald, sky, violet)
        petal_colors = [
            (0.98, 0.24, 0.48, 1),
            (1.0, 0.52, 0.14, 1),
            (0.98, 0.82, 0.16, 1),
            (0.14, 0.86, 0.44, 1),
            (0.18, 0.72, 1.0, 1),
            (0.62, 0.32, 0.98, 1),
        ]
        petal_mats = []
        petal_alphas = []
        for idx, col in enumerate(petal_colors):
            pm, _, pa = make_unlit_cel_mat(f"HAPetal_{idx}", col, 0.96, 0.96)
            petal_mats.append(pm); petal_alphas.append(pa)

        floral_out = create_notched_rune_ring("HAFloralOut", 0.92, 1.06, 8, ring_mat, z=0.04)
        floral_in = create_floor_ring_mesh("HAFloralIn", 0.58, 0.66, 40, gold_mat, z=0.05)

        # 2 gentle spiraling mint-emerald silk veils wrapping ally
        veils = [
            create_helical_ribbon_obj("HAVeil_0", 0.78, 1.02, 2.75, 1.1, 0.24, 34, 0.0, mint_mat),
            create_helical_ribbon_obj("HAVeil_1", 0.78, 1.02, 2.75, 1.1, 0.14, 34, math.pi, gold_mat),
        ]

        # 28 fluttering curved pastel-rainbow blossom petals + 16 dew stars
        rng = random.Random(61)
        petals = []
        for i in range(28):
            ang = (i / 28.0) * math.tau + rng.uniform(-0.2, 0.2)
            o = create_curved_petal_mesh(f"HAPet_{i}", rng.uniform(0.18, 0.28), rng.uniform(0.10, 0.16), petal_mats[i % len(petal_mats)])
            petals.append((o, ang, rng.uniform(0.42, 1.25), rng.uniform(0.0, 0.34), rng.uniform(2.1, 3.3), rng.uniform(1.2, 2.6)))

        stars = []
        for i in range(16):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"HASt_{i}", rng.uniform(0.06, 0.11), gold_mat)
            stars.append((o, ang, rng.uniform(0.4, 1.2), rng.uniform(0.05, 0.35), rng.uniform(1.8, 3.1)))

        for f in range(frames):
            u = f / float(frames - 1)
            rise = min(1.0, u / 0.24)
            re = 1.0 - (1.0 - rise) ** 3
            fade = 1.0 if u < 0.66 else max(0.0, 1.0 - (u - 0.66) / 0.34)
            env = re * fade

            mn_a.outputs[0].default_value = 0.68 * env
            gd_a.outputs[0].default_value = 0.92 * env
            rg_a.outputs[0].default_value = 0.88 * env
            for av in (mn_a, gd_a, rg_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)
            for pa in petal_alphas:
                pa.outputs[0].default_value = 0.96 * fade
                pa.outputs[0].keyframe_insert("default_value", frame=f)

            floral_out.scale = (re * 1.08, re * 1.08, 1.0); floral_out.rotation_euler = Euler((0, 0, u * 1.6), 'XYZ')
            floral_in.scale = (re, re, 1.0); floral_in.rotation_euler = Euler((0, 0, -u * 2.2), 'XYZ')
            floral_out.keyframe_insert("scale", frame=f); floral_out.keyframe_insert("rotation_euler", frame=f)
            floral_in.keyframe_insert("scale", frame=f); floral_in.keyframe_insert("rotation_euler", frame=f)

            for idx, v in enumerate(veils):
                v.scale = (re, re, max(0.001, re))
                v.rotation_euler = Euler((0, 0, u * (2.6 if idx == 0 else -2.2)), 'XYZ')
                v.keyframe_insert("scale", frame=f); v.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, dly, h_max, flt in petals:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                sw = ang + lu * 2.1
                rn = rad * (0.82 + 0.28 * math.sin(lu * math.pi))
                o.location = Vector((math.cos(sw) * rn, math.sin(sw) * rn, 0.14 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) ** 0.5 * 1.15)
                o.scale = (sc, sc, sc)
                o.rotation_euler = Euler((math.sin(lu * 6.0 * flt) * 0.8, math.cos(lu * 5.0 * flt) * 0.7, sw), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, dly, h_max in stars:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                o.location = Vector((math.cos(ang - lu * 1.4) * rad, math.sin(ang - lu * 1.4) * rad, 0.18 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.1)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "heal_all")
        return {
            "key": "heal_all", "frames": frames, "cols": 6, "rows": 4, "fps": 20,
            "target_w": 192, "target_h": 208, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.84, "worldHeight": 2.48, "anchorMode": "feet",
            "targetFitStrength": 0.40, "minFitScale": 0.88, "maxFitScale": 1.25,
            "lightColor": [0.28, 0.94, 0.60], "lightIntensity": 6.2, "hdrGlowBoost": 1.22,
            "sparkCount": 18, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 15. MP_RESTORE (#33 魔法药水 / #34 魔法圣水 — Sapphire Mana Crystal Vortex!)
    #     Royal-blue starlight ring + cobalt spirals + ascending faceted sapphire crystals!
    # =========================================================================
    def bake_mp_restore(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 18
        setup_diorama_camera(scene, 320, 384, ortho_scale=4.2, look_z=1.35, tilt_deg=18.0)

        sap_mat, _, sp_a = make_cel_crystal_mat(
            "MPSapphire", (0.04, 0.14, 0.52, 1), (0.10, 0.38, 0.96, 1), (0.30, 0.72, 1.0, 1), (0.76, 0.96, 1.0, 1), 0.96, 0.94)
        cyn_mat, _, cy_a = make_unlit_cel_mat("MPCyan", (0.24, 0.76, 1.0, 1), 1.02, 0.94)
        ring_mat, _, rg_a = make_unlit_cel_mat("MPRing", (0.14, 0.56, 1.0, 1), 0.98, 0.90)

        ring = create_notched_rune_ring("MPFloorRing", 0.76, 0.92, 6, ring_mat, z=0.04)
        threads = [
            create_helical_ribbon_obj("MPTh_0", 0.68, 0.88, 2.45, 1.35, 0.14, 32, 0.0, sap_mat),
            create_helical_ribbon_obj("MPTh_1", 0.68, 0.88, 2.45, 1.35, 0.09, 32, math.pi, cyn_mat),
        ]

        rng = random.Random(33)
        shards = []
        for i in range(14):
            ang = (i / 14.0) * math.tau
            o = create_faceted_crystal_mesh(f"MPShd_{i}", height=rng.uniform(0.22, 0.34), radius=rng.uniform(0.06, 0.095), sides=6, mat=sap_mat if i % 2 == 0 else cyn_mat, double_ended=True)
            shards.append((o, ang, rng.uniform(0.45, 1.02), rng.uniform(0.0, 0.30), rng.uniform(1.8, 2.75)))

        stars = []
        for i in range(12):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"MPSt_{i}", rng.uniform(0.055, 0.10), cyn_mat)
            stars.append((o, ang, rng.uniform(0.4, 1.05), rng.uniform(0.05, 0.35), rng.uniform(1.7, 2.7)))

        for f in range(frames):
            u = f / float(frames - 1)
            re = 1.0 - (1.0 - min(1.0, u / 0.26)) ** 3
            fade = 1.0 if u < 0.65 else max(0.0, 1.0 - (u - 0.65) / 0.35)
            env = re * fade
            sp_a.outputs[0].default_value = 0.92 * env
            cy_a.outputs[0].default_value = 0.96 * env
            rg_a.outputs[0].default_value = 0.90 * env
            for av in (sp_a, cy_a, rg_a): av.outputs[0].keyframe_insert("default_value", frame=f)

            ring.scale = (re, re, 1.0); ring.rotation_euler = Euler((0, 0, u * 2.2), 'XYZ')
            ring.keyframe_insert("scale", frame=f); ring.keyframe_insert("rotation_euler", frame=f)

            for idx, t in enumerate(threads):
                t.scale = (re, re, max(0.001, re))
                t.rotation_euler = Euler((0, 0, u * (3.4 if idx == 0 else 2.8)), 'XYZ')
                t.keyframe_insert("scale", frame=f); t.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, dly, h_max in shards:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                sw = ang + lu * 2.4
                o.location = Vector((math.cos(sw) * rad, math.sin(sw) * rad, 0.15 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) ** 0.55 * 1.1)
                o.scale = (sc, sc, sc); o.rotation_euler = Euler((0.2, 0.2, lu * 4.5), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, dly, h_max in stars:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                o.location = Vector((math.cos(ang - lu * 1.6) * rad, math.sin(ang - lu * 1.6) * rad, 0.18 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.1)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "mp_restore")
        return {
            "key": "mp_restore", "frames": frames, "cols": 6, "rows": 3, "fps": 20,
            "target_w": 160, "target_h": 192, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.85, "worldHeight": 2.20, "anchorMode": "feet",
            "targetFitStrength": 0.40, "minFitScale": 0.88, "maxFitScale": 1.25,
            "lightColor": [0.20, 0.58, 1.0], "lightIntensity": 5.5, "hdrGlowBoost": 1.22,
            "sparkCount": 14, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 16. DARK_FIRE (#160 恶魔火焰 / #163/#164 地狱烈焰 — 女巫/巴拉姆/最终魔王索蒙!)
    #     Abyssal obsidian-violet & electric-magenta demon flames + black miasma!
    # =========================================================================
    def bake_dark_fire(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 22
        setup_diorama_camera(scene, 384, 448, ortho_scale=5.8, look_z=2.05, tilt_deg=18.0)

        # 4-tier sinister abyssal hellfire cel shader: midnight obsidian -> royal violet -> crimson-magenta -> hot violet-rose heart (ZERO white-pink marshmallows!)
        hfire_mat, _, hf_a = make_elemental_flame_mat(
            "DFHellfire", (0.06, 0.004, 0.14, 1), (0.36, 0.02, 0.62, 1), (0.86, 0.08, 0.46, 1), (1.0, 0.46, 0.72, 1), 1.02, 0.96)
        miasma_mat, _, mi_a = make_elemental_smoke_mat(
            "DFMiasma", (0.006, 0.003, 0.014, 1), (0.020, 0.008, 0.044, 1), (0.12, 0.016, 0.20, 1), (0.46, 0.05, 0.30, 1), 0.90, 0.90)
        seal_mat, _, sl_a = make_unlit_cel_mat("DFSeal", (0.80, 0.08, 0.48, 1), 1.02, 0.92)
        tongue_mat, _, tg_a = make_unlit_cel_mat("DFTongue", (0.58, 0.06, 0.88, 1), 1.00, 0.86)
        emb_mat, _, em_a = make_unlit_cel_mat("DFEmber", (1.0, 0.24, 0.62, 1), 1.18, 1.0)

        seal = create_ground_cracks_mesh("DFSeal", 1.50, count=9, mat=seal_mat, z=0.04, seed=163)
        tongues = [create_helical_ribbon_obj(f"DFTg_{i}", 0.52, 1.06, 3.45, 1.35, 0.22, 34, i * math.tau / 3.0, tongue_mat) for i in range(3)]

        rng = random.Random(163)
        flames = []
        for i in range(14):
            ang = (i / 14.0) * math.tau + rng.uniform(-0.2, 0.2)
            o = create_displaced_rock_mesh(f"DFF_{i}", radius=rng.uniform(0.36, 0.60), subdivisions=3, jagged=0.26, seed=1630 + i, smooth=True)
            o.data.materials.append(hfire_mat)
            flames.append((o, ang, rng.uniform(0.35, 0.92), rng.uniform(0.65, 3.05), rng.uniform(0.0, 0.20)))

        miasma = []
        for i in range(10):
            ang = (i / 10.0) * math.tau + 0.25
            o = create_displaced_rock_mesh(f"DFM_{i}", radius=rng.uniform(0.42, 0.62), subdivisions=3, jagged=0.24, seed=1660 + i, smooth=True)
            o.data.materials.append(miasma_mat)
            miasma.append((o, ang, rng.uniform(0.85, 1.38), rng.uniform(2.2, 3.85), rng.uniform(0.16, 0.32)))

        embers = []
        for i in range(16):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"DFE_{i}", rng.uniform(0.06, 0.12), emb_mat)
            embers.append((o, ang, rng.uniform(0.5, 1.35), rng.uniform(2.2, 4.1), rng.uniform(0.05, 0.35)))

        for f in range(frames):
            u = f / float(frames - 1)
            re = 1.0 - (1.0 - min(1.0, u / 0.24)) ** 3
            fade_f = 1.0 if u < 0.56 else max(0.0, 1.0 - (u - 0.56) / 0.38)
            fade_m = min(1.0, u * 3.0) if u < 0.66 else max(0.0, 1.0 - (u - 0.66) / 0.34)

            sl_a.outputs[0].default_value = 0.92 * min(1.0, 0.42 + u * 4.5) * (1.0 - u ** 2)
            hf_a.outputs[0].default_value = 0.96 * fade_f
            tg_a.outputs[0].default_value = 0.88 * fade_f
            mi_a.outputs[0].default_value = 0.90 * fade_m
            em_a.outputs[0].default_value = fade_m
            for av in (sl_a, hf_a, tg_a, mi_a, em_a): av.outputs[0].keyframe_insert("default_value", frame=f)

            seal.scale = (max(0.32, re * 1.15), max(0.32, re * 1.15), 1.0)
            seal.keyframe_insert("scale", frame=f)

            for i, tg in enumerate(tongues):
                t_xy = 0.001 if re < 0.05 else (0.8 + 0.3 * re)
                tg.scale = (t_xy, t_xy, max(0.001, re))
                tg.rotation_euler = Euler((0, 0, -u * 4.5 + i * 0.4), 'XYZ')
                tg.keyframe_insert("scale", frame=f); tg.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, z_end, dly in flames:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 0.92 - dly)))
                e = 1.0 - (1.0 - lu) ** 2.2
                sw = ang - lu * 2.2
                o.location = Vector((math.cos(sw) * rad * (0.55 + 0.65 * e), math.sin(sw) * rad * 0.85, 0.22 + z_end * e))
                sc = max(0.001, math.sin(min(1.0, lu * 1.08) * math.pi) ** 0.5 * (0.78 + 0.55 * e)) if lu < 0.92 else 0.001
                o.scale = (sc, sc, sc * 1.12)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, z_end, dly in miasma:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                e = 1.0 - (1.0 - lu) ** 1.8
                sw = ang - lu * 1.4
                o.location = Vector((math.cos(sw) * rad * (0.5 + 0.72 * e), math.sin(sw) * rad * 0.85, 0.75 + z_end * e))
                sc = max(0.001, (0.48 + 0.85 * e) * (1.0 if lu < 0.70 else max(0.0, 1.0 - (lu - 0.70) / 0.30)))
                o.scale = (sc, sc, sc * 0.88)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            for o, ang, rad, h_max, dly in embers:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                sw = ang - lu * 2.4
                o.location = Vector((math.cos(sw) * rad, math.sin(sw) * rad, 0.16 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.1)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "dark_fire")
        return {
            "key": "dark_fire", "frames": frames, "cols": 6, "rows": 4, "fps": 20,
            "target_w": 192, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.84, "worldHeight": 3.30, "anchorMode": "feet",
            "targetFitStrength": 0.38, "minFitScale": 0.88, "maxFitScale": 1.35,
            "lightColor": [0.76, 0.14, 0.92], "lightIntensity": 10.5, "hdrGlowBoost": 1.46,
            "sparkCount": 20, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 17. DARK (#175 死亡召唤 — Boss 黑暗精灵王 & 最终魔王黑暗魔神索蒙!)
    #     Reaper's Void Singularity: pitch-black eclipse orb w/ razor violet corona +
    #     6 curved phantom scythe-tendrils imploding -> ghostly soul-shard shatter!
    # =========================================================================
    def bake_dark(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 24
        setup_diorama_camera(scene, 416, 448, ortho_scale=5.8, look_z=1.75, tilt_deg=18.0)

        void_mat, _, vd_a = make_void_corona_mat("DkVoid", (0.004, 0.002, 0.012, 1), (0.72, 0.16, 1.0, 1), 1.48, 0.98)
        scythe_mat, _, scy_a = make_unlit_cel_mat("DkScythe", (0.54, 0.10, 0.96, 1), 1.08, 0.94)
        scy_core_mat, _, scc_a = make_unlit_cel_mat("DkScyCore", (0.94, 0.76, 1.0, 1), 1.32, 0.98)
        ring_mat, _, rg_a = make_unlit_cel_mat("DkRing", (0.58, 0.14, 0.98, 1), 1.06, 0.92)
        mist_mat, _, mst_a = make_elemental_smoke_mat(
            "DkMist", (0.008, 0.004, 0.016, 1), (0.028, 0.010, 0.056, 1), (0.14, 0.025, 0.24, 1), (0.46, 0.08, 0.72, 1), 0.90, 0.90)

        eclipse_ring = create_notched_rune_ring("DkFloorRing", 0.96, 1.20, 12, ring_mat, z=0.04)

        # Hovering pitch-black eclipse singularity orb
        orb = create_displaced_rock_mesh("DkVoidOrb", radius=0.72, subdivisions=3, jagged=0.08, seed=175, smooth=True)
        orb.data.materials.append(void_mat)
        orb.location = Vector((0, 0, 1.35))

        # 6 curved phantom reaper scythe-tendrils coiling inward into the void orb
        tendrils = []
        for i in range(6):
            ang0 = (i / 6.0) * math.tau
            pts = []
            rads = []
            for s in range(13):
                t = s / 12.0
                r = 2.05 * (1.0 - t) + 0.18
                a = ang0 + t * 1.65
                z = 1.35 + (0.95 if i % 2 == 0 else -0.75) * (1.0 - t) + math.sin(t * math.pi) * 0.35
                pts.append(Vector((math.cos(a) * r, math.sin(a) * r * 0.85, max(0.12, z))))
                rads.append(0.11 * math.sin(t * math.pi) + 0.015)
            o_t = create_tapered_curve_obj(f"DkTend_{i}", pts, rads, scythe_mat if i % 2 == 0 else scy_core_mat, 3)
            tendrils.append((o_t, ang0))

        # Shatter burst: 20 sharp cel-faceted obsidian-amethyst soul spears + 8 jagged rising shadow wisps (ZERO round grape-balls!)
        shard_mat, _, _ = make_cel_crystal_mat(
            "DkShard", (0.04, 0.01, 0.12, 1), (0.36, 0.06, 0.72, 1), (0.72, 0.24, 1.0, 1), (0.96, 0.80, 1.0, 1), 1.04, 0.96)
        rng = random.Random(175)
        shards = []
        for i in range(20):
            ang = (i / 20.0) * math.tau + rng.uniform(-0.14, 0.14)
            elev = rng.uniform(-0.28, 0.68)
            o = create_faceted_crystal_mesh(f"DkShd_{i}", height=rng.uniform(0.55, 0.92), radius=rng.uniform(0.065, 0.11), sides=4, mat=shard_mat if i % 3 != 0 else scy_core_mat, double_ended=True)
            shards.append((o, Vector((math.cos(ang) * math.cos(elev), math.sin(ang) * math.cos(elev) * 0.85, math.sin(elev))).normalized(), rng.uniform(1.8, 3.1)))

        # Tall twisted obsidian shadow-wraith ribbons rising around the shatter blast
        mists = []
        for i in range(6):
            ph = (i / 6.0) * math.tau
            o = create_helical_ribbon_obj(f"DkWraith_{i}", 0.45, 1.48, 3.15, 0.95, 0.20, 28, ph, mist_mat)
            mists.append((o, ph, 1.0, 1.0))

        burst_f = 13
        for f in range(frames):
            u = f / float(frames - 1)
            if f < burst_f:
                pu = f / float(burst_f - 1)
                pe = 1.0 - (1.0 - pu) ** 2.2
                # Orb grows menacingly then compresses sharply just before shatter
                osc = (0.25 + 1.05 * pe) if pu < 0.82 else (1.30 - (pu - 0.82) * 3.8)
                orb.scale = (max(0.15, osc), max(0.15, osc), max(0.15, osc))
                orb.rotation_euler = Euler((pu * 2.0, pu * 1.5, pu * 3.0), 'XYZ')
                orb.keyframe_insert("scale", frame=f); orb.keyframe_insert("rotation_euler", frame=f)

                vd_a.outputs[0].default_value = 0.98 * min(1.0, pu * 3.0)
                scy_a.outputs[0].default_value = 0.94 * math.sin(pu * math.pi) ** 0.45
                scc_a.outputs[0].default_value = 0.98 * math.sin(pu * math.pi) ** 0.45
                rg_a.outputs[0].default_value = 0.92 * min(1.0, pu * 3.0)
                mst_a.outputs[0].default_value = 0.0

                eclipse_ring.scale = (0.4 + 0.85 * pe, 0.4 + 0.85 * pe, 1.0)
                eclipse_ring.rotation_euler = Euler((0, 0, -pu * 3.2), 'XYZ')
                eclipse_ring.keyframe_insert("scale", frame=f); eclipse_ring.keyframe_insert("rotation_euler", frame=f)

                for o_t, _ in tendrils:
                    tsc = max(0.001, 1.25 - 0.75 * pu)
                    o_t.scale = (tsc, tsc, tsc)
                    o_t.rotation_euler = Euler((0, 0, -pu * 2.8), 'XYZ')
                    o_t.keyframe_insert("scale", frame=f); o_t.keyframe_insert("rotation_euler", frame=f)
                for item in shards: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
                for item in mists: item[0].scale = (0.001, 0.001, 0.001); item[0].keyframe_insert("scale", frame=f)
            else:
                bu = (f - burst_f) / float(frames - 1 - burst_f)
                be = 1.0 - (1.0 - bu) ** 2.6
                orb.scale = (0.001, 0.001, 0.001); orb.keyframe_insert("scale", frame=f)
                for o_t, _ in tendrils: o_t.scale = (0.001, 0.001, 0.001); o_t.keyframe_insert("scale", frame=f)

                vd_a.outputs[0].default_value = 0.0
                scy_a.outputs[0].default_value = 0.94 * max(0.0, 1.0 - bu ** 1.3)
                scc_a.outputs[0].default_value = 0.98 * max(0.0, 1.0 - bu ** 1.2)
                rg_a.outputs[0].default_value = 0.92 * max(0.0, 1.0 - bu ** 1.4)
                mst_a.outputs[0].default_value = 0.90 * (min(1.0, bu * 4.0) if bu < 0.55 else max(0.0, 1.0 - (bu - 0.55) / 0.45))

                eclipse_ring.scale = (1.25 + 0.75 * be, 1.25 + 0.75 * be, 1.0)
                eclipse_ring.rotation_euler = Euler((0, 0, -3.2 - bu * 2.5), 'XYZ')
                eclipse_ring.keyframe_insert("scale", frame=f); eclipse_ring.keyframe_insert("rotation_euler", frame=f)

                for o, dvec, spd in shards:
                    o.location = Vector((0, 0, 1.35)) + dvec * (spd * be)
                    o.rotation_euler = dvec.to_track_quat('Z', 'Y').to_euler()
                    sc = max(0.001, 1.0 - bu)
                    o.scale = (sc, sc, sc * 1.4)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("rotation_euler", frame=f); o.keyframe_insert("scale", frame=f)

                for o, ang, rad, tz in mists:
                    o.location = Vector((0.0, 0.0, 0.12))
                    sc = max(0.001, (0.45 + 0.85 * be) * (1.0 if bu < 0.62 else max(0.0, 1.0 - (bu - 0.62) / 0.38)))
                    o.scale = (sc, sc, max(0.001, be * 1.15))
                    o.rotation_euler = Euler((0, 0, -bu * 3.6 + ang * 0.2), 'XYZ')
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for av in (vd_a, scy_a, scc_a, rg_a, mst_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "dark")
        return {
            "key": "dark", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 208, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.81, "worldHeight": 3.35, "anchorMode": "feet",
            "targetFitStrength": 0.36, "minFitScale": 0.90, "maxFitScale": 1.35,
            "lightColor": [0.58, 0.16, 1.0], "lightIntensity": 11.2, "hdrGlowBoost": 1.45,
            "sparkCount": 20, "sparkShape": "Sphere",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 18. EARTH_LIGHT (#177 大地之光 — Boss 亚辛守护神 AOE -800!)
    #     Ancient Guardian Tectonic Solar Judgment: jagged golden-amber quartz spires
    #     erupting UPWARD from cracked glowing earth fissures + upward solar beams!
    # =========================================================================
    def bake_earth_light(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 24
        setup_diorama_camera(scene, 416, 480, ortho_scale=6.4, look_z=2.30, tilt_deg=18.0)

        # Crisp cel-faceted ancient earth gemstones (dark bronze shadow -> amber/gold/jade mid -> luminous rim)
        amber_mat, _, am_a = make_cel_crystal_mat(
            "ELAmber", (0.28, 0.11, 0.02, 1), (0.86, 0.42, 0.05, 1), (1.0, 0.72, 0.16, 1), (1.0, 0.92, 0.54, 1), 0.98, 0.96)
        gold_mat, _, gd_a = make_cel_crystal_mat(
            "ELGold", (0.34, 0.18, 0.03, 1), (0.94, 0.62, 0.10, 1), (1.0, 0.84, 0.28, 1), (1.0, 0.96, 0.70, 1), 1.00, 0.96)
        jade_mat, _, jd_a = make_cel_crystal_mat(
            "ELJade", (0.04, 0.20, 0.14, 1), (0.14, 0.64, 0.36, 1), (0.38, 0.90, 0.56, 1), (0.78, 1.0, 0.82, 1), 0.96, 0.95)
        fiss_mat, _, fs_a = make_unlit_cel_mat("ELFiss", (1.0, 0.68, 0.14, 1), 1.04, 0.94)
        # Sculpted volumetric upward-surging luminous golden solar aurora chalice (ZERO stiff straight bars!)
        veil_mat, _, vl_a, vl_scroll = make_volumetric_caustic_beam_mat(
            "ELSolarVeil", (1.0, 0.66, 0.12, 1), (1.0, 0.95, 0.56, 1), emit_strength=1.48, alpha=0.86, noise_xy=2.4, noise_z=0.38)
        core_veil_mat, _, cv_a, cv_scroll = make_volumetric_caustic_beam_mat(
            "ELCoreVeil", (1.0, 0.80, 0.24, 1), (1.0, 0.98, 0.76, 1), emit_strength=1.55, alpha=0.68, noise_xy=3.1, noise_z=0.45)
        ribbon_mat, _, rb_a = make_unlit_cel_mat("ELRibbon", (1.0, 0.80, 0.24, 1), 1.12, 0.88)
        crown_mat, _, cr_a = make_unlit_cel_mat("ELCrown", (1.0, 0.88, 0.44, 1), 1.16, 0.90)
        earth_mat, _, er_a = make_unlit_cel_mat("ELEarth", (0.22, 0.12, 0.05, 1), 0.76, 0.94)

        fissure_out = create_ground_cracks_mesh("ELFissOut", 1.88, count=11, mat=fiss_mat, z=0.04, seed=177)
        fissure_in = create_ground_cracks_mesh("ELFissIn", 1.05, count=7, mat=gold_mat, z=0.06, seed=178)

        # 12 dramatic sculpted golden-quartz & ancient-jade tectonic crystal spires bursting UP from the earth!
        rng = random.Random(177)
        spires = []
        for i in range(12):
            ang = (i / 12.0) * math.tau + 0.14
            is_inner = (i % 2 == 0)
            rad = rng.uniform(0.55, 0.92) if is_inner else rng.uniform(1.05, 1.56)
            h_sp = rng.uniform(1.85, 2.75) if is_inner else rng.uniform(1.15, 1.90)
            r_sp = rng.uniform(0.24, 0.36) if is_inner else rng.uniform(0.16, 0.26)
            mat = gold_mat if i % 3 == 0 else (amber_mat if i % 3 == 1 else jade_mat)
            o = create_faceted_crystal_mesh(f"ELSpire_{i}", height=h_sp, radius=r_sp, sides=6, mat=mat)
            tilt_out = math.radians(rng.uniform(10, 26))
            spires.append((o, ang, rad, tilt_out, rng.uniform(0.0, 0.14)))

        # Sculpted fluted golden solar chalice plume erupting FROM crystal crater & blooming into ethereal sky!
        solar_veil = create_flared_light_veil(
            "ELSolarVeil", r_bot=0.78, r_waist=0.66, r_top=1.92, height=4.75,
            waist_t=0.22, flute_amp=0.18, flutes=7, twist=-1.8, mat=veil_mat)
        solar_veil.location = Vector((0.0, 0.16, 0.08))
        core_veil = create_flared_light_veil(
            "ELCoreVeil", r_bot=0.48, r_waist=0.40, r_top=1.18, height=3.65,
            waist_t=0.20, flute_amp=0.14, flutes=5, twist=1.6, mat=core_veil_mat)
        core_veil.location = Vector((0.0, 0.22, 0.08))

        # 2 sweeping golden solar energy ribbons surging dynamically up from the crystal cluster
        solar_ribs = [
            create_helical_ribbon_obj("ELRib_0", 0.72, 1.48, 3.65, 1.05, 0.22, 34, 0.0, ribbon_mat),
            create_helical_ribbon_obj("ELRib_1", 0.72, 1.48, 3.65, 1.05, 0.14, 34, math.pi, crown_mat),
        ]
        # Expanding tilted golden solar shock-crown rising off the crystal tips
        solar_crown = create_floor_ring_mesh("ELSolarCrown", 0.88, 1.04, 48, crown_mat, z=0.0)

        # 18 flying ancient bronze-rock & faceted gold shards + 22 rising golden diamond star-motes
        chunks = []
        for i in range(18):
            ang = (i / 18.0) * math.tau + rng.uniform(-0.2, 0.2)
            o = create_faceted_crystal_mesh(f"ELChk_{i}", height=rng.uniform(0.22, 0.38), radius=rng.uniform(0.075, 0.13), sides=5, mat=earth_mat if i % 2 == 0 else gold_mat, double_ended=True)
            chunks.append((o, Vector((math.cos(ang) * rng.uniform(1.1, 2.4), math.sin(ang) * rng.uniform(0.9, 1.9), rng.uniform(2.8, 4.9)))))

        motes = []
        for i in range(22):
            ang = rng.uniform(0, math.tau)
            o = create_star_spark_obj(f"ELMote_{i}", rng.uniform(0.065, 0.14), crown_mat)
            motes.append((o, ang, rng.uniform(0.42, 1.55), rng.uniform(0.04, 0.30), rng.uniform(2.4, 4.4)))

        for f in range(frames):
            u = f / float(frames - 1)
            re = 1.0 - (1.0 - min(1.0, u / 0.26)) ** 3
            fade = 1.0 if u < 0.62 else max(0.0, 1.0 - (u - 0.62) / 0.38)
            env = re * fade

            am_a.outputs[0].default_value = 0.96 * env
            gd_a.outputs[0].default_value = 0.96 * env
            jd_a.outputs[0].default_value = 0.95 * env
            fs_a.outputs[0].default_value = 0.94 * env
            vl_a.outputs[0].default_value = 0.86 * env
            cv_a.outputs[0].default_value = 0.68 * env
            # Surge upward FROM earth into sky!
            vl_scroll.outputs[0].default_value = -u * 2.4
            cv_scroll.outputs[0].default_value = -u * 3.1 + 0.8
            rb_a.outputs[0].default_value = 0.88 * env
            cr_a.outputs[0].default_value = 0.90 * math.sin(u * math.pi) ** 0.55
            er_a.outputs[0].default_value = 0.94 * fade
            for av in (am_a, gd_a, jd_a, fs_a, vl_a, cv_a, vl_scroll, cv_scroll, rb_a, cr_a, er_a):
                av.outputs[0].keyframe_insert("default_value", frame=f)

            fissure_out.scale = (re * 1.16, re * 1.16, 1.0)
            fissure_in.scale = (re * 1.10, re * 1.10, 1.0)
            fissure_out.keyframe_insert("scale", frame=f)
            fissure_in.keyframe_insert("scale", frame=f)

            for o, ang, rad, tilt, dly in spires:
                lu = max(0.0, min(1.0, (u - dly) / 0.24))
                le = 1.0 - (1.0 - lu) ** 3
                o.location = Vector((math.cos(ang) * rad, math.sin(ang) * rad * 0.85, 0.02))
                o.rotation_euler = Euler((-math.sin(ang) * tilt, math.cos(ang) * tilt, ang), 'XYZ')
                sc_z = max(0.001, le * (1.0 if u < 0.66 else max(0.0, 1.0 - (u - 0.66) / 0.34)))
                o.scale = (max(0.001, le), max(0.001, le), sc_z)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("rotation_euler", frame=f); o.keyframe_insert("scale", frame=f)

            solar_veil.scale = (max(0.001, re * (0.88 + 0.22 * u)), max(0.001, re * (0.88 + 0.22 * u)), max(0.001, re))
            solar_veil.rotation_euler = Euler((0, 0, -u * 1.15), 'XYZ')
            solar_veil.keyframe_insert("scale", frame=f); solar_veil.keyframe_insert("rotation_euler", frame=f)

            core_veil.scale = (max(0.001, re * (0.92 + 0.16 * u)), max(0.001, re * (0.92 + 0.16 * u)), max(0.001, re))
            core_veil.rotation_euler = Euler((0, 0, u * 1.45), 'XYZ')
            core_veil.keyframe_insert("scale", frame=f); core_veil.keyframe_insert("rotation_euler", frame=f)

            for idx_r, r_obj in enumerate(solar_ribs):
                r_xy = 0.001 if re < 0.05 else (0.78 + 0.30 * re)
                r_obj.scale = (r_xy, r_xy, max(0.001, re * (0.85 + 0.24 * u)))
                r_obj.rotation_euler = Euler((0, 0, u * (3.2 if idx_r == 0 else -2.6)), 'XYZ')
                r_obj.keyframe_insert("scale", frame=f); r_obj.keyframe_insert("rotation_euler", frame=f)

            solar_crown.location = Vector((0.0, 0.0, 0.65 + u * 2.55))
            csc = 0.65 + 1.05 * re
            solar_crown.scale = (csc, csc, 1.0)
            solar_crown.rotation_euler = Euler((math.radians(12), math.radians(-8), u * 3.0), 'XYZ')
            solar_crown.keyframe_insert("location", frame=f); solar_crown.keyframe_insert("scale", frame=f); solar_crown.keyframe_insert("rotation_euler", frame=f)

            for o, vel in chunks:
                pos = Vector((0, 0, 0.2)) + vel * u + Vector((0, 0, -2.6 * u * u))
                pos.z = max(0.06, pos.z)
                o.location = pos
                sc = max(0.001, math.sin(u * math.pi) ** 0.45)
                o.scale = (sc, sc, sc); o.rotation_euler = Euler((u * 7, u * 5, u * 3), 'XYZ')
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f); o.keyframe_insert("rotation_euler", frame=f)

            for o, ang, rad, dly, h_max in motes:
                lu = max(0.0, min(1.0, (u - dly) / max(0.25, 1.0 - dly)))
                sw = ang + lu * 1.4
                o.location = Vector((math.cos(sw) * rad * (0.65 + 0.55 * lu), math.sin(sw) * rad * 0.78, 0.35 + lu * h_max))
                sc = max(0.001, math.sin(lu * math.pi) * 1.2)
                o.scale = (sc, sc, sc)
                o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "earth_light")
        return {
            "key": "earth_light", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 208, "target_h": 240, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.85, "worldHeight": 3.85, "anchorMode": "feet",
            "targetFitStrength": 0.35, "minFitScale": 0.90, "maxFitScale": 1.35,
            "lightColor": [1.0, 0.74, 0.22], "lightIntensity": 10.5, "hdrGlowBoost": 1.32,
            "sparkCount": 22, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    # =========================================================================
    # 19. RAINBOW_NOVA (#200 七彩星爆 — Rainbow Castle 7-Gem Prismatic Supernova!)
    #     7 jewel-colored prism beams spiral into a diamond core -> 7-color crystal starflower burst!
    # =========================================================================
    def bake_rainbow_nova(work_dir):
        DEPTH_MASK_NODES.clear()
        scene = clear_scene()
        frames = 24
        setup_diorama_camera(scene, 416, 448, ortho_scale=5.8, look_z=1.75, tilt_deg=18.0)

        # The 7 Rainbow Castle Gems (红橙黄绿青蓝紫) — true jewel-faceted cel crystal shaders (deep shadow -> rich mid -> crystal specular!)
        gem_palettes = [
            ((0.36, 0.02, 0.06, 1), (0.94, 0.10, 0.20, 1), (1.0, 0.36, 0.44, 1), (1.0, 0.80, 0.84, 1)),  # Ruby
            ((0.38, 0.12, 0.01, 1), (0.98, 0.42, 0.04, 1), (1.0, 0.68, 0.18, 1), (1.0, 0.90, 0.62, 1)),  # Amber
            ((0.38, 0.24, 0.01, 1), (0.96, 0.76, 0.06, 1), (1.0, 0.90, 0.28, 1), (1.0, 0.98, 0.74, 1)),  # Topaz
            ((0.02, 0.28, 0.12, 1), (0.08, 0.82, 0.34, 1), (0.34, 0.96, 0.56, 1), (0.80, 1.0, 0.86, 1)), # Emerald
            ((0.02, 0.26, 0.38, 1), (0.06, 0.76, 0.96, 1), (0.36, 0.92, 1.0, 1), (0.82, 0.98, 1.0, 1)),  # Aquamarine
            ((0.04, 0.10, 0.44, 1), (0.14, 0.34, 0.98, 1), (0.40, 0.64, 1.0, 1), (0.82, 0.90, 1.0, 1)),  # Sapphire
            ((0.22, 0.03, 0.42, 1), (0.64, 0.14, 0.96, 1), (0.82, 0.44, 1.0, 1), (0.96, 0.80, 1.0, 1)),  # Amethyst
        ]
        gem_mats, gem_alphas = [], []
        for idx, (cs, cm, cl, cr) in enumerate(gem_palettes):
            gm, _, ga = make_cel_crystal_mat(f"RNGem_{idx}", cs, cm, cl, cr, 0.98, 0.96)
            gem_mats.append(gm); gem_alphas.append(ga)
        core_mat, _, cor_a = make_cel_crystal_mat(
            "RNCore", (0.45, 0.34, 0.62, 1), (0.88, 0.82, 1.0, 1), (1.0, 0.96, 0.86, 1), (1.0, 1.0, 1.0, 1), 1.15, 0.98)
        ring_mat, _, rg_a = make_unlit_cel_mat("RNRing", (1.0, 0.82, 0.38, 1), 1.00, 0.90)
        halo_mat, _, hl_a = make_unlit_cel_mat("RNHalo", (0.98, 0.76, 0.94, 1), 1.02, 0.84)

        floor_ring = create_notched_rune_ring("RNFloor", 0.95, 1.15, 7, ring_mat, z=0.04)
        # 2 tilted hairline prismatic shockwave halos around the converging diamond star!
        halo1 = create_floor_ring_mesh("RNHalo1", 0.92, 1.02, 48, halo_mat, z=0.0)
        halo2 = create_floor_ring_mesh("RNHalo2", 0.78, 0.87, 48, ring_mat, z=0.0)
        halo1.location = Vector((0, 0, 1.38)); halo1.rotation_euler = Euler((math.radians(32), math.radians(24), 0), 'XYZ')
        halo2.location = Vector((0, 0, 1.38)); halo2.rotation_euler = Euler((math.radians(-30), math.radians(-26), 0), 'XYZ')

        prism_core = create_faceted_crystal_mesh("RNCoreGem", height=0.88, radius=0.34, sides=7, mat=core_mat, double_ended=True)
        prism_core.location = Vector((0, 0, 1.38))

        # 7 faceted jewel-cut Rainbow Gems orbiting inward (f=0..9) + 7 graceful curved prismatic lotus-wing crescents + 7 ribbon trails!
        orbit_gems = []
        burst_rays = []
        star_streaks = []
        for i in range(7):
            ang = (i / 7.0) * math.tau
            og = create_faceted_crystal_mesh(f"RNOGem_{i}", height=0.46, radius=0.16, sides=6, mat=gem_mats[i], double_ended=True)
            orbit_gems.append((og, ang))
            # Graceful curved sweeping prismatic crescent-wing petal (ZERO stiff straight stick!)
            br = create_tapered_crescent_blade(f"RNWing_{i}", radius_outer=1.65, thickness=0.34, arc_deg=92, segs=28, mat=gem_mats[i])
            burst_rays.append((br, ang))
            # Graceful helical rainbow prism ribbon blooming outward on burst
            sr = create_helical_ribbon_obj(f"RNRib_{i}", 0.25, 1.82, 2.55, 0.72, 0.14, 26, ang, gem_mats[i])
            sr.location = Vector((0, 0, 0.42))
            star_streaks.append((sr, ang))

        rng = random.Random(200)
        motes = []
        for i in range(32):
            ang = (i / 32.0) * math.tau
            elev = rng.uniform(-0.32, 0.75)
            o = create_star_spark_obj(f"RNMote_{i}", rng.uniform(0.08, 0.16), gem_mats[i % 7])
            motes.append((o, Vector((math.cos(ang) * math.cos(elev), math.sin(ang) * math.cos(elev) * 0.85, math.sin(elev))).normalized(), rng.uniform(1.6, 3.1)))

        imp = 9
        for f in range(frames):
            if f < imp:
                pu = f / float(imp - 1)
                pe = pu ** 1.35
                cor_a.outputs[0].default_value = min(0.98, pu * 2.5)
                rg_a.outputs[0].default_value = 0.90 * min(1.0, pu * 2.5)
                hl_a.outputs[0].default_value = 0.0
                for ga in gem_alphas: ga.outputs[0].default_value = 0.96 * min(1.0, pu * 3.0)

                floor_ring.scale = (0.4 + 0.7 * pu, 0.4 + 0.7 * pu, 1.0)
                floor_ring.rotation_euler = Euler((0, 0, pu * 2.8), 'XYZ')
                floor_ring.keyframe_insert("scale", frame=f); floor_ring.keyframe_insert("rotation_euler", frame=f)

                halo1.scale = (0.001, 0.001, 1.0); halo1.keyframe_insert("scale", frame=f)
                halo2.scale = (0.001, 0.001, 1.0); halo2.keyframe_insert("scale", frame=f)

                psc = 0.16 + 0.88 * pe
                prism_core.scale = (psc, psc, psc); prism_core.rotation_euler = Euler((0, 0, pu * 5.0), 'XYZ')
                prism_core.keyframe_insert("scale", frame=f); prism_core.keyframe_insert("rotation_euler", frame=f)

                for og, ang in orbit_gems:
                    r = 1.95 * (1.0 - pe) + 0.14
                    a = ang + pu * 3.2
                    og.location = Vector((math.cos(a) * r, math.sin(a) * r * 0.85, 1.38 + math.sin(a * 2.0) * 0.25 * (1.0 - pe)))
                    og.scale = (1.0, 1.0, 1.0); og.rotation_euler = Euler((pu * 4, 0, a), 'XYZ')
                    og.keyframe_insert("location", frame=f); og.keyframe_insert("scale", frame=f); og.keyframe_insert("rotation_euler", frame=f)

                for br, _ in burst_rays: br.scale = (0.001, 0.001, 0.001); br.keyframe_insert("scale", frame=f)
                for sr, _ in star_streaks: sr.scale = (0.001, 0.001, 0.001); sr.keyframe_insert("scale", frame=f)
                for m, _, _ in motes: m.scale = (0.001, 0.001, 0.001); m.keyframe_insert("scale", frame=f)
            else:
                bu = (f - imp) / float(frames - 1 - imp)
                be = 1.0 - (1.0 - bu) ** 2.6
                fade = 1.0 if bu < 0.52 else max(0.0, 1.0 - (bu - 0.52) / 0.48)
                cor_a.outputs[0].default_value = max(0.0, 0.98 - bu * 1.45)
                rg_a.outputs[0].default_value = 0.90 * fade
                hl_a.outputs[0].default_value = 0.84 * max(0.0, 1.0 - bu ** 1.3)
                for ga in gem_alphas: ga.outputs[0].default_value = 0.96 * fade

                floor_ring.scale = (1.1 + 0.85 * be, 1.1 + 0.85 * be, 1.0)
                floor_ring.rotation_euler = Euler((0, 0, 2.8 + bu * 2.2), 'XYZ')
                floor_ring.keyframe_insert("scale", frame=f); floor_ring.keyframe_insert("rotation_euler", frame=f)

                hs1 = 0.42 + 1.65 * be
                hs2 = 0.35 + 1.45 * be
                halo1.scale = (hs1, hs1, 1.0); halo1.rotation_euler = Euler((math.radians(32), math.radians(24), bu * 3.5), 'XYZ')
                halo2.scale = (hs2, hs2, 1.0); halo2.rotation_euler = Euler((math.radians(-30), math.radians(-26), -bu * 4.0), 'XYZ')
                halo1.keyframe_insert("scale", frame=f); halo1.keyframe_insert("rotation_euler", frame=f)
                halo2.keyframe_insert("scale", frame=f); halo2.keyframe_insert("rotation_euler", frame=f)

                psc = max(0.001, (1.05 + 0.55 * be) * max(0.0, 1.0 - bu * 1.45))
                prism_core.scale = (psc, psc, psc); prism_core.keyframe_insert("scale", frame=f)
                for og, _ in orbit_gems: og.scale = (0.001, 0.001, 0.001); og.keyframe_insert("scale", frame=f)

                for idx, (br, ang) in enumerate(burst_rays):
                    a = ang + bu * 1.45
                    tilt_x = math.radians(24 + (idx % 3) * 14)
                    br.location = Vector((0, 0, 1.38))
                    br.rotation_euler = Euler((tilt_x, math.radians(-18 + (idx % 2) * 36), a), 'XYZ')
                    sc_w = max(0.001, math.sin(min(1.0, bu * 1.10) * math.pi) ** 0.45 * (0.48 + 0.88 * be))
                    br.scale = (sc_w, sc_w, sc_w)
                    br.keyframe_insert("location", frame=f); br.keyframe_insert("rotation_euler", frame=f); br.keyframe_insert("scale", frame=f)

                for sr, ang in star_streaks:
                    sc_r = max(0.001, (0.35 + 0.92 * be) * fade)
                    sr.scale = (sc_r, sc_r, max(0.001, (0.35 + 0.85 * be)))
                    sr.rotation_euler = Euler((0, 0, bu * 2.8), 'XYZ')
                    sr.keyframe_insert("scale", frame=f); sr.keyframe_insert("rotation_euler", frame=f)

                for o, dvec, spd in motes:
                    o.location = Vector((0, 0, 1.38)) + dvec * (spd * be)
                    sc = max(0.001, (1.0 - bu) * 1.25)
                    o.scale = (sc, sc, sc)
                    o.keyframe_insert("location", frame=f); o.keyframe_insert("scale", frame=f)

            cor_a.outputs[0].keyframe_insert("default_value", frame=f)
            rg_a.outputs[0].keyframe_insert("default_value", frame=f)
            hl_a.outputs[0].keyframe_insert("default_value", frame=f)
            for ga in gem_alphas: ga.outputs[0].keyframe_insert("default_value", frame=f)

        fp, bp = render_frames(scene, frames, True, work_dir, "rainbow_nova")
        return {
            "key": "rainbow_nova", "frames": frames, "cols": 6, "rows": 4, "fps": 22,
            "target_w": 208, "target_h": 224, "has_back": True,
            "pivotX": 0.5, "pivotY": 0.81, "worldHeight": 3.45, "anchorMode": "feet",
            "targetFitStrength": 0.36, "minFitScale": 0.90, "maxFitScale": 1.35,
            "lightColor": [1.0, 0.74, 0.92], "lightIntensity": 10.5, "hdrGlowBoost": 1.34,
            "sparkCount": 26, "sparkShape": "Circle",
            "front_paths": fp, "back_paths": bp,
        }

    return [
        ("hit_spark", bake_hit_spark),
        ("double_slash", bake_double_slash),
        ("thunder_slash", bake_thunder_slash),
        ("fire_ball", bake_fire_ball),
        ("fire_pillar", bake_fire_pillar),
        ("wind_cutter", bake_wind_cutter),
        ("storm", bake_storm),
        ("dark_storm", bake_dark_storm),
        ("thunder_bolt", bake_thunder_bolt),
        ("explosion", bake_explosion),
        ("mega_explosion", bake_mega_explosion),
        ("buff_atk", bake_buff_atk),
        ("defend", bake_defend),
        ("heal_all", bake_heal_all),
        ("mp_restore", bake_mp_restore),
        ("dark_fire", bake_dark_fire),
        ("dark", bake_dark),
        ("earth_light", bake_earth_light),
        ("rainbow_nova", bake_rainbow_nova),
    ]
