"""Original 90-unit character studies. Coordinates are (right in front view, up, forward)."""
detail=True
names=['Brasskin','TreeFrog','Wizard','Cowboy','Goth']
grips=[(-26,52,16),(-22,43,13),(-19,59,15),(-20,54,14),(-16,49,12)]
crowns=[(0,87,1),(0,71.5,0),(0,95,0),(0,89,0),(0,81,0)]
hips=[40,34,55,46,43]
shoulders=[(18.8,66,0),(10,52,0),(10,75,0),(13,69,0),(8.2,62,0)]
necks=[(0,73,0),(0,57.5,0),(0,82,0),(0,76,0),(0,67,0)]

def face(points, color, coords=None):
    faces.append(tuple(range(len(verts),len(verts)+len(points))))
    verts.extend(points)
    pigments.append(color)
    texcoords.append(coords if coords else [(1/256,1/256)]*len(points))

def patch(points,tile,coords,dye='Ivory'):
    face(points,dye,[swatch(tile,u,v) for u,v in coords])

def band(bottom,top,tile,dye='Ivory',repeat=1,low=0,high=1):
    n=len(bottom)
    for i in range(n):
        j=(i+1)%n
        phase=n//(2*repeat) if tile!=7 else 0
        a=(i+phase)%(n//repeat)/(n//repeat)
        b=a+repeat/n
        patch([bottom[i],bottom[j],top[j],top[i]],tile,[(a,low),(b,low),(b,high),(a,high)],dye)

def oval(y,w,d,x=0,z=0,n=8):
    return [(x+sin(tau*i/n)*w,y,z+cos(tau*i/n)*d) for i in range(n)]

def medallion(x,y,z,w,h,color,n=8,depth=0):
    def rim(dz,scale):
        return [(x+cos(tau*i/n)*w*scale,y+sin(tau*i/n)*h*scale,z-dz) for i in range(n)]
    front=rim(0,1)
    if depth: strip(rim(depth,.87),front,color)
    face(front,color)

def point(a,b,c,tip,color):
    for p,q in ((a,b),(b,c),(c,a)): face([p,q,tip],color)

def clamp(x):
    return min(1,max(0,x))


def shape(rows,dye,texture=13,n=8,repeat=2,caps=True):
    rings=[oval(*row,n=n) for row in rows]
    for j,(a,b) in enumerate(zip(rings,rings[1:])):
        c=dye[j] if isinstance(dye,list) else dye
        if texture is None:
            strip(a,b,c)
        else:
            band(a,b,texture,c,repeat,j/(len(rows)-1),(j+1)/(len(rows)-1))
    if caps:
        face(rings[0][::-1],dye[0] if isinstance(dye,list) else dye)
        face(rings[-1],dye[-1] if isinstance(dye,list) else dye)

def gem(x,y,z,w,h,d,c,n=6):
    shape([(y-h,w*.46,d*.46,x,z),(y,w,d,x,z),(y+h,w*.47,d*.47,x,z)],c,13,6)

def tube(a,b,r,s,dye,tile=13,n=6):
    a,b=Vector(a),Vector(b)
    axis=(b-a).normalized()
    u=axis.orthogonal().normalized()
    v=axis.cross(u)
    rings=[[p+size*(u*cos(t*tau/n)+v*sin(t*tau/n)) for t in range(n)]
           for p,size in [(a,r),(b,s)]]
    band(*rings,tile,dye,2)
    face(rings[-1],dye)

def tuft(a,b,w,d,color):
    x,y,z=a
    point((x-w,y,z),(x+w,y,z),(x,y,z-d),b,color)

# Distinct eye sockets on the two non-human faces. Their pupils stay in a
# separate mesh so combat can recolor them while keeping the head shaded.
def creature(i):
    robot=i==0
    if robot:
        rows=[(73,5.1,4,2),(76.4,6.35,6,1.8),(85.5,6.94,6,1),(88.8,5.95,5.5,1)]
    else:
        rows=[(57.5,7.3,6.6,2.1),(61.5,12,10.2,2),(67.5,11.86,9.7,1),(73.5,6,6.45,0)]
    coat=['Bronzed','Verdant'][i]
    rings=[]
    for y,w,d,z in rows:
        ring=[(w*x,y,z+d*dz) for x,dz in ((0,1),(.72,.93),(1,.42),
             (.95,-.66),(.45,-1),(-.45,-1),(-.95,-.66),(-1,.42),(-.72,.93))]
        rings.append(ring)
    for j,(a,b) in enumerate(zip(rings,rings[1:])):
        for k in range(9):
            l=(k+1)%9
            quad=[a[k],a[l],b[l],b[k]]
            if k in (0,1,7,8):
                patch(quad,i+4,[(clamp(.5+.5*x/rows[1][1]),clamp((y-rows[0][0])/16)) for x,y,z in quad])
            else: face(quad,coat if j==1 else ('Alloy' if robot else 'Vine'))
    face(rings[0][::-1],coat)
    face(rings[-1],coat)
    if robot:
        for s in (-1,1):
            rod((s*5.2,81,1),(s*8.32,81,1),3.7,'DarkIron',3.2,6)
            rod((s*7.41,81,1),(s*8.64,81,1),2.52,'Brass',2.24,6)
        medallion(0,81.7,7.94,3.8,3.64,'Ink',depth=1.86)
        medallion(0,81.7,8.1,3.38,3.19,'Gold')
    else:
        for s in (-1,1):
            x=s*6.7
            shape([(64.7,3.44,3,x,7),(68,4.32,4,x,6.93),(73.45,2,2.7,x,5)],'Reed',13,6)
            medallion(x,68.38,11.1,3.82,3.76,'Spruce',depth=2.7)
            medallion(x,68.4,11.24,3.35,3.42,'Lemon')
    finish('head',necks[i])
    if robot:
        medallion(0,81.7,8.26,2.84,2.74,'Teal')
        medallion(0,81.7,8.32,2.36,2.22,'Pool')
        medallion(.13,81.56,8.39,1.34,1.42,'Ink',6)
        medallion(-.65,82.63,8.44,.63,.61,'Ivory',4)
    else:
        for s in (-1,1):
            medallion(s*6.45,68.4,11.37,2.22,2.55,'Ink')
            medallion(s*6.45-.7,69.5,11.49,.74,.77,'Ivory',5)
    finish('eyes',necks[i])

def human(i):
    x,y,z=necks[i]
    w=[0,0,5.35,5.89,6.55][i]
    skin='Pale' if i==4 else 'Skin'
    hair=['','','Whiskers','Suede','Hair'][i]
    # Cheekbones, temples and jaw. A flat cheek plane gives pixel brows
    # a continuous surface in profile.
    shape([(y-1,2.94,3.15,0,1.3),(y+2,w*.78,4.66,0,.83),
           (y+6,w,5.35,0,.5),(y+10.5,w*.96,5.1,0,.42),(y+13.3,w*.7,4.5)],skin,1)
    for s in (-1,1):
        gem(s*w*.92,y+5,.1,1.07,1.69,1.03,skin,5)
        if i==4:
            medallion(s*5.96,y+3.45,1,.62,1.09,'Silver',4,1)
    shape([(y+3,4.66,3.46,0,-1.58),(y+9,w+1,5.77,0,-.7),
           (y+13.5,w+.37,5.59),(y+15,4,3.5)],hair,8)
    if i!=4:
        # Angular moustache, long forked beard on the wizard only.
        if i==2:
            shape([(y-7.9,1.14,1.5,1.8,10),(y-3.7,4.56,3,0,7.19),
                   (y+1,5.33,4.43,0,3.45),(y+4,4.86,3.58,0,2.25)],'Whiskers',8)
            for s in (-1,1):
                tuft((s*4,y+2,7.2),(s*3,y-7,10),1.85,3.56,'Fleece')
                tuft((s*w,y+9,1.6),(s*6,y-2,1.5),1.62,3.7,'Whiskers')
        else:
            shape([(y-1.6,2.72,2.96,0,1.8),(y+.25,4.6,4.46,0,1.6),(y+2.55,4.4,4.53,0,.38)],'Chestnut',8)
        for s in (-1,1):
            point((0,y+4.4,6),(0,y+2.71,7.5),(s*3,y+3.5,4.5),(s*5.35,y+1.89,6.54),hair)
            point((s*.48,y+7,6),(s*.9,y+8.29,5.71),(s*2.7,y+7,4),(s*5.3,y+8.43,3.3),hair)
        point((-1.06,y+4.42,5.47),(1.06,y+4.42,5.47),(0,y+7,5.3),(0,y+4.39,8.02),'Peach')
    else:
        for j in range(-2,3):
            tuft((j*2.1,y+11.85,5.66),(j*2.64-.5,y+7.61-.47*(j%2),6.21),1.78,3.7,'Hair' if j%2 else 'Black')
        for s in (-1,1):
            tuft((s*5.43,y+9.4,4),(s*6.44,y-3.11,4.55),1.82,3.77,'Black')
            # Twin high ponytails stay attached to the head during the fall.
            rod((s*4.74,y+12,0),(s*8.2,y+13,0),2.03,'Orchid',1.64,6)
            shape([(y-3,1.27,1.5,s*13,-2.5),(y+4,3.17,3.17,s*11.05,-1.65),
                   (y+11,3.69,3.45,s*9.71,-.5),(y+15.93,2.55,2.32,s*9.93,-1.5)],'Hair',8,6)
            tuft((s*11.36,y+6,1),(s*15.51,y+1,.7),2.21,4.32,'Plum')
        medallion(0,y+2.6,5.7,1.39,.53,'Berry',6,.6)
    for s in (-1,1):
        ex=s*(2.49 if i==4 else 2.28)
        ey=y+5.88
        medallion(ex,ey,5.96,1.98 if i==4 else 1.64,1.58 if i==4 else 1.15,'Ink',6,3.04)
        medallion(ex,ey-.12,6.04,1.51 if i==4 else 1.25,1.16 if i==4 else .84,'Ivory',6)
    finish('head',necks[i])
    for s in (-1,1):
        ex=s*(2.43 if i==4 else 2.11)
        medallion(ex,ey,6.12,1.02 if i==4 else .74,1.21 if i==4 else .9,'Orchid' if i==4 else 'Ink',6)
        medallion(ex-.22,ey+.36,6.18,.28,.31,'Ivory',4)
    finish('eyes',necks[i])
