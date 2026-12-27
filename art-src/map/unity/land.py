"""Height field shared by terrain, river, prop pivots and spawn positions."""
import math
import sites
import numpy as np
from geometry import Mesh, unit, V, strips, color, rand, pick, turn, sin, cos, pi, tau, hypot
from unity_scene import node, asset

POOLS=[]
OBSTACLES=[]


def clamp(a):
    return min(1.,max(0.,a))


def smooth(t):
    t=clamp(t)
    return t*t*(3-2*t)


def creek(x):
    t=(x+30)/18
    return -20-10*t+2.35*sin(t*pi)-.92*sin(t*tau)


def bank(x,y):
    a=math.atan2(y+20,x+30)
    d=hypot(x+30,y+20)-8-.39*sin(4*a)-.33*cos(7*a)
    if x < -30: return d
    return min(d,abs(y-creek(x))/hypot(1, (creek(x+.1)-creek(x-.1))*5)-1.4-.17*cos(.63*x))


def gully(y):
    return 10+.16*(y+5)+2.5*sin((y+5)*pi/50)+1.2*sin((y+5)*pi*.08)


def crossing_sections(curve, spans):
    for start, end in spans:
        count = math.ceil((end-start)/1.5)
        yield [curve(start + step*(end-start)/count) for step in range(count+1)]


RAVINE_RADIUS = 2.6
# The visible rails and the blocking boxes share endpoints, leaving both passes open.
RAVINE_RAILS = list(crossing_sections(lambda z: (gully(z), z),
                                      [(-5, 5.65), (8.35, 29.65), (32.35, 45)]))


def ravine(x,y):
    t=max(-5,min(45,y))
    d=hypot(x-gully(t),y-t)
    saddle=smooth((min(abs(t-7),abs(t-31))-.87)/2.8)
    return d, saddle


def road(y):
    # Hermite interpolation with tangents at each waypoint.
    for a,b in zip(WAY,WAY[1:]):
        if y<=b[1]:
            h=b[1]-a[1]
            t=(y-a[1])/h
            return a[0]+(b[0]-a[0])*smooth(t)+t*(1-t)*h*((1-t)*a[2]-t*b[2])
    return -30


WAY=[(50,-80,0),(41,-52,-.4),(38,-45,-.58),(25,-25,-.9),(5,-10,-.75),
     (-3,1,-.25),(-5,10,-.39),(-10,25,-.17),(-13,33,-.74),(-20,40,-.92),(-32,55,-.75),(-30,84,0)]


def road_dist(x,y):
    return abs(x-road(y))/hypot(1,(road(y+.1)-road(y-.1))*5)


def height(x,y):
    base=(.42*sin(.167*x+.08*y)*cos(.22*y)+.16*sin(.36*y-.19*x)+.113*cos(.41*x+.22*y))
    base*=smooth((hypot(x,y-20)-11)/7)*smooth((hypot(x+38,y+38)-4)/5)
    base*=smooth((hypot(x+39,y-6)-4)/5)
    hill=hypot(x-32,y-34)
    z=base*smooth((hill-3)/10)+6*(1-smooth((hill-3)/16))
    z+=smooth((max(abs(x),abs(y))-46)/18)*(3+1.6*cos(.21*x)+1.4*sin(.33*y))
    if 5<x<23 and -10<y<52:
        d,s=ravine(x,y)
        # Leave slope headroom for both 45-degree motors where the east bank climbs the hill.
        depth=.5+.5*smooth((hill-14)/6)
        z-=depth*(1-smooth(d/RAVINE_RADIUS))*s
    if y<-8:
        d=bank(x,y)
        if d<3:
            ford=1-smooth((min(abs(x+19),abs(x-11))-.9)/1.8)
            z=z*smooth((d-.6)/2.4)-.64*(1-smooth((d+.72)/1.44))+.22*ford*(1-smooth((d+.7)/.7))
    return sites.pad(x,y,z,smooth)


def place(group,name,x,y,model=None,angle=0,scale=1,collider=None,mask=None,r=0,z=None,**kw):
    z=height(x,y) if z is None else z
    if isinstance(model,Mesh):
        asset(name,model)
        model=name
    if r:
        OBSTACLES.append((x,y,r))
    node(group,name,(x,y,z),model,angle,scale,collider,mask,**kw)


def free(x,y,margin=.3):
    return all((x-u)**2+(y-v)**2>(r+margin)**2 for u,v,r in OBSTACLES)


def lerp(c,t,b):
    return c+(color(b)-c)*np.clip(t,0,1)[:,None]


def check_ravine_slopes(vertices, faces, ditch):
    # Test the actual MeshCollider triangles, including diagonals and both pass entrances.
    banks=faces[np.min(ditch[faces],axis=1)<RAVINE_RADIUS]
    if not len(banks): return
    a,b,c=vertices[banks].transpose(1,0,2)
    normals=unit(np.cross(b-a,c-a))
    steepest=normals[:,2].argmin()
    limit=40
    if normals[steepest,2]<cos(math.radians(limit)):
        raise ValueError(f'Ravine slope exceeds {limit} degrees near {a[steepest]}')


def ground():
    # Tile boundaries use identical world samples for normals and blended colours.
    for tx in range(-2,2):
        for ty in range(-2,2):
            x0,y0=tx*36,ty*36
            n=109
            x,y=[v.flatten() for v in np.meshgrid(np.linspace(x0,x0+36,n),np.linspace(y0,y0+36,n))]
            def values(func,u=x,v=y):
                return V([func(float(i),float(j)) for i,j in zip(u,v)])
            z=values(height)
            p=np.stack((x,y,z),axis=-1)
            norms=unit(np.stack((values(height,x-.1,y)-values(height,x+.1,y),
                                 values(height,x,y-.1)-values(height,x,y+.1),np.full(len(x),.2)),axis=-1))
            roadD=values(road_dist)
            b=values(bank)
            ditch,saddle=values(ravine).T
            wave=np.sin(.42*x+.21*y)*np.cos(.39*y)+.7*np.sin(.15*y-.21*x)+.26*np.cos(.92*x+.71*y)
            noise=np.sin(13.7*x+1.59*y)*np.sin(2.42*x+11.69*y)
            col=lerp(color('819641'),.55+.33*wave,'b5b54f')
            col=lerp(col,1-(b-1)/5,'719245')
            col=lerp(col,1-(b-.3)/1.5,'b8a05c')
            col=lerp(col,1-b/.75,'856d4d')
            col=lerp(col,(RAVINE_RADIUS-ditch+.28*noise)*1.7*saddle,'a67a52')
            col=lerp(col,(1.65-ditch)*1.6*saddle,'694733')
            camp=np.hypot((x-.3)/12.6,(y-20)/11.5)
            col=lerp(col,(1-camp+.055*wave+.022*noise)*7,'b99060')
            col=lerp(col,(2.35-roadD+.19*wave+.09*noise)*1.75,'a6774d')
            col=lerp(col,(.63-np.abs(roadD-.84+.08*wave))*1.22,'825635')
            col=lerp(col, (.55-roadD)*1.2,'c1955d')
            path=sites.trails(x,y,np)
            col=lerp(col, (.89-path+.12*wave+.066*noise)*1.6,'b18c5a')
            col=lerp(col, (.42-b+.07*noise)*1.44,'685441')
            col*=(1+.032*noise+.036*wave)[:,None]
            for ox,oy,r in OBSTACLES:
                if x0-r*3-3<ox<x0+39+3*r and y0-r*3-3<oy<y0+39+3*r:
                    d=((x-ox)**2+(y-oy)**2)/(r*r+.13)
                    path=sites.trails(x,y,np)
            col=lerp(col, (.89-path+.12*wave+.066*noise)*1.6,'b18c5a')
            col=lerp(col, (.42-b+.07*noise)*1.44,'685441')
            col*=(1-.31*np.exp(-1.65*d))[:,None]
            m=Mesh()
            faces=strips(n,n,False)
            check_ravine_slopes(p,faces,ditch)
            m.add(p,faces,col,norms)
            name=f'Soil_{tx+2}{ty+2}'
            asset(name,m)
            node('Landscape',name,model=name,collider='mesh',mat='Meadow',shadows=False)
    for side in (-1,1):
        m=Mesh()
        vertices=[]
        colors=[]
        for i in range(831):
            y=i*.156-65
            slope=(road(y+.1)-road(y-.1))*5
            width=hypot(1,slope)
            for dx,col in [(-.156,'966843'),(-.094,'785236'),(.07,'7a5539'),(.161,'916440')]:
                x=road(y)+width*(side*(.83+.037*sin(y*.72))+dx)
                vertices.append((x,y,height(x,y)+.016))
                colors.append(color(col))
        m.add(vertices,strips(4,831,False),colors)
        place('Landscape','RutWest' if side<0 else 'RutEast',0,0,m,z=0,shadows=False)
    m=Mesh()
    water=[]
    idx={}
    faces=[]
    # Only tessellate the wet cells. At the shore the riverbed hides the boundary.
    for i in range(-84,85):
        for j in range(-144,-18):
            if bank(i*.5,j*.5)>.84: continue
            face=[]
            for a,b in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]:
                if (a,b) not in idx:
                    idx[a,b]=len(water)
                    water.append((a*.5,b*.5,-.32))
                face.append(idx[a,b])
            faces.extend((face[:3],(face[0],face[2],face[3])))
    m.add(water,faces,lerp(color('386984'),V([.89+bank(x,y)*.53 for x,y,z in water]),'638f91'))
    asset('KingfisherBrook',m)
    node('Landscape','KingfisherBrook',model='KingfisherBrook',mat='Brook',shadows=False)
    for x,y,w,d in [(0,51,104,1),(0,-51,104,1),(51,0,1,104),(-51,0,1,104)]:
        node('Landscape',f'Limit_{x}_{y}',(x,y,0),collider=[((0,0,4),(w,d,16))])
