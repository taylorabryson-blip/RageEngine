import bpy, json, sys
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
for k in ['res','ner','car']:
    bpy.ops.import_scene.gltf(filepath=f'/tmp/anat/{k}_plain.glb')
def center(name):
    o = bpy.data.objects.get(name)
    if o is None: return None
    pts = []
    for c in [o] + list(o.children_recursive):
        if c.type == 'MESH':
            pts += [c.matrix_world @ Vector(b) for b in c.bound_box]
    if not pts: return None
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (mn + mx) / 2, mx - mn
for n in ['FMA7370','FMA7333','FMA12513','FMA67944','FMA7274','FMA7394']:
    print(n, center(n))
