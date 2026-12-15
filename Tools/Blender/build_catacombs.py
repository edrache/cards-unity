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
# importer reflects X. All joints start with identity local rotations.
collection('Delver')
random.seed(9513)
root=finish('Traveller')
body=finish('Body',(0,0,.45),root)
wool,linen,canvas,hem='53504b','ada18d','948167','c6b498'
hide,strap,edge,iron,pewter='74452f','51372b','a87149','494441','94836e'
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

def rag(c,levels,fray,opening=0,n=52):
    # Tapered folds, irregular tears, and a contrasting turned inner lining.
    points=[]
    rows=len(levels)
    tears=[r(0,1)**4 for _ in range(n+1)]
    for inside in (False,True):
        for row,(z,rx,ry,drop) in enumerate(levels):
            for i in range(n+1):
                a=opening+(2*pi-2*opening)*i/n
                fold=(.06*sin(9*a+.6*row)+.029*cos(17*a))*(1-row/rows)
                radius=1+fold-(.045 if inside else 0)
                fall=drop*(1-cos(a))*.5
                t=fray*(tears[i]+.3*cos(5*a)) if row==0 else 0
                points.append((rx*radius*sin(a),-ry*radius*cos(a),z-fall+t))
    size=rows*(n+1)
    polys=[]
    for i in range(n):
        for j in range(rows-1):
            a=i+j*(n+1)
            face=(a,a+1,a+n+2,a+n+1)
            polys.extend([face,tuple(v+size for v in reversed(face))])
        polys.append((i+1,i,i+size,i+size+1))
    part(points,polys,c,(0,0,0),(0,0,0))
    colors[-size:]=[wool]*size
    for i in range(n+1):
        if tears[i]>.4:
            colors[-size*2+i]=hem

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
finish('Doublet',parent=body)
rag('71685d',[(-.143,.185,.14,.033),(-.052,.162,.13,.021),(.035,.136,.099,0)],.046,.19)
skirt=finish('Coattails',parent=body)
rag(linen,[(-.11,.261,.146,.069),(-.034,.23,.135,.039),(.024,.102,.091,0)],.038,.12)
for i in range(3):
    loop(['393b36','585850','44443d'][i],(0,-.012,.007+i*.017),.103-i*.007,.106-i*.006,.023,(16-i*3,i*9-6,0))
oval(gold,(.092,-.092,-.033),.013,.009,.014)
mantle=finish('Mantle',(0,0,.294),body)
# Two hanging panels leave the legs free even during a deep crouch.
tails=[]
for d in (-1,1):
    points=[]
    for row,(w,z,y) in enumerate([(.111,-.49,.12),(.117,-.31,.102),(.092,-.13,.061),(.075,.0,0)]):
        for i in range(17):
            t=i/16
            points.append((d*(.008+2*w*t),y-.107*t*t+.016*sin(14*t+row),z+(r(0,.06)+.09*t if not row else 0)))
    quads=[(i,i+1,i+18,i+17) for i in range(51) if i%17!=16]
    part(points,quads+[tuple(reversed(q)) for q in quads],'807466',(0,0,0),(0,0,0))
    tails.append(finish('Cape'+('R' if d<0 else 'L'),(0,.08,.28),body))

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
pack=finish('Rucksack',parent=body)

# A narrow jaw, hollow cheeks, heavy eyebrows and a long, angular nose.
rings(skin,(0,0,0),[(-.082,.036,.041,0,-.046),(-.054,.067,.066,0,-.021),
    (-.013,.077,.081,0,-.009),(.012,.085,.088),(.066,.081,.086),(.098,.061,.071)],16)
rings(beard,(0,0,0),[(-.09,.033,.036,0,-.05),(-.075,.05,.048,0,-.04),(-.05,.066,.059,0,-.028)],13,noise=.07)
oval(skin,(0,-.08,-.069),.032,.015,.013)
rings('d0956d',(0,-.087,0),[(-.031,.015,.019,0,-.015),(-.02,.019,.022,0,-.022),(.024,.01,.011)],7)
rod('603831',(-.025,-.09,-.049),(.014,-.094,-.046),.003)
oval(hair,(0,.032,.012),.096,.088,.091)
for d in (-1,1):
    oval(blush,(.081*d,-.005,-.014),.018,.021,.033)
    oval(beard,(d*.036,-.08,.007),.026,.007,.012,(0,d*-12,0))
    oval('211917',(d*.035,-.088,.006),.015,.005,.006)
    oval('f2c99a',(d*.032,-.093,.008),.003,.002,.002,n=5)
    rod(hair,(d*.013,-.092,.015),(d*.059,-.074,.024),.009)
    for j in range(7):
        a=j*.34-.83
        rings(pick([hair,'50372b','442f24']),(.078*d*cos(a),.094*sin(a),.027),
            [(-r(.059,.102),.002,.003,d*.01,.01),(-.033,.014,.023),(.037,.022,.024)],6)
# Beaten kettle hat with a scalloped lip, leather binding and rivets.
rings('625a50',(0,0,0),[(.025,.174,.182),(.032,.18,.19),(.04,.166,.178),(.062,.119,.132),
    (.095,.112,.12),(.131,.091,.099),(.156,.066,.067),(.17,.032,.034)],24,noise=.019)
loop(pewter,(0,0,.03),.178,.187,.005,n=28)
rings(strap,(0,0,0),[(.059,.124,.135),(.085,.119,.13)],24)
for j in range(12):
    a=j*pi/6
    oval(gold,(.12*cos(a),.133*sin(a),.073),.006,.006,.006,n=6)
oval(pewter,(0,0,.17),.016,.017,.009)
buckle(-.055,-.121,.072,.036,.027)
block(iron,(0,-.149,.062),(.036,.104,.018),.005)
head=finish('Head',(0,-.035,.446),body)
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
lamp=finish('Candle',(0,-.184,.071),head)
rings(fire,(0,0,0),[(0,.009,.009),(.021,.019,.018),(.044,.014,.013,.004,0),(.08,.001,.001,-.005,.003)],9)
finish('Flame',(0,0,.119),lamp)

# Overlapping sleeves and gaiters conceal the two-bone joints.
for side,d in [('L',1),('R',-1)]:
    rings('5e5143',(0,0,0),[(-.225,.059,.061),(-.195,.078,.079),(-.136,.069,.077),(.009,.075,.082)],12,noise=.063)
    thigh=finish('Thigh'+side,(d*.066,0,0),body)
    rings('bca481',(0,0,0),[(-.202,.034,.038),(-.083,.042,.044),(.014,.049,.054)],11)
    for j in range(4):
        tube('928065',(0,0,-.076-.024*j),.045-j*.001,.009,11,(0,8*d,0))
    rings('6f604d',(0,0,0),[(-.069,.048,.052),(-.052,.067,.066),(.023,.063,.071)],11,noise=.11)
    shin=finish('Shin'+side,(0,0,-.21),thigh)
    block('302725',(0,-.033,-.047),(.108,.19,.026),.01)
    block('594032',(0,-.036,-.022),(.104,.178,.057),.021,wear=.25)
    tube(strap,(0,0,.018),.055,.066)
    tube(hide,(0,0,.047),.062,.033,12,(0,6*d,0))
    for j in range(3):
        rod(edge,(-.043,-.055-j*.017,.003),(.043,-.043-j*.017,.003),.006)
    finish('Boot'+side,(0,0,-.207),shin)
    rings('797166',(0,0,0),[(-.172,.055,.061),(-.111,.069,.072),(-.03,.073,.075),(.035,.047,.045)],12,noise=.05)
    upper=finish('Arm'+side,(d*.15,0,.268),body)
    rag('8e8272',[(-.125,.065,.066,.021),(-.062,.057,.06,.008),(.024,.06,.064,0)],.022,n=23)
    tube(wool,(0,0,-.114),.046,.051,10)
    tube(hide,(0,0,-.136),.042,.018,10)
    fore=finish('Forearm'+side,(0,0,-.169),upper)
    oval(skin,(0,.009,0),.034,.031,.048)
    for j in range(4):
        oval(skin,(-d*.013,-.016,.028-j*.018),.032,.014,.009,(0,0,d*-16),n=7)
    oval(skin,(-d*.035,-.009,.014),.013,.018,.029,(30,d*16,0),n=7)
    finish('Grip'+side,(0,0,-.181),fore)

# The staff spans one metre from left to right with the ferrule at local +X in Unity.
tube('855831',(0,0,0),.016,1,11,(0,90,0))
for j in range(18):
    tube(hide,(-.15+j*.022,0,0),.018,.019,10,(0,89,6))
for x in (-.439,-.396,-.162,.24,.427,.468):
    tube(pewter,(x,0,0),.021,.021,10,(0,90,0))
    tube(gold,(x+.009,0,0),.022,.004,10,(0,90,0))
rings(iron,(-.461,0,0),[(-.039,.02,.02),(.039,.008,.008)],9,(0,-90,0))
tube(iron,(.482,0,0),.023,.036,10,(0,90,0))
staff=finish('Staff',parent=root)
# Give the editable rig a relaxed standing pose. The game solves these
# rotations again every frame, using the same joint positions and lengths.
for side,d in [('L',1),('R',-1)]:
    group.objects['Arm'+side].rotation_euler=Euler((radians(7),radians(-14*d),0))
    group.objects['Forearm'+side].rotation_euler.x=radians(-92 if d<0 else -22)
    group.objects['Grip'+side].rotation_euler.x=radians(85 if d<0 else 15)
    group.objects['Thigh'+side].rotation_euler.x=radians(-18 if d<0 else 2)
    group.objects['Shin'+side].rotation_euler.x=radians(20 if d<0 else 12)
    group.objects['Boot'+side].rotation_euler.x=radians(-2 if d<0 else -14)
bpy.context.view_layer.update()
hand=group.objects['GripR'].matrix_world.translation
staff.location=(hand.x,hand.y,.543)
staff.rotation_euler.y=radians(-90)
staff.scale.x=1.13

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
        gain=(1.03-hits*.034)*r(.93,1.065)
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
    key(mantle,f,(2*sin(t),1.5*cos(t),0),(0,0,.294+.006*sin(t)))
    key(pack,f,(-3+3*cos(t*2-.65),4*sin(t-.45),-5*cos(t)) if walk else (-1+sin(t),0,0),
        (0,0,.009*sin(t*2-.72) if walk else .004*sin(t)))
    key(skirt,f,(0,2*sin(t),6*cos(t)) if walk else (0,0,sin(t)))
    for i,tail in enumerate(tails):
        key(tail,f,(17+10*sin(t+i*pi-.6),3*cos(t),5*sin(t)) if walk else (3+2*sin(t+i),0,0))
scene.timeline_markers.new('Idle',frame=0)
scene.timeline_markers.new('Walk',frame=61)
scene.frame_set(0)
export(True)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Tools/Blender/OSR.blend'),compress=True)
