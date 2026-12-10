"""Bake approved Blender materials into one atlas; export five mesh parts for Unity."""
import bpy, json, os, sys
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]
out=args[0];os.makedirs(out,exist_ok=True)
source=args[1] if len(args)>1 else os.path.join(os.path.dirname(__file__),'grizzly.blend')
prefix=args[2] if len(args)>2 else 'grizzly'
bpy.ops.wm.open_mainfile(filepath=source)
collection=bpy.data.collections[bpy.context.scene.get('car_collection','GRIZZLY • reference model')]
wheel_names=['Front left wheel','Front right wheel','Rear left wheel','Rear right wheel']
origins=[(0,0,0)]+[tuple(bpy.data.objects[n].matrix_world.translation) for n in wheel_names]
parts=[]
for ob in list(collection.objects):
    if ob.type not in {'MESH','CURVE'}:continue
    group=0
    if ob.parent:
        name=ob.parent.name
        group={'Front left wheel':1,'Front right wheel':2,'Rear left wheel':3,'Rear right wheel':4}.get(name,0)
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
    bpy.ops.object.convert(target='MESH');ob=bpy.context.object
    ob.data=ob.data.copy()
    world=ob.matrix_world.copy();ob.parent=None;ob.matrix_world=world
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    attr=ob.data.attributes.new('part_id','INT','FACE')
    for value in attr.data:value.value=group
    parts.append(ob)
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:ob.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();ob=bpy.context.object
# Collapse unneeded triangulation while preserving contours, UVs are generated afterwards.
mod=ob.modifiers.new('Game mesh reduction','DECIMATE');mod.ratio=.20
bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.008);bpy.ops.object.mode_set(mode='OBJECT')
img=bpy.data.images.new('Grizzly paint atlas',width=2048,height=2048,alpha=False)
for mat in ob.data.materials:
    if not mat:continue
    node=mat.node_tree.nodes.new('ShaderNodeTexImage');node.image=img;mat.node_tree.nodes.active=node
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=1
scene.render.bake.use_pass_direct=False;scene.render.bake.use_pass_indirect=False;scene.render.bake.use_pass_color=True;scene.render.bake.margin=8
bpy.ops.object.bake(type='DIFFUSE')
img.filepath_raw=os.path.join(out,prefix+'-albedo.png');img.file_format='PNG';img.save()
me=ob.data;me.calc_loop_triangles();uv=me.uv_layers.active.data

def convert(p):return [p[1]*.65,p[2]*.65,-p[0]*.65]
result=[]
for group,name in enumerate(['Body','FrontLeft','FrontRight','RearLeft','RearRight']):
    pivot=Vector(origins[group]);positions=[];normals=[];uvs=[];indices=[]
    for tri in me.loop_triangles:
        if me.attributes['part_id'].data[tri.polygon_index].value!=group:continue
        base=len(positions)//3
        for li in tri.loops:
            positions.extend(convert(me.vertices[me.loops[li].vertex_index].co-pivot))
            no=me.corner_normals[li].vector;normals.extend([no.y,no.z,-no.x]);uvs.extend(uv[li].uv)
        indices.extend([base,base+2,base+1])
    result.append(dict(name=name,pivot=convert(pivot),positions=positions,normals=normals,uv=uvs,triangles=indices))
with open(os.path.join(out,prefix+'-mesh.json'),'w') as f:json.dump(dict(parts=result,wheelRadius=float(scene.get("wheel_radius",.325))),f,separators=(',',':'))
print('UNITY_EXPORT',[(p['name'],len(p['triangles'])//3) for p in result])
