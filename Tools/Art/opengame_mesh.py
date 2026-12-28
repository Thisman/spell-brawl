"""Run in Blender 5.3 from the project root after downloading the roster GLBs.

The source maps have thousands of tiny disconnected UV islands. Reproject
the colour to a fresh UV layout after simplifying the mesh, never averaging
unrelated surfaces together by shrinking the source image in place.
"""
from pathlib import Path
import math
import json
import struct
import sys

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

OUT = Path("Logs/OpenGame")
RES = 256
ROSTER = json.loads(Path(__file__).with_name("opengame_roster.json").read_text(encoding="utf-8"))


def bake(source, low, image):
    # Use the closest point on the dense mesh for each texel, including
    # concave regions such as the inside of a hat or the gap below an arm.
    source_points = [v.co.copy() for v in source.vertices]
    faces = [tuple(f.vertices) for f in source.polygons]
    tree = BVHTree.FromPolygons(source_points, faces, all_triangles=True)
    src_uv = [Vector((p.uv.x, p.uv.y, 0)) for p in source.uv_layers.active.data]
    width, height = image.size
    data = np.empty(width * height * 4, dtype='f')
    image.pixels.foreach_get(data)
    colors = data.reshape(height, width, 4)
    dst = np.zeros((RES, RES, 4), dtype='f')
    uv = low.uv_layers.active.data
    for tri in low.loop_triangles:
        a, b, c = [Vector((uv[j].uv.x*RES, uv[j].uv.y*RES, 0)) for j in tri.loops]
        ab, ac = b-a, c-a
        det = ab.x*ac.y - ab.y*ac.x
        if abs(det) < 1.e-8:
            continue
        pa, pb, pc = [low.vertices[j].co.copy() for j in tri.vertices]
        for y in range(max(0, int(min(a.y,b.y,c.y))), min(RES, int(max(a.y,b.y,c.y))+1)):
            for x in range(max(0, int(min(a.x,b.x,c.x))), min(RES, int(max(a.x,b.x,c.x))+1)):
                dx, dy = x+.5-a.x, y+.5-a.y
                u, v = (dx*ac.y-dy*ac.x)/det, (ab.x*dy-ab.y*dx)/det
                if u < 0 or v < 0 or u+v > 1:
                    continue
                hit, _, index, _ = tree.find_nearest(pa*(1-u-v)+pb*u+pc*v)
                i, j, k = faces[index]
                p = barycentric_transform(hit, source_points[i], source_points[j], source_points[k],
                                         *src_uv[3*index:3*index+3])
                # Let padding fill the occasional zero-area source triangle.
                if not (math.isfinite(p.x) and math.isfinite(p.y)):
                    continue
                tx, ty = int(p.x*width)%width, int(p.y*height)%height
                dst[y,x,:3] = colors[max(0,ty-1):ty+2,max(0,tx-1):tx+2,:3].mean((0,1))
                dst[y,x,3] = 1
    print("texels:", int(np.sum(dst[:,:,3])))
    # Pad the edges of UV islands to avoid dark seams on skinny triangles.
    for _ in range(10):
        old = dst.copy()
        for axis in [0,1]:
            for direction in [-1,1]:
                new = np.roll(old, direction, axis)
                take = (dst[:,:,3] == 0) & (new[:,:,3] != 0)
                dst[take] = new[take]
    # The GLB byte textures expose sRGB bytes already. Applying the display
    # transfer a second time washes out the dark parts of the face.
    srgb = np.clip(dst[:,:,:3],0,1)
    # Four bits per channel. Match the point sampling of the Unity material.
    def skin(co):
        hit, _, idx, _ = tree.find_nearest(co)
        ids = faces[idx]
        bary = barycentric_transform(hit, *(source_points[n] for n in ids),
                                     Vector((1,0,0)),Vector((0,1,0)),Vector((0,0,1)))
        values = {}
        for n, influence in zip(ids, bary):
            for w in source.vertices[n].groups:
                values[w.group] = values.get(w.group,0) + max(0,influence)*w.weight
        weights = sorted(((w, g) for g, w in values.items() if math.isfinite(w) and w>0), reverse=True)[:4]
        if weights:
            return weights
        # A degenerate scan triangle can have zero barycentric area. Use
        # the closest weighted source vertex for just this corner.
        nearest = min((v for v in source.vertices if any(g.weight > 0 for g in v.groups)),
                      key=lambda v: (v.co-co).length_squared)
        return sorted(((g.weight, g.group) for g in nearest.groups if g.weight>0), reverse=True)[:4]

    return (np.rint(srgb*15)*17).astype('u1').tobytes(), skin


def exterior(obj, source, pitch=.007):
    """Fill overlapping shells (coat, armour, apron) before remeshing.

    Rasterise the scan without trusting winding. Only fill a voxel if its
    six axis rays hit geometry. This keeps the gap under the arms open.
    """
    points = np.empty((len(source.vertices), 3), dtype='f')
    source.vertices.foreach_get("co", points.ravel())
    origin = points.min(0) - 3*pitch
    points = (points-origin)/pitch
    grid = np.zeros(tuple(np.ceil(points.max(0)).astype(int)+4), dtype=bool)
    ids = np.empty(len(source.loops),dtype='i')
    source.loops.foreach_get("vertex_index", ids)
    faces = points[ids.reshape(-1,3)]
    grid[tuple(points.round().astype(int).T)] = True
    while len(faces):
        faces = faces[np.ptp(faces,axis=1).max(axis=1) > .85]
        if not len(faces):
            break
        mids = (faces + np.roll(faces,1,axis=1))*.5
        grid[tuple(mids.reshape(-1,3).round().astype(int).T)] = True
        faces = np.concatenate((mids,np.stack((faces,mids,np.roll(mids,-1,axis=1)),2).reshape(-1,3,3)))
    solid = np.ones_like(grid)
    for axis in range(3):
        solid &= np.logical_or.accumulate(grid,axis)
        solid &= np.flip(np.logical_or.accumulate(np.flip(grid,axis),axis),axis)
    # Construct only exposed quads. Weld shared corners on the integer lattice.
    faces = []
    for axis in range(3):
        for sign in (-1,1):
            cells = np.argwhere(solid & ~np.roll(solid,-sign,axis))
            corners = np.array([[0,0,0],[0,1,0],[0,1,1],[0,0,1]])
            if sign > 0:
                corners[:,0] = 1
            else:
                corners = corners[::-1]
            coords = cells[:,None,:]+np.roll(corners,axis,axis=1)[None,:,:]
            faces.append(np.ravel_multi_index(tuple(coords.transpose(2,0,1)),grid.shape))
    keys, indices = np.unique(np.concatenate(faces),return_inverse=True)
    verts = (np.array(np.unravel_index(keys,grid.shape)).T-.5)*pitch+origin
    volume = bpy.data.meshes.new("Exterior")
    volume.from_pydata(verts.tolist(),[],indices.reshape(-1,4).tolist())
    volume.update()
    obj.data = volume


def build(name, slug, size, budget, layered):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(Path("Logs/og-"+slug+".glb").resolve()))
    obj = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
    image = next(t.image for t in obj.active_material.node_tree.nodes
                 if t.type == 'TEX_IMAGE' and t.image.colorspace_settings.name == 'sRGB')
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    matrix = obj.matrix_world.copy()
    obj.modifiers.clear()
    obj.parent = None
    obj.matrix_world.identity()
    obj.data.transform(matrix)
    source = obj.data.copy()
    print(name, "height", obj.dimensions.z, "texture", image.name, list(image.size),flush=True)
    # Resolve overlapping layers and non-manifold scan geometry before
    # reduction, then transfer original joint weights by closest triangle.
    groups = [g.name.split(':')[-1] for g in obj.vertex_groups]
    if layered:
        exterior(obj, source)
    obj.data.remesh_voxel_size = .009
    obj.data.use_remesh_preserve_volume = True
    bpy.ops.object.voxel_remesh()
    relax = obj.modifiers.new("Relax scan noise", 'SMOOTH')
    relax.factor = .57
    relax.iterations = 7 if layered else 4
    bpy.ops.object.modifier_apply(modifier=relax.name)
    obj.data.uv_layers.new(name="Skin")
    obj.data.calc_loop_triangles()
    reduce = obj.modifiers.new("Silhouette", 'DECIMATE')
    reduce.ratio = min(1.,budget/len(obj.data.loop_triangles))
    reduce.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=reduce.name)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(69), island_margin=.0014,
                             margin_method='FRACTION', correct_aspect=False, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    mesh = obj.data
    mesh.calc_loop_triangles()
    print(name, "low", len(mesh.vertices), len(mesh.loop_triangles), flush=True)
    pixels, skin = bake(source, mesh, image)
    floor = min(v.co.z for v in mesh.vertices)
    scale = size/(max(v.co.z for v in mesh.vertices)-floor)
    temporary = OUT / (name+'.mesh.tmp')
    with temporary.open('wb') as out:
        out.write(struct.pack('<4siii',b'SBG1',len(mesh.vertices),len(mesh.loop_triangles),len(groups)))
        for g in groups:
            key = g.encode('ascii')
            out.write(bytes([len(key)])+key)
        for v in mesh.vertices:
            x,y,z = v.co
            weights = skin(v.co)
            total = sum(w for w,_ in weights)
            if total == 0:
                raise ValueError(f"{name} unweighted vertex {v.index}")
            weights += [(0,0)]*(4-len(weights))
            out.write(struct.pack('<3f4B4f',-x*scale,(z-floor)*scale,-y*scale,
                                  *(g for _,g in weights), *(w/total for w,_ in weights)))
        uv = mesh.uv_layers.active.data
        for tri in mesh.loop_triangles:
            # Blender Z-up to Unity Y-up plus handedness change.
            for j in reversed(tri.loops):
                out.write(struct.pack('<i2f',mesh.loops[j].vertex_index,*uv[j].uv))
        out.write(pixels)
    temporary.replace(OUT / (name+'.mesh'))


if __name__ == '__main__':
    OUT.mkdir(exist_ok=True,parents=True)
    only = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for hero in ROSTER:
        if not only or hero["key"] in only:
            build(hero["key"], hero["slug"], hero["height"], hero["budget"], hero["layered"])
