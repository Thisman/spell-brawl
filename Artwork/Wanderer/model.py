# Procedural source of Wanderer.blend. Run with Blender --background --factory-startup.
from math import sin, cos, pi, tau
from pathlib import Path
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
bpy.context.preferences.filepaths.save_version = 0

# Six palette columns, sRGB. Use material slots as stable IDs on export.
colors = {
    'Felt': '92a5ba 5797ef e65349 45ba94 f884aa 74709b',
    'Felt shade': '62738a 344c95 882f29 22585a a54471 3b3758',
    'Cape': '9c903f 386ccb bc3832 229573 d35083 544973',
    'Pleat': '746834 284b9c 8f262a 1c6b59 ab366b 362c53',
    'Collar': 'ab9b45 6eabff f9674d 4dcda1 ff99bc 867caa',
    'Tunic': 'e9c79d b9d8fa f6c596 bce4c5 ffdbd5 b5adc4',
    'Fold': 'be966e 759ac4 ca8969 82af99 d5989f 89819e',
    'Mist': 'a5b6be', 'Patina': '697986', 'Ink': '100e15', 'Hood': '29222a',
    'Hide': '713f2c', 'Umber': '40262a', 'Tan': 'aa6237', 'Wood': '94522a',
    'Gold': 'ffbf4a', 'Bronze': 'c5742a', 'Edge': 'ffe09a', 'Iron': '583c32',
    'Fire': '61ffae 68eeff ff6842 63ffae f488ff ffab40', 'Core': 'defff4',
    'Glass': '7abc85', 'Fleece': 'f8ecd5', 'Scarlet': 'd44438',
    'Reed': '92d74d', 'Moss': '468650', 'Lime': 'd7f584', 'Spruce': '1d5545',
    'Porcelain': 'ffe8ba', 'Saffron': 'ff9b27', 'Rust': 'ac4724', 'Chestnut': '62342d',
    'Steel': '374153', 'Copper': 'bc652d', 'Brass': 'eb9642', 'Lamp': '5ef7fc',
    'Peach': 'ff9572', 'Teal': '14888e', 'Quill': 'ef8033', 'Lemon': 'fff099',
    'Ivory': 'ffffff', 'Alloy': 'ffad50', 'Vine': '91df54', 'Tawny': 'ee9c5e',
    'Navy': '314d8c', 'King': '477dee', 'Pine': '125c52', 'Wine': '912a32',
    'Bronzed': 'b76626', 'Midnight': '302843', 'Down': 'ffda92', 'Verdant': '6fb139',
    'Tights': '8f91a4', 'Boot': '452d36', 'Amber': 'ffb12c', 'Pool': '53f2ec',
    'Black': '1b182b', 'Onyx': '373147', 'Plum': '692e69', 'Orchid': 'c862d4',
    'Silver': 'c2becb', 'Skin': 'f8ba89', 'Pale': 'fbd9d0', 'Hair': '332643',
    'Whiskers': 'eac8a7', 'Denim': '536e88', 'Red': 'd8392c', 'Turquoise': '2cbdb5',
    'Suede': 'b56635', 'Jade': '4e9a43', 'Berry': '91244f', 'Ash': '8b8095',
    'Midblue': '30416c', 'Metal': '4b536b', 'DarkIron': '262533', 'Honey': 'ffbf51'
}
mats = {}
for i, (name, row) in enumerate(colors.items()):
    m = mats[name] = bpy.data.materials.new(name)
    # Keep palette indices stable across save/reopen, including retired colours.
    m.use_fake_user = True
    m['dye'] = 73+i
    m['palette'] = row
    m.diffuse_color = [((c/255+.055)/1.055)**2.4 for c in bytes.fromhex(row[:6])] + [1]

def collection(name, visible):
    c = bpy.data.collections.new(name)
    scene.collection.children.link(c)
    c.hide_viewport = c.hide_render = not visible
    return c

# Work in front elevation (right, height, towards viewer), 100 units to tip.
S = .026
def xyz(p):
    x,y,z = p
    return Vector((x,-z,y))*S

def finish(name, pivot, slot=-1):
    if not detail and name in ('arm','foot0','foot1','cloak00','cloak01','cloak10','cloak30',
                               'staff0','jewel0','jewel2'):
        source = bpy.data.objects['preview/'+name]
        ob = bpy.data.objects.new(lod+name,source.data)
        groups[slot].objects.link(ob)
        ob.location = source.location
        verts.clear()
        faces.clear()
        pigments.clear()
        return
    mesh = bpy.data.meshes.new(lod+name)
    points = {}
    polygons = []
    for poly in faces:
        ids = [points.setdefault(tuple(round(a,5) for a in verts[v]),len(points)) for v in poly]
        polygons.append(tuple(dict.fromkeys(ids)))
    mesh.from_pydata([xyz(v)-xyz(pivot) for v in points], [], polygons)
    for k in dict.fromkeys(pigments):
        mesh.materials.append(mats[k])
    for f,k in zip(mesh.polygons,pigments):
        f.material_index = mesh.materials.find(k)
    if texcoords:
        layer = mesh.uv_layers.new(name='Atlas')
        for f,coords in zip(mesh.polygons,texcoords):
            for i,uv in zip(f.loop_indices,coords):
                layer.data[i].uv = uv
        texcoords.clear()
    mesh.update()
    assert not mesh.validate(), name
    ob = bpy.data.objects.new(mesh.name, mesh)
    groups[slot].objects.link(ob)
    ob.location = xyz(pivot)
    verts.clear()
    faces.clear()
    pigments.clear()

verts, faces, pigments, texcoords = [], [], [], []
def face(points, color):
    faces.append(tuple(range(len(verts), len(verts)+len(points))))
    verts.extend(points)
    pigments.append(color)

def strip(a,b,color,closed=True):
    for i in range(len(a) - (not closed)):
        j = (i+1)%len(a)
        face([a[i],a[j],b[j],b[i]],color(i) if callable(color) else color)

def loft(rows,color,n=12,fold=0,caps=True):
    prev = None
    for j,row in enumerate(rows):
        y,w,d,*off = row
        x,z = (off+[0,0])[:2]
        ring = []
        for i in range(n):
            t = i*tau/n
            r = 1-fold*(i%2)
            ring.append((x+w*r*sin(t),y,z+d*r*cos(t)))
        if prev:
            strip(prev,ring,color[j-1] if isinstance(color,list) else color)
        elif caps:
            face(ring[::-1],color if isinstance(color,str) else 'Umber')
        prev = ring
    if caps:
        face(prev,color if isinstance(color,str) else 'Umber')

def rod(a,b,r,c,end=None,n=7,caps=True):
    a,b = Vector(a),Vector(b)
    axis = (b-a).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    rings = [[p+size*(u*cos(t*tau/n)+v*sin(t*tau/n)) for t in range(n)]
             for p,size in [(a,r),(b,r if end is None else end)]]
    strip(*rings,c)
    if caps:
        face(rings[0][::-1],c)
        face(rings[1],c)

def gem(x,y,z,w,h,d,c,n=8):
    loft([(y-h,w*.26,d*.26,x,z),(y-h*.42,w*.91,d*.91,x,z),
          (y+h*.27,w,d,x,z),(y+h,w*.36,d*.36,x,z)],c,n)

def disc(x,y,z,r,d,c,n=12):
    rod((x,y,z-d),(x,y,z),r,c,n=n)

def ring(x,y,z,r,width,c,n=20,arc=tau,begin=0,depth=.5):
    prev = None
    for i in range(n+1):
        a = begin+arc*i/n
        profile = [(x+sin(a)*t,y+cos(a)*t,z+b) for t,b in
                   [(r-width,-depth),(r+width,-depth),(r+width,depth*.45),
                    (r+width*.65,depth),(r-width*.7,depth),(r-width,depth*.45)]]
        if prev:
            strip(prev,profile,c)
        prev = profile

def spike(x,y,z,a,r,length,w,c='Gold'):
    u = Vector((sin(a),cos(a),0))
    v = Vector((cos(a),-sin(a),0))
    p = Vector((x,y,z))+r*u
    base = [p+v*w,p+Vector((0,0,w)),p-v*w,p-Vector((0,0,w))]
    for j in range(4):
        face([base[j],base[(j+1)%4],p+u*length],c if j!=2 else 'Bronze')

def boot(s):
    x = s*8
    loft([(0,4.7,7,x,2.4),(1.3,4.8,7.2,x,2.4),(1.7,4.5,6.9,x,2.4),
          (3.4,4.4,6.5,x,2.2),(4.9,3.8,4.5,x,.8),(6.1,3.6,3.9,x),
          (7,4.1,4.3,x),(8,3.8,4,x),(12,4.6,4.7,x),(13,4.8,4.9,x),
          (13.7,4.4,4.5,x),(17,3.8,4.1,s*7),(25,3.6,4.1,s*5.7)],
         ['Umber','Tan','Hide','Hide','Hide','Umber','Hide','Hide','Umber','Tan','Umber','Umber'],10)
    loft([(5,4,4.6,x,.4),(6.2,4.2,4.2,x)],'Tan',10)
    disc(x+s*2,5.6,4.3,.57,.6,'Bronze',6)
    finish('foot'+str(int(s>0)),(x,16,0))

def hood():
    # A single dark silhouette under the brim, with fabric folding into the collar.
    loft([(63,3.8,3.9),(68,4.7,5.1,0,.7),(71,5.3,6.1,0,.9),
          (75,6.35,6.9,0,1),(79,6.4,6.6,0,.8),(82,5,4)],
         ['Hood','Hood','Ink','Ink','Hood'],14)
    loft([(65.5,4.6,5.1,0,1),(68.2,6.1,6.2,0,1.1),(70.1,5.5,6.4,0,1),
          (70.6,5.2,6.2,0,.9)],['Hood','Umber','Hood'],12,.06)

def eyes():
    # Follow the angled front of the hood. Both eyes share the rage material.
    for s in (-1,1):
        def oval(w,h,offset):
            return [(s*(2.56+w*cos(a)),75.25+h*sin(a),7.52-.5*w*cos(a)+offset)
                    for a in (k*tau/12 for k in range(12))]
        edge = oval(1.02,1.87,0)
        core = oval(.68,1.51,.13)
        strip(edge,core,'Fire')
        face(core,'Core')
    finish('face',(0,77.1,9.12))

def sleeves():
    rod((7.3,62.2,0),(10.7,48,1),3.7,'Fold',3.65,9)
    rod((11,49,1),(11,40,4),3.7,'Hide',2.6)
    gem(11,38,4,3.2,4,3,'Umber')
    finish('arm',(8,63,0))

def satchel():
    for a,b in [((-8,51,7),(-10,43,9)),((2,50,8),(-7,42,11))]:
        rod(a,b,1.1,'Hide',n=5)
    loft([(34,4,2,-9,11),(35,5,3,-9,11),(43,5.5,3,-8,11),(44,4.6,2.5,-8,11)],'Hide',8)
    loft([(39,5.2,3.35,-8.6,11.2),(40,5.55,3.55,-8.5,11.2),(44,5.5,3.3,-8,11),
          (44.5,4.8,2.5,-8,11)],['Umber','Tan','Hide'],8)
    for x in [-11,-6]:
        rod((x,37,13.9),(x+.5,42,14.4),.53,'Umber',n=5)
        disc(x+.23,39.6,15, .81,.9,'Gold',4)
    rod((-.7,50,8),(-1.4,41,10),.38,'Hide')
    gem(-1.4,37.7,11,2.5,3,2.5,'Glass')
    rod((-1.4,40,11),(-1.4,41.6,11),1,'Bronze')
    gem(-2.2,38.6,13,.44,.54,.42,'Core',5)


def sun(x,y,z):
    for i in range(12):
        spike(x,y,z,i*pi/6,2.1,3 if i%2==0 else 2.15,.84)
    disc(x,y,z+.45,2.95,1,'Bronze',16)
    disc(x,y,z+.67,2.54,.35,'Gold',16)
    if detail:
        for s in (-1,1):
            rod((x+s*.45,y+.42,z+.71),(x+s*1.53,y+.22,z+.71),.14,'Iron',n=4)
        spike(x,y+.4,z+.71,pi,.05,1,.28,'Bronze')
        rod((x-.58,y-.94,z+.73),(x+.58,y-.94,z+.73),.12,'Iron',n=4)

def suit(i):
    hood()
    hem = [13,17,21,11][i]
    cloth = ['Tunic','Felt','Cape','Felt shade'][i]
    loft([(hem,14,10),(hem+1,14,10),(hem+3,13.8,9.9),(46,9.5,7.7),
          (51,9.7,7.8),(60,11.3,8.6),(65,11.2,7.9),(68,6.6,6)],
         ['Fold','Gold' if i else 'Tunic',cloth,cloth,cloth,cloth,'Hood'],24,.105)
    rod((0,hem+.3,10),(0,48,7.7),.24,'Fold' if not i else 'Gold',n=4)
    loft([(49,10.4,8.3),(49.55,10.55,8.6),(53,10.5,8.65),(53.6,10.2,8.3)],
         ['Umber','Hide','Tan'],16)
    for a,b in [((-3,49),(1,49)),((-3,53),(1,53)),((-3,49),(-3,53)),((1,49),(1,53))]:
        rod((*a,8.86),(*b,8.86),.44,'Gold',n=5)
    satchel()
    # Bent staff arm ends at a fixed grip common to the four staves.
    rod((-7.5,62,0),(-13.6,50,2),3.7,'Cape' if i==0 else cloth,3.8,9)
    rod((-13,50,2),(-19,52,6),4.6,'Cape',4.15,9)
    rod((-18,52,5.6),(-22,53,8),4.1,'Hide',3.3,9)
    rod((-21,52.7,7),(-22,53,8),3.7,'Umber',3.55)
    gem(-24,53,9,3.55,4,3.4,'Umber')
    for j in range(4):
        rod((-27,50.7+j*1.52,10),(-23,50.7+j*1.52,11.85),.92,'Hide',1.04,7)
    gem(-22.3,54.4,11.4,1.4,2.1,1.3,'Hide',6)
    if i == 2:
        for s in (-1,1):
            rod((s*7,65,6),(0,53,8),.9,'Hide')
        loft([(64,9,7),(66,10,8),(69,8,7)],'Felt shade',14,.12)
        sun(0,61,9)
    else:
        # Raised lapels frame the hood.
        for s in (-1,1):
            a = [(0,64,10),(s*4,68,8),(s*6,71,5),(s*7,73,0),(s*6,73,-5),(0,73,-8)]
            b = [(0,64,10),(s*6,66,8.4),(s*10,69,6),(s*11,70,0),(s*9,70,-7),(0,70,-11)]
            c = [(0,63,10),(s*5,64,8.4),(s*9,64,6),(s*10,65,0),(s*8,65,-6),(0,65,-8)]
            strip(a,b,'Fleece' if i==3 else 'Collar',False)
            strip(b,c,'Fold' if i==3 else 'Pleat',False)
        if i==3:
            for j in range(13):
                t = (j-6)*.36
                gem(sin(t)*10,65,-cos(t)*8,3.3,3,3,'Fleece',6)
        loft([(61.8,12,8.5),(64,12,9),(66.2,10.6,8.8),(68.5,7.1,7)],
             'Cape',22,.035)
        sun(0,64,11)
    finish('suit'+str(i),(0,0,0),i)

def cape(i):
    # From the open right lapel, over the back to the staff elbow.
    N = 32
    hem = [8,29,0,16][i]
    def point(j,k):
        y,w,d,z,start,end = [(67,8,8.6,0,.03,5.95),(64,13.4,10,0,.01,5.92),
                             (58,16.2,11.9,-.5,.04,5.48),(47,17.1,13,-1,.09,4.69),
                             (hem+2,20.8,16,-2,.14,4.4),(hem,21,16.2,-2,.14,4.4)][k]
        if i:
            start += [.03,.12,.58,1.28,1.56,1.57][k]
            end = max(end,4.72)
        a = start+(pi-start)*j/20 if j<=20 else pi+(end-pi)*(j-20)/12
        r = 1-(j%2)*(.12 if j<17 or j>23 else .035)
        return (w*r*sin(a),y+(.9*sin(2.5*a)+1.2*cos(a*3) if k>=4 else 0),z+d*r*cos(a))
    for k in range(5):
        strip([point(j,k) for j in range(N+1)],[point(j,k+1) for j in range(N+1)],
              lambda j:'Gold' if (k==4 and i or j==0 and i) else ('Pleat' if j%5==1 else 'Cape'),False)
    def back(x,y):
        a,b = (2,3) if y>47 else (3,4)
        cols = []
        for k in (a,b):
            j=20
            while point(j,k)[0] < x: j-=1
            while point(j+1,k)[0] > x: j+=1
            p,q = Vector(point(j,k)),Vector(point(j+1,k))
            cols.append(p.lerp(q,(x-p.x)/(q.x-p.x)))
        p,q=cols
        return (x,y,p.lerp(q,(y-p.y)/(q.y-p.y)).z-.48)
    def moon(y,r,sign):
        outer,inner=[],[]
        for j in range(13):
            t = pi*j/12
            outer.append(back(r*cos(t),y+sign*r*sin(t)))
            inner.append(back(r*cos(t),y+sign*r*sin(t)*(.38 if r>2 else .65)))
        strip(outer,inner,'Gold',False)
    y = [42,46,0,43][i]
    for j in range(16):
        t = j*tau/16
        def arc(u,b):
            return back(b*sin(u),y+b*cos(u))
        face([arc(t,2.5),arc(t,3.45),arc(t+pi/8,3.45),arc(t+pi/8,2.5)],'Gold')
        if j%2==0:
            face([arc(t-.22,3.7),arc(t+.22,3.7),arc(t,5.45)],'Gold')
    for s in (-1,1):
        moon(y+s*9,2.5,-s)
        if i==0: moon(y+s*15,1.93,-s)
    finish('cloak'+str(i)+'0',(0,65,0),i)
    if i==0:
        a=[(0,65,10),(-6,66,8),(-12,63,5),(-15,59,2),(-16,55,-1),(-15,50,-5)]
        b=[(0,64,11),(-5,62,10),(-10,59,9),(-14,56,8),(-18,55,6),(-17,52,1)]
        c=[(-1,63,10),(-4,60,10),(-9,57,9),(-14,55,8),(-18,54,6),(-16,49,1)]
        strip(a,b,'Cape',False)
        strip(b,c,'Collar',False)
        finish('cloak01',(0,64,10))

for detail in [True,False]:
    lod = 'preview/' if detail else 'arena/'
    groups = [collection(lod+name,False) for j,name in
              enumerate(['Wanderer','Royal','Forager','Northern','Base'])]
    boot(-1)
    boot(1)
    eyes()
    sleeves()
    for i in range(4):
        suit(i)
        if i!=2: cape(i)


for script in ('paint.py','characters.py','wardrobe.py','regalia.py'):
    exec(compile((ROOT/script).read_text(encoding='utf-8-sig'),script,'exec'))

for area in bpy.context.screen.areas:
    if area.type == 'VIEW_3D':
        space = area.spaces.active
        space.shading.type = 'MATERIAL'
        space.shading.color_type = 'MATERIAL'
        space.overlay.show_overlays = False
        space.region_3d.view_distance = 8.15
        space.region_3d.view_location = (0,0,1.3)
        space.region_3d.view_rotation = (.7071,.7071,0,0)
        space.region_3d.view_perspective = 'ORTHO'
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Wanderer.blend'),compress=True)
