"""Rebuild the two FBX collections and their editable Blender source, from the project root."""
import math
import os
import random
import re
import sys

import bpy
import bmesh
import numpy as np
from math import sin, cos, pi, radians
from mathutils import Vector, Euler

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
scene.frame_start, scene.frame_end = 0, 80
bpy.context.preferences.filepaths.save_version = 0
folder = os.path.abspath('Assets/OSRPrototype/Models')
random.seed(1701)
r = random.uniform
pick = random.choice

# Periodic mineral noise and its slopes, sampled in world space by the stone shader.
def save_map(name,packed):
    image = bpy.data.images.new(name,width=1024,height=1024,alpha=True)
    image.colorspace_settings.name = 'Non-Color'
    image.alpha_mode = 'CHANNEL_PACKED'
    image.pixels.foreach_set(np.clip(packed,0,1).astype('f').ravel())
    image.filepath_raw = os.path.join(folder,name+'.png')
    image.file_format='PNG'
    image.save()
    bpy.data.images.remove(image)

def mineral():
    rng = np.random.default_rng(591)
    def octave(n):
        pos = np.arange(1024) * n / 1024
        low = pos.astype(int)
        high = (low + 1) % n
        w = pos - low
        w = w*w*(3 - 2*w)
        field = rng.standard_normal((n,n))
        field = field[:,low]*(1-w) + field[:,high]*w
        return field[low]*(1-w[:,None]) + field[high]*w[:,None]
    coarse, mid, fine = [sum(octave(n) for n in group) for group in
                         [(4,8,16),(32,64,128),(256,512,1024)]]
    h = coarse*.074 + mid*.055 + fine*.039 - np.abs(mid)*.05
    h += np.clip((coarse + mid*.7 - 1.2)*3,0,1)*.07
    slope = h + mid*.05 + coarse*.23
    dx,dy = [np.roll(slope,1,i)-np.roll(slope,-1,i) for i in [1,0]]
    packed = np.stack([.53+h,.5+dx*.74,.5+dy*.74,.5+coarse*.135],axis=-1)
    save_map('Mineral',packed)

    # Fracture lines between distorted mineral grains. Pack dark seams,
    # pale chipped edges and two scales of broken pigment for the wall faces.
    y,x = np.mgrid[:1024,:1024]/1024
    def flakes(u,v,n):
        sites = rng.uniform(.03,.97,(n,n,2))
        u,v = u*n,v*n
        i,j = np.floor(u).astype(int),np.floor(v).astype(int)
        first = second = np.full_like(u,100)
        tone = np.zeros_like(u)
        for dx in [-1,0,1]:
            for dy in [-1,0,1]:
                a,b = i+dx,j+dy
                sx,sy = sites[a%n,b%n].transpose(2,0,1)
                d = (u-a-sx)**2+(v-b-sy)**2
                tone = np.where(d<first,sx,tone)
                second = np.minimum(second,np.maximum(first,d))
                first = np.minimum(first,d)
        return np.sqrt(second)-np.sqrt(first),tone
    warp = (octave(8)*.009+octave(24)*.004+octave(64)*.0015+fine*.00054)
    seam,face = flakes(x+warp,y+np.roll(warp,201,1),7)
    edge,flake = flakes(x+warp*.45,y+warp*.28,24)
    wear = np.clip(.46+coarse*.29+mid*.086,0,1)
    crack = np.clip(1.7-seam*46,0,1)*wear
    lip = np.clip(1.4-abs(seam-.059)*38,0,1)*wear*flake
    lip += np.clip(1-edge*16,0,1)*np.clip(mid*.51,0,1)
    save_map('Schist',np.stack([crack,lip,face,flake],axis=-1))


gym_only = "--gym-only" in sys.argv
delver_only = "--delver-only" in sys.argv
if not delver_only and not gym_only:
    mineral()

# All pieces share a palette painted on the mesh. Alpha marks luminous surfaces.
mat = bpy.data.materials.new('Crypt')
mat.use_nodes=True
nodes=mat.node_tree.nodes
paint=nodes.new('ShaderNodeVertexColor')
paint.layer_name='Pigment'
mat.node_tree.links.new(paint.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
rock=['6d665c','797264','776e5f','837968','696259','807768']
floor=['79797a','737575','716f68','82817c','888782','757370']
dark=['383732','4b4740','514d44','3d3c37']
oak=['71402a','8e5732','683c22','7d5030']
brass,metal,leather,bone,fire='be8a47','403d38','492c21','cdbba0','ffbd45'

def collection(name):
    global group
    group=bpy.data.collections.new(name)
    scene.collection.children.link(group)

def export(animated):
    bpy.ops.object.select_all(action='DESELECT')
    for o in group.objects:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder,group.name+'.fbx'),use_selection=True,
        apply_scale_options='FBX_SCALE_ALL', bake_anim=animated, bake_anim_use_all_actions=False,
        bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0, add_leaf_bones=False,
        object_types={'MESH','EMPTY'}, axis_forward='-Z',axis_up='Y', colors_type='SRGB',
        bake_space_transform=not animated)

verts, faces, colors=[],[],[]
def part(points,polys,color,at,angles):
    base=len(verts)
    rot=Euler(tuple(map(radians,angles))).to_matrix()
    verts.extend(Vector(at)+rot@Vector(v) for v in points)
    faces.extend([tuple(base+i for i in face) for face in polys])
    colors.extend([color]*len(points))

def rings(color,at,levels,n=10,rot=(0,0,0),noise=0,phase=0):
    points=[]
    for z,x,y,*offset in levels:
        for i in range(n):
            angle=(2*pi*i/n)+phase
            k=1+r(-noise,noise)
            points.append((cos(angle)*x*k+(offset[0] if offset else 0),
                           sin(angle)*y*k+(offset[1] if offset else 0),z))
    shell(points,n,color,at,rot)

def shell(points,n,color,at,rot):
    polys=[tuple(reversed(range(n))),tuple(range(len(points)-n,len(points)))]
    for j in range(0,len(points)-n,n):
        for i in range(n):
            a,b=j+i,j+(i+1)%n
            polys.append((a,b,b+n,a+n))
    part(points,polys,color,at,rot)

def block(color,at,size,b=.012,rot=(0,0,0),wear=0):
    x,y,z=[s*.5 for s in size]
    b=min(b,x*.45,y*.45,z*.65)
    points=[]
    cut=[b*(1+r(0,wear*3)) for _ in range(8)]
    for level,inset in [(-z,b),(-z+b,0),(z-b,0),(z,b)]:
        for j,(sx,sy) in enumerate([(1,1),(-1,1),(-1,-1),(1,-1)]):
            for i in range(2):
                k=cut[j*2+i]
                dx,dy=(k,0) if (j+i)%2==1 else (0,k)
                points.append(((x-dx-inset)*sx+r(-1,1)*wear*b*.36,
                               (y-dy-inset)*sy+r(-1,1)*wear*b*.36,
                               level+r(-1,1)*wear*b*.38))
    shell(points,8,color,at,rot)

def tube(c,p,radius,h,n=12,rot=(0,0,0)):
    rings(c,p,[(-h*.5,radius,radius),(h*.5,radius,radius)],n,rot)

def oval(c,p,x,y,z,rot=(0,0,0),n=10):
    rings(c,p,[(z*sin(t),x*cos(t),y*cos(t)) for t in [-1.46,-.84,-.35,.2,.77,1.46]],n,rot)

def rod(c,a,b,width,n=7):
    v=Vector(b)-Vector(a)
    ang=v.to_track_quat('Z','Y').to_euler()
    tube(c,(Vector(a)+Vector(b))*.5,width,v.length,n,tuple(map(math.degrees,ang)))

def finish(name,at=(0,0,0),parent=None):
    data=None
    if verts:
        data=bpy.data.meshes.new(name)
        data.from_pydata(verts,[],faces)
        data.materials.append(mat)
        pigment=data.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='POINT')
        for col,entry in zip(colors,pigment.data):
            entry.color_srgb=tuple(v/255 for v in bytes.fromhex(col))+(0 if col==fire else 1,)
        bm=bmesh.new()
        bm.from_mesh(data)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        if name.startswith('Floor'):
            # Preserve the distance to each flagstone edge through static batching.
            uv=bm.loops.layers.uv.new('Slab')
            for face in bm.faces:
                for loop in face.loops:
                    x,y,_=loop.vert.co
                    loop[uv].uv=(.5+2*x,.5+2*y)
        if group.name=='Delver':
            # UV0 carries finishing masks independently of the emissive alpha channel.
            uv=bm.loops.layers.uv.new('Finish')
            for face in bm.faces:
                face.smooth=True
                for loop in face.loops:
                    col=colors[loop.vert.index]
                    if name=='Flame':
                        # Height along the tongue, or the phase of a rising ember.
                        loop[uv].uv=(loop.vert.co.z/.32,ember_phase.get(loop.vert.index,0))
                        continue
                    metal=col in (iron,pewter,gold,'625a50','655e53')
                    leather=col in (hide,strap,edge,'594032','584335','624832','73553d')
                    cloth=not (metal or leather or col in (skin,hair,beard,blush) or name in ('Staff','Head','Flame','Candle'))
                    loop[uv].uv=(1 if metal else .5 if leather else 0,1 if cloth else 0)
            for e in bm.edges:
                e.smooth=e.calc_face_angle(pi)<radians(61)
        bm.to_mesh(data)
        bm.free()
        data.update()
        verts.clear()
        faces.clear()
        colors.clear()
    # Scale the mesh independently of the joint so the next bone can rotate
    # without inheriting non-uniform scale from the upper arm or thigh.
    if data and name.startswith(('Arm','Forearm','Thigh','Shin')):
        joint=finish(name,at,parent)
        shape=bpy.data.objects.new(name+'Shape',data)
        group.objects.link(shape)
        shape.parent=joint
        return joint
    obj=bpy.data.objects.new(name,data)
    group.objects.link(obj)
    obj.parent=parent
    obj.location=at
    if not data:
        obj.empty_display_size=.06
    return obj

collection('GymKit' if gym_only else 'DungeonKit')
def module(name):
    i=len(group.objects)
    return finish(name,((i%6-2.5)*2.8,2+(i//6)*2.4,0))

def skull(x,y,z,s=1):
    oval(bone,(x,y,z+.064*s),.060*s,.070*s,.066*s)
    block('b2a082',(x,y-.035*s,z+.022*s),(.08*s,.061*s,.042*s),.009*s)
    for d in [-1,1]:
        oval('211917',(x+.026*d*s,y-.060*s,z+.065*s),.019*s,.014*s,.022*s,n=7)
    oval('382c1e',(x,y-.072*s,z+.038*s),.01*s,.007*s,.013*s,n=6)

def stones(x,y,z,count,spread):
    for _ in range(count):
        radius=r(.008,.045)
        rings(pick(rock+dark),(x+r(-spread,spread),y+r(-.1,.1),z),
              [(-.01,radius,radius),(radius*.6,radius*1.1,radius*.72),
               (radius*1.2,radius*.45,radius*.31)],6,noise=.38)

for i in range(0 if gym_only else 6):
    block(floor[i],(0,0,-.077),(.502,.502,.152),r(.005,.010),wear=1.04)
    module('Floor'+str(i))

def tile_cells(layer):
    # Match the named tilemap even when Unity changes the order of scene objects.
    source = "Gym" if gym_only else "OSRPrototype"
    with open(f'Assets/Scenes/{source}.unity', encoding='utf8') as file:
        objects = file.read().split('--- !u!')
    wall = next(obj for obj in objects if f'\n  m_Name: {layer}\n' in obj)
    owner = wall.split('&', 1)[1].splitlines()[0]
    tiles = next(obj for obj in objects if '  m_Tiles:' in obj and
                 'm_GameObject: {fileID: '+owner+'}' in obj)
    cells = re.findall(r'first: {x: (-?\d+), y: (-?\d+), z: 0}', tiles)
    if not cells:
        raise ValueError(f'Missing {layer} cells in {source}')
    return sorted((int(x),int(y)) for x,y in cells)


def carve_walls():
    # A shared lattice along the exposed contours, with no faces between tiles.
    from mathutils.noise import noise
    from collections import defaultdict
    steps = 4 if gym_only else 6
    spacing = .5/steps
    caps, edges = [], {}
    cells = tile_cells('Walls')
    # A low parapet along the near edge exposes the mechanisms in narrow test lanes.
    # Share the transition across the lattice so corners and caps stay watertight.
    height_scale = {}
    if gym_only:
        board = set(tile_cells('Floor'))
        for x,y in cells:
            if (x,y+1) not in board or (x,y-1) in board:
                continue
            for i in range(-steps,steps+1):
                for j in range(-steps,steps+1):
                    key = (x*steps+i, y*steps+j)
                    t = max(0, max(abs(i),abs(j))/steps*2-1)
                    height_scale[key] = min(height_scale.get(key,1), .25+.75*t)
    for x,y in cells:
        for i in range(steps):
            for j in range(steps):
                u,v = x*steps+i-steps//2, y*steps+j-steps//2
                quad = [(u,v),(u+1,v),(u+1,v+1),(u,v+1)]
                caps.append(quad)
                for a,b in zip(quad,quad[1:]+quad[:1]):
                    if (b,a) in edges:
                        del edges[b,a]
                    else:
                        edges[a,b] = Vector((b[1]-a[1],a[0]-b[0]))
    normals = defaultdict(lambda: Vector((0,0)))
    for (a,b),normal in edges.items():
        normals[a] += normal
        normals[b] += normal

    # Cut a shallow, worn bevel into a continuous slab. Share every point
    # across adjoining cells and keep the silhouette close to the collision grid.
    levels = [-.10, .05, .32, .78, 1.28, 1.86, 2.31, 2.64, 2.705, 2.74]
    last = len(levels)-1
    cache = {}
    def vertex(key,level):
        if (key,level) in cache:
            return cache[key,level]
        x,y = key[0]*spacing,key[1]*spacing
        h = levels[level]
        plane = noise((x*.92+h*.13,y*.92-h*.11,h*.56))
        grain = noise((x*4.3,y*4.3,h*2.7))
        nick = max(0,noise((x*6,y*6,7.3)))
        # Local spalls cut through both bevel rings and the lip of the face.
        chip = max(0,noise((x*9.3,y*9.3,2.4))-.26)
        spall = max(0,noise((x*2.9,y*2.9,5.1))-.22)*.102 + .081*chip
        bevel = (.034 + .037*nick + spall, .009 + .014*nick + spall*.76,
                 spall*.38, 0)[min(last-level,3)]
        # Never fold the rim over the first row of interior vertices.
        relief = max(-spacing*.84,.034*plane + .019*grain - bevel)
        dx,dy = normals[key].normalized()*relief
        crest = .071*noise((x*.85,y*.85,4.7)) + .018*grain - .038*nick
        if key in normals and normals[key].length_squared:
            crest -= spall*1.41
        z = h + crest*max(0,(h-2)*1.36) + r(-.005,.005)
        if gym_only and z > 0:
            z *= height_scale.get(key,1)
        tone = 118 + 17*plane + 10*grain - 180*spall + (12 if level >= last-1 else 0)
        index = len(verts)
        cache[key,level] = index
        verts.append((x+dx,y+dy,z))
        colors.append(bytes((int(tone),int(tone*.975),int(tone*.92))).hex())
        return index

    for a,b in edges:
        for i in range(last):
            faces.append((vertex(a,i),vertex(b,i),vertex(b,i+1),vertex(a,i+1)))
    for quad in caps:
        faces.append(tuple(vertex(p,last) for p in quad))
        faces.append(tuple(vertex(p,0) for p in reversed(quad)))
    finish('WallShell',(0,-6,0))


carve_walls()

if gym_only:
    import runpy
    runpy.run_path(os.path.join(os.path.dirname(__file__), 'build_gym.py'), init_globals=globals())
    export(False)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Tools/Blender/Gym.blend'), compress=True)
    sys.exit(0)

# Keep other props stable when editing the wall contours.
random.seed(317)
for x in [-.685,.685]:
    for z,w,h in [(.127,.22,.25),(.32,.204,.14),(.85,.18,.95),(1.4,.23,.17)]:
        block(pick(rock),(x,0,z),(w,.52,h),.014,wear=.65)
    block('6d4532',(x*.86,-.066,.68),(.07,.22,1.36),.006)
block('7f7362',(0,0,1.575),(1.69,.55,.213),.022,wear=1)
block('785136',(0,-.12,1.377),(1.28,.19,.148),.008)
block('49413b',(0,0,.01),(1.45,.46,.028),.008)
module('Frame')
for i in range(10):
    block(pick(oak),((i-4.5)*.117,0,.69),(.116,.133,1.37),.006,wear=.7)
for y in [-.077,.077]:
    for z in [.15,.99,1.21]:
        block(metal,(0,y,z),(1.15,.033,.059),.005)
        for i in range(6):
            tube('997753',((i-2.5)*.206,y*1.28,z),.012,.013,7,(90,0,0))
    block('302423',(.32,y,.657),(.12,.05,.19),.006)
    tube(brass,(.32,y*1.5,.67),.038,.052,9,(90,0,0))
module('Door')
for i in range(10):
    tube(metal,((i-4.5)*.161,0,.81),.027,1.62,8)
for z in [.1,.96,1.54]:
    block('886540',(0,0,z),(1.5,.087,.072),.007)
module('Grate')
block(metal,(0,0,.012),(.12,1.5,.024),.005)
module('Track')
block(metal,(0,0,.01),(.62,1.7,.032),.007)
block('a17845',(0,0,.031),(.572,1.65,.018),.005)
for i in [-1,0,1]:
    block('605c52',(0,i*.53,.043),(.532,.527,.021),.004,wear=1)
    block(brass,(0,i*.53,.056),(.149,.149,.01),.004,(0,0,45))
    block('39322b',(0,i*.53,.062),(.09,.09,.01),.004,(0,0,45))
module('Plate')
for z,rad,c in [(.015,.31,metal),(.039,.26,brass),(.054,.226,'433d34'),(.071,.113,'4c8874')]:
    tube(c,(0,0,z),rad,.024,8)
module('Seal')
tube('956038',(0,0,0),.018,1,9,(0,90,0))
for d in [-1,1]:
    tube(brass,(d*.47,0,0),.023,.06,9,(0,90,0))
module('Pole')
tube(fire,(0,0,.123),.053,.146,10)
for z in [.034,.201]:
    tube(metal,(0,0,z),.079,.037)
    tube(brass,(0,0,z+.016),.081,.008)
for x in [-.045,.045]:
    for y in [-.045,.045]:
        rod(metal,(x,y,.04),(x,y,.203),.008)
    rod(brass,(x,0,.21),(x*.55,0,.29),.006)
rod(brass,(-.025,0,.29),(.025,0,.29),.006)
module('Lamp')
stones(0,0,.005,24,.24)
module('Rubble')

# Objects are grouped by vignette to keep the runtime hierarchy compact.
for i in range(3):
    stones(0,0,.004,19,.32)
    skull(-.142,-.052,.008,1.04)
    for j in range(6):
        x,y,a=r(-.23,.23),r(-.13,.14),r(0,pi)
        dx,dy=cos(a)*r(.07,.133),sin(a)*.1
        rod(bone,(x-dx,y-dy,.018),(x+dx,y+dy,.023),.009)
        for d in [-1,1]:
            oval('bdaa89',(x+dx*d,y+dy*d,.02),.017,.014,.017,n=5)
    if i==1:
        for j in range(6):
            x=.075+j*.035
            for d in [-1,1]:
                rod(bone,(x,0,.019),(x,d*(.13-j*.008),.064),.008)
                rod(bone,(x,d*(.13-j*.008),.064),(x-.01,d*.066,.104),.006)
        rod(bone,(-.03,0,.023),(.42,0,.023),.018)
    module('Bones'+str(i))
for i in range(2):
    radius=.202-i*.03
    h=.534-i*.09
    for j in range(14):
        a=j*2*pi/14
        points=[]
        for z,scale in [(0,.86),(h*.48,1),(h,.87)]:
            for angle,t in [(a-.216,1),(a+.216,1),(a+.216,.91),(a-.216,.91)]:
                points.append((cos(angle)*radius*scale*t,sin(angle)*radius*scale*t,z))
        shell(points,4,pick(oak),(0,0,0),(0,0,0))
    for z in [.07,.24,.77,.94]:
        tube(metal,(0,0,z*h),radius*(.916 if z<.1 or z>.9 else .97),.029,14)
    tube('493222',(0,0,h*(.965 if i==0 else .7)),radius*.813,.014,14)
    if not i:
        for j in range(-2,3):
            block(pick(oak),(0,j*.06,h-.012),(.32-abs(j)*.048,.057,.014),.003)
    module('Barrel'+str(i))
for x,y,h in [(-.065,.024,.219),(.015,-.026,.108),(.063,.032,.151)]:
    tube('dfc697',(x,y,h/2),.026,h,9)
    tube('aa9576',(x,y,.009),.045,.017,9)
    rings(fire,(x,y,h),[(0,.009,.009),(.029,.017,.017),(.082,.002,.003,.008,.001)],7)
module('Candles')

# Timber details sit just proud of the cut faces. Positive local Y faces
# the camera after Unity places a module along a north wall.
for i in range(9):
    block(pick(oak),((i-4)*.123,0,1.58),(.12,.068,1.31),.009,wear=.31)
for z in [1.035,2.13]:
    block('50382b',(0,.044,z),(1.15,.048,.095),.005)
    for x in [-.48,-.24,0,.24,.48]:
        tube(metal,(x,.074,z),.018,.015,8,(90,0,0))
block(metal,(.412,.045,1.58),(.13,.04,.16),.011)
for j in range(10):
    a=j*pi/5
    b=(j+1)*pi/5
    rod('886544',(.412+.071*cos(a),.101,1.516+.071*sin(a)),
        (.412+.071*cos(b),.101,1.516+.071*sin(b)),.014)
module('Shutter')

for d in [-1,1]:
    block('4b3b2e',(d*.213,.08,1.26),(.052,.054,2.53),.007,(4,0,0))
for i in range(10):
    h=.19+.235*i
    tube('836345',(0,.167-h*.07,h),.023,.49,9,(0,90,0))
module('Ladder')

block('493323',(0,0,.215),(.422,.422,.427),.006)
for i in range(5):
    block(pick(oak),(0,(i-2)*.082,.431),(.406,.079,.019),.004)
    block(pick(oak),((i-2)*.082,.21,.214),(.079,.02,.405),.004)
for d in [-1,1]:
    block('996944',(d*.207,0,.224),(.044,.452,.451),.006)
    block('856044',(0,d*.207,.439),(.41,.044,.036),.005)
    block('805438',(0,.222,.217+d*.182),(.422,.032,.046),.004)
block('9d724c',(0,.23,.22),(.479,.024,.044),.004,(0,39,0))
block('946441',(0,0,.461),(.501,.051,.023),.004,(0,0,43))
module('Crate')
if not delver_only:
    export(False)

# The candle bearer. Model in metres, with -Y forward and Z up. The FBX
# importer reflects X. Joint offsets run down local Z.
collection('Delver')
random.seed(9513)
root=finish('Traveller')
body=finish('Body',(0,0,.863),root)
wool,linen,canvas,hem='56524a','afa18a','948167','c9b89d'
hide,strap,edge,iron,pewter='73503b','4b3529','937058','494441','94836e'
skin,blush,hair,beard='c58b65','ae6749','352825','78503b'
gold,thread='c29760','d2b988'

# Broad shapes with a few bright landmarks readable from the overhead view.
# The joints and clip bindings are shared with the original traveller.
rings(wool,(0,0,0),[(-.075,.17,.13),(.15,.16,.12),(.45,.22,.145),(.56,.17,.115)],10)
tube(skin,(0,0,.62),.079,.21)
tube(strap,(0,0,.094),.18,.068)
block(gold,(0,-.179,.094),(.078,.02,.055),.007)
finish('Doublet',parent=body)
rings('474641',(0,0,0),[(-.212,.222,.175),(-.176,.224,.177),(.08,.171,.143)],10)
skirt=finish('Coattails',parent=body)
rings('8c4931',(0,0,0),[(-.121,.305,.175),(-.054,.288,.18),(.028,.158,.15),(.087,.128,.123)],12)
mantle=finish('Mantle',(0,0,.535),body)
tails=[]
for d in (-1,1):
    block('713827',(d*.099,.066,-.326),(.199,.043,.66),.016,(10,d*-5,0))
    tails.append(finish('Cape'+('R' if d<0 else 'L'),(0,.085,.515),body))

block(hide,(0,.213,.217),(.36,.185,.355),.04)
block(edge,(0,.299,.294),(.36,.05,.143),.021)
tube('a98c65',(0,.216,.44),.085,.459,10,(0,90,0))
for d in (-1,1):
    tube(strap,(d*.128,.216,.44),.089,.041,10,(0,90,0))
    block(strap,(d*.128,.322,.214),(.038,.018,.304),.007)
pack=finish('Rucksack',parent=body)

# A dark iron cap, a simple face in shadow and a brass candle socket.
oval(skin,(0,-.023,-.026),.136,.139,.161)
rings(beard,(0,-.031,0),[(-.211,.045,.065,0,-.067),(-.121,.118,.139),(-.049,.138,.143)],10)
block(hair,(0,-.154,.001),(.19,.035,.045),.012)
block(skin,(0,-.176,-.019),(.045,.044,.061),.012)
rings(iron,(0,0,0),[(.006,.159,.171),(.063,.161,.169),(.15,.111,.114),(.183,.044,.048)],12)
rings(pewter,(0,0,0),[(.013,.191,.21),(.03,.192,.21),(.055,.155,.167)],12)
block(iron,(0,-.169,.078),(.091,.143,.03),.008)
head=finish('Head',(0,-.043,.731),body)
tube(gold,(0,0,.01),.059,.02)
tube('ffdfac',(0,0,.071),.028,.105,10)
tube(hair,(0,0,.13),.005,.019,6)
lamp=finish('Candle',(0,-.217,.09),head)
# Three lifted tongues share the same root. Their silhouette stays
# asymmetric in the overhead view even when the carrier turns around.
ember_phase={}
rings(fire,(0,0,0),[(0,.013,.012),(.048,.056,.052),(.105,.068,.061),
      (.157,.052,.044,.014,-.01),(.208,.039,.028,-.005,-.026),
      (.248,.028,.018,-.029,-.035),(.284,.014,.012,-.018,-.044),
      (.32,.002,.002,.005,-.067)],10)
for sign in [-1,1]:
    rings(fire,(sign*.027,0,.033),[(0,.011,.013),(.046,.032,.028,sign*.015,0),
          (.097,.023,.020,sign*.037,-.01),(.163+sign*.025,.002,.002,sign*.043,-.043)],7)
for i in range(7):
    start=len(verts)
    rings(fire,(0,0,0),[(-.013,.002,.002),(0,.009,.008),(.023,.001,.001)],5)
    for vertex in range(start,len(verts)):
        ember_phase[vertex]=(i+1)/7

finish('Flame',(0,0,.139),lamp)

for side,d in [('L',1),('R',-1)]:
    rings('51483e',(0,0,0),[(-.449,.067,.071),(-.354,.09,.094),(-.11,.099,.111),(.035,.087,.09)],9)
    thigh=finish('Thigh'+side,(d*.093,0,0),body)
    rings(hide,(0,0,0),[(-.415,.057,.058),(-.122,.079,.081),(.035,.075,.075)],9)
    tube(edge,(0,0,-.106),.086,.059,9)
    shin=finish('Shin'+side,(0,0,-.412),thigh)
    block('302725',(0,-.049,-.07),(.146,.279,.038),.014)
    block('584335',(0,-.051,-.017),(.142,.26,.105),.037)
    tube(hide,(0,0,.048),.074,.12,9)
    finish('Boot'+side,(0,0,-.39),shin)
    rings('6f6a61',(0,0,0),[(-.355,.067,.073),(-.239,.086,.091),(-.056,.099,.098),(.067,.065,.067)],9)
    upper=finish('Arm'+side,(d*.188,0,.529),body)
    rings(hide,(0,0,0),[(-.331,.048,.048),(-.15,.063,.071),(.035,.073,.075)],9)
    tube(edge,(0,0,-.104),.075,.046,9)
    fore=finish('Forearm'+side,(0,0,-.32),upper)
    oval(strap,(0,0,0),.059,.052,.075,n=8)
    oval(hide,(-d*.041,-.028,.019),.025,.023,.04,n=7)
    finish('Grip'+side,(0,0,-.327),fore)

# Ten international feet from cap to ferrule. The local +X end in Unity is the tip.
tube('855831',(0,0,0),.021,3.0,20,(0,90,0))
for j in range(37):
    tube(hide,(-.53+j*.032,0,0),.023,.031,17,(0,90,4))
for x in (-1.397,-1.34,-.57,.663,1.365,1.41):
    tube(pewter,(x,0,0),.026,.028,20,(0,90,0))
    tube(gold,(x+.012,0,0),.027,.007,20,(0,90,0))
rings(iron,(-1.455,0,0),[(-.045,.025,.025),(.032,.024,.024),(.069,.008,.008)],18,(0,-90,0))
tube(iron,(1.492,0,0),.027,.064,20,(0,90,0))
staff=finish('Staff',parent=root)
# Pose the source with the same two-bone construction as the in-game rig.
for side,d in [('L',1),('R',-1)]:
    arm=group.objects['Arm'+side]
    fore=group.objects['Forearm'+side]
    grip=group.objects['Grip'+side]
    down=Vector((0,0,-1))
    delta=Vector((d*.148,-.348,.252-d*.113))-arm.location
    axis=delta.normalized()
    pole=Vector((d*.66,.5,-1))
    bend=(pole-axis*axis.dot(pole)).normalized()
    along=(.32**2-.327**2+delta.length_squared)/(2*delta.length)
    elbow=axis*along+bend*math.sqrt(.32**2-along**2)
    a=down.rotation_difference(elbow)
    b=down.rotation_difference(delta-elbow)
    arm.rotation_euler=a.to_euler()
    fore.rotation_euler=(a.inverted()@b).to_euler()
    grip.rotation_euler=(b.inverted()@down.rotation_difference(Vector((.148,0,-.113)))).to_euler()
    group.objects['Thigh'+side].rotation_euler.x=radians(-15 if d<0 else 1)
    group.objects['Shin'+side].rotation_euler.x=radians(18 if d<0 else 11)
    group.objects['Boot'+side].rotation_euler.x=radians(-3 if d<0 else -12)
staff.location=(0,-.348,body.location.z+.252)
staff.rotation_euler=Vector((-1,0,0)).rotation_difference(Vector((.148,0,-.113))).to_euler()

# Vertex patina and ambient occlusion baked per part keep the folds and
# fittings readable as the light moves, even in the overhead camera.
def weather(obj):
    from mathutils.bvhtree import BVHTree
    mesh=obj.data
    tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],[p.vertices for p in mesh.polygons],all_triangles=True)
    rays=[Vector((cos(i*2.4),sin(i*2.4),.15+i*.105)).normalized() for i in range(12)]
    for v,entry in zip(mesh.vertices,mesh.color_attributes['Pigment'].data):
        normal=v.normal
        if normal.length<.01:
            continue
        origin=v.co+normal*.001
        rot=normal.to_track_quat('Z','Y')
        hits=sum(tree.ray_cast(origin,rot@ray,.058)[0] is not None for ray in rays)
        gain=(1.02-hits*.041)*r(.91,1.08)
        entry.color_srgb=tuple(min(1,c*gain) for c in entry.color_srgb[:3])+(entry.color_srgb[3],)
for obj in group.objects:
    if obj.type=='MESH' and obj.name not in ('Flame','Candle'):
        weather(obj)


def key(obj,f,angles,pos=None):
    obj.rotation_euler=tuple(map(radians,angles))
    obj.keyframe_insert(data_path='rotation_euler',frame=f)
    if pos is not None:
        obj.location=pos
        obj.keyframe_insert(data_path='location',frame=f)

# Author secondary movement only. Unity drives the gait, hands and knees.
for f in list(range(0,61,5))+list(range(61,81)):
    walk=f>=61
    t=2*pi*((f-61)/19 if walk else f/60)
    key(mantle,f,(2*sin(t),1.5*cos(t),2*sin(t-.7)),(0,0,.535+.009*sin(t-.34)))
    key(pack,f,(-4+3*cos(t*2-.86),3*sin(t-.65),-5*cos(t-.65)) if walk else (-1+sin(t),0,0),
        (0,0,.072+(.018*sin(t*2-.96) if walk else .006*sin(t))))
    key(skirt,f,(0,2*sin(t),6*cos(t)) if walk else (0,0,sin(t)))
    for i,tail in enumerate(tails):
        key(tail,f,(15+8*sin(t+i*pi-.92),3*cos(t),5*sin(t)) if walk else (5+2*sin(t+i-.8),0,0))
# Blender preview of the same worn paint and differentiated finishes used in URP.
def dress_material():
    bsdf=nodes.get('Principled BSDF')
    link=mat.node_tree.links.new
    def node(kind,x,y):
        n=nodes.new('ShaderNode'+kind)
        n.location=(x,y)
        return n
    paint.location=(-520,460)
    coord=node('TexCoord',-1200,0)
    uv=node('UVMap',-1200,-400)
    uv.uv_map='Finish'
    masks=node('SeparateXYZ',-980,-400)
    link(uv.outputs[0],masks.inputs[0])
    link(masks.outputs[0],bsdf.inputs['Metallic'])
    rough=node('MapRange',-350,-400)
    rough.inputs['To Min'].default_value=.86
    rough.inputs['To Max'].default_value=.41
    link(masks.outputs[0],rough.inputs[0])
    link(rough.outputs[0],bsdf.inputs['Roughness'])
    base=paint.outputs[0]
    for i,scale in enumerate([8,87]):
        noise=node('TexNoise',-955+i*260,205-i*235)
        noise.inputs['Scale'].default_value=scale
        noise.inputs['Detail'].default_value=6
        noise.inputs['Roughness'].default_value=.73
        link(coord.outputs['Object'],noise.inputs[0])
        layer=node('MixRGB',-540+i*205,200)
        layer.blend_type='OVERLAY'
        layer.inputs[0].default_value=1
        link(base,layer.inputs[1])
        link(noise.outputs[0],layer.inputs[2])
        base=layer.outputs[0]
    link(base,bsdf.inputs['Base Color'])
    bump=node('Bump',-275,-110)
    bump.inputs['Strength'].default_value=.36
    bump.inputs['Distance'].default_value=.004
    link(noise.outputs[0],bump.inputs['Height'])
    link(bump.outputs[0],bsdf.inputs['Normal'])

dress_material()

scene.timeline_markers.new('Idle',frame=0)
scene.timeline_markers.new('Walk',frame=61)
scene.frame_set(0)
export(True)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Tools/Blender/OSR.blend'),compress=True)
