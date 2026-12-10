"""Build Seven/Taiga from the game's reference illustrations. Blender 4.5."""
from pathlib import Path
import sys
args=sys.argv[sys.argv.index('--')+1:];model=args[0];out=args[1]
assert model in ('Seven','Taiga')
source=(Path(__file__).parent.parent/'Grizzly'/'build_grizzly.py').read_text()
sys.argv=['blender','--',out]
prefix=source[:source.index('# Underframe')]
if model=='Seven':
    prefix=prefix.replace('(.205,.051,.041)','(.20,.39,.31)').replace('(.24,.067,.051)','(.23,.42,.34)').replace('(.235,.078,.059)','(.13,.25,.20)')
else:
    prefix=prefix.replace('(.205,.051,.041)','(.19,.20,.175)').replace('(.24,.067,.051)','(.23,.24,.21)').replace('(.235,.078,.059)','(.105,.115,.10)')
exec(compile(prefix,'shared_grizzly_helpers','exec'))
vehicle.name=model+' vehicle'
suv=model=='Taiga';axles=[-1.16,1.14] if suv else [-1.45,1.42]
front=-2.00 if suv else -2.35;rear=1.94 if suv else 2.25
width=1.00 if suv else .93;wheel_scale=.96 if suv else .80
wheel_z=.5*wheel_scale;wheel_y=1.00 if suv else .92
radius=.595*wheel_scale
belt=1.23 if suv else 1.09

def arch(x):
    d=min(abs(x-a) for a in axles)
    return wheel_z+math.sqrt(max(0,radius*radius-d*d)) if d<radius else .34

def sidewidth(x,z):
    flare=max(math.exp(-((x-a)/.60)**4) for a in axles)*.045
    return width+flare-.055*max(0,(belt-z)/.9)**2

def side_y(x,z):
    low=arch(x);top=belt
    t=max(0,min(1,(z-low)/max(.01,top-low)))
    return sidewidth(x,z)-.045*max(0,(t-.82)/.18)
for side in [-1,1]:
    verts=[];faces=[];N=160
    for i in range(N+1):
        x=front+(rear-front)*i/N;low=arch(x)
        for j in range(7):
            z=low+(belt-low)*j/6;verts.append((x,side*side_y(x,z),z))
    for i in range(N):
        for j in range(6):
            q=(i*7+j,(i+1)*7+j,(i+1)*7+j+1,i*7+j+1);faces.append(q if side<0 else q[::-1])
    ob=mesh('Stamped body side',verts,faces,paint)
    ob.modifiers.new('Sheet metal thickness','SOLIDIFY').thickness=.025
    for f in ob.data.polygons:f.use_smooth=True
    for a in axles:
        pts=[(a+radius*cos(i*pi/40),side*(width+.04),wheel_z+radius*sin(i*pi/40)) for i in range(41)]
        line('Wheel arch hem',pts,.023,edge)
    box('Rocker sill',(.05,side*(width-.015),.35),(1.85,.075,.09),darkpaint,.03)
# Dark inner wheel wells close the view through the arch above the tyre.
for side in [-1,1]:
    for a in axles:
        pts=[(a,side*(width-.13),wheel_z)]+[(a+(radius+.025)*cos(i*pi/40),side*(width-.13),wheel_z+(radius+.025)*sin(i*pi/40)) for i in range(41)]
        mesh('Wheel well liner',pts,[(0,i+1,i+2) for i in range(40)],black)
box('Chassis',(.0,0,.33),(rear-front-.3,width*1.65,.18),black,.06)
# Compound-curved deck panels, closed at the front and back.
def deck(name,x0,x1,h0,h1,w):
    verts=[];faces=[];nx=12;ny=16
    for i in range(nx+1):
        t=i/nx;x=x0+(x1-x0)*t
        for j in range(ny+1):
            u=j/ny;y=(u*2-1)*w;z=h0+(h1-h0)*t+.045*sin(pi*u)+.025*sin(pi*t)
            verts.append((x,y,z))
    for i in range(nx):
        for j in range(ny):
            a=i*(ny+1)+j;faces.append((a,a+ny+1,a+ny+2,a+1))
    ob=mesh(name,verts,faces,paint)
    for f in ob.data.polygons:f.use_smooth=True
    ob.modifiers.new('Panel thickness','SOLIDIFY').thickness=.045
    for x,h in [(x0,h0),(x1,h1)]:box(name+' end',(x,0,h-.025),(.045,w*2,.09),paint,.025)
    for side in [-1,1]:
        rim=[]
        for i in range(nx+1):
            t=i/nx;x=x0+(x1-x0)*t;h=h0+(h1-h0)*t+.025*sin(pi*t)
            rim.extend([(x,side*w,h),(x,side*w,belt-.02)])
        mesh(name+' side closure',rim,[(i*2,i*2+2,i*2+3,i*2+1) for i in range(nx)],paint)
        line(name+' seam',[(x0+(x1-x0)*i/nx,side*w,h0+(h1-h0)*i/nx+.025*sin(pi*i/nx)) for i in range(nx+1)],.004,black)
    return ob
hood_end=-.62 if suv else -.82
deck('Rounded hood',front,hood_end,belt-.005,belt+.045,width-.035)
if not suv:deck('Trunk lid',1.30,rear,belt+.025,belt-.015,width-.035)
else:deck('Hatch lower sill',1.80,rear,belt,belt,width-.035)
# The cabin proportions and silhouettes differ; the SUV has a tall rear hatch.
if suv:
    profile=[(-.70,1.20,.98),(-.28,1.98,.86),(-.11,2.06,.85),(1.40,2.06,.85),(1.58,1.97,.89),(1.84,1.20,.98)]
    roof_z=2.06
else:
    profile=[(-.88,1.02,.91),(-.42,1.73,.79),(-.25,1.79,.78),(.70,1.79,.78),(.87,1.69,.82),(1.36,1.02,.91)]
    roof_z=1.79
v=[(x,side*w,z) for side in [-1,1] for x,z,w in profile];n=len(profile)
f=[tuple(range(n-1,-1,-1)),tuple(range(n,2*n))]
for i in range(n):j=(i+1)%n;f.append((i,j,n+j,n+i))
cab=mesh('Rounded cabin',v,f,paint,.065)
for f in cab.data.polygons:f.use_smooth=True
# Crown the roof while retaining the characteristic window pillars.
import bmesh
bm=bmesh.new();bm.from_mesh(cab.data)
roof_faces=[f for f in bm.faces if all(abs(v.co.z-roof_z)<.001 for v in f.verts)]
bmesh.ops.subdivide_edges(bm,edges=list({e for f in roof_faces for e in f.edges}),cuts=10,use_grid_fill=True)
for v in bm.verts:
    if abs(v.co.z-roof_z)<.001:
        x0=profile[2][0];x1=profile[3][0];w=profile[2][2]
        v.co.z+=.035*sin(pi*max(0,min(1,(v.co.x-x0)/(x1-x0))))*sin(pi*max(0,min(1,(v.co.y+w)/(2*w))))
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(cab.data);bm.free()
exec(source[source.index('def window('):source.index("window('Windshield'")])
if suv:
    window('Windshield',[(-.688,-.89,1.30),(-.688,.89,1.30),(-.315,.79,1.94),(-.315,-.79,1.94)])
    window('Rear hatch glass',[(1.84,-.86,1.34),(1.84,.86,1.34),(1.61,.80,1.91),(1.61,-.80,1.91)])
else:
    window('Windshield',[(-.832,-.84,1.14),(-.832,.84,1.14),(-.47,.73,1.68),(-.47,-.73,1.68)])
    window('Rear windshield',[(1.32,-.80,1.13),(1.32,.80,1.13),(.93,.73,1.64),(.93,-.73,1.64)])
for side in [-1,1]:
    def sy(z):return side*((.98-(z-1.20)*.15+.018) if suv else (.91-(z-1.02)*.16+.019))
    outlines=[ [(-.54,1.30),(.43,1.30),(.43,1.96),(-.20,1.96)],[(.58,1.30),(1.65,1.30),(1.46,1.94),(.58,1.96)] ] if suv else [ [(-.73,1.13),(.20,1.13),(.20,1.70),(-.34,1.70)],[(.33,1.13),(1.21,1.13),(.81,1.66),(.33,1.70)] ]
    for i,outline in enumerate(outlines):
        pts=[(x,sy(z),z) for x,z in outline];window(('Door' if i==0 else 'Rear')+' side window',pts if side<0 else pts[::-1])
    if not suv:line('Rear quarter glass divider',[(.92,sy(1.14),1.14),(.67,sy(1.67),1.67)],.014,trim)
    seams=[-.61,.51] if suv else [-.78,.27,1.28]
    for x in seams:
        low=max(.38,arch(x)+.025)
        line('Door shutline',[(x,side*(side_y(x,z)+.006),z) for z in [low+(belt-.02-low)*j/32 for j in range(33)]],.0045,black)
    for x in ([.35] if suv else [.10,1.09]):
        box('Door handle',(x,side*(side_y(x,belt-.13)+.03),belt-.13),(.19,.045,.055),steel if suv else trim,.018)
    for a in [axles[0]]:
        box('Mirror stalk',(hood_end+.16,side*(width+.03),belt+.22),(.11,.18,.06),trim,.025)
        box('Mirror housing',(hood_end+.14,side*(width+.14),belt+.25),(.23,.23,.17),trim,.045)
    line('Side moulding',[(x,side*(side_y(x,belt-.18)+.012),belt-.18) for x in [front+.2+(rear-front-.35)*i/100 for i in range(101)]],.008,trim if suv else darkpaint)
# Front and rear sheet metal close the shell.
box('Front valance',(front+.03,0,belt-.20),(.10,width*1.98,.40),paint,.055)
box('Lower front panel',(front+.04,0,.49),(.13,width*1.94,.27),trim if not suv else darkpaint,.055)
box('Rear valance',(rear-.03,0,belt-.26),(.10,width*1.98,.48),paint,.055)
if suv:
    box('Grille bezel',(front-.04,0,1.00),(.12,1.78,.42),trim,.045)
    box('Grille recess',(front-.111,0,1.00),(.02,1.13,.30),black,.015)
    for z in [.92,1.01,1.10]:box('Grille bar',(front-.126,0,z),(.018,1.1,.018),steel,.006)
    for side in [-1,1]:
        ob=cylinder('Round headlamp',(front-.12,side*.73,1.00),.15,.06,steel,32);ob.rotation_euler=(0,pi/2,0)
        ob=cylinder('Headlamp lens',(front-.16,side*.73,1.00),.12,.025,lamp,32);ob.rotation_euler=(0,pi/2,0)
        box('Upper indicator',(front-.07,side*.77,1.19),(.10,.30,.095),trim,.02)
        box('Amber indicator',(front-.127,side*.77,1.19),(.018,.19,.06),amber,.009)
    box('Steel front bumper',(front-.19,0,.65),(.20,2.16,.16),steel,.045)
    for y in [-.63,.63]:box('Bumper overrider',(front-.30,y,.66),(.08,.14,.23),trim,.025)
    box('Steel rear bumper',(rear+.13,0,.62),(.20,2.10,.16),steel,.04)
    box('Rear hatch panel',(rear-.015,0,1.0),(.09,1.72,.38),paint,.045)
    box('Hatch handle',(rear+.04,0,1.16),(.025,.25,.06),trim,.02)
else:
    box('Grille bezel',(front-.03,0,.94),(.12,.95,.20),trim,.025)
    box('Grille recess',(front-.101,0,.94),(.015,.84,.12),black,.008)
    for side in [-1,1]:
        box('Headlamp bezel',(front-.04,side*.65,.96),(.12,.39,.23),trim,.03)
        box('Rectangular headlamp',(front-.109,side*.63,.97),(.025,.32,.18),lamp,.023)
        box('Corner indicator',(front-.08,side*.88,.96),(.08,.12,.19),lamp,.023)
    box('Plastic front bumper',(front-.11,0,.70),(.26,2.03,.22),trim,.075)
    box('Lower intake',(front-.253,0,.67),(.012,.85,.075),black,.018)
    box('Plastic rear bumper',(rear+.09,0,.63),(.25,2.02,.22),trim,.07)
for side in [-1,1]:
    box('Rear lamp bezel',(rear+.045,side*(width-.13),belt-.17),(.07,.22,.29),trim,.025)
    box('Rear red lens',(rear+.085,side*(width-.13),belt-.12),(.02,.17,.15),red,.017)
    box('Reverse lens',(rear+.085,side*(width-.13),belt-.245),(.02,.17,.065),lamp,.012)
box('Rear plate',(rear+.10,0,belt-.22),(.018,.43,.13),plate,.012)
for y in [-.40,.38]:line('Wiper',[(hood_end-.01,y-.16,belt+.09),(hood_end+.04,y+.15,belt+.15)],.009,trim)
# Proven separated wheel rig, scaled for each vehicle.
wheelcode=source[source.index('# Radial tyre'):source.index('# Restrained scratches')]
wheelcode=wheelcode.replace('-1.64',str(axles[0]))
exec(compile(wheelcode,'wheel_rig','exec'))
for ob in vehicle.objects:
    if ob.type=='EMPTY' and 'wheel' in ob.name:
        ob.scale=(wheel_scale,wheel_scale,wheel_scale);ob.location.z=wheel_z;ob.location.y=wheel_y*(-1 if 'left' in ob.name else 1)
# Persist exporter metadata instead of hard-coding wheel centres for each new car.
scene['car_collection']=vehicle.name;scene['wheel_radius']=.50*wheel_scale*.65
scene['model_name']=model
bpy.context.view_layer.update()
scene['wheel_origins']=[v for ob in vehicle.objects if ob.type=='EMPTY' and 'wheel' in ob.name for v in ob.location]
# Shared studio lighting, two review cameras.
exec(source[source.index('# Studio, deliberately'):source.index('views=[')])
for i,(name,loc) in enumerate([('front',(-8,-10,3.8)),('rear',(8,-10,4.0)),('side',(0,-12,1.0))]):
    cam.location=loc;cam.rotation_euler=(Vector((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=6.1
    scene.render.filepath=os.path.join(OUT,model+'-'+name+'.png')
    if i==0:bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT,model+'.blend'))
    bpy.ops.render.render(write_still=True)
print('MODEL_READY',model)
