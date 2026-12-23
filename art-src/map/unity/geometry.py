"""Parametric geometry in metres, XY on the map, Z up. Export swaps north/up."""
from functools import lru_cache
from math import cos, sin, tau, pi, sqrt, atan2, hypot, radians
from random import Random
import numpy as np

rng = Random(7373)
rand, pick = rng.uniform, rng.choice
V = np.asarray


def unit(v):
    return v / np.maximum(1e-10, np.linalg.norm(v, axis=-1, keepdims=True))


def color(c):
    if isinstance(c, str):
        return V(list(bytes.fromhex(c)), float)
    return V(c, float)


def tint(c, gain):
    return np.clip(color(c)*gain, 0, 255)


def turn(yaw=0, pitch=0, roll=0):
    c,s = cos(yaw),sin(yaw)
    a,b = cos(pitch),sin(pitch)
    u,v = cos(roll),sin(roll)
    return V([[c,-s,0],[s,c,0],[0,0,1]]) @ V([[a,0,b],[0,1,0],[-b,0,a]]) @ V([[1,0,0],[0,u,-v],[0,v,u]])


@lru_cache(None)
def strips(n, rows, closed=True):
    faces=[]
    for i in range(rows-1):
        for j in range(n if closed else n-1):
            a,b = i*n+j, i*n+(j+1)%n
            faces.extend(((a,b,b+n),(a,b+n,a+n)))
    return V(faces,dtype=np.int32)


@lru_cache(None)
def rings(n):
    a = np.arange(n)*tau/n
    return np.stack((np.cos(a),np.sin(a),np.zeros(n)),axis=1)


@lru_cache(None)
def sphere(n):
    m = max(4, n//2+1)
    t = np.linspace(-pi/2,pi/2,m+1)[1:-1]
    p = rings(n)[None,:,:]*np.cos(t)[:,None,None]
    p[:,:,2]=np.sin(t)[:,None]
    p=p.reshape(-1,3)
    bottom,top=len(p), len(p)+1
    cap=[(bottom,(j+1)%n,j) for j in range(n)]
    cap+=[(top,bottom-n+j,bottom-n+(j+1)%n) for j in range(n)]
    return np.vstack((p,[0,0,-1],[0,0,1])),np.vstack((strips(n,m-1),cap))


class Mesh:
    def __init__(self):
        self.parts=[]
        self.size=0

    def add(self, p, f, c, normals=None, glow=0):
        p,f=V(p,float),V(f,np.int32)
        if normals is None:
            v=p[f]
            face=np.cross(v[:,1]-v[:,0],v[:,2]-v[:,0])
            normals=np.zeros_like(p)
            for i in range(3):
                np.add.at(normals,f[:,i],face)
            normals=unit(normals)
        colors=np.empty((len(p),4),np.uint8)
        colors[:,:3]=np.clip(color(c),0,255)
        colors[:,3]=glow
        self.parts.append((p,normals,colors,f+self.size))
        self.size+=len(p)

    def data(self):
        return tuple(np.concatenate(a) for a in zip(*self.parts))

    def put(self, other, at, rotation=None, scale=1):
        p,n,c,f=other.data()
        p=p*scale
        if rotation is not None:
            p,n=p@rotation.T,n@rotation.T
        self.parts.append((p+at,n,c,f+self.size))
        self.size+=len(p)

    def ball(self, at, radius, c, n=10, rot=None, rough=0, glow=0):
        p,f=sphere(n)
        v=p*radius
        if rough:
            v=v*(1+np.sin(p[:,0]*5+p[:,1]*3+p[:,2]*6)*rough)[:,None]
        normals=unit(p/radius)
        if rot is not None:
            v,normals=v@rot.T,normals@rot.T
        colors=(.89+.14*p[:,2,None])*color(c)
        self.add(v+at,f,colors,normals,glow)

    def profile(self, at, sections, c, n=12, rot=None, caps=True, ripple=0, glow=0):
        """Revolve a bottom-to-top list of (height, radius) pairs."""
        a=np.arange(n)*tau/n
        p=np.array([rings(n)*r+[0,0,z] for z,r in sections])
        if ripple:
            p[1,:,2]+=ripple*np.sin(5*a)
            p[1,:,:2]*=(1+.09*np.sin(5*a))[:,None]
        p=p.reshape(-1,3)
        f=strips(n,len(sections))
        if caps:
            k=len(p)-n
            cap=[(0,i+1,i) for i in range(1,n-1)]+[(k,k+i,k+i+1) for i in range(1,n-1)]
            f=np.vstack((f,cap))
        if rot is not None:
            p=p@rot.T
        self.add(p+at,f,c,glow=glow)

    def beam(self, a, b, r, c, end=None, n=9, glow=0):
        d=V(b)-a
        h=np.linalg.norm(d)
        if end is None: end=r
        rot=turn(atan2(d[1],d[0]),atan2(hypot(*d[:2]),d[2]))
        e=min(h*.21,r*.14,end*.14)
        self.profile(a,[(0,r-e),(e,r),(h-e,end),(h,end-e)],c,n,rot,glow=glow)

    def hoop(self, at, r, t, c, rot=None, n=16, sides=6):
        a=np.arange(sides+1)*tau/sides
        self.profile(at,[(t*sin(i),r+t*cos(i)) for i in a],c,n,rot,False)

    def box(self, at, size, c, bevel=.05, rot=None, glow=0):
        # Six rounded rectangular grids sharing analytic bevel normals.
        size=V(size)/2
        b=min(bevel,.89*min(size))
        extent=size-b
        p=np.sign(BOX_GRID)*np.where(abs(BOX_GRID)==1, size, extent)
        clamped=np.clip(p,-extent,extent)
        normals=unit(p-clamped)
        p=clamped+normals*b
        if rot is not None:
            p,normals=p@rot.T,normals@rot.T
        self.add(p+at,BOX_FACES,c,normals,glow)

    def bar(self,a,b,width,c,thickness=None):
        d=V(b)-a
        self.box((V(a)+b)/2,(width,thickness or width,np.linalg.norm(d)),c,width*.13,
                 turn(atan2(d[1],d[0]),atan2(hypot(*d[:2]),d[2])))


def box_template():
    # Normalized cube grid. The middle two samples are mapped to bevel tangencies.
    grid,faces=[],[]
    for k in range(3):
        for sign in (-1,1):
            f=strips(4,4,False)+len(grid)
            faces.extend(f if sign==1 else f[:,::-1])
            for v in [-1,-.999,.999,1]:
                for u in [-1,-.999,.999,1]:
                    grid.append(np.roll([u,v,sign],k))
    return V(grid),V(faces)


BOX_GRID,BOX_FACES=box_template()
