import bpy
import math
import os
import json
import shutil
import random
from mathutils import Vector, Matrix


ROOT = r"D:\hussnain\RoyalRush\Assets\MagicRune"
TEX_DIR = os.path.join(ROOT, "Textures")
BLEND_PATH = os.path.join(ROOT, "MagicRune.blend")
FBX_PATH = os.path.join(ROOT, "MagicRune.fbx")
PREVIEW_PATH = os.path.join(ROOT, "MagicRune_Preview.png")
REIMPORT_BLEND = os.path.join(ROOT, "_MagicRune_FBX_Verification.blend")
REIMPORT_PREVIEW = os.path.join(ROOT, "_MagicRune_FBX_Verification.png")
REPORT_PATH = os.path.join(ROOT, "MagicRune_Verification.json")

os.makedirs(TEX_DIR, exist_ok=True)


def reset_scene():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials,
                       bpy.data.cameras, bpy.data.lights):
        pass


def make_textures():
    import numpy as np

    size = 2048
    u = np.linspace(0.0, 1.0, size, dtype=np.float32)
    v = np.linspace(0.0, 1.0, size, dtype=np.float32)
    uu, vv = np.meshgrid(u, v)
    facets = (0.48 + 0.22 * np.sin((uu * 9.0 + vv * 3.0) * math.pi)
              + 0.16 * np.sin((uu * -5.0 + vv * 13.0) * math.pi)
              + 0.08 * np.cos((uu * 19.0 - vv * 7.0) * math.pi))
    facets = np.clip(facets, 0.0, 1.0).astype(np.float32)
    vignette = np.clip(1.15 - 0.55 * ((uu - 0.5) ** 2 + (vv - 0.5) ** 2), 0.55, 1.0)

    base = np.empty((size, size, 4), dtype=np.float32)
    base[..., 0] = (0.015 + facets * 0.035) * vignette
    base[..., 1] = (0.22 + facets * 0.32) * vignette
    base[..., 2] = (0.48 + facets * 0.46) * vignette
    base[..., 3] = 1.0
    save_image_array("MagicRune_BaseColor", base, os.path.join(TEX_DIR, "MagicRune_BaseColor.png"), is_data=False)
    del base

    rough_value = np.clip(0.18 + (1.0 - facets) * 0.27 + 0.035 * np.sin(uu * 43.0), 0.12, 0.58)
    rough = np.empty((size, size, 4), dtype=np.float32)
    rough[..., 0] = rough_value
    rough[..., 1] = rough_value
    rough[..., 2] = rough_value
    rough[..., 3] = 1.0
    save_image_array("MagicRune_Roughness", rough, os.path.join(TEX_DIR, "MagicRune_Roughness.png"), is_data=True)
    del rough

    gy, gx = np.gradient(facets)
    normal = np.empty((size, size, 4), dtype=np.float32)
    normal[..., 0] = np.clip(0.5 - gx * 1.8, 0.0, 1.0)
    normal[..., 1] = np.clip(0.5 - gy * 1.8, 0.0, 1.0)
    normal[..., 2] = np.sqrt(np.clip(1.0 - (normal[..., 0] * 2 - 1) ** 2 - (normal[..., 1] * 2 - 1) ** 2, 0.0, 1.0))
    normal[..., 3] = 1.0
    save_image_array("MagicRune_Normal", normal, os.path.join(TEX_DIR, "MagicRune_Normal.png"), is_data=True)


def save_image_array(name, arr, filepath, is_data):
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    height, width = arr.shape[:2]
    image = bpy.data.images.new(name, width=width, height=height, alpha=True, float_buffer=False, is_data=is_data)
    image.pixels.foreach_set(arr.ravel())
    image.filepath_raw = filepath
    image.file_format = 'PNG'
    image.save()
    image.filepath = filepath


def principled_input(bsdf, name, value):
    socket = bsdf.inputs.get(name)
    if socket is not None:
        socket.default_value = value


def material_principled(name, base, metallic, roughness, emission=None, emission_strength=0.0,
                        transmission=0.0, alpha=1.0, texture=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = (*base, alpha)
    mat.metallic = metallic
    mat.roughness = roughness
    mat["RoyalRush_MaterialRole"] = name
    mat["EmissionStrength"] = emission_strength
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    principled_input(bsdf, "Base Color", (*base, 1.0))
    principled_input(bsdf, "Metallic", metallic)
    principled_input(bsdf, "Roughness", roughness)
    principled_input(bsdf, "IOR", 1.46)
    principled_input(bsdf, "Transmission Weight", transmission)
    principled_input(bsdf, "Coat Weight", 0.28 if metallic > 0.5 else 0.18)
    principled_input(bsdf, "Coat Roughness", 0.12)
    principled_input(bsdf, "Alpha", alpha)
    if emission:
        principled_input(bsdf, "Emission Color", (*emission, 1.0))
        principled_input(bsdf, "Emission Strength", emission_strength)
    if texture:
        base_img = bpy.data.images.get("MagicRune_BaseColor")
        rough_img = bpy.data.images.get("MagicRune_Roughness")
        normal_img = bpy.data.images.get("MagicRune_Normal")
        tex = nodes.new("ShaderNodeTexImage")
        tex.name = "MagicRune_BaseColor_2048"
        tex.image = base_img
        tex.interpolation = 'Linear'
        mix = nodes.new("ShaderNodeMixRGB")
        mix.blend_type = 'MULTIPLY'
        mix.inputs[0].default_value = 0.72
        mix.inputs[2].default_value = (*base, 1.0)
        links.new(tex.outputs["Color"], mix.inputs[1])
        links.new(mix.outputs["Color"], bsdf.inputs["Base Color"])
        rtex = nodes.new("ShaderNodeTexImage")
        rtex.name = "MagicRune_Roughness_2048"
        rtex.image = rough_img
        rtex.image.colorspace_settings.name = 'Non-Color'
        links.new(rtex.outputs["Color"], bsdf.inputs["Roughness"])
        ntex = nodes.new("ShaderNodeTexImage")
        ntex.name = "MagicRune_Normal_2048"
        ntex.image = normal_img
        ntex.image.colorspace_settings.name = 'Non-Color'
        nmap = nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = 0.28
        links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    if alpha < 1.0:
        try:
            mat.surface_render_method = 'DITHERED'
        except Exception:
            try:
                mat.blend_method = 'BLEND'
            except Exception:
                pass
    return mat


def create_crystal_mesh(name, height=6.4, radius=0.82, depth_scale=0.66, sides=10, material=None, seed=1):
    rng = random.Random(seed)
    z_levels = [-height * 0.5, -height * 0.37, -height * 0.14, height * 0.17, height * 0.38, height * 0.5]
    ring_radii = [0.0, radius * 0.66, radius, radius * 0.93, radius * 0.61, 0.0]
    verts = [(0.0, 0.0, z_levels[0])]
    ring_indices = []
    for ring_i in range(1, len(z_levels) - 1):
        ring = []
        angle_offset = (ring_i % 2) * math.pi / sides * 0.55
        for i in range(sides):
            angle = 2.0 * math.pi * i / sides + angle_offset
            irregular = 1.0 + rng.uniform(-0.055, 0.055)
            x = math.cos(angle) * ring_radii[ring_i] * irregular
            y = math.sin(angle) * ring_radii[ring_i] * depth_scale * (1.0 + rng.uniform(-0.04, 0.04))
            ring.append(len(verts))
            verts.append((x, y, z_levels[ring_i]))
        ring_indices.append(ring)
    top_idx = len(verts)
    verts.append((0.06 * radius, -0.015, z_levels[-1]))
    faces = []
    first = ring_indices[0]
    for i in range(sides):
        faces.append((0, first[(i + 1) % sides], first[i]))
    for lower, upper in zip(ring_indices[:-1], ring_indices[1:]):
        for i in range(sides):
            faces.append((lower[i], lower[(i + 1) % sides], upper[(i + 1) % sides], upper[i]))
    last = ring_indices[-1]
    for i in range(sides):
        faces.append((last[i], last[(i + 1) % sides], top_idx))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if material:
        obj.data.materials.append(material)
    bevel = obj.modifiers.new("FacetEdgeChamfer", 'BEVEL')
    bevel.width = min(radius * 0.035, 0.035)
    bevel.segments = 1
    return obj


def create_tube(name, points, radius, material, sides=6, closed=False):
    pts = [Vector(p) for p in points]
    verts = []
    faces = []
    count = len(pts)
    for i, p in enumerate(pts):
        prev = pts[(i - 1) % count] if (closed or i > 0) else pts[i]
        nxt = pts[(i + 1) % count] if (closed or i < count - 1) else pts[i]
        tangent = (nxt - prev).normalized()
        ref = Vector((0, 0, 1)) if abs(tangent.z) < 0.88 else Vector((0, 1, 0))
        n = tangent.cross(ref).normalized()
        b = tangent.cross(n).normalized()
        for j in range(sides):
            a = 2.0 * math.pi * j / sides
            verts.append(tuple(p + radius * (math.cos(a) * n + math.sin(a) * b)))
    segment_count = count if closed else count - 1
    for i in range(segment_count):
        ni = (i + 1) % count
        for j in range(sides):
            nj = (j + 1) % sides
            faces.append((i * sides + j, i * sides + nj, ni * sides + nj, ni * sides + j))
    if not closed:
        faces.append(tuple(range(sides - 1, -1, -1)))
        faces.append(tuple((count - 1) * sides + j for j in range(sides)))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(material)
    return obj


def ellipse_tube(name, center, radii, tilt, tube_radius, material, segments=48, sides=6, phase=0.0):
    pts = []
    rx, ry, rz = radii
    tx, ty, tz = tilt
    rot = Matrix.Rotation(tx, 4, 'X') @ Matrix.Rotation(ty, 4, 'Y') @ Matrix.Rotation(tz, 4, 'Z')
    c = Vector(center)
    for i in range(segments):
        a = 2.0 * math.pi * i / segments + phase
        local = Vector((rx * math.cos(a), ry * math.sin(a), rz * math.sin(a)))
        pts.append(tuple(c + rot @ local))
    return create_tube(name, pts, tube_radius, material, sides=sides, closed=True)


def add_ico(name, location, scale, material, subdivisions=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1.0, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale if hasattr(scale, '__len__') else (scale, scale, scale)
    obj.data.materials.append(material)
    return obj


def add_gem(name, location, scale, rotation, material):
    obj = create_crystal_mesh(name, height=1.0, radius=0.46, depth_scale=0.72, sides=8, material=material, seed=hash(name) & 0xffff)
    obj.location = location
    obj.scale = scale
    obj.rotation_euler = rotation
    return obj


def look_at(obj, target):
    direction = Vector(target) - obj.location
    obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def apply_all_mesh_modifiers_and_transforms(asset_objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in list(asset_objects):
        if obj.type != 'MESH':
            continue
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        for mod in list(obj.modifiers):
            try:
                bpy.ops.object.modifier_apply(modifier=mod.name)
            except Exception:
                pass
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        obj.select_set(False)


def ensure_uvs(asset_objects):
    for obj in asset_objects:
        if obj.type != 'MESH' or len(obj.data.polygons) == 0:
            continue
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        try:
            bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.015)
        except TypeError:
            bpy.ops.uv.smart_project(angle_limit=math.radians(66))
        bpy.ops.object.mode_set(mode='OBJECT')
        obj.select_set(False)


def join_group(objects, name):
    objects = [o for o in objects if o and o.name in bpy.context.view_layer.objects and o.type == 'MESH']
    if not objects:
        return None
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    joined = bpy.context.object
    joined.name = name
    return joined


def triangulate_count(objects):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    total = 0
    for obj in objects:
        if obj.type != 'MESH':
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        total += sum(max(0, len(p.vertices) - 2) for p in mesh.polygons)
        eval_obj.to_mesh_clear()
    return total


def create_asset():
    reset_scene()
    make_textures()

    crystal_mat = material_principled("MR_Crystal", (0.02, 0.34, 0.78), 0.06, 0.17,
                                      emission=(0.0, 0.22, 0.82), emission_strength=0.55,
                                      transmission=0.23, alpha=0.91, texture=True)
    inner_mat = material_principled("MR_InnerArcaneGlow", (0.01, 0.38, 0.84), 0.0, 0.18,
                                    emission=(0.0, 0.52, 1.0), emission_strength=3.8, alpha=0.68)
    gold_mat = material_principled("MR_RoyalGold", (0.82, 0.39, 0.055), 0.92, 0.21, texture=True)
    gem_mat = material_principled("MR_CyanGem", (0.005, 0.22, 0.68), 0.10, 0.14,
                                  emission=(0.0, 0.38, 1.0), emission_strength=1.55,
                                  transmission=0.12, alpha=0.96, texture=True)
    rune_mat = material_principled("MR_RuneEmission", (0.01, 0.66, 1.0), 0.0, 0.12,
                                   emission=(0.0, 0.75, 1.0), emission_strength=8.0)
    energy_mat = material_principled("MR_ArcaneEnergy", (0.10, 0.42, 1.0), 0.0, 0.16,
                                     emission=(0.12, 0.44, 1.0), emission_strength=6.0, alpha=0.80)

    asset_collection = bpy.data.collections.new("MagicRune_Asset")
    bpy.context.scene.collection.children.link(asset_collection)
    work_collection = bpy.context.collection
    crystal_objs, inner_objs, gold_objs, gem_objs, rune_objs, energy_objs = [], [], [], [], [], []

    main = create_crystal_mesh("Crystal_Primary", height=6.6, radius=1.05, depth_scale=0.62,
                               sides=12, material=crystal_mat, seed=23)
    crystal_objs.append(main)
    inner = create_crystal_mesh("Crystal_InnerGlow", height=5.7, radius=0.64, depth_scale=0.54,
                                sides=10, material=inner_mat, seed=41)
    inner.scale = (0.88, 0.75, 1.0)
    inner_objs.append(inner)

    # Golden cuffs and rear halo give a readable premium silhouette.
    gold_objs.append(ellipse_tube("Gold_Cuff_Top", (0, 0, 2.18), (0.73, 0.52, 0.0),
                                  (0, 0, 0), 0.115, gold_mat, segments=44, sides=8, phase=0.08))
    gold_objs.append(ellipse_tube("Gold_Cuff_Bottom", (0, 0, -2.16), (0.78, 0.54, 0.0),
                                  (0, 0, 0), 0.115, gold_mat, segments=44, sides=8, phase=-0.06))
    gold_objs.append(ellipse_tube("Gold_BackHalo", (0, 0.32, 0.0), (1.42, 0.0, 2.66),
                                  (0, 0, 0), 0.075, gold_mat, segments=64, sides=6, phase=0.0))

    # Angular gold rails on the presentation face.
    left_rail = [(-0.55, -0.69, 2.05), (-0.78, -0.72, 1.62), (-0.71, -0.73, 0.92),
                 (-0.92, -0.69, 0.52), (-0.78, -0.72, -0.18), (-0.82, -0.70, -1.17),
                 (-0.56, -0.66, -2.05)]
    right_rail = [(-x, y, z) for x, y, z in left_rail]
    gold_objs.append(create_tube("Gold_Rail_Left", left_rail, 0.105, gold_mat, sides=8))
    gold_objs.append(create_tube("Gold_Rail_Right", right_rail, 0.105, gold_mat, sides=8))
    for side in (-1, 1):
        gold_objs.append(create_tube(f"Gold_Wing_{side}_Top",
                                     [(side * 0.68, -0.70, 1.44), (side * 1.04, -0.55, 1.68), (side * 1.25, -0.34, 1.45)],
                                     0.085, gold_mat, sides=8))
        gold_objs.append(create_tube(f"Gold_Wing_{side}_Bottom",
                                     [(side * 0.70, -0.70, -1.25), (side * 1.05, -0.54, -1.48), (side * 1.19, -0.30, -1.22)],
                                     0.085, gold_mat, sides=8))

    # Original Royal Rush rune: crown-diamond core with lightning-like branches.
    rune_paths = [
        [(0.0, -0.82, 1.58), (-0.43, -0.84, 0.88), (0.0, -0.86, 0.34), (0.43, -0.84, 0.88), (0.0, -0.82, 1.58)],
        [(0.0, -0.87, 0.34), (0.0, -0.88, -0.34), (-0.36, -0.84, -0.74), (0.0, -0.86, -1.48)],
        [(0.0, -0.88, -0.34), (0.48, -0.84, -0.74), (0.15, -0.86, -1.15)],
        [(-0.43, -0.84, 0.88), (-0.67, -0.78, 0.47), (-0.36, -0.83, 0.18)],
        [(0.43, -0.84, 0.88), (0.68, -0.78, 0.47), (0.36, -0.83, 0.18)],
    ]
    for i, path in enumerate(rune_paths):
        rune_objs.append(create_tube(f"Rune_Glyph_{i:02d}", path, 0.105 if i < 3 else 0.075, rune_mat, sides=8, closed=(i == 0)))
    rune_objs.append(add_ico("Rune_Core", (0, -0.91, 0.33), (0.23, 0.10, 0.23), rune_mat, subdivisions=2))

    # Embedded gemstones at the cuffs and shoulders.
    gem_specs = [
        ((0, -0.62, 2.25), (0.30, 0.24, 0.38), (math.pi / 2, 0, 0)),
        ((0, -0.64, -2.23), (0.28, 0.23, 0.35), (math.pi / 2, 0, 0)),
        ((-0.90, -0.61, 1.43), (0.20, 0.17, 0.26), (math.pi / 2, 0.25, -0.2)),
        ((0.90, -0.61, 1.43), (0.20, 0.17, 0.26), (math.pi / 2, -0.25, 0.2)),
        ((-0.92, -0.58, -1.27), (0.18, 0.15, 0.23), (math.pi / 2, 0.2, 0.1)),
        ((0.92, -0.58, -1.27), (0.18, 0.15, 0.23), (math.pi / 2, -0.2, -0.1)),
    ]
    for i, (loc, scale, rot) in enumerate(gem_specs):
        gem_objs.append(add_gem(f"Gem_Embedded_{i:02d}", loc, scale, rot, gem_mat))

    # Orbiting crystal fragments.
    fragment_specs = [
        ((-2.05, -0.12, 1.80), (0.32, 0.25, 0.72), (0.30, -0.24, -0.42)),
        ((1.86, 0.22, 1.22), (0.27, 0.22, 0.62), (-0.35, 0.18, 0.48)),
        ((-1.68, -0.18, -1.47), (0.24, 0.20, 0.54), (0.18, 0.36, 0.28)),
        ((1.95, 0.18, -1.86), (0.34, 0.25, 0.76), (-0.24, -0.30, -0.48)),
        ((1.36, 0.42, 2.58), (0.18, 0.15, 0.42), (0.42, 0.15, 0.22)),
        ((-1.25, 0.32, -2.72), (0.18, 0.14, 0.40), (-0.30, -0.20, 0.34)),
    ]
    for i, (loc, scale, rot) in enumerate(fragment_specs):
        frag = create_crystal_mesh(f"Crystal_Fragment_{i:02d}", height=1.5, radius=0.48,
                                   depth_scale=0.72, sides=8, material=crystal_mat, seed=101 + i)
        frag.location = loc
        frag.scale = scale
        frag.rotation_euler = rot
        crystal_objs.append(frag)
        glow = create_crystal_mesh(f"Fragment_Glow_{i:02d}", height=1.18, radius=0.28,
                                   depth_scale=0.62, sides=7, material=inner_mat, seed=201 + i)
        glow.location = loc
        glow.scale = scale
        glow.rotation_euler = rot
        inner_objs.append(glow)

    # Three distinct real-geometry magical trails.
    energy_objs.append(ellipse_tube("Energy_Orbit_Lower", (0, 0, -0.82), (2.12, 0.88, 0.42),
                                    (0.16, -0.08, 0.04), 0.052, energy_mat, segments=72, sides=6, phase=0.22))
    energy_objs.append(ellipse_tube("Energy_Orbit_Mid", (0, 0.02, 0.38), (1.82, 0.95, 0.58),
                                    (-0.21, 0.16, -0.12), 0.044, energy_mat, segments=68, sides=6, phase=-0.45))
    energy_objs.append(ellipse_tube("Energy_Orbit_Upper", (0, 0.15, 1.35), (1.45, 0.78, 0.48),
                                    (0.28, -0.14, 0.10), 0.035, energy_mat, segments=60, sides=5, phase=0.78))

    # Lightweight magic motes, biased to the silhouette perimeter.
    rng = random.Random(8871)
    for i in range(30):
        angle = rng.random() * math.tau
        radial = rng.uniform(1.35, 2.65)
        x = math.cos(angle) * radial
        y = rng.uniform(-0.45, 0.65)
        z = rng.uniform(-3.1, 3.15)
        size = rng.uniform(0.035, 0.105)
        mote = add_ico(f"Energy_Mote_{i:02d}", (x, y, z), size, energy_mat, subdivisions=1)
        energy_objs.append(mote)

    all_created = crystal_objs + inner_objs + gold_objs + gem_objs + rune_objs + energy_objs
    apply_all_mesh_modifiers_and_transforms(all_created)
    ensure_uvs(all_created)

    # Consolidate to six renderer-friendly mesh objects/material groups.
    final_meshes = [
        join_group(crystal_objs, "MagicRune_CrystalAndFragments"),
        join_group(inner_objs, "MagicRune_InternalGlow"),
        join_group(gold_objs, "MagicRune_GoldOrnament"),
        join_group(gem_objs, "MagicRune_EmbeddedGems"),
        join_group(rune_objs, "MagicRune_RaisedRune"),
        join_group(energy_objs, "MagicRune_EnergyAndParticles"),
    ]
    final_meshes = [o for o in final_meshes if o]
    for obj in final_meshes:
        for col in list(obj.users_collection):
            col.objects.unlink(obj)
        asset_collection.objects.link(obj)
        obj["RoyalRush_Asset"] = "MagicRune"
        obj["ExportGeometry"] = True

    root = bpy.data.objects.new("MagicRune_ROOT", None)
    asset_collection.objects.link(root)
    root["RoyalRush_PowerUp"] = True
    root["ForwardAxis"] = "-Y"
    root["UpAxis"] = "+Z"
    for obj in final_meshes:
        obj.parent = root

    # Smooth shading with auto-smooth-by-angle modifier on appropriate pieces.
    for obj in final_meshes:
        for poly in obj.data.polygons:
            poly.use_smooth = obj.name not in {"MagicRune_CrystalAndFragments", "MagicRune_InternalGlow"}

    return asset_collection, root, final_meshes


def add_inspection_scene():
    inspection = bpy.data.collections.new("MagicRune_Inspection")
    bpy.context.scene.collection.children.link(inspection)
    dark_mat = material_principled("MR_InspectionBackdrop", (0.004, 0.008, 0.025), 0.0, 0.32)

    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 1.7, 0), rotation=(math.pi / 2, 0, 0))
    backdrop = bpy.context.object
    backdrop.name = "Inspection_Backdrop"
    backdrop.data.materials.append(dark_mat)
    for col in list(backdrop.users_collection):
        col.objects.unlink(backdrop)
    inspection.objects.link(backdrop)

    bpy.ops.object.camera_add(location=(8.6, -15.4, 5.8))
    cam = bpy.context.object
    cam.name = "MagicRune_InspectionCamera"
    cam.data.lens = 64
    look_at(cam, (0, 0, 0.05))
    for col in list(cam.users_collection):
        col.objects.unlink(cam)
    inspection.objects.link(cam)
    bpy.context.scene.camera = cam

    light_specs = [
        ("Key_Cyan", 'AREA', (-4.8, -6.5, 6.7), (0.08, 0.55, 1.0), 1050, 4.2),
        ("Rim_Purple", 'AREA', (5.6, 2.8, 4.3), (0.44, 0.12, 1.0), 1250, 3.6),
        ("Gold_Fill", 'AREA', (3.6, -4.1, -2.3), (1.0, 0.42, 0.10), 850, 3.0),
        ("Core_Point", 'POINT', (0.0, -1.8, 0.2), (0.0, 0.48, 1.0), 430, 0.0),
    ]
    for name, kind, loc, color, energy, size in light_specs:
        data = bpy.data.lights.new(name, kind)
        data.color = color
        data.energy = energy
        if kind == 'AREA':
            data.shape = 'DISK'
            data.size = size
        else:
            data.shadow_soft_size = 1.15
        obj = bpy.data.objects.new(name, data)
        inspection.objects.link(obj)
        obj.location = loc
        look_at(obj, (0, 0, 0))

    world = bpy.context.scene.world or bpy.data.worlds.new("MagicRuneWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.0015, 0.003, 0.012, 1)
    bg.inputs["Strength"].default_value = 0.12

    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.film_transparent = False
    scene.render.filepath = PREVIEW_PATH
    scene.render.image_settings.color_depth = '8'
    scene.view_settings.look = 'AgX - Medium High Contrast'

    # Compositor bloom remains inspection-only; exported materials retain their emission.
    scene.use_nodes = True
    tree = bpy.data.node_groups.new("MagicRune_InspectionCompositor", 'CompositorNodeTree')
    scene.compositing_node_group = tree
    rl = tree.nodes.new('CompositorNodeRLayers')
    glare = tree.nodes.new('CompositorNodeGlare')
    glare.inputs['Type'].default_value = 'Fog Glow'
    glare.inputs['Quality'].default_value = 'High'
    glare.inputs['Threshold'].default_value = 0.65
    glare.inputs['Size'].default_value = 0.72
    tree.interface.new_socket(name='Image', in_out='OUTPUT', socket_type='NodeSocketColor')
    comp = tree.nodes.new('NodeGroupOutput')
    tree.links.new(rl.outputs['Image'], glare.inputs['Image'])
    tree.links.new(glare.outputs['Image'], comp.inputs['Image'])
    return inspection


def save_and_export(asset_collection, root, final_meshes):
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    bpy.context.scene.render.filepath = PREVIEW_PATH
    bpy.ops.render.render(write_still=True)
    bpy.ops.file.pack_all()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)

    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for obj in final_meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        use_space_transform=True,
        bake_space_transform=False,
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        use_triangles=True,
        path_mode='COPY',
        embed_textures=True,
        add_leaf_bones=False,
        bake_anim=False,
    )


def verify_fbx():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH, use_custom_normals=True)
    imported_meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    imported_empties = [o for o in bpy.context.scene.objects if o.type == 'EMPTY']
    tri_count = triangulate_count(imported_meshes)
    material_names = sorted({slot.material.name for o in imported_meshes for slot in o.material_slots if slot.material})
    uv_ok = all(len(o.data.uv_layers) > 0 for o in imported_meshes)
    dimensional = all(min(o.dimensions) > 0.001 for o in imported_meshes)
    emission_names = [n for n in material_names if any(k in n for k in ("Glow", "Emission", "Energy", "Rune", "Crystal", "Gem"))]

    # Neutral verification scene built after import, never included in FBX.
    world = bpy.data.worlds.new("FBXVerificationWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.002, 0.004, 0.014, 1)
    bg.inputs["Strength"].default_value = 0.1
    bpy.ops.object.camera_add(location=(8.6, -15.4, 5.8))
    cam = bpy.context.object
    cam.data.lens = 64
    look_at(cam, (0, 0, 0))
    bpy.context.scene.camera = cam
    for name, loc, color, energy, size in [
        ("VerifyKey", (-4.8, -6.5, 6.7), (0.08, 0.55, 1.0), 1100, 4.2),
        ("VerifyRim", (5.6, 2.8, 4.3), (0.5, 0.12, 1.0), 1250, 3.6),
        ("VerifyGold", (3.6, -4.1, -2.3), (1.0, 0.42, 0.1), 800, 3.0),
    ]:
        data = bpy.data.lights.new(name, 'AREA')
        data.color = color
        data.energy = energy
        data.size = size
        obj = bpy.data.objects.new(name, data)
        bpy.context.collection.objects.link(obj)
        obj.location = loc
        look_at(obj, (0, 0, 0))
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 768
    scene.render.resolution_y = 768
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.filepath = REIMPORT_PREVIEW
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.use_nodes = True
    tree = bpy.data.node_groups.new("MagicRune_VerificationCompositor", 'CompositorNodeTree')
    scene.compositing_node_group = tree
    rl = tree.nodes.new('CompositorNodeRLayers')
    glare = tree.nodes.new('CompositorNodeGlare')
    glare.inputs['Type'].default_value = 'Fog Glow'
    glare.inputs['Quality'].default_value = 'High'
    glare.inputs['Threshold'].default_value = 0.65
    glare.inputs['Size'].default_value = 0.72
    tree.interface.new_socket(name='Image', in_out='OUTPUT', socket_type='NodeSocketColor')
    comp = tree.nodes.new('NodeGroupOutput')
    tree.links.new(rl.outputs['Image'], glare.inputs['Image'])
    tree.links.new(glare.outputs['Image'], comp.inputs['Image'])
    bpy.ops.wm.save_as_mainfile(filepath=REIMPORT_BLEND)
    bpy.ops.render.render(write_still=True)

    textures = {}
    for filename in ("MagicRune_BaseColor.png", "MagicRune_Roughness.png", "MagicRune_Normal.png"):
        path = os.path.join(TEX_DIR, filename)
        img = bpy.data.images.load(path, check_existing=False)
        textures[filename] = {
            "exists": os.path.exists(path),
            "resolution": [int(img.size[0]), int(img.size[1])],
            "bytes": os.path.getsize(path) if os.path.exists(path) else 0,
        }
        bpy.data.images.remove(img)

    report = {
        "asset": "Royal Rush Magic Rune",
        "fbx_path": FBX_PATH,
        "blend_path": BLEND_PATH,
        "fbx_reimport_blend": REIMPORT_BLEND,
        "fbx_reimport_success": len(imported_meshes) == 6 and tri_count > 0,
        "mesh_object_count": len(imported_meshes),
        "empty_count": len(imported_empties),
        "triangle_count": tri_count,
        "material_count": len(material_names),
        "materials": material_names,
        "emissive_materials_present": len(emission_names) >= 4,
        "emissive_materials": emission_names,
        "all_meshes_have_uvs": uv_ok,
        "all_meshes_are_3d": dimensional,
        "textures": textures,
        "inspection_preview": PREVIEW_PATH,
        "reimport_preview": REIMPORT_PREVIEW,
        "fbx_bytes": os.path.getsize(FBX_PATH) if os.path.exists(FBX_PATH) else 0,
        "blend_bytes": os.path.getsize(BLEND_PATH) if os.path.exists(BLEND_PATH) else 0,
    }
    with open(REPORT_PATH, 'w', encoding='utf-8') as handle:
        json.dump(report, handle, indent=2)
    print("MAGIC_RUNE_VERIFICATION=" + json.dumps(report))
    return report


if __name__ == "__main__":
    asset_collection, root, final_meshes = create_asset()
    add_inspection_scene()
    save_and_export(asset_collection, root, final_meshes)
    report = verify_fbx()
    if not report["fbx_reimport_success"]:
        raise RuntimeError("FBX re-import verification failed")
    if not report["all_meshes_have_uvs"] or not report["all_meshes_are_3d"]:
        raise RuntimeError("Geometry or UV verification failed")
    if not report["emissive_materials_present"]:
        raise RuntimeError("Emissive material verification failed")
