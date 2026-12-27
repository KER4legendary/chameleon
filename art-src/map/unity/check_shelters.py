"""Offline geometry contracts for Camp. Does not simulate Unity or PhysX."""
import re
import numpy as np
from check_world import P, vertices, vector


def check():
    scene=(P/'Scenes/Camp.unity').read_text()
    book=(P/'Configs/PropBook.asset').read_text()
    art={re.search('guid: (.*)',p.read_text())[1]:p.with_suffix('') for p in (P/'Art/Camp').glob('*.asset.meta')}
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
            good+=1
        if not good:failed.append((label,art[mesh[1]].stem))
        total+=1
    assert total==298 and len(points)==85 and not failed,(total,failed)
    cfg=(P/'Configs/Camouflage.asset').read_text()
    for part in ('Shell','Pupil','Lid'):
        guid=re.search('Eye'+part+r': .*guid: (\w+)',cfg)[1]
        assert len(vertices(art[guid]))>=100
    print(total,'targets with a local observation point,',sum(map(len,points.values())),'sockets, 3 eye meshes')


if __name__=='__main__':check()
