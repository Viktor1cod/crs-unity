"""Reference-led Grizzly pickup review asset. Blender 4.5, metres, front = -X.
Run: blender -b --python ArtSource/Grizzly/build_grizzly.py -- OUTPUT_DIRECTORY
"""
import bpy, math, sys, os, random
from mathutils import Vector
from math import sin, cos, pi
OUT = sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else '/tmp/grizzly-review'
os.makedirs(OUT, exist_ok=True)
random.seed(31)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
for d in list(bpy.data.materials): bpy.data.materials.remove(d)
scene=bpy.context.scene
vehicle=bpy.data.collections.new('GRIZZLY • reference model'); scene.collection.children.link(vehicle)

def move(obj):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    vehicle.objects.link(obj)
    return obj

def material(name,color,rough=.75,metallic=0,paint=False):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    n=m.node_tree.nodes;l=m.node_tree.links;p=n.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*color,1);p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metallic
    if paint:
        tex=n.new('ShaderNodeTexNoise');tex.inputs['Scale'].default_value=4;tex.inputs['Detail'].default_value=2;tex.inputs['Roughness'].default_value=.7
        ramp=n.new('ShaderNodeValToRGB');ramp.color_ramp.elements[0].position=.22;ramp.color_ramp.elements[0].color=(*(v*.86 for v in color),1)
        ramp.color_ramp.elements[1].position=.79;ramp.color_ramp.elements[1].color=(*(min(v*1.06,1) for v in color),1)
        coord=n.new('ShaderNodeTexCoord');l.new(coord.outputs['Object'],tex.inputs['Vector'])
        l.new(tex.outputs['Fac'],ramp.inputs[0]);l.new(ramp.outputs[0],p.inputs['Base Color'])
        fine=n.new('ShaderNodeTexNoise');fine.inputs['Scale'].default_value=110;fine.inputs['Detail'].default_value=2
        bump=n.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.035;bump.inputs['Distance'].default_value=.008
        l.new(fine.outputs['Fac'],bump.inputs['Height']);l.new(bump.outputs[0],p.inputs['Normal'])
    return m
paint=material('01 • faded brick red enamel',(.205,.051,.041),.73,.12,True)
edge=material('02 • raised edges of red paint',(.24,.067,.051),.67,.1,True)
darkpaint=material('03 • lower weathered paint',(.235,.078,.059),.88,.08,True)
trim=material('04 • charcoal plastic',(.043,.047,.045),.89,0,True)
black=material('05 • deep recesses',(.009,.013,.014),.95)
rubber=material('06 • tyre rubber',(.026,.029,.027),.92,0,True)
treadmat=material('07 • tread shoulders',(.038,.041,.037),.91)
steel=material('08 • aged steel wheels',(.27,.28,.25),.57,.5,True)
chrome=material('09 • worn grille trim',(.33,.35,.32),.43,.65)
glass=material('10 • opaque blue grey glass',(.037,.078,.105),.32,.22)
glass2=material('11 • glass painted reflection',(.065,.105,.127),.4,.15)
lamp=material('12 • cloudy headlight glass',(.48,.46,.35),.3,.22,True)
amber=material('13 • amber indicators',(.55,.245,.045),.4,.12)
red=material('14 • red tail lights',(.36,.028,.018),.4,.1)
plate=material('15 • blank licence plates',(.52,.52,.45),.62,.1)
dirt=material('16 • dried dust',(.105,.078,.051),.98,0,True)

def weather_material(m):
    n=m.node_tree.nodes;l=m.node_tree.links;p=n.get('Principled BSDF')
    base=p.inputs['Base Color'].links[0].from_socket
    geo=n.new('ShaderNodeNewGeometry'); sep=n.new('ShaderNodeSeparateXYZ');l.new(geo.outputs['Position'],sep.inputs[0])
    noise=n.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=15;noise.inputs['Detail'].default_value=2;l.new(geo.outputs['Position'],noise.inputs['Vector'])
    mult=n.new('ShaderNodeMath');mult.operation='MULTIPLY';mult.inputs[1].default_value=.16;l.new(noise.outputs['Fac'],mult.inputs[0])
    add=n.new('ShaderNodeMath');add.operation='ADD';l.new(sep.outputs['Z'],add.inputs[0]);l.new(mult.outputs[0],add.inputs[1])
    ramp=n.new('ShaderNodeMapRange');ramp.inputs['From Min'].default_value=.48;ramp.inputs['From Max'].default_value=.88;ramp.inputs['To Min'].default_value=.72;ramp.inputs['To Max'].default_value=0;l.new(add.outputs[0],ramp.inputs['Value'])
    mix=n.new('ShaderNodeMixRGB');mix.blend_type='MIX';mix.inputs[2].default_value=(.105,.075,.048,1);l.new(ramp.outputs['Result'],mix.inputs[0]);l.new(base,mix.inputs[1]);l.new(mix.outputs[0],p.inputs['Base Color'])
for m in [paint,edge,darkpaint]:weather_material(m)
# Broad graphic variations in the glass, with muted reflectivity.
n=glass.node_tree.nodes;l=glass.node_tree.links;p=n.get('Principled BSDF');p.inputs['Metallic'].default_value=.05;p.inputs['Roughness'].default_value=.55
geo=n.new('ShaderNodeNewGeometry');sep=n.new('ShaderNodeSeparateXYZ');l.new(geo.outputs['Position'],sep.inputs[0])
r=n.new('ShaderNodeMapRange');r.inputs['From Min'].default_value=1.4;r.inputs['From Max'].default_value=2.05;l.new(sep.outputs['Z'],r.inputs[0])
c=n.new('ShaderNodeValToRGB');c.color_ramp.elements[0].color=(.026,.041,.054,1);c.color_ramp.elements[1].color=(.055,.073,.085,1)
e=c.color_ramp.elements.new(.53);e.color=(.027,.044,.058,1);e=c.color_ramp.elements.new(.55);e.color=(.043,.061,.075,1)
l.new(r.outputs[0],c.inputs[0]);l.new(c.outputs[0],p.inputs['Base Color'])

def mesh(name,verts,faces,mat,bevel=0):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    ob=bpy.data.objects.new(name,me);vehicle.objects.link(ob);ob.data.materials.append(mat)
    if bevel:
        mod=ob.modifiers.new('Soft stamped edges','BEVEL');mod.width=bevel;mod.segments=3
        mod=ob.modifiers.new('Weighted corner normals','WEIGHTED_NORMAL');mod.keep_sharp=True
    return ob

def box(name,loc,scale,mat,bevel=.02):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);ob=move(bpy.context.object);ob.name=name
    ob.dimensions=scale;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);ob.data.materials.append(mat)
    if bevel:
        mod=ob.modifiers.new('Rounded manufactured edges','BEVEL');mod.width=bevel;mod.segments=3
        ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL')
    return ob

def line(name,points,radius,mat):
    cu=bpy.data.curves.new(name,'CURVE');cu.dimensions='3D';cu.resolution_u=1;cu.bevel_depth=radius;cu.bevel_resolution=2
    sp=cu.splines.new('POLY');sp.points.add(len(points)-1)
    for p,co in zip(sp.points,points):p.co=(*co,1)
    ob=bpy.data.objects.new(name,cu);vehicle.objects.link(ob);cu.materials.append(mat);return ob

def cylinder(name,loc,radius,depth,mat,vertices=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices,radius=radius,depth=depth,location=loc,rotation=(pi/2,0,0))
    ob=move(bpy.context.object);ob.name=name;ob.data.materials.append(mat)
    mod=ob.modifiers.new('Rounded lip','BEVEL');mod.width=.008;mod.segments=2;ob.modifiers.new('Weighted normals','WEIGHTED_NORMAL');return ob

# Underframe and lower chassis. Axles are separate from rotating wheel assemblies.
box('Chassis',(.1,0,.43),(4.9,1.56,.23),black,.07)
for x in [-1.64,1.80]: cylinder('Axle',(x,0,.50),.065,2.1,black,16)
box('Rear differential',(1.8,0,.47),(.35,.34,.24),trim,.07)
# Body panels have an arched lower edge, a shouldered beltline and flared wheel openings.
axles=[-1.64,1.80]
def arch(x):
    d=min(abs(x-a) for a in axles)
    return .50+math.sqrt(max(0,.595**2-d*d)) if d<.595 else .43

def side_width(x,z):
    flare=max(math.exp(-((x-a)/.68)**6) for a in axles)*.09
    return 1.055 + flare - max(0,z-1.18)*.13 - max(0,.82-z)*.08

def panel_y(x,z):
    # Match the actual piecewise-linear body surface, including its mesh columns.
    def column(x):
        top=1.36 if x<1.12 else 1.43;low=arch(x)
        rows=[(low,0),(max(low+.015,1.07),.01),(top-.055,-.015),(top,-.065)]
        for (z0,o0),(z1,o1) in zip(rows,rows[1:]):
            if z<=z1:
                t=max(0,min(1,(z-z0)/(z1-z0)))
                return (side_width(x,z0)+o0)*(1-t)+(side_width(x,z1)+o1)*t
        return side_width(x,top)-.065
    u=(x+2.65)/5.40*140;i=math.floor(u);t=u-i
    return column(-2.65+5.4*i/140)*(1-t)+column(-2.65+5.4*(i+1)/140)*t

for side in [-1,1]:
    verts=[];N=140
    for i in range(N+1):
        x=-2.65+5.40*i/N
        top=1.36 if x<1.12 else 1.43
        low=arch(x)
        # Four transverse rows give the stamped shoulder a soft bevel.
        for z,offset in [(low,0),(max(low+.015,1.07),.01),(top-.055,-.015),(top,-.065)]:
            verts.append((x,side*(side_width(x,z)+offset),z))
    faces=[]
    for i in range(N):
        for j in range(3):
            q=(4*i+j,4*(i+1)+j,4*(i+1)+j+1,4*i+j+1)
            faces.append(q if side<0 else q[::-1])
    ob=mesh('Left stamped body' if side<0 else 'Right stamped body',verts,faces,paint)
    solid=ob.modifiers.new('Panel thickness','SOLIDIFY');solid.thickness=.035
    # Wheel arch mouldings follow the actual cut-outs.
    for a in axles:
        points=[(a+.612*cos(t),side*(1.15),.50+.612*sin(t)) for t in [i*pi/32 for i in range(33)]]
        line('Painted wheel arch lip',points,.032,edge)
        points=[(a+.585*cos(t),side*(1.12),.50+.585*sin(t)) for t in [i*pi/32 for i in range(33)]]
        line('Dark inner arch lining',points,.028,trim)
    box('Rocker sill',(.05,side*1.075,.445),(2.15,.095,.105),darkpaint,.025)
    # Stamped shoulder is part of the panel mesh.

# Hood: a curved, raised centre and sloping nose, not a cuboid.
rings=[(-2.66,1.00,1.40),(-2.60,1.04,1.435),(-2.48,1.07,1.47),(-2.20,1.08,1.485),(-1.38,1.055,1.49),(-.98,1.00,1.43)]
v=[]
for x,w,h in rings:
    for f,z in [(-1,h-.07),(-.82,h),(-.48,h+.025),(.48,h+.025),(.82,h),(1,h-.07)]:v.append((x,w*f,z))
f=[]
for i in range(len(rings)-1):
    for j in range(5):f.append(((i+1)*6+j,(i+1)*6+j+1,i*6+j+1,i*6+j))
hood=mesh('Sculpted hood',v,f,paint,.012)
mesh('Hood nose closure',v[:6]+[(x,y,1.30) for x,y,z in v[:6]],[(i,i+1,i+7,i+6) for i in range(5)],paint,.008)
for side_index in [0,5]:
    rim=[v[i*6+side_index] for i in range(len(rings))]
    mesh('Hood side return',rim+[(x,y,1.34) for x,y,z in rim],[(i,i+1,i+1+len(rim),i+len(rim)) for i in range(len(rim)-1)],paint,.006)
for side in [-1,1]:
    line('Hood panel gap',[(x,side*w*.98,h-.055) for x,w,h in rings],.009,black)
    # Hood highlights will be painted into the baked texture.
box('Cowl beneath windshield',(-.98,0,1.39),(.18,1.97,.10),trim,.025)

# Double-cab silhouette, with rounded roof corners.
profile=[(-1.05,1.32,1.025),(-.52,2.025,.91),(-.36,2.105,.89),(.86,2.105,.89),(1.045,2.025,.94),(1.15,1.32,1.025)]
v=[(x,side*w,z) for side in [-1,1] for x,z,w in profile];n=len(profile)
f=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
for i in range(n):j=(i+1)%n;f.append((i,j,n+j,n+i))
mesh('Rounded double cab shell',v,f,paint,.045)
# Window panels, with a gasket and a shallow rounded surface.
def window(name,points):
    raw=[Vector(p) for p in points];points=[]
    for i,corner in enumerate(raw):
        prev=raw[(i-1)%len(raw)];nxt=raw[(i+1)%len(raw)]
        radius=.075
        start=corner+(prev-corner).normalized()*min(radius,(prev-corner).length*.18)
        end=corner+(nxt-corner).normalized()*min(radius,(nxt-corner).length*.18)
        for step in range(6):
            t=step/5;points.append(tuple((1-t)**2*start+2*(1-t)*t*corner+t*t*end))
    ob=mesh(name,points,[tuple(range(len(points)))],glass)
    sol=ob.modifiers.new('Glass thickness','SOLIDIFY');sol.thickness=.012
    bev=ob.modifiers.new('Glass edge radius','BEVEL');bev.width=.025;bev.segments=3
    line(name+' rubber seal',points+[points[0]],.024,trim)
    return ob
window('Windshield',[(-1.009,-.938,1.424),(-1.009,.938,1.424),(-.529,.843,2.01),(-.529,-.843,2.01)])
# A broad, translucent-looking band is painted into the opaque game glass.
# Glass bands are shaded on the actual window surface.
for side in [-1,1]:
    def sy(z):return side*(1.025-(z-1.32)*.13+.018)
    front=[(-.91,sy(1.40),1.40),(.06,sy(1.40),1.40),(.06,sy(1.975),1.975),(-.43,sy(1.975),1.975)]
    rear=[(.19,sy(1.40),1.40),(1.06,sy(1.40),1.40),(.957,sy(1.96),1.96),(.19,sy(1.975),1.975)]
    if side>0:front=front[::-1];rear=rear[::-1]
    window('Front side glass',front);window('Rear side glass',rear)
    line('B pillar',[(.125,sy(1.40),1.40),(.125,sy(1.98),1.98)],.043,trim)
    # Door shut lines and recessed pull handles.
    for x in [-.98,.125,1.125]:
        bottom=max(.48,arch(x)+.03)
        pts=[]
        for j in range(41):
            t=j/40;z=1.31*(1-t)+bottom*t;xx=x+.025*t
            pts.append((xx,side*(panel_y(xx,z)+.003),z))
        line('Door shut line',pts,.0045,black)
    line('Door lower seam',[(-.90,side*1.078,.49),(1.10,side*1.078,.49)],.008,black)
    for x in [-.08,.94]:
        box('Handle recess',(x,side*1.081,1.255),(.23,.026,.072),black,.025)
        box('Door handle',(x-.008,side*1.105,1.268),(.205,.045,.052),trim,.018)
    box('Mirror stalk',(-.82,side*1.11,1.49),(.13,.25,.07),trim,.02)
    box('Mirror housing',(-.84,side*1.29,1.52),(.29,.28,.24),trim,.065)
    box('Mirror glass',(-.693,side*1.29,1.52),(.008,.20,.16),glass2,.025)
    # No roof rails: this reference has a plain double-cab roof.
window('Rear cab glass',[(1.154,-.87,1.47),(1.154,.87,1.47),(1.080,.82,1.96),(1.080,-.82,1.96)])
for y in [-.60,.55]:
    line('Wiper',[(-1.027,y-.24,1.45),(-.995,y+.16,1.487)],.012,trim)

# Cargo bed: open cavity with corrugations, inner wheel tubs, rim and tailgate.
box('Bed floor',(1.94,0,.91),(1.57,1.99,.10),trim,.025)
for y in [i*.115 for i in range(-8,9)]:box('Bed floor rib',(1.94,y,.971),(1.48,.028,.022),trim,.008)
for side in [-1,1]:
    box('Inside bed wall',(1.96,side*.992,1.19),(1.58,.075,.46),darkpaint,.025)
    box('Bed rail cap',(1.97,side*1.045,1.436),(1.64,.15,.045),trim,.017)
    box('Inner wheel tub',(1.80,side*.85,1.015),(.90,.35,.30),trim,.10)
box('Bed front wall',(1.165,0,1.18),(.08,1.98,.48),darkpaint,.025)
box('Tailgate',(2.73,0,1.15),(.105,2.09,.54),paint,.045)
box('Tailgate cap',(2.73,0,1.439),(.14,2.15,.045),trim,.014)
box('Tailgate recessed handle',(2.793,0,1.30),(.026,.29,.085),trim,.025)
for side in [-1,1]:
    box('Rear lamp bezel',(2.775,side*.98,1.12),(.08,.18,.46),trim,.025)
    box('Rear red lens',(2.822,side*.98,1.19),(.018,.135,.25),red,.018)
    box('Rear reverse lens',(2.822,side*.98,.995),(.018,.135,.10),lamp,.012)
box('Rear step bumper',(2.80,0,.67),(.29,2.30,.26),trim,.065)
box('Rear plate',(2.953,0,.68),(.012,.43,.13),plate,.012)

# Front fascia matches the broad rectangular grille and stacked lamps in the reference.
box('Front grille surround',(-2.674,0,1.08),(.12,1.45,.49),trim,.045)
box('Grille deep cavity',(-2.744,0,1.08),(.018,1.27,.36),black,.02)
for z in [.94,1.065,1.19]:box('Horizontal grille bar',(-2.765,0,z),(.035,1.27,.045),steel,.01)
for y in [-.43,0,.43]:box('Grille inner support',(-2.758,y,1.07),(.018,.018,.34),trim,.006)
for side in [-1,1]:
    box('Headlamp black bezel',(-2.667,side*.896,1.095),(.13,.405,.46),trim,.033)
    box('Main headlight',(-2.742,side*.849,1.155),(.025,.30,.27),lamp,.025)
    box('Lower headlight',(-2.744,side*.849,.967),(.028,.30,.085),lamp,.014)
    box('Amber side marker',(-2.727,side*1.027,1.105),(.027,.10,.36),amber,.017)
    # Fine lens fluting belongs in the baked texture.
box('Contoured front bumper',(-2.77,0,.715),(.28,2.34,.32),trim,.075)
box('Lower valance',(-2.73,0,.467),(.22,2.06,.22),trim,.05)
box('Bumper lower intake',(-2.925,0,.66),(.012,.89,.105),black,.022)
for side in [-1,1]:box('Bumper corner recess',(-2.915,side*.89,.70),(.015,.23,.12),black,.025)
# Reference front bumper has no licence plate.

# Radial tyre cross section, raised tread blocks, steel rim with actual vent holes.
def tyre(name,x,y):
    seg=48;profile=[(-.175,.345),(-.195,.402),(-.172,.465),(-.12,.496),(.12,.496),(.172,.465),(.195,.402),(.175,.345)]
    v=[(x+r*cos(a*2*pi/seg),y+dy,.50+r*sin(a*2*pi/seg)) for dy,r in profile for a in range(seg)]
    f=[]
    for j in range(len(profile)):
        for i in range(seg):f.append((j*seg+i,j*seg+(i+1)%seg,((j+1)%len(profile))*seg+(i+1)%seg,((j+1)%len(profile))*seg+i))
    return mesh(name,v,f,rubber)
# Make a perforated rim once; reuse its mesh for the other wheels.
rim_template=cylinder('Steel rim master',(-1.64,-1.257,.50),.31,.064,steel,48)
bpy.context.view_layer.objects.active=rim_template
for mod in list(rim_template.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
for i in range(8):
    a=2*pi*i/8
    cutter=cylinder('temporary vent cutter',(-1.64+.213*cos(a),-1.257,.50+.213*sin(a)),.046,.18,black,16)
    for mod in list(cutter.modifiers):cutter.modifiers.remove(mod)
    mod=rim_template.modifiers.new('Vent hole','BOOLEAN');mod.operation='DIFFERENCE';mod.object=cutter
    bpy.context.view_layer.objects.active=rim_template;bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter,do_unlink=True)
for x in axles:
    for side in [-1,1]:
        y=side*1.08;wheelparts=[]
        wheelparts.append(tyre('All terrain tyre',x,y))
        wheelparts.append(cylinder('Dark brake behind rim',(x,side*1.19,.50),.32,.04,black))
        if x==-1.64 and side==-1:rim=rim_template
        else:
            rim=bpy.data.objects.new('Perforated steel wheel',rim_template.data);vehicle.objects.link(rim);rim.location=(x,side*1.257,.50);rim.rotation_euler=(pi/2,0,0)
        wheelparts.append(rim)
        wheelparts.append(cylinder('Raised wheel hub',(x,side*1.30,.50),.115,.10,steel,32))
        wheelparts.append(cylinder('Hub dust cap',(x,side*1.36,.50),.074,.022,trim,24))
        bpy.ops.mesh.primitive_torus_add(major_segments=48,minor_segments=8,location=(x,side*1.29,.50),rotation=(pi/2,0,0),major_radius=.31,minor_radius=.017)
        ob=move(bpy.context.object);ob.name='Rolled steel rim lip';ob.data.materials.append(chrome);wheelparts.append(ob)
        for i in range(6):
            a=i*2*pi/6
            wheelparts.append(cylinder('Wheel lug',(x+.135*cos(a),side*1.30,.50+.135*sin(a)),.021,.028,chrome,6))
        for i in range(36):
            a=i*2*pi/36
            for lane in [-1,0,1]:
                ob=box('Tyre tread',(x+.497*cos(a),y+lane*.095,.50+.497*sin(a)),(.065,.080,.016),treadmat,.006)
                ob.rotation_euler[1]=pi/2-a;ob.rotation_euler[2]=lane*.15;wheelparts.append(ob)
        # Parent to an axle-centred pivot without changing world coordinates.
        pivot=bpy.data.objects.new(('Front' if x<0 else 'Rear')+(' left wheel' if side<0 else ' right wheel'),None);vehicle.objects.link(pivot);pivot.location=(x,y,.50)
        bpy.context.view_layer.update()
        for ob in wheelparts:
            matrix=ob.matrix_world.copy();ob.parent=pivot;ob.matrix_world=matrix
# Restrained scratches and dusty lower edges, intentionally not photorealistic damage.
for side in [-1,1]:
    for i in range(0):
        x=random.uniform(-2.45,2.55);z=random.uniform(.46,.79)
        if z<arch(x)+.07:continue
        yy=side*(side_width(x,z)+.007)
        length=random.uniform(.025,.13)
        line('Paint scuff',[(x,yy,z),(x+length,yy,z+random.uniform(-.015,.015))],random.uniform(.0007,.0015),dirt)
# Fuel flap on the left rear quarter and a recessed tailgate stamping.
fuel=[]
for a,b in [((2.35,1.20),(2.57,1.20)),((2.57,1.20),(2.57,.99)),((2.57,.99),(2.35,.99)),((2.35,.99),(2.35,1.20))]:
    for i in range(9):
        t=i/8;x=a[0]*(1-t)+b[0]*t;z=a[1]*(1-t)+b[1]*t;fuel.append((x,-panel_y(x,z)-.003,z))
line('Fuel filler panel',fuel,.004,black)
box('Tailgate inset',(2.787,0,1.06),(.012,1.65,.24),darkpaint,.035)
# V3: soften stamped surfaces and add a real convex roof instead of a flat slab.
import bmesh
cab=bpy.data.objects.get('Rounded double cab shell')
bm=bmesh.new();bm.from_mesh(cab.data)
roof_faces=[f for f in bm.faces if all(abs(v.co.z-2.105)<.001 for v in f.verts)]
roof_edges=list({e for f in roof_faces for e in f.edges})
bmesh.ops.subdivide_edges(bm,edges=roof_edges,cuts=12,use_grid_fill=True)
for v in bm.verts:
    if abs(v.co.z-2.105)<.001:
        u=max(0,min(1,(v.co.x+.36)/1.22));w=max(0,min(1,(v.co.y+.89)/1.78))
        v.co.z+=.065*sin(pi*u)*sin(pi*w)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(cab.data);bm.free()
for mod in cab.modifiers:
    if mod.type=='BEVEL':mod.width=.095;mod.segments=6
for name in ['Sculpted hood','Left stamped body','Right stamped body']:
    ob=bpy.data.objects.get(name)
    for face in ob.data.polygons:face.use_smooth=True
# Smooth the hood interior while retaining the fitted perimeter.
hood=bpy.data.objects.get('Sculpted hood')
bm=bmesh.new();bm.from_mesh(hood.data);crease=bm.edges.layers.float.get('crease_edge') or bm.edges.layers.float.new('crease_edge')
for e in bm.edges:
    if e.is_boundary:e[crease]=1
bm.to_mesh(hood.data);bm.free()
sub=hood.modifiers.new('Curved hood stamping','SUBSURF');sub.levels=2;sub.render_levels=2
bpy.context.view_layer.objects.active=hood
bpy.ops.object.modifier_move_up(modifier=sub.name)
bpy.ops.object.modifier_move_up(modifier=sub.name)
# Rounded bumpers and mirrors, with smooth normals through their bevels.
for ob in vehicle.objects:
    if ob.type!='MESH':continue
    if ob.name.startswith(('Contoured front bumper','Rear step bumper','Lower valance','Mirror housing','Tailgate','Inside bed wall','Rounded double cab shell')):
        for face in ob.data.polygons:face.use_smooth=True
        for mod in ob.modifiers:
            if mod.type=='BEVEL':
                mod.segments=6
                if ob.name.startswith(('Contoured front bumper','Rear step bumper')):mod.width=.12
                elif ob.name.startswith('Mirror housing'):mod.width=.09
# Replace thick tubular arch lips by a broad, softly radiused stamped flare.
for ob in list(vehicle.objects):
    if ob.name.startswith('Painted wheel arch lip'):bpy.data.objects.remove(ob,do_unlink=True)
for side in [-1,1]:
    for a in axles:
        verts=[];faces=[]
        for i in range(49):
            t=pi*i/48
            for j in range(5):
                u=j/4;r=.59+.105*u;x=a+r*cos(t);z=.50+r*sin(t)
                y=panel_y(x,z)+.012+.033*sin(pi*u)
                verts.append((x,side*y,z))
        for i in range(48):
            for j in range(4):
                q=(i*5+j,(i+1)*5+j,(i+1)*5+j+1,i*5+j+1)
                faces.append(q if side<0 else q[::-1])
        flare=mesh('Rounded stamped wheel flare',verts,faces,paint)
        for f in flare.data.polygons:f.use_smooth=True
# Studio, deliberately outside the vehicle collection.
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.013));floor=bpy.context.object;floor.name='Studio floor'
floor.data.materials.append(material('Studio sand',(.57,.54,.47),.95))
world=bpy.data.worlds.new('Soft neutral studio') if not bpy.data.worlds else bpy.data.worlds[0];scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.68,.73,.8,1);world.node_tree.nodes['Background'].inputs[1].default_value=.5

def area(name,loc,power,size):
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
area('Large softbox',(-4,-5,8),1050,6);area('Warm fill',(3,3,6),650,5)
bpy.ops.object.camera_add(location=(-8.8,-10.8,4.0));cam=bpy.context.object;cam.name='Reference angle camera';cam.rotation_euler=(Vector((0,0,1.02))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=7.6;scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
scene.render.resolution_x=1536;scene.render.resolution_y=1024;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
scene.render.image_settings.file_format='PNG'
views=[
 ('01-front-left',(-8.8,-10.8,3.8),7.3),
 ('02-front-right',(-8.8,10.8,3.8),7.3),
 ('03-rear-left',(8.8,-10.8,4.0),7.3),
 ('04-rear-right',(8.8,10.8,4.0),7.3),
 ('05-left',(0,-12,1.08),6.8),
 ('06-right',(0,12,1.08),6.8),
 ('07-front',(-12,0,1.08),5.0),
 ('08-rear',(12,0,1.08),5.0),
 ('09-top',(0,0,14),6.8),
]
for index,(name,loc,scale) in enumerate(views):
    cam.location=loc;cam.rotation_euler=(Vector((0,0,1.05))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
    scene.render.filepath=os.path.join(OUT,name+'.png')
    if index==0:bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,'grizzly.blend'))
    bpy.ops.render.render(write_still=True)
bpy.ops.object.select_all(action='DESELECT')
for ob in vehicle.objects:ob.select_set(True)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT,'grizzly-review.glb'),use_selection=True,export_apply=True)
print('GRIZZLY_REVIEW_READY',OUT)
