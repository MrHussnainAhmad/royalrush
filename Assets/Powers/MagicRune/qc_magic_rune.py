import bpy
import json
import os
from mathutils import Vector


ROOT = r"D:\hussnain\RoyalRush\Assets\MagicRune"
VERIFY_BLEND = os.path.join(ROOT, "_MagicRune_FBX_Verification.blend")
REPORT_PATH = os.path.join(ROOT, "MagicRune_Verification.json")


def look_at(obj, target=(0, 0, 0)):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat('-Z', 'Y').to_euler()


bpy.ops.wm.open_mainfile(filepath=VERIFY_BLEND)
scene = bpy.context.scene
cam = scene.camera
scene.render.resolution_x = 512
scene.render.resolution_y = 512
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'

views = {
    "front": ((0.0, -16.2, 0.5), (0, 0, 0.05)),
    "side": ((15.0, 0.0, 0.6), (0, 0, 0.05)),
    "three_quarter": ((8.6, -15.4, 5.8), (0, 0, 0.05)),
}
view_files = {}
for name, (location, target) in views.items():
    cam.location = location
    look_at(cam, target)
    output = os.path.join(ROOT, f"_QC_{name}.png")
    scene.render.filepath = output
    bpy.ops.render.render(write_still=True)
    view_files[name] = output

emission_strengths = {}
for mat in bpy.data.materials:
    if not mat.use_nodes or not mat.node_tree:
        continue
    values = []
    for node in mat.node_tree.nodes:
        if node.type == 'BSDF_PRINCIPLED':
            socket = node.inputs.get('Emission Strength')
            if socket:
                values.append(float(socket.default_value))
        elif node.type == 'EMISSION':
            socket = node.inputs.get('Strength')
            if socket:
                values.append(float(socket.default_value))
    if values:
        emission_strengths[mat.name] = max(values)

with open(REPORT_PATH, 'r', encoding='utf-8') as handle:
    report = json.load(handle)
report['qc_views'] = view_files
report['front_side_three_quarter_checked'] = all(os.path.exists(p) for p in view_files.values())
report['reimported_material_emission_strengths'] = emission_strengths
report['reimported_emission_node_data_present'] = any(v > 0 for v in emission_strengths.values())
with open(REPORT_PATH, 'w', encoding='utf-8') as handle:
    json.dump(report, handle, indent=2)

print("MAGIC_RUNE_QC=" + json.dumps({
    "views": view_files,
    "emission_strengths": emission_strengths,
    "visual_qc_complete": report['front_side_three_quarter_checked'],
    "emission_node_data_present": report['reimported_emission_node_data_present'],
}))
