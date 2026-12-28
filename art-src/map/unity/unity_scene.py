"""Write editable Unity scenes, not a runtime level generator. No editor import plugin."""
from pathlib import Path
import uuid
import re
from math import sin, cos, radians
import numpy as np
import sunlight
from geometry import V, color

ROOT=Path(__file__).resolve().parents[3]
P=ROOT/'Assets/_Project'
ART=P/'Art/Camp'
MAT=P/'Materials/Camp'
BOOT=(P/'Scenes/Boot.unity').read_text(encoding='utf-8-sig')
HEAD='%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'
assets={}
nodes=[]
groups={}
masks=[]
spawns=[]


def guid(path):
    return uuid.uuid5(uuid.NAMESPACE_URL,'chameleon/camp/'+path.relative_to(ROOT).as_posix()).hex


def meta(path, main=None):
    target=Path(str(path)+'.meta')
    if target.exists():
        return re.search(r'guid: (\w+)',target.read_text())[1]
    ident=guid(path)
    text=f'fileFormatVersion: 2\nguid: {ident}\n'
    if path.is_dir(): text+='folderAsset: yes\n'
    if main: text+=f'NativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: {main}\n'
    elif path.suffix=='.shader': text+='ShaderImporter:\n  externalObjects: {}\n  defaultTextures: []\n  nonModifiableTextures: []\n'
    elif path.suffix=='.cs': text+='MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n'
    else: text+='DefaultImporter:\n  externalObjects: {}\n'
    target.write_text(text)
    return ident


def ref(path,fid,kind=2):
    return f'{{fileID: {fid}, guid: {meta(path,fid)}, type: {kind}}}'


def vec(v):
    x,y,z=v
    return f'{{x: {x:.7g}, y: {z:.7g}, z: {y:.7g}}}'


def local(i):
    return f'{{fileID: {i}}}'


def asset(name,mesh):
    if name in assets: return
    path=ART/(name+'.asset')
    p,n,c,f=mesh.data()
    assert len(p)<65535 and len(p)>0, (name,len(p))
    assert np.isfinite(p).all() and np.isfinite(n).all() and f.max()<len(p)
    if name.startswith('Soil_'):
        c[:,3]=sunlight.shade(p)
    elif not name.startswith(('Meadow_', 'Rut', 'Road gravel', 'KingfisherBrook')):
        sunlight.register(name,p,f)
    low,high=p.min(0),p.max(0)
    bounds='{m_Center: '+vec((low+high)/2)+', m_Extent: '+vec((high-low)/2)+'}'
    # Unity Mesh streams: Float32 position & normal followed by UNorm8 RGBA.
    vertices=np.empty(len(p),dtype=[('p','<3f4'),('n','<3f4'),('color','4u1')])
    vertices['p']=p[:,[0,2,1]]
    vertices['n']=n[:,[0,2,1]]
    vertices['color']=c
    ids=f[:,::-1].astype('<u2')
    channels=[(0,0,3),(12,0,3),(0,0,0),(24,2,4)]+[(0,0,0)]*10
    layout=''.join(f'    - stream: 0\n      offset: {o}\n      format: {fmt}\n      dimension: {dim}\n' for o,fmt,dim in channels)
    path.write_text(HEAD+f"""--- !u!43 &4300000
Mesh:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  serializedVersion: 12
  m_SubMeshes:
  - serializedVersion: 2
    firstByte: 0
    indexCount: {ids.size}
    topology: 0
    baseVertex: 0
    firstVertex: 0
    vertexCount: {len(p)}
    localAABB: {bounds}
  m_Shapes:
    vertices: []
    shapes: []
    channels: []
    fullWeights: []
  m_BindPose: []
  m_BoneNameHashes:
  m_RootBoneNameHash: 0
  m_BonesAABB: []
  m_VariableBoneCountWeights:
    m_Data:
  m_MeshCompression: 0
  m_IsReadable: 1
  m_KeepVertices: 1
  m_KeepIndices: 1
  m_IndexFormat: 0
  m_IndexBuffer: {ids.tobytes().hex()}
  m_VertexData:
    serializedVersion: 3
    m_VertexCount: {len(p)}
    m_Channels:
{layout}    m_DataSize: {vertices.nbytes}
    _typelessdata: {vertices.tobytes().hex()}
  m_LocalAABB: {bounds}
  m_MeshUsageFlags: 0
  m_CookingOptions: 30
  m_BakedConvexCollisionMesh:
  m_BakedTriangleCollisionMesh:
  m_MeshMetrics[0]: 1
  m_MeshMetrics[1]: 1
  m_MeshOptimizationFlags: -1
  m_StreamData:
    serializedVersion: 2
    offset: 0
    size: 0
    path:
""")
    assets[name]=ref(path,4300000)


def material(name,hexcode=None):
    path=MAT/(name+'.mat')
    if not path.exists() or name not in written:
        if hexcode:
            r,g,b=color(hexcode)/255
            surface=f'{{r: {r:.4f}, g: {g:.4f}, b: {b:.4f}, a: 1}}'
            text=(P/'Materials/BootGround.mat').read_text()
            text=re.sub(r'(_BaseColor|_Color): \{[^}]+\}',lambda m:m[1]+': '+surface,text).replace('m_Name: BootGround','m_Name: '+name)
        else:
            shader=meta(P/'Shaders/CampLandscape.shader')
            text=HEAD+f"""--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {shader}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_CustomRenderQueue: -1
  stringTagMap:
    RenderType: Opaque
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs: []
    m_Ints: []
    m_Floats:
    - _Water: {int(name=='Brook')}
    - _Grass: {int(name=='Meadow')}
    - _Wind: {dict(Foliage=1,Canopy=2,Linens=3,Float=4,Flame=5).get(name,0)}
    - _Cull: 2
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
"""
        path.write_text("\n".join(line.rstrip() for line in text.splitlines())+"\n")
        written.add(name)
    return ref(path,2100000)


written=set()
for folder in [ART.parent,ART,MAT,P/'Scripts/Camp']:
    folder.mkdir(exist_ok=True)
    meta(folder)


def template(class_id,start,end):
    return BOOT.split(f'--- !u!{class_id} &{start}\n')[1].split('--- !u!',1)[0].split(end)[0]


def node(group,name,pos=(0,0,0),model=None,angle=0,scale=1,collider=None,mask=None,mat='Paint',shadows=True,
         bake_shadow=True):
    if group not in groups: groups[group]=10000+len(groups)*10
    go=20000+len(nodes)*20
    parts=[]
    if model:
        if group in ('Trees','Forest edge','Understory','Shrubs') and model.startswith(('Oak','Birch','Fir','Hazel')):
            mat='Canopy'
        if name=='Laundry': mat='Linens'
        if name=='Campfire': mat='Flame'
        if name=='Lilies': mat='Float'
        if name=='Cattails' or group=='Wildflowers': mat='Foliage'
        mesh=assets[model]
        if shadows and bake_shadow:
            sunlight.cast(model,pos,angle,scale)
        parts.append((33,template(33,1545761937,'  m_Mesh:')+'  m_Mesh: '+mesh+'\n'))
        renderer=template(23,1545761935,'###')
        renderer=re.sub(r'  - \{fileID: 2100000, guid: [^}]+\}','  - '+material(mat),renderer)
        if not shadows: renderer=renderer.replace('m_CastShadows: 1','m_CastShadows: 0')
        parts.append((23,renderer))
    if collider in ('mesh', 'trunk'):
        collision = assets[model+' trunk'] if collider=='trunk' else mesh
        base=template(65,1545761936,'  serializedVersion: 3').replace('BoxCollider:','MeshCollider:')
        parts.append((64,base+'  serializedVersion: 5\n  m_Convex: 0\n  m_CookingOptions: 30\n  m_Mesh: '+collision+'\n'))
    elif collider:
        for center,size in collider:
            parts.append((65,template(65,1545761936,'  m_Size:')+
                          '  m_Size: '+vec(size)+'\n  m_Center: '+vec(center)+'\n'))
    if mask:
        assert collider
        masks.append(name)
        label,skin,hexcode=mask
        parts.append(script('Camouflage/MaskTarget',f'  _targetId: {300000+len(masks)}\n  _skinMaterial: {material(skin,hexcode)}\n  _displayName: {label}\n'))
    if group=='Spawns': spawns.append(go+1)
    if name=='CampDirector':
        poacher=P/'Prefabs/Poacher.prefab'
        player=P/'Prefabs/Player.prefab'
        parts.append(script('Camp/CampDirector', f"""  _manager: {{fileID: 469952597}}
  _view: {{fileID: 1707069600}}
  _room: {{fileID: 20051}}
  _poacherPrefab: {ref(poacher,1892868082582810135,3)}
  _chameleonVisual: {ref(player,90001,3)}
  _poacherVisual: {ref(poacher,90001,3)}
  _portraitPosition: {{x: -4.2, y: 0.96, z: 17.05}}
  _portraitPitch: 7
  _portraitFov: 49
  _chameleonPosition: {{x: -4.00, y: 0.005, z: 19.03}}
  _chameleonYaw: 144
  _poacherPosition: {{x: -2.61, y: 0, z: 20.92}}
  _poacherYaw: 214
  _starts:
"""+''.join('  - '+local(x)+'\n' for x in spawns)))
    nodes.append((group,name,pos,angle,scale,parts,go))


def script(key,fields):
    ident=meta(P/'Scripts'/(key+'.cs'))
    return (114,f"""MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 1545761934}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {ident}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: Assembly-CSharp::Chameleon.{key.replace('/','.')}
"""+fields)


def entry(go,name,pos,angle,scale,parts,parent=0,children=()):
    components=''.join('  - component: '+local(go+i+1)+'\n' for i in range(len(parts)+1))
    childrefs='\n'+''.join('  - '+local(i)+'\n' for i in children) if children else ' []\n'
    a=radians(-angle/2)
    s=template(1,1545761934,'  m_Component:')
    s=f'--- !u!1 &{go}\n'+s+f"""  m_Component:
{components}  m_Layer: 0
  m_Name: {name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{go+1}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {local(go)}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: {sin(a):.8g}, z: 0, w: {cos(a):.8g}}}
  m_LocalPosition: {vec(pos)}
  m_LocalScale: {vec((scale,)*3)}
  m_ConstrainProportionsScale: 1
  m_Children:{childrefs}  m_Father: {local(parent)}
  m_LocalEulerAnglesHint: {{x: 0, y: {-angle}, z: 0}}
"""
    for i,(tag,body) in enumerate(parts):
        s+=f'--- !u!{tag} &{go+2+i}\n'+body.replace('1545761934',str(go))
    return s


def finish():
    assert len(masks)==len(set(masks))==104 and len(spawns)==6
    import gameplay
    gameplay.routes()
    import expansion
    expansion.add_world()
    import lighting,lodge
    lodge.furnish()
    assert len(masks)==len(set(masks))==108
    lighting.install()
    node('Session','CampDirector')
    nodes[-1][-2].append(script('UI/CaptureHud', '  _events: '+gameplay.config('CaptureEvents')+'\n'))
    expansion.evidence()
    import quarters, landmarks, placement
    quarters.camp()
    quarters.room()
    landmarks.build()
    placement.populate()
    import book
    book.bind()
    assert all(len(o[-2])<=18 for o in nodes)
    assert 20000+20*len(nodes)<49000
    main=BOOT.split('--- !u!1 &1545761934')[0]
    main+=('--- !u!1 &1707069596'+BOOT.split('--- !u!1 &1707069596')[1]).split('--- !u!1660057539')[0]
    main=main.replace('Assembly-CSharp::Chameleon.Core.GameNetworkUI','Assembly-CSharp::Chameleon.Core.GameNetworkUI\n  _sessionTitle: Лагерь браконьера\n  _menuArt: '+ref(P/'Configs/MenuArt.asset',11400000))
    main=main.replace('m_Shadows:\n    m_Type: 0','m_Shadows:\n    m_Type: 2').replace('m_Strength: 1\n','m_Strength: 0.78\n')
    main=main.replace('x: 0.40821794, y: -0.23456973, z: 0.10938166','x: 0.40821794, y: 0.23456973, z: -0.10938166')
    main=main.replace('m_Color: {r: 1, g: 1, b: 1, a: 1}', 'm_Color: {r: 1, g: 0.94, b: 0.8, a: 1}')
    main=main.replace('m_LocalPosition: {x: 0, y: 8, z: -7}','m_LocalPosition: {x: 0, y: 88, z: -99}')
    main=main.replace('x: 0.38268343, y: 0, z: 0, w: 0.92387956','x: 0.34202014, y: 0, z: 0, w: 0.93969262')
    main=main.replace('orthographic: 0','orthographic: 1').replace('orthographic size: 5','orthographic size: 35.6')
    main=main.replace('near clip plane: 0.3','near clip plane: 0.08').replace('ConnectionApproval: 0','ConnectionApproval: 1')
    main=re.sub(r'ProtocolVersion: [0-9]+','ProtocolVersion: 18',main)
    main=main.replace('AutoSpawnPlayerPrefabClientSide: 1','AutoSpawnPlayerPrefabClientSide: 0')
    main=main.replace('m_Fog: 0','m_Fog: 1').replace('m_FogMode: 3','m_FogMode: 1').replace('m_LinearFogStart: 0','m_LinearFogStart: 104')
    main=main.replace('m_FogColor: {r: 0.5, g: 0.5, b: 0.5','m_FogColor: {r: 1, g: 0.86, b: 0.62')
    main=lighting.sky(main)
    for key,go in groups.items():
        main+=entry(go,key,(0,0,0),0,1,[],children=[o[-1]+1 for o in nodes if o[0]==key])
    for key,name,pos,angle,scale,parts,go in nodes:
        if name=='Iron cage':
            main+=gameplay.cage(go,pos,angle,parts,groups[key]+1)
        else:
            body=entry(go,name,pos,angle,scale,parts,groups[key]+1)
            # Ignore Raycast layer keeps invisible traversal barriers out of camera and aim casts.
            if key=='Crossings': body=body.replace('  m_Layer: 0','  m_Layer: 2')
            main+=body
    main+='--- !u!1660057539'+BOOT.split('--- !u!1660057539')[1].replace('  - {fileID: 1545761938}\n','')
    main+=''.join('  - '+local(i+1)+'\n' for i in groups.values())
    scene=P/'Scenes/Camp.unity'
    scene.write_text('\n'.join(line.rstrip() for line in main.splitlines())+'\n',encoding='utf8')
    expansion.scenes()
    print(scene,meta(scene),len(nodes),'objects',len(assets),'meshes',len(masks),'masks')
