"""Offline geometry contracts for Camp. Does not simulate Unity or PhysX."""
import re
import numpy as np
from placement import surface as ground
from check_world import P, vertices, vector


def pose(obj):
    x,y,z,w = vector(obj,'m_LocalRotation')
    a = np.array([[0,-z,y],[z,0,-x],[-y,x,0]])
    return np.array(vector(obj,'m_LocalPosition')), np.eye(3)+2*(w*a+a@a)


def obstacles(scene):
    # Camp solid box colliders in their initial poses. Skip trigger-only targets.
    solids=[]
    for obj in scene.split('--- !u!1 &')[1:]:
        if 'BoxCollider:' not in obj:continue
        origin, rotation = pose(obj)
        scale = np.array(vector(obj,'m_LocalScale'))
        name=re.search('  m_Name: (.*)',obj)[1]
        for col in obj.split('BoxCollider:')[1:]:
            if 'm_IsTrigger: 1' in col.split('--- !u!')[0]:continue
            center = origin + rotation @ (scale*vector(col,'m_Center'))
            half = scale*np.array(vector(col,'m_Size'))*.5
            solids.append((name,center,half,rotation))
    return solids


def check():
    scene=(P/'Scenes/Camp.unity').read_text()
    book=(P/'Configs/PropBook.asset').read_text()
    art={re.search('guid: (.*)',p.read_text())[1]:p.with_suffix('') for p in (P/'Art/Camp').glob('*.asset.meta')}
    cfg=(P/'Configs/Camouflage.asset').read_text()
    near=float(re.search('  NearClip: (.*)',cfg)[1])
    solids=obstacles(scene)
    points={}
    for rule in book.split('  - Name: ')[1:]:
        points[rule.splitlines()[0]]=rule.split('    - Position: ')[1:]
    total=0
    failed=[]
    for obj in scene.split('--- !u!1 &')[1:]:
        if '_targetId:' not in obj:continue
        label=re.search('_displayName: (.*)',obj)[1]
        mesh=re.search(r'm_Mesh: \{fileID: 4300000, guid: (\w+)',obj)
        v=vertices(art[mesh[1]])[:,[0,2,1]]
        scale=vector(obj,'m_LocalScale')[0]
        name=re.search('  m_Name: (.*)',obj)[1]
        origin, rotation = pose(obj)
        nearby=[entry for entry in solids if entry[0]!=name and np.linalg.norm(entry[1]-origin) < 4+np.linalg.norm(entry[2])]
        blocked=[]
        good=0
        for row in points[label]:
            def value(k):return float(re.search(k+': (.*)',row)[1])
            p=np.array(vector('p: '+row,'p'))
            axis=np.array(vector(row,'Direction'))
            r=np.clip(value('Radius')*scale,.028,.135)
            assert abs(np.linalg.norm(axis)-1)<.01 and 0<value('Turn')<=180 and value('Spacing')>=2*value('Radius')
            d=v-p
            depth=d@axis
            use=np.linalg.norm(d-np.outer(depth,axis),axis=1)<value('Spacing')
            if value('Style')!=2:use&=depth<=max(.21,value('Extension')*2)
            surface=p+axis*depth[use].max() if use.any() else v[np.argmin(np.linalg.norm(d,axis=1))]
            center=surface*scale+axis*r
            if center[1] < r or center[1] > value('HeightLimit'):continue
            if np.linalg.norm(v*scale-center,axis=1).min()>max(4*r,.35):continue
            world=origin+rotation@center
            half=max(1.08*r+max(r,value('Spacing')*scale*.5),near*2.4)
            extent=np.array([half,max(1.1*r,near*1.35),half])
            y,_=ground(world[0],world[2])
            if world[1]-extent[1] < y:
                blocked.append('terrain')
                continue
            # Conservative test of the eye volume against the local axes of both boxes.
            for other,pos,e,rot in nearby:
                d=world-pos
                if (abs(rot.T@d)<e+abs(rot.T)@extent).all() and (abs(d)<extent+abs(rot)@e).all():
                    blocked.append(other)
                    break
            else:
                good+=1
        if not good:failed.append((name,label,blocked))
        total+=1
    assert total==298 and len(points)==85 and not failed,(total,failed)
    for part in ('Shell','Pupil','Lid'):
        guid=re.search('Eye'+part+r': .*guid: (\w+)',cfg)[1]
        assert len(vertices(art[guid]))>=100
    print(total,'targets with a local observation point,',sum(map(len,points.values())),'sockets, 3 eye meshes')


if __name__=='__main__':check()
