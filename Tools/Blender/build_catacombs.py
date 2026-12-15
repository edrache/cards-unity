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


delver_only = "--delver-only" in sys.argv
if not delver_only:
    mineral()

# All pieces share a palette painted on the mesh. Alpha marks luminous surfaces.
mat = bpy.data.materials.new('Crypt')
mat.use_nodes=True
nodes=mat.node_tree.nodes
paint=nodes.new('ShaderNodeVertexColor')
paint.layer_name='Pigment'
mat.node_tree.links.new(paint.outputs[0],nodes.get('Principled BSDF').inputs['Base Color'])
rock=['6d665c','797264','776e5f','837968','696259','807768']
floor=['8e8372','8a806f','857864','968876','9e907e','887d6e']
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
        if group.name=='Delver':
            # UV0 carries finishing masks independently of the emissive alpha channel.
            uv=bm.loops.layers.uv.new('Finish')
            for face in bm.faces:
                face.smooth=True
                for loop in face.loops:
                    col=colors[loop.vert.index]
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
    obj=bpy.data.objects.new(name,data)
    group.objects.link(obj)
    obj.parent=parent
    obj.location=at
    if not data:
        obj.empty_display_size=.06
    return obj

collection('DungeonKit')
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

for i in range(6):
    block(floor[i],(0,0,-.077),(.501,.501,.152),r(.004,.008),wear=1.1)
    module('Floor'+str(i))

def wall_cells():
    # Match the named tilemap even when Unity changes the order of scene objects.
    with open('Assets/Scenes/OSRPrototype.unity', encoding='utf8') as file:
        objects = file.read().split('--- !u!')
    wall = next(obj for obj in objects if '\n  m_Name: Walls\n' in obj)
    owner = wall.split('&', 1)[1].splitlines()[0]
    tiles = next(obj for obj in objects if '  m_Tiles:' in obj and
                 'm_GameObject: {fileID: '+owner+'}' in obj)
    cells = re.findall(r'first: {x: (-?\d+), y: (-?\d+), z: 0}', tiles)
    if not cells:
        raise ValueError('Missing wall cells in OSRPrototype')
    return sorted((int(x),int(y)) for x,y in cells)


def carve_walls():
    # A shared lattice along the exposed contours, with no faces between tiles.
    from mathutils.noise import noise
    from collections import defaultdict
    steps = 4
    caps, edges = [], {}
    for x,y in wall_cells():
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

    # South-facing ossuaries. Coordinates in eighths of a metre and profile rows.
    niches = [(-33,-27,-2,5), (-26,-20,-2,8), (-15,-8,22,6),
              (-6,0,22,6), (19,26,22,8), (34,40,22,5)]
    levels = [-.21,.04,.16,.34,.58,.79,.96,1.19,1.42,1.6,1.81,2.06,
              2.32,2.61,2.81,3.04,3.25,3.49,3.65,3.74]
    last = len(levels)-1
    cache = {}
    def vertex(key,level):
        if (key,level) in cache:
            return cache[key,level]
        u,v = key
        x,y = u*.125,v*.125
        h = levels[level]
        # Sheared vertical cleavage planes, broad folds and a chipped lip.
        fold = noise((x*1.6+h*.27,y*1.6-h*.31,h*.68))
        seam = noise((x*4.3-h*.52,y*4.3+h*.8,h*1.36))
        chip = noise((x*8,y*8,h*6))
        relief = .087*fold + .077*abs(seam) + chip*.028
        relief += .047*max(0,1-h*2) - [.064,.018,0][min(2,last-level)]
        normal = normals[key].normalized()
        dx,dy = normal * relief
        if normal.x == 0: dx += r(-.024,.024)
        if normal.y == 0: dy += r(-.024,.024)
        crest = noise((x*.97,y*.97,4.7))*.43 + noise((x*3,y*3,2.3))*.11
        z = h + crest*max(0,(h-1.85)/1.89) + r(-.032,.032)
        tone = 111 + fold*29 + seam*13 + abs(seam)*14 + chip*8
        if level == last:
            tone += 22
        for left,right,row,sill in niches:
            if row != v or not left <= u <= right or not sill <= level <= sill+3:
                continue
            z = levels[level] + r(-.009,.009)
            if left < u < right and sill < level < sill+3:
                dy = .22 + chip*.027
                z += -.13 if level == sill+1 else .13
                tone *= .31
            else:
                dy = -.042 + chip*.02
        index = len(verts)
        cache[key,level] = index
        verts.append((x+dx,y+dy,z))
        colors.append(bytes((int(tone*1.04),int(tone),int(tone*.91))).hex())
        return index

    for a,b in edges:
        for i in range(last):
            faces.append((vertex(a,i),vertex(b,i),vertex(b,i+1),vertex(a,i+1)))
    for quad in caps:
        faces.append(tuple(vertex(p,last) for p in quad))
        faces.append(tuple(vertex(p,0) for p in reversed(quad)))

    for left,right,row,sill in niches:
        center,y,z = (left+right)/16,row/8,levels[sill]
        block('716858',(center,y,z),((right-left)*.119,.21,.062),.012,wear=1)
        for offset in [-.15,.011,.158]:
            skull(center+offset,y+.018,z+.031,r(.78,1.04))
        skull(center+.076,y+.044,z+.146,.88)
    # UV0 carries planar cutaway anchors. Move adjacent niches as one rigid
    # surface. Sample narrow partitions along the spine to avoid twisting.
    def anchor(x,y):
        if -4.5 < x < -2 and -.5 < y < 2:
            t = max(0,min(1,(y-.35)/1.17))
            return (-3.25 + .75*t, y*t)
        if y > 2.45:
            for left,right,row,sill in niches:
                if row != 22:
                    continue
                center = (left+right)/16
                gap = abs(x-center) - (right-left)/16
                if gap < .42:
                    t = max(0,gap/.42)
                    return (center + (x-center)*t, 3+(y-3)*t)
        for spine in [1,3.5]:
            if abs(x-spine) < .43:
                t = max(0,min(1,(abs(y+.25)-2.28)/.84))
                return (spine+(x-spine)*t,y)
        return (x,y)

    anchors = [anchor(v[0],v[1]) for v in verts]
    for (key,level),index in cache.items():
        anchors[index] = anchor(key[0]*.125,key[1]*.125)
    mesh = finish('WallShell',(0,-6,0)).data
    uv = mesh.uv_layers.new(name='Cutaway')
    for loop in mesh.loops:
        uv.data[loop.index].uv = anchors[loop.vertex_index]

carve_walls()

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

def loop(c,p,rx,ry,thickness,rot=(0,0,0),n=20):
    points=[]
    for i in range(n):
        t=i*2*pi/n
        for j in range(6):
            a=j*pi/3
            points.append(((rx+thickness*cos(a))*cos(t),(ry+thickness*cos(a))*sin(t),thickness*sin(a)))
    polys=[(i*6+j,i*6+(j+1)%6,((i+1)%n)*6+(j+1)%6,((i+1)%n)*6+j) for i in range(n) for j in range(6)]
    part(points,[tuple(reversed(f)) for f in polys],c,p,rot)

def buckle(x,y,z,w=.034,h=.027):
    for d in (-1,1):
        block(gold,(x+d*w*.5,y,z),(.004,.006,h),.001)
        block(gold,(x,y,z+d*h*.5),(w,.006,.004),.001)
    rod(gold,(x,y,z),(x+w*.57,y,z),.0025)

def pouch(p,w,h,c,side=1):
    x,y,z=p
    block(c,p,(w,.055,h),.012,wear=.27)
    block(edge,(x,y+side*.026,z+h*.22),(w*1.03,.018,h*.52),.009,(0,3,0),.2)
    block(strap,(x,y+side*.035,z),(.018,.012,h*.75),.003)
    buckle(x,y+side*.044,z,.022,.017)

def rag(c,levels,fray,opening=0,n=128,side=0):
    """Pattern a torn, lined garment around the body or a single trailing panel."""
    count=n+1
    folds=5 if side else 11
    points=[]
    # Make isolated long tears between clusters of small bites and hanging threads.
    bites=[r(-.12,.17) for i in range(count)]
    for j in range(n//7):
        centre=random.randrange(2,n-2)
        depth=r(.17,1.05)
        for k in (-1,0,1):
            bites[centre+k]+=depth*(.23 if k else 1)
    if not opening and not side:
        bites[-1]=bites[0]
    for row,(z,rx,ry,drop) in enumerate(levels):
        v=row/(len(levels)-1)
        for i in range(count):
            u=i/n
            a=opening+(2*pi-2*opening)*u
            wave=u*folds*2*pi+1.1*v+.38*sin(17*u)
            crease=(.06*sin(wave)+.025*sin(wave*2+.7)+.018*cos(47*u-2*v))*(1-.63*v)
            tear=fray*(bites[i]+.39*sin(17*u)+.21*cos(39*u)+.26*sin(9*u+1))*max(0,1-2*v)**2
            if side:
                x=side*(.003+rx*u)
                y=ry-.155*u*u+crease*.41
                h=z+drop*(u**2)+tear
            else:
                x=rx*sin(a)*(1+crease)
                y=-ry*cos(a)*(1+crease)
                h=z-drop*(1-cos(a))*.5+tear
            points.append((x,y,h))
    # Wind each panel outwards. Keep the two layers separate at the holes.
    size=len(points)
    lining=[(x*.984,y-.004 if side else y*.984,z+.001) for x,y,z in points]
    faces=[]
    for i in range(n):
        for j in range(len(levels)-1):
            a=i+j*count
            if j==0 and bites[i]>.15 and r(0,1)<.13:
                continue
            q=(a,a+1,a+count+1,a+count)
            if side>0:
                q=q[::-1]
            faces.extend((q,tuple(k+size for k in q[::-1])))
        faces.append((i+1,i,i+size,i+size+1))
    part(points+lining,faces,c,(0,0,0),(0,0,0))
    colors[-size:]=['514b43']*size
    for i in range(count):
        colors[-2*size+i]=pick([hem,hem,'907963','7b6651'])
        if r(0,1)>.56:
            x,y,z=points[i]
            rod(pick([hem,thread,c]),(x,y,z+.003),(x+r(-.004,.004),y,z-r(.006,.026)),.0009,4)

def fit(obj,x,y,z):
    for v in obj.data.vertices:
        v.co=Vector((v.co.x*x,v.co.y*y,v.co.z*z))
    obj.data.update()
    return obj

# A fitted doublet under a belt and crossed harness.

rings(wool,(0,0,0),[(-.052,.137,.094),(.11,.114,.081),(.264,.164,.099),(.31,.106,.066)],16,noise=.036)
tube(skin,(0,0,.345),.047,.118)
rings(strap,(0,0,0),[(.023,.143,.11),(.071,.14,.106)],18)
buckle(0,-.112,.048,.057,.042)
pouch((-.092,-.088,.019),.084,.092,hide,-1)
pouch((.11,-.066,.034),.073,.07,canvas,-1)
for d in (-1,1):
    block(strap,(.09*d,-.079,.192),(.032,.026,.26),.005,(0,d*10,0))
    buckle(.084*d,-.095,.152,.036,.027)
    rod(pewter,(.086*d,-.09,.239),(0,-.117,.151),.005)
loop(gold,(0,-.119,.155),.016,.016,.004,(90,0,0))
fit(finish('Doublet',parent=body),1.24,1.32,1.76)
rag('71685d',[(-.332,.235,.195,.04),(-.209,.208,.182,.039),(-.057,.195,.151,.022),
    (.044,.167,.134,0),(.085,.153,.123,0)],.091,.13,192)
skirt=finish('Coattails',parent=body)
# A split, uneven stole over a longer, darker underlayer.
rag('645949',[(-.232,.346,.199,.092),(-.141,.327,.185,.054),(-.044,.304,.167,.038),(.034,.12,.112,0)],.075,.26)
rag(linen,[(-.178,.358,.209,.118),(-.096,.339,.195,.077),(-.016,.303,.181,.046),
    (.035,.227,.162,.012),(.068,.106,.114,0)],.086,.16,192)
for i in range(4):
    loop(['383732','585850','504e41','3e403a'][i],(0,-.017,.009+i*.022),
        .133-i*.008,.138-i*.007,.03,(16-i*3,i*9-10,0),34)
oval(gold,(.119,-.112,-.039),.019,.011,.018)
mantle=finish('Mantle',(0,0,.535),body)
tails=[]
for d in (-1,1):
    rag('746959',[(-1.003,.282,.229,.147),(-.789,.258,.212,.088),(-.481,.226,.139,.058),
        (-.236,.221,.092,.032),(0,.164,.035,0)],.11,n=78,side=d)
    tails.append(finish('Cape'+('R' if d<0 else 'L'),(0,.085,.515),body))


# Canvas pack, two buckled straps, a rolled blanket, coil of rope and flask.
block('7f684c',(0,.174,.14),(.288,.16,.302),.031,wear=.26)
block('a48866',(0,.244,.145),(.279,.05,.255),.022,wear=.24)
block('b49a74',(0,.266,.229),(.285,.034,.099),.016,wear=.23)
for d in (-1,1):
    x=.092*d
    block(strap,(x,.275,.154),(.028,.016,.31),.005)
    block(hide,(x,.288,.226),(.022,.012,.166),.004)
    buckle(x,.297,.181)
    for i in range(4):
        oval(pewter,(x,.296,.206+i*.016),.0026,.002,.003,n=5)
    rod(strap,(x,.275,.297),(x,.235,.375),.014)
    block(strap,(d*.147,.19,.147),(.018,.134,.031),.005)
pouch((-.073,.288,.085),.132,.124,hide)
pouch((.143,.208,.05),.091,.118,'625c50')
tube('554b47',(0,.186,.353),.077,.369,20,(0,90,0))
for d in (-1,1):
    tube(hair,(d*.185,.186,.353),.065,.005,16,(0,90,0))
    for j in range(32):
        def coil(k):
            a=k*.52
            rad=.009+k*.00172
            return (d*.19,.186+rad*sin(a),.353+rad*cos(a))
        rod('786b5d',coil(j),coil(j+1),.008,6)
    tube(hide,(d*.095,.186,.353),.082,.031,18,(0,90,0))
    buckle(d*.095,.268,.354,.032,.021)
for j in range(4):
    loop(['b48b55','977446'][j%2],(-.16-j*.009,.187,.184),.048,.107-j*.004,.009,(90,j*4-7,90))
for j in range(4):
    rod(strap,(-.203,.176,.24+j*.008),(-.138,.176,.24+j*.008),.006)
rod(thread,(-.169,.179,.235),(-.19,.224,.023),.006)
rod(hide,(.091,.29,.198),(.088,.318,.138),.011)
oval('655e53',(.092,.315,.092),.044,.035,.054)
tube(pewter,(.092,.315,.144),.022,.031)
loop(gold,(.092,.315,.166),.016,.016,.004,(90,0,0))
pack=fit(finish('Rucksack',parent=body),1.36,1.39,1.66)

# A narrow jaw, hollow cheeks, heavy eyebrows and a long, angular nose.
rings(skin,(0,0,0),[(-.082,.036,.041,0,-.046),(-.054,.067,.066,0,-.021),
    (-.026,.067,.077,0,-.013),(-.012,.076,.085,0,-.008),(.012,.081,.088),(.066,.081,.086),(.098,.061,.071)],32)
rings(beard,(0,0,0),[(-.09,.033,.036,0,-.05),(-.075,.05,.048,0,-.04),(-.05,.066,.059,0,-.028)],13,noise=.07)
oval(skin,(0,-.08,-.069),.032,.015,.013)
rings('d0956d',(0,-.087,0),[(-.031,.015,.019,0,-.015),(-.02,.019,.022,0,-.022),(.024,.01,.011)],13)
oval('995f48',(0,-.089,-.052),.024,.006,.005)
rod('603831',(-.025,-.09,-.049),(.014,-.094,-.046),.003)
oval(hair,(0,.032,.012),.096,.088,.091)
for d in (-1,1):
    oval(blush,(.081*d,-.005,-.014),.018,.021,.033)
    oval(beard,(d*.036,-.08,.007),.026,.007,.012,(0,d*-12,0))
    oval('211917',(d*.035,-.088,.006),.015,.005,.006)
    oval('f2c99a',(d*.032,-.093,.008),.003,.002,.002,n=5)
    rod(hair,(d*.013,-.092,.015),(d*.059,-.074,.024),.009)
    for j in range(20):
        a=j*.128-.92
        rings(pick([hair,'50372b','442f24']),(.078*d*cos(a),.094*sin(a),.027),
            [(-r(.052,.15),.0008,.001,d*.02,r(-.038,.036)),(-.048,.008,.01,d*.008,.005),(-.009,.013,.013),(.037,.017,.015)],8)
# Beaten kettle hat with a scalloped lip, leather binding and rivets.
rings('625a50',(0,0,0),[(.018,.174,.182),(.023,.18,.19),(.031,.166,.178),(.058,.119,.132),
    (.092,.112,.12),(.117,.105,.114),(.138,.091,.099),(.156,.066,.067),(.166,.047,.05),(.17,.032,.034)],56,noise=.006)
loop(pewter,(0,0,.023),.178,.187,.004,n=56)
rings(strap,(0,0,0),[(.059,.124,.135),(.085,.119,.13)],44)
for j in range(12):
    a=j*pi/6
    oval(gold,(.12*cos(a),.133*sin(a),.073),.006,.006,.006,n=6)
oval(pewter,(0,0,.17),.016,.017,.009)
buckle(-.055,-.121,.072,.036,.027)
block(iron,(0,-.149,.062),(.036,.104,.018),.005)
head=fit(finish('Head',(0,-.043,.731),body),1.10,1.19,1.26)
tube(iron,(0,0,.01),.061,.012,16)
loop(gold,(0,0,.016),.059,.059,.004)
rings('f9deb0',(0,0,0),[(.015,.037,.036),(.026,.029,.028),(.102,.026,.026),(.113,.023,.022)],13,noise=.071)
for j in range(10):
    a=j*pi/5
    h=r(.009,.051)
    oval('ffeac0',(.025*sin(a),.025*cos(a),.112-h*.5),.006,.006,h*.57,n=6)
    if j%3==0:
        oval('ffedc5',(.058*sin(a),.058*cos(a),.012),.006,.007,r(.013,.029),n=6)
rod(hair,(0,0,.108),(.006,0,.13),.003)
lamp=fit(finish('Candle',(0,-.217,.09),head),1.06,1.06,1.17)
rings(fire,(0,0,0),[(0,.009,.009),(.021,.019,.018),(.044,.014,.013,.004,0),(.08,.001,.001,-.005,.003)],9)
finish('Flame',(0,0,.139),lamp)

# Soft breeches, narrow wrapped shins and worn leather shoes.
for side,d in [('L',1),('R',-1)]:
    rings('5e5143',(0,0,0),[(-.425,.072,.077),(-.382,.098,.113),(-.341,.091,.102),
        (-.306,.105,.114),(-.26,.092,.108),(-.16,.093,.092),(.028,.087,.093)],26,noise=.052)
    thigh=finish('Thigh'+side,(d*.093,0,0),body)
    rings('ae997c',(0,0,0),[(-.39,.043,.045),(-.235,.046,.048),(-.165,.052,.059),
        (-.107,.057,.063),(.025,.069,.073)],20)
    for j in range(8):
        tube(pick(['93826a','aa967d','b19f82']),(0,0,-.113-.022*j),.059-j*.0014,.021,20,(0,8*d,0))
    rings('685842',(0,0,0),[(-.109,.064,.071),(-.091,.084,.085),(-.062,.081,.082),
        (-.04,.094,.093),(.04,.081,.085)],24,noise=.072)
    shin=finish('Shin'+side,(0,0,-.412),thigh)
    block('302725',(0,-.049,-.071),(.146,.279,.035),.014,wear=.15)
    block('584335',(0,-.061,-.036),(.143,.259,.07),.031,wear=.27)
    oval('624832',(0,-.037,.001),.065,.104,.065,(20,0,0),18)
    tube(strap,(0,0,.025),.067,.096,20)
    rings('73553d',(0,0,0),[(.045,.071,.071),(.082,.08,.08),(.127,.083,.086)],19,noise=.05)
    for j in range(5):
        rod(edge,(-.054,-.074-j*.021,.035-j*.008),(.054,-.064-j*.021,.035-j*.008),.006)
    buckle(.046,-.057,.079)
    finish('Boot'+side,(0,0,-.39),shin)
    rings('6f6a61',(0,0,0),[(-.35,.07,.081),(-.30,.078,.082),(-.278,.087,.09),
        (-.246,.077,.081),(-.157,.092,.096),(-.043,.088,.092),(.052,.053,.054)],24,noise=.05)
    upper=finish('Arm'+side,(d*.188,0,.529),body)
    rag('857a69',[(-.259,.103,.106,.078),(-.174,.094,.092,.039),
        (-.122,.082,.084,0),(-.047,.087,.088,0),(.04,.073,.075,0)],.065,n=92)
    tube(wool,(0,0,-.165),.057,.183,18)
    tube(hide,(0,0,-.252),.054,.031,18)
    fore=finish('Forearm'+side,(0,0,-.32),upper)
    oval(skin,(0,.022,0),.044,.034,.057,n=18)
    for j in range(4):
        oval(skin,(-d*.009,-.017,.032-j*.022),.041,.016,.012,(0,0,d*-14),n=11)
        oval(blush,(-d*.038,-.012,.03-j*.022),.012,.021,.011,n=10)
    oval(skin,(-d*.042,.002,.023),.016,.025,.038,(30,d*16,0),n=14)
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
