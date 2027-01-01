"""Verify the shipped Camp scene without the editor. Distances are in metres, Z is up here."""
from functools import lru_cache
import math
import re
import wave
import numpy as np
from check_routes import vector
from placement import surface, SOLID_PROPS
from unity_scene import P


def xyz(body,key):
    return np.asarray(vector(body,key))[[0,2,1]]


def field(scene,key):
    return scene.split('  '+key+':')[1].split('--- !u!')[0].split('\n  _')[0]


@lru_cache(None)
def vertices(path):
    # Position, normal and RGBA8 in the Mesh stream emitted by unity_scene.asset.
    text=path.read_text()
    raw=bytes.fromhex(re.search('_typelessdata: (.*)',text)[1])
    v=np.frombuffer(raw,'<f4').reshape(-1,7)[:,[0,2,1]]
    assert np.isfinite(v).all(),path
    return v


def approaches(solids, starts, radius, body):
    # Terrain samples at 1/3 m, one role-specific clearance test per cell.
    # This is an offline smoke test. Unity's Check walkable routes also bakes the full mesh colliders.
    from collections import deque
    from sites import SITES
    tiles=np.zeros((433,433))
    for i in range(4):
        for j in range(4):
            path=P/'Art/Camp'/f'Soil_{i}{j}.asset'
            samples=vertices(path).reshape(109,109,3)
            tiles[i*108:i*108+109,j*108:j*108+109]=samples[:,:,2].T
    floor=tiles[72:361,72:361].copy()
    x,y=np.mgrid[-144:145,-144:145]/3
    # Prefer the stairs and the deck over the space beneath them at the lookout.
    ramp=(abs(x+11)<=.68)&(y>=-2.31)&(y<2.11)
    floor[ramp]=(y[ramp]+2.3)*(3/4.41)
    floor[(abs(x+11)<=2.19)&(abs(y-4)<1.9)]=3
    floor[(abs(x+30)<.92)&(abs(y+14.01)<2.985)]=.094
    # Open leaf is parallel to the left jamb. Walk from the campfire to the rug via the porch.
    porch=(abs(x)<1.02)&(y>=21.67)&(y<23.66)
    floor[porch]=np.clip(.1+np.floor((y[porch]-21.67)*2)*.1,.1,.3)
    floor[(abs(x)<2.57)&(y>=23.66)&(y<28.76)]=.30
    blocked=np.zeros_like(floor,bool)
    for name,p,e,r in solids:
        if name=='Cabin Door':
            p=np.array([-.91,23.65+.91,1.47])
            e=np.array([.102,.91,1.16])
        area=(abs(x-p[0])<sum(e[:2])+.5)&(abs(y-p[1])<sum(e[:2])+.5)
        height=floor[area]
        dx,dy=x[area]-p[0],y[area]-p[1]
        a=np.maximum(abs(dx*r[0,0]+dy*r[1,0])-e[0],0)
        b=np.maximum(abs(dx*r[0,1]+dy*r[1,1])-e[1],0)
        blocked[area]|=(a*a+b*b<radius**2)&(p[2]+e[2]>height+.29)&(p[2]-e[2]<height+body)
    def cell(a,b):
        return round(a*3+144),round(b*3+144)
    queue=deque([cell(0,20)])
    reached=set(queue)
    while queue:
        i,j=queue.popleft()
        for u,v in [(i-1,j),(i+1,j),(i,j-1),(i,j+1)]:
            if not (0<=u<len(x) and 0<=v<len(y)) or (u,v) in reached or blocked[u,v]:continue
            if abs(floor[i,j]-floor[u,v])>.334:continue
            reached.add((u,v))
            queue.append((u,v))
    goals=dict(SITES, Lookout=(-11,3), Pier=(-30,-16), Stair=(-11,-2.67),
               Rope=(-12.24,1.54), Landing=(-9.64,-3.72))
    goals.update(Porch=(0,23), Rug=(.16,26.254), CageS=(7,19.35), CageN=(7.5,25),
                 CageW=(4.6,22), CageE=(10.2,22))
    goals.update(starts)
    for name,(u,v) in goals.items():
        assert cell(u,v) in reached,('unreachable',name)
    line=[cell(32,j/3) for j in range(-6,31)]
    assert all(c in reached for c in line) and all(abs(floor[a]-floor[b])<=.334 for a,b in zip(line,line[1:])), 'mine'
    print('Radius',radius,len(reached),'reachable cells, landmarks, all phone approaches, spawns, cabin, cage, pier, stairs and ropes clear')


def check():
    scene=(P/'Scenes/Camp.unity').read_text()
    art={re.search('guid: (.*)',p.read_text())[1]:p.with_suffix('') for p in (P/'Art/Camp').glob('*.asset.meta')}
    ids=set(re.findall(r'^--- !u!\d+ &(\d+)',scene,re.M))
    assert set(re.findall(r'\{fileID: (-?\d+)\}',scene)) <= ids|{'0'}
    assert 'ProtocolVersion: 19' in scene
    assert scene.count('m_Name: CanvasTent') == scene.count('m_Name: Tent lantern') == 2
    assert 'm_Name: Police phone' in scene and all(name not in scene for name in
        ('CanvasTent3','Tent lantern 3','Police mailbox','Police ring','Golden bait','_lure:','_zone:','_mail:'))
    for key,name in [('_photoBody','Field camera'),('_flash','Shutter flash'),
                     ('_glove','Hunter glove'),('_sleeve','Hunter sleeve'),('_handNet','Hunter hand net')]:
        guid=re.search(key+r': \{fileID: 4300000, guid: (\w+),',scene)[1]
        assert art[guid].stem==name and art[guid].is_file(),name
    assert np.ptp(vertices(P/'Art/Camp/Field camera.asset')[:,0]) > .76
    def audio_guid(name):
        path=P/'Audio'/name
        if path.suffix=='.wav':
            with wave.open(str(path),'rb') as clip:
                assert clip.getnchannels()==1 and clip.getframerate()==24000 and clip.getnframes()>0,name
        else:
            assert path.read_bytes()[:4]==b'OggS'
        return re.search('guid: (.*)',path.with_suffix(path.suffix+'.meta').read_text())[1]
    for key,name in dict(_birds='ForestBirds.ogg',_fire='Fireplace.ogg',_water='MineDrops.ogg',
                         _music='Grove.ogg',_twitch='Twitch.wav',_jump='Jump.wav',_landing='Landing.wav',
                         _splash='Splash.wav',_netSwipe='NetSwipe.wav').items():
        assert audio_guid(name) in field(scene,key),name
    for key,names in [('_steps',['Steps','StepDirt','StepLeaves','StepTrail']),
                      ('_cues',['Shutter','Key','Siren','Safe','CabinHinge','NetSnap'])]:
        assert re.findall(r'guid: ([a-f0-9]{32})',field(scene,key))==[audio_guid(n+'.wav') for n in names],key
    assert '_recorder:' not in scene and 'm_Name: Recorder' not in scene
    for key,count in dict(_bits=10,_lamps=7,_spots=50,_returns=76,_traps=7,_sites=8,
                          _fixtures=6,_lights=2,_hands=2,_evidenceSpots=10).items():
        assert field(scene,key).count('  - {')==count,key
    assert '_book:' not in scene and '_rule:' not in scene and '_sounds:' not in scene
    solids=[]
    starts={'Practice':(-4,19.03), 'Photo target':(-1.64,21.58)}
    spots={}
    transforms={}
    collision_meshes=[]
    props={}
    masks={}
    for obj in scene.split('--- !u!1 &')[1:]:
        if 'm_LocalPosition:' not in obj:continue
        name=obj.split('  m_Name: ')[1].splitlines()[0]
        transforms[re.search(r'--- !u!4 &(\d+)',obj)[1]]=name
        angle=-2*math.asin(vector(obj,'m_LocalRotation')[1])
        s=vector(obj,'m_LocalScale')[0]
        p=xyz(obj,'m_LocalPosition')
        c,t=math.cos(angle),math.sin(angle)
        rot=np.array([[c,-t,0],[t,c,0],[0,0,1]])
        for block in obj.split('BoxCollider:')[1:]:
            if 'm_IsTrigger: 1' in block.split('--- !u!')[0]:continue
            solids.append((name,p+s*rot@xyz(block,'m_Center'),xyz(block,'m_Size')*.5*s,rot))
        if name.startswith('Spot '):
            # Leave space for the phone and check a position within reach in front of its keypad.
            spots[name]=(p,rot)
        if name.startswith('Chameleon_') or name=='Poacher':
            starts[name]=p[:2]
        if name.startswith(('cover_tree_', 'Sapling_', 'cover_barrel_', 'cover_stump_', 'Crate_')) or name in ('OldOak','Tool shelter','Moored skiff'):
            assert 'm_IsTrigger: 0' in obj,name
        if 'MeshCollider:' in obj and name.startswith(('cover_', 'Sapling_', 'Prop ', 'OldOak', 'Moored skiff')):
            source=obj.split('MeshCollider:')[1]
            path=art[re.search(r'm_Mesh: .*guid: (\w+)',source)[1]]
            v=vertices(path)*s
            if name.startswith(('cover_tree_', 'Sapling_', 'OldOak')):
                render=art[re.search(r'm_Mesh: .*guid: (\w+)',obj)[1]]
                assert path.stem==render.stem+' trunk' and np.array_equal(vertices(render)[:len(v)],vertices(path))
            center=(v.min(0)+v.max(0))*.5
            collision_meshes.append((name,p+rot@center,np.ptp(v,axis=0)*.5,rot))
        if 'MeshCollider:' in obj and name.startswith(('cover_log','cover_rock')):
            mesh=re.search(r'm_Mesh: \{fileID: 4300000, guid: (\w+)',obj)
            v=vertices(art[mesh[1]])*s
            center=(v.min(0)+v.max(0))*.5
            solids.append((name,p+rot@center,np.ptp(v,axis=0)*.5,rot))
        if '_targetId:' in obj:
            target=int(re.search(r'_targetId: (\d+)',obj)[1])
            label=re.search('_displayName: (.*)',obj)[1]
            assert target > 0 and target not in masks and label,name
            assert not name.startswith(('Safe','Police','Iron cage','Clue','Trap','Recorder','Chameleon','Poacher')),name
            masks[target]=label
        if not name.startswith('Prop ') and name not in ('Cattails','ShoreBoulders'):continue
        mesh=re.search(r'm_Mesh: \{fileID: 4300000, guid: (\w+)',obj)
        local=vertices(art[mesh[1]])*s
        v=local@rot.T+p
        if not name.startswith('Prop '):
            assert not ((abs(v[:,0]+30)<.95)&(abs(v[:,1]+13.81)<3.15)).any(),name
            continue
        assert '_targetId:' in obj,name
        assert ('m_IsTrigger: 0' in obj)==(name.split()[1] in SOLID_PROPS),name
        ref=obj.rsplit('--- !u!114 &',1)[1].splitlines()[0]
        props[ref]=(name,p,v.min(0),v.max(0),np.linalg.norm(local[:,:2],axis=1).max(),v)
    assert sorted(masks)==list(range(300001,300001+len(masks)))
    labels=set(masks.values())
    assert len(props)==len(masks)-108 and len(labels)==85

    # Check every permitted permutation by reserving the largest rotated/scaled footprint at every slot.
    reserved={}
    groups=field(scene,'_groups').split('  - Items:')[1:]
    for group in groups:
        refs=re.findall(r'fileID: (\d+)',group)
        normals=group.split('    Normals:')[1].split('    - ')[1:]
        assert len(refs)==len(normals)
        radius=1.07*max(props[i][4] for i in refs)
        for ref,normal in zip(refs,normals):
            name,p,*_=props[ref]
            z,n=surface(*p[:2])
            assert abs(z-p[2])<.001 and np.allclose(n,xyz('n: '+normal,'n'),atol=.0002),name
            assert ref not in reserved
            reserved[ref]=radius
    assert len(masks)==298 and len(groups)==13 and len(reserved)==84
    seen=[]
    for ref,(name,p,lo,hi,r,v) in props.items():
        for other,pos,a,b,d,key in seen:
            if key in reserved or ref in reserved:
                assert np.linalg.norm((pos-p)[:2])>reserved.get(ref,r)+reserved.get(key,d),(name,other)
            else:
                assert not (np.minimum(hi,b)-np.maximum(lo,a)>.022).all(),(name,other)
        seen.append((name,p,lo,hi,r,ref))
        for other,o,e,rot in solids:
            if name==other or np.linalg.norm(o-p)>10:continue
            if ref in reserved:
                d=np.maximum(abs((p-o)@rot)-e,0)
                assert d[2]>.93 or np.linalg.norm(d[:2])>reserved[ref],(name,other)
            else:
                assert (abs((v-o)@rot)<e-.017).all(axis=1).sum()<=4,(name,other)
    for key in ['_returns','_spots']:
        for j,point in enumerate(field(scene,key).split('  - ')[1:]):
            p=xyz('point: '+point,'point')
            for name,o,e,rot in solids:
                assert not (abs((p-o)@rot)<e+.4).all(),(key,j,name)
            for name,pos,a,b,r,ref in seen:
                if ref in reserved:
                    assert np.linalg.norm((pos-p)[:2])>reserved[ref]+.4,(key,j,name)
                else:
                    assert not ((p+.44>a).all() and (p-.44<b).all()),(key,j,name)
    # From a chameleon's chest, a table can block the bottom of a target.
    # Check that a ray to the upper near edge of each elevated trigger is clear at a real approach.
    probes={'Kettle':(1.45,27.086,.68), 'Lamp':(.31,26.692,.68), 'Quilt':(-.562,25.375,.68),
            'Mug':(-.437,26.588,.68), 'Smoker':(-25.152,11.115,.64),
            'Honey':(-26.306,12.033,.38), 'Tools':(22.445,-5.085,.38)}
    for key,origin in probes.items():
        name,p,lo,hi,_,_=next(obj for obj in seen if obj[0].split()[1]==key and np.linalg.norm(obj[1]-origin)<3)
        origin=np.asarray(origin)
        dest=np.clip(origin,lo,hi)
        dest[2]=hi[2]
        assert np.linalg.norm(dest-origin)<1.5,name
        for other,pos,e,rot in solids:
            if np.linalg.norm(pos-origin)>8:continue
            base=(origin-pos)@rot
            ray=(dest-origin)@rot+1e-10
            a,b=(-e-base)/ray,(e-base)/ray
            assert max(0,np.minimum(a,b).max())>=min(1,np.maximum(a,b).min()),(name,other)
    assert len(starts)==8 and len(spots)==10
    for key,name in dict(_safe='Safe',_phone='Police phone',_clue='Clue board',
                         _campfire='Campfire',_mine='Mine').items():
        assert transforms[re.search(r'fileID: (\d+)',field(scene,key))[1]]==name,key
    assert {transforms[i] for i in re.findall(r'fileID: (\d+)',field(scene,'_evidenceSpots'))}==set(spots)
    routes=[v for v in solids if not v[0].startswith(('cover_log','cover_rock'))]+collision_meshes
    # Reserve the largest of the three colliders at every potential site at once.
    # This is stricter than a round, which only places one of each object.
    moving={'Safe','Clue board','Police phone'}
    items=[s for s in routes if s[0] in moving]
    assert {s[0] for s in items}==moving
    routes=[s for s in routes if s[0] not in moving]
    size=np.max([2*s[2] for s in items],axis=0)
    for name,(place,rotation) in spots.items():
        assert all(np.linalg.norm((place-p)[:2])>8 for key,(p,_) in spots.items() if key != name),name
        center=place+np.array((0,0,size[2]*.5))
        approach=place-rotation[:,1]*1.4
        starts[name]=approach[:2]
        origin=approach.copy()
        origin[2]=surface(*approach[:2])[0]+.38
        for other,pos,e,rot in routes:
            if np.linalg.norm(pos-center)>np.linalg.norm(e)+3:continue
            local=(center-pos)@rot
            overlap=(abs(local)<e+abs(rot.T@rotation)@(size*.5)).all()
            assert not overlap or (abs((center-pos)@rotation)>=size*.5+abs(rotation.T@rot)@e).any(),(name,other)
            # Same chest-height visibility ray as RoundDirector.Reach.
            base=(origin-pos)@rot
            ray=(place+[0,0,.38]-origin)@rot+1e-10
            a,b=(-e-base)/ray,(e-base)/ray
            assert max(0,np.minimum(a,b).max())>=min(1,np.maximum(a,b).min()),(name,other,'blocked call')
        routes.append((name,center,size*.5,rotation))
    for role in ('Player','Poacher'):
        motor=(P/('Prefabs/'+role+'.prefab')).read_text().split('CharacterController:')[1]
        radius,body=[float(re.search('m_'+k+': (.*)',motor)[1]) for k in ('Radius','Height')]
        approaches(routes,starts,radius,body)
    print(len(labels),'forms,',len(masks),'targets,',len(groups),'groups,',len(reserved),'slots, returns and flies clear')


if __name__=='__main__':
    check()
