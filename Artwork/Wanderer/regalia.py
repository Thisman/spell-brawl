"""Silhouette pieces at the same density in the dressing room and in combat."""
def headwear(i):
    if i==0:
        rim=[(x,y+.9*cos(j*tau/10)+.67*sin(j*3*tau/10),z)
             for j,(x,y,z) in enumerate(oval(79.23,17.88,14.4,n=10))]
        strip(oval(79,4.85,4.25,n=10),rim,'Wine')
        strip(rim,oval(81.52,6.42,6.51,n=10),'Scarlet')
        a=oval(80.6,6.87,6.9)
        b=oval(83.62,5.88,5.74)
        band(a,b,9,repeat=4)
        c=oval(90,3.8,3.72,1.3,-1.34)
        d=oval(94,2.1,2.4,4.14,-2.61)
        band(b,c,8,'Scarlet',2,.25,.85)
        strip(c,d,'Scarlet')
        for k in range(8):
            face([d[k],d[(k+1)%8],(10,92,-3)],'Scarlet')
    elif i==1:
        a=oval(78.1,6.83,6.37,n=10)
        b=oval(81.67,7.42,6.77,n=10)
        band(a,b,9,repeat=5)
        for k in range(10):
            t=tau*(k+.5)/10
            tip=(sin(t)*8.55,86.8 if k%2 else 84.9,cos(t)*8.55)
            point(b[k],b[(k+1)%10],(4.5*sin(t),81,4.5*cos(t)),tip,'Gold')
        loft([(80.56,5.38,5.27),(83.92,2.47,2.36)],'King',8)
        medallion(0,80,6.18,1.27,1.43,'Pool',4)
    elif i==2:
        a=oval(79.9,14.61,12.41,n=12)
        b=oval(84.36,10.88,9.31,n=12)
        c=oval(87.44,4.61,4.17,-.9,-1.1,n=12)
        strip(oval(79.1,5,4.54,n=12),a,'Fleece')
        band(a,b,7,repeat=3,low=0,high=.48)
        band(b,c,7,repeat=3,low=.48,high=1)
        face(c,'Scarlet')
    elif i==3:
        # Creased cattleman's hat with upturned sides.
        rim=[(x,y+.023*x*x-.91*cos(j*tau/12),z) for j,(x,y,z) in enumerate(oval(78,13.01,11.86,n=12))]
        strip(oval(77.8,5.53,5.18,n=12),rim,'Hide')
        strip(rim,oval(79.4,6.47,6.11,n=12),'Suede')
        shape([(78,7.35,7.07),(80.35,7.43,6.93),(85.78,6.35,6.41),(87,5.5,5.6)],'Suede',13,10)
        band(oval(78.72,7.6,7.18),oval(81,7.71,7.15),11,repeat=4)
        medallion(0,79.7,7.3,1.92,1.82,'Gold',4,1.42)
    else:
        # The silk hair bow detaches separately from the twin ponytails.
        for s in (-1,1):
            tube((0,81,1),(s*5.87,83,1),.85,3.54,'Plum',13,6)
            tuft((s*2,81,1.5),(s*5,77,2.4),1.6,2.8,'Orchid')
        gem(0,81,1.68,1.65,2.05,2,'Orchid',6)
    finish('hat'+str(i),(0,80,0),i)

def wand(i):
    # Each weapon's light is a separate socket for fading and afterimages.
    x,y,z=-25,85,10
    if i==0:
        # Brass-tipped repeater. Local +Y becomes forward at the strike key.
        tube((x-1,46,z+4.41),(x,56,z),2.61,2.14,'Hide',11,6)
        rod((x-1.1,45,z+4.88),(x-.9,47,z+4.19),2.69,'Brass',n=6)
        tube((x,55,z),(x,65,z),2.23,2.24,'Metal',6,6)
        rod((x,57,z),(x,62,z),3.81,'Bronze',3.71,8)
        rod((x,55,z+.6),(x+1,60,z+5.64),1.61,'Steel',1.31,5)
        rod((x,56,z-1.2),(x,60,z-5.31),1.01,'Bronze',.75,4)
        rod((x,60,z-5.31),(x,64,z-1.24),.75,'Bronze',1.05,4)
        rod((x,63,z),(x,84,z),1.54,'Steel',1.22,7)
        rod((x,80.8,z),(x,84.6,z),1.87,'Brass',n=7)
        rod((x,64,z-2),(x,75,z-1.6),1.21,'Hide',n=5)
        y=85
    else:
        base=53-[54,59,43,52,49][i]+.48
        a=oval(base,.86,.86,x,z,5)
        b=oval(base+3,1.19,1.19,x,z,5)
        c=oval(69,1.09,1.09,x,z,5)
        d=oval(78,1.4,1.4,x,z,5)
        strip(a,b,'Gold' if i!=4 else 'Silver')
        strip(b,c,'Wood' if i!=4 else 'Onyx')
        band(c,d,11 if i!=4 else 6,'Ivory' if i!=4 else 'Plum')
    if i==4:
        # Paired bat wings on the crystal scepter.
        rod((x,77,z),(x,83,z),1.31,'Silver',2.21,6)
        for s in (-1,1):
            a=(x+1.6*s,83,z)
            b=(x+4.83*s,88,z+1)
            c=(x+10.98*s,91,z)
            e=(x+8.77*s,82,z-.68)
            d=(x+6.49*s,84.62,z+.6)
            point(a,b,d,c,'Black')
            point(c,d,b,e,'Plum')
            point(a,d,b,(x+4.25*s,80,z+1),'Plum')
            rod(b,c,.62,'Silver',.12,4)
        rod((x,86,z),(x,93,z),1.78,'Silver',.21,5)
    elif i==2:
        base=oval(79,4.4,4.4,x,z,4)
        top=oval(90,4.81,4.81,x,z,4)
        strip(oval(77,1.6,1.6,x,z,4),base,'Gold')
        for p,q in zip(base,top): rod(p,q,.44,'Iron',n=3,caps=False)
        strip(top,oval(91,5,5,x,z,4),'Gold')
        strip(oval(91,5,5,x,z,4),oval(94.4,.74,.74,x,z,4),'Pine')
    elif i in (1,3):
        if i==1: rod((x,77,z),(x,79.8,z),1.34,'Bronze',1.17,n=5,caps=False)
        n=10 if i==1 else 12
        prev=None
        for j in range(n+1):
            t=(.68+1.47*j/n)*pi if i==1 else tau*j/n
            r=5.96 if i==1 else 5.2
            w=(.31+sin(pi*j/n)*1.61) if i==1 else 1
            row=[(x+sin(t)*(r+dr),y+cos(t)*(r+dr),z+dz)
                 for dr,dz in [(-w,0),(w,.96),(w,-.96)]]
            if prev: strip(prev,row,'Gold')
            prev=row
            if i==3 and j<n: spike(x,y,z,t,6.09,3.53 if j%2==0 else 1.65,1.25)
    finish('staff'+str(i),(x,53,z),i)
    w,h=[(1.36,1.31),(1.49,3),(2.14,4.81),(3.36,3.21),(2.71,4.21)][i]
    mid=oval(y,w,w,x,z,6)
    for k in range(6):
        face([mid[k],mid[(k+1)%6],(x,y+h,z)],'Fire')
        face([mid[(k+1)%6],mid[k],(x,y-h,z)],'Fire')
    finish('jewel'+str(i),(x,y,z),i)

for lod in ('preview/','arena/'):
    groups=[bpy.data.collections[lod+key] for key in ('Wanderer','Royal','Forager','Northern')]+[collection(lod+'Night',False)]
    for i in range(5):
        headwear(i)
        wand(i)

# Open the .blend on a linked lineup. Changes in Edit Mode also update the
# exported meshes. Only named source objects carry rest pivots.
for i,kind in enumerate(names):
    target=collection('Lineup - '+kind,True)
    base=Vector((((2-i if i<3 else i)-2)*1.98,0,0))
    def instance(key,at=None):
        source=bpy.data.objects[key]
        piece=bpy.data.objects.new('Display '+key,source.data)
        target.objects.link(piece)
        piece.location=base+(xyz(at) if at else source.location)
        if 'jewel' in key: piece.color=(*linear(colors['Fire'].split()[[1,3,2,0,5][i]]),1)
    for source in bpy.data.collections[kind].objects:
        instance(source.name)
    if i in (0,2): instance('Mantles/cape'+str(i+1))
    instance('preview/hat'+str([1,2,0,3,4][i]),crowns[i])
    instance('preview/staff'+str([3,2,1,0,4][i]),grips[i])
    x,y,z=grips[i]
    instance('preview/jewel'+str([3,2,1,0,4][i]),(x,y+32,z))

# Point sampling is part of the look. Material Preview multiplies the same
# pigment and painted texel as the game, before scene lighting.
for m in mats.values():
    nodes=m.node_tree.nodes
    link=m.node_tree.links.new
    nodes.clear()
    tex=nodes.new('ShaderNodeTexImage')
    tex.image=atlas
    tex.interpolation='Closest'
    tex.location=(-600,0)
    multiply=nodes.new('ShaderNodeMixRGB')
    multiply.blend_type='MULTIPLY'
    multiply.inputs[0].default_value=1
    multiply.inputs[2].default_value=[c*255/154 for c in m.diffuse_color[:3]]+[1]
    if m.name=='Fire':
        info=nodes.new('ShaderNodeObjectInfo')
        info.location=(-600,-320)
        link(info.outputs['Color'],multiply.inputs[2])
    multiply.location=(-300,0)
    link(tex.outputs['Color'],multiply.inputs[1])
    out=nodes.new('ShaderNodeOutputMaterial')
    link(multiply.outputs[0],out.inputs['Surface'])
scene.view_settings.view_transform='Standard'
