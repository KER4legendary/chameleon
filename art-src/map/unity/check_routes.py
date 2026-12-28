"""Conservative 2D camp route smoke test, independent of the Unity NavMesh check."""
from collections import deque
from math import cos, sin, asin
import re
import numpy as np
from unity_scene import P

def vector(body, key):
    return [float(n) for n in re.findall(r'[xyzw]: ([-+.e0-9]+)', body.split(key+': {',1)[1].split('}',1)[0])]


def check():
    scene=(P/'Scenes/Camp.unity').read_text()
    prefab=(P/'Prefabs/Cage.prefab').read_text()
    for data in (scene,prefab):
        ids=re.findall(r'^--- !u!\d+ &(\d+)',data,re.M)
        assert len(set(ids))==len(ids)
        components=re.findall(r'component: \{fileID: (\d+)\}',data)
        assert set(components)<=set(ids)
        assert scene.split('  _extraSeats:')[1].split('--- !u!')[0]==data.split('  _extraSeats:')[1].split('--- !u!')[0]
    names={}
    poses={}
    boxes=[]
    for block in re.split(r'^--- !u!',scene,flags=re.M)[1:]:
        kind,ident=block.splitlines()[0].split()[:2]
        if kind=='1':
            names[ident[1:]]=block.split('  m_Name: ')[1].splitlines()[0]
        if kind not in ('4','65'): continue
        owner=block.split('m_GameObject: {fileID: ')[1].split('}')[0]
        if kind=='4':
            poses[owner]=(vector(block,'m_LocalPosition'),2*asin(vector(block,'m_LocalRotation')[1]),vector(block,'m_LocalScale'))
        else:
            if 'm_IsTrigger: 1' in block: continue
            boxes.append((owner,vector(block,'m_Center'),vector(block,'m_Size')))
    seats=[poses[key][0] for key,name in names.items() if name=='Seat' or name.startswith('Crew')]
    assert len(seats)==5
    for i,seat in enumerate(seats):
        assert abs(seat[0])<1.4 and abs(seat[2])<1.4 and 0<seat[1]<2
        assert all(np.linalg.norm(np.subtract(seat,prev))>1 for prev in seats[:i])
    # Reserve room for a hunter plus clearance around every side, including rotated corners.
    cage=next(key for key,name in names.items() if name=='Iron cage')
    (x0,_,z0),yaw,_=poses[cage]
    for owner,(cx,cy,cz),(w,h,d) in boxes:
        if not names[owner].startswith('Crate_'):continue
        (x,_,z),a,(sx,_,sz)=poses[owner]
        dx=cos(yaw)*(x-x0)-sin(yaw)*(z-z0)
        dz=sin(yaw)*(x-x0)+cos(yaw)*(z-z0)
        gap=np.hypot(max(0,abs(dx)-1.8),max(0,abs(dz)-1.77))-np.hypot(w*sx,d*sz)*.5
        assert gap>1.0,(names[owner],gap)
    # Include solid boxes near the camp at ground height, expanded by hunter radius.
    x,z=np.mgrid[-13:14:.1,7:33:.1]
    wall=np.zeros(x.shape,bool)
    for owner,(cx,cy,cz),(w,h,d) in boxes:
        (px,py,pz),a,(sx,sy,sz)=poses[owner]
        if py+sy*(cy-h/2)>1.84 or py+sy*(cy+h/2)<.01: continue
        if abs(px)>20+max(w,d) or abs(pz-20)>20+max(w,d): continue
        u=cos(a)*(x-px)-sin(a)*(z-pz)-cx*sx
        v=sin(a)*(x-px)+cos(a)*(z-pz)-cz*sz
        wall|=(abs(u)<w*sx*.5+.39)&(abs(v)<d*sz*.5+.39)
    queue=deque([(130,130)])
    visited=set()
    while queue:
        i,j=queue.popleft()
        if not (0<=i<x.shape[0] and 0<=j<x.shape[1]) or wall[i,j] or (i,j) in visited: continue
        visited.add((i,j))
        queue.extend(((i+1,j),(i-1,j),(i,j+1),(i,j-1)))
    for point in [(7,19.35),(10.2,22),(7.5,25),(4.6,22),(0,21),(-5,10),(0,14)]:
        assert (round((point[0]+13)*10),round((point[1]-7)*10)) in visited,point
    sites=scene.split('  _returns:')[1].split('  _traps:')[0].count('  - {')
    assert sites>=32
    print(len(seats),'seats,',sites,'sites,',len(visited),'reachable cells, all four approaches open')

if __name__=='__main__':
    check()
