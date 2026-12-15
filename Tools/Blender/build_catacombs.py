"""Rebuild the two FBX collections and their editable Blender source, from the project root."""
import math
import os
import random
import re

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
export(False)

collection('Delver')
root=finish('Traveller')
body=finish('Body',(0,0,.37),root)
legs=finish('Stride',(0,0,.36),root)
cloth,skin,hair='6c8077','c78b61','35251e'
rings(cloth,(0,0,0),[(-.052,.137,.094),(.043,.112,.081),(.189,.15,.097),(.219,.116,.061)],12)
tube(skin,(0,0,.233),.05,.081)
rings(leather,(0,0,0),[(.003,.133,.093),(.049,.129,.091)],12)
block(brass,(0,-.093,.027),(.053,.016,.041),.004)
rings('a84423',(0,0,.208),[(-.016,.134,.098),(.013,.146,.102),(.041,.093,.076)],11,(0,7,0),.08)
for x in [-1,1]:
    block('6a4328',(x*.09,-.077,.129),(.032,.025,.19),.006,(0,x*8,0))
    block(brass,(x*.091,-.093,.117),(.035,.008,.02),.003)
    block('825331',(x*.129,.004,.007),(.057,.12,.083),.011)
block('794527',(0,.129,.107),(.271,.15,.24),.03)
block('96643b',(0,.207,.158),(.257,.034,.084),.015)
block('5e371f',(0,.212,.074),(.116,.037,.075),.011)
tube('b99a6e',(0,.141,.256),.057,.325,14,(0,90,0))
for d in [-1,1]:
    tube('725239',(.162*d,.141,.256),.042,.006,14,(0,90,0))
    tube('aa8358',(.165*d,.141,.256),.027,.007,14,(0,90,0))
    tube(leather,(.092*d,.141,.256),.061,.026,14,(0,90,0))
    block(leather,(.088*d,.227,.124),(.025,.013,.191),.004)
    block(brass,(.088*d,.237,.119),(.031,.01,.024),.003)
finish('Coat',parent=body)
oval(skin,(0,-.007,.028),.081,.084,.103)
oval(hair,(0,.007,.072),.088,.096,.078)
for j in range(10):
    a=2*pi*j/10
    oval('473023',(.06*sin(a),.007+.066*cos(a),.08+.012*sin(3*a)),.033,.032,.045,n=7)
for d in [-1,1]:
    oval(skin,(d*.078,-.006,.019),.016,.021,.027)
    block(hair,(d*.031,-.084,.044),(.045,.018,.012),.003,(0,-10*d,0))
    oval('251718',(d*.032,-.084,.027),.011,.005,.006)
oval(hair,(0,-.028,-.021),.076,.071,.061)
oval(skin,(0,-.089,.012),.018,.022,.025)
head=finish('Head',(0,-.017,.307),body)
limbs=[]
for side,x in [('L',1),('R',-1)]:
    oval(cloth,(.016*x,-.008,-.029),.064,.067,.079,(-19,0,0))
    rod(skin,(.021*x,-.027,-.058),(.043*x,-.073,-.123),.046)
    rod(skin,(.043*x,-.073,-.123),(.046*x,-.185,-.053),.035)
    rod(leather,(.043*x,-.108,-.102),(.046*x,-.178,-.06),.041)
    rod(brass,(.046*x,-.168,-.066),(.046*x,-.18,-.059),.043)
    oval('775139',(.046*x,-.202,-.044),.037,.044,.043)
    arm=finish('Arm'+side,(.14*x,0,.171),body)
    finish('Grip'+side,(.046*x,-.211,-.04),arm)
    rings('534536',(0,0,0),[(-.185,.047,.05),(-.081,.063,.071),(.024,.068,.071)],10)
    thigh=finish('Thigh'+side,(x*.064,0,0),legs)
    rings('58351f',(0,0,0),[(-.147,.049,.048),(-.095,.046,.048),(-.021,.061,.067)],10)
    tube('764525',(0,0,-.029),.066,.038,10)
    block('513223',(0,-.031,-.139),(.109,.174,.075),.026)
    block('34221c',(0,-.031,-.174),(.113,.184,.023),.008)
    shin=finish('Boot'+side,(0,0,-.174),thigh)
    limbs.append((x,thigh,shin,arm))

def key(obj,f,angles,pos=None):
    obj.rotation_euler=tuple(map(radians,angles))
    obj.keyframe_insert(data_path='rotation_euler',frame=f)
    if pos:
        obj.location=pos
        obj.keyframe_insert(data_path='location',frame=f)

for f in list(range(0,61,5))+list(range(61,81)):
    walk=f>=61
    t=2*pi*((f-61)/19 if walk else f/60)
    bob=.022*(-cos(t*2))-.018 if walk else .007*sin(t)
    key(body,f,(-6 if walk else 0,2*sin(t),6*cos(t) if walk else 0),(0,0,.37+bob))
    key(head,f,(-3*sin(t),0,3*sin(t)))
    key(legs,f,(0,0,0),(0,0,.361+(bob if walk else 0)))
    for x,thigh,shin,arm in limbs:
        swing=x*cos(t)
        key(thigh,f,(-36*swing-10 if walk else -3,0,0))
        key(shin,f,(15+max(0,x*sin(t))*46 if walk else 6,0,0))
        key(arm,f,((10*swing if walk else 3*sin(t))-(36 if x>0 else 0),0,0))
scene.timeline_markers.new('Idle',frame=0)
scene.timeline_markers.new('Walk',frame=61)
scene.frame_set(0)
export(True)
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath('Tools/Blender/OSR.blend'),compress=True)
