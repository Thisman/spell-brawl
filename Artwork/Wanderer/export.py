"""Write the two Blender rigs into the game's SBM1 library, keeping the sundial and fabric."""
from pathlib import Path
import struct
import io
import bpy

path = Path(__file__).resolve().parents[2]/'Assets/SpellBrawl/Editor/SourceAssets/MageParts.bytes'
source = io.BytesIO(path.read_bytes())
def read(fmt):
    return struct.unpack('<'+fmt, source.read(struct.calcsize('<'+fmt)))

header = source.read(4+128*128*4)
assert header[:4] == b'SBM1'
palette = bytearray(source.read(read('B')[0]*72))
palette = palette[:73*72]
for mat in sorted((m for m in bpy.data.materials if 'dye' in m),key=lambda m:m['dye']):
    assert len(palette)==mat['dye']*72, mat.name
    cols = mat['palette'].split()
    assert len(cols) in [1,6]
    for h in cols*6 if len(cols)==1 else cols:
        rgba = [v/255 for v in bytes.fromhex(h)]
        palette.extend(struct.pack('<3f',*(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgba)))

# Bake contact shadows as dye indices, so all six colourways share the mesh.
# Keep indices of the initial 24 dyes and their three shadow levels stable.
width = 24
base = palette[73*72:(73+width)*72]
extra = palette[(73+width)*72:]
del palette[(73+width)*72:]
for brightness in (.72,.46,.24):
    for (v,) in struct.iter_unpack('<f',base):
        palette.extend(struct.pack('<f',v*brightness))
palette.extend(extra)

def shade(piece, p):
    x,y,z = p.x/.026,p.z/.026,-p.y/.026
    if piece.startswith('suit'):
        if y>68 and abs(x)<6.4 and z<10:
            return 3 if y>77.5 else 2 if y>75 else 1
        if 62<y<68 and z<9:
            return 2
        if 53<y<62 and abs(x)<11:
            return 2 if y>58 else 1
        if 34<y<49 and z<10:
            return 2 if x<0 else 1
        if x<-19 and 49<y<57:
            return 1
    if piece.startswith('foot'):
        return 3 if y>=13 else 1 if y>=7 else 0
    if piece.startswith('cloak'):
        return 2 if y>=63 else 1 if y>=58 or y<12 else 0
    if piece.startswith('hat'):
        return 1 if 81<y<82 or y>86 and x>5 else 0
    return 0

motes = source.read(2)
meshes = [source.read(read('I')[0]*17) for _ in range(read('B')[0])]
parts = []
# The Unity rig holds Body at 0.4. Feet are attached to the root, flames to the grip.
def unity(p):
    return (-p.x, p.z, -p.y)

def geometry(ob, piece):
    mesh = ob.data
    mesh.calc_loop_triangles()
    basis = ob.matrix_basis.to_3x3()
    data = bytearray()
    uv = mesh.uv_layers.active
    for tri in mesh.loop_triangles:
        if tri.area < 1e-10:
            continue
        dye = mesh.materials[tri.material_index]['dye']
        for v,loop in zip(tri.vertices,tri.loops):
            local = basis @ mesh.vertices[v].co
            pigment = dye+3*width if dye>=73+width else dye+width*shade(piece,local+ob.location)
            coords = [round(t*65535) for t in uv.data[loop].uv] if uv else [256,256]
            data.extend(struct.pack('<3fHHB',*unity(local),*coords,pigment))
    return data

for _ in range(read('B')[0]):
    name = source.read(read('B')[0])
    key = name.decode()
    x,y,z,mode,index,emission,count = read('3f4B')
    halos = source.read(count*22)
    if key.endswith(('hat4','staff4','jewel4')):
        continue  # added after the fixed sundial slots below
    if key.startswith(('preview/','arena/')) and not key.endswith(('cloak20','cloak21')):
        ob = bpy.data.objects[key]
        piece = key.split('/')[1]
        origin = ob.location.copy()
        if piece.startswith('jewel'):
            origin -= bpy.data.objects[key.replace('jewel','staff')].location
        elif not piece.startswith('foot'):
            origin.z -= .4
        x,y,z = unity(origin)
        # Mesh indices shared in SBM1 are authored on the preview rig.
        if key.startswith('preview/') or not any(p[1]==index for p in parts):
            meshes[index] = geometry(ob,piece)
        if piece=='face':
            count,halos = 0,b''
    if key.startswith(('preview/','arena/')) or '/' not in key:
        parts.append((name,index,struct.pack('<3f4B',x,y,z,mode,index,emission,count)+halos))

assert not source.read(1)
# Replace previous character exports, keeping the legacy shared mesh slots.
meshes = meshes[:max(i for _,i,_ in parts)+1]
# Additional equipment uses the same rendering and glow as the sun wand.
for lod in ('arena/','preview/'):
    for kind in ('hat','staff','jewel'):
        key=lod+kind+'4'
        ob=bpy.data.objects[key]
        template=next(data for name,i,data in parts if name.decode()==lod+kind+('1' if kind=='hat' else '3'))
        x,y,z,mode,_,emission,count=struct.unpack('<3f4B',template[:16])
        pivot=ob.location.copy()
        if kind=='jewel':
            pivot-=bpy.data.objects[lod+'staff4'].location
        else:
            pivot.z-=.4
        index=len(meshes)
        meshes.append(geometry(ob,kind))
        parts.append((key.encode(),index,struct.pack('<3f4B',*unity(pivot),mode,index,emission,count)+template[16:]))
for ob in sorted(bpy.data.objects,key=lambda o:o.name):
    if ob.type != 'MESH' or not ob.name.startswith(('Brasskin/','TreeFrog/','Wizard/','Cowboy/','Goth/','Mantles/')):
        continue
    index = len(meshes)
    meshes.append(geometry(ob,''))
    eyes = ob.name.endswith('/eyes')
    part = struct.pack('<3f4B',*unity(ob.location),0 if eyes else 1,index,0 if eyes else 4,0)
    parts.append((ob.name.encode(),index,part))
out = bytearray(header+bytes([len(palette)//72])+palette+motes+bytes([len(meshes)]))
for data in meshes:
    out.extend(struct.pack('<I',len(data)//17)+data)
out.append(len(parts))
for name,index,data in parts:
    out.extend(bytes([len(name)])+name+data)
    if name[-1:] == b'0' or name.endswith((b'arm',b'face')):
        print(name,len(meshes[index])//17)
path.write_bytes(out)
# Keep the platform on its original fabric. The packed linear atlas is shared
# by the two hero surfaces and their motion echoes.
image = bpy.data.images['Heroes']
image.file_format = 'PNG'
image.save(filepath=str(path.parents[2]/'Art/Textures/Models/Heroes.png'),save_copy=True)
