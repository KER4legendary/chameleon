"""Only these hand picked groups can shuffle. Slot clearance uses the largest item in a group."""
import math
from random import Random
import numpy as np
from collection import model, NAMES
from land import height, road_dist, free, bank, ravine, place
from sites import SITES
from expansion import EVIDENCE_SPOTS
import unity_scene as u

# Fixed, bulky floor props must stop the motor and camera. Keep foliage, small
# items and soft bedding as picking triggers. Shuffled slots already reserve the largest footprint.
SOLID_PROPS = {'Seat', 'Chair', 'Crate', 'Basket', 'Drum', 'Cart', 'Hive', 'Tank', 'Milk',
               'Dummy', 'Grain', 'Straw', 'Potatoes', 'Firewood', 'Pot', 'Bucket', 'Pack', 'Case',
               'Box', 'Battery', 'Pallet', 'Tyre', 'Fuel', 'Jack', 'Traffic', 'Produce', 'Can',
               'Tools', 'Pail', 'Coil', 'Smoker', 'Lantern'}
MESH_PROPS = {'Tyre', 'Drum', 'Chair', 'Seat', 'Cart', 'Tank', 'Jack', 'Traffic', 'Tools', 'Pail', 'Coil', 'Smoker', 'Lantern'}
normals={}
groups=[]
used=set()
footprints=[]
random=Random(76551)


def surface(x,y):
    # Follow the same diagonal as geometry.strips in the 1/3 m terrain lattice.
    i,j=math.floor(3*x),math.floor(3*y)
    a,b=3*x-i,3*y-j
    if a+b==0:return height(x,y),(0,0,1)
    z0=height(i/3,j/3)
    z1=height((i+1)/3,(j+1)/3)
    if a>b:
        cut=height((i+1)/3,j/3)
        dx,dy=cut-z0,z1-cut
    else:
        cut=height(i/3,(j+1)/3)
        dx,dy=z1-cut,cut-z0
    return z0+dx*a+dy*b,(-3*dx,-3*dy,1)


def item(key,x,y,scale=1,yaw=0,z=None,variable=False):
    mesh=model(key)
    name='Prop '+key
    u.asset(name,mesh)
    p=mesh.data()[0]
    lo,hi=p.min(0),p.max(0)
    mat='Float' if key=='Lily' else 'Foliage' if key in ['Bloom','Reed','Fern'] else 'Paint'
    label=NAMES[key]
    used.add(key)
    if z is None:z,normal=surface(x,y)
    place('Round props' if variable else 'Collectibles',name+' '+str(len(u.masks)+1),x,y,name,yaw,scale,
          'mesh' if key in MESH_PROPS else [((lo+hi)*.5,np.maximum(hi-lo,.09))],(label,'OakWood','a86638'),z=z,mat=mat,bake_shadow=False)
    parts=u.nodes[-1][-2]
    if key not in SOLID_PROPS:
        parts[2]=(65,parts[2][1].replace('m_IsTrigger: 0','m_IsTrigger: 1'))
    footprints.append((x,y,scale*max(np.linalg.norm(p[:,:2],axis=1))))
    ref=u.local(u.nodes[-1][-1]+1+len(parts))
    if variable:normals[ref]=u.vec(normal)
    return ref


def group(x,y,keys,inner,outer):
    keys=keys.split()
    scales=[min(1,.795/np.ptp(model(k).data()[0],axis=0).max()) for k in keys]
    bound=1.09*max(np.linalg.norm(model(k).data()[0][:,:2],axis=1).max()*s for k,s in zip(keys,scales))
    ids=[]
    for key,s in zip(keys,scales):
        for attempt in range(3000):
            a=random.random()*math.tau
            r=random.uniform(inner,outer)
            px,py=round(x+r*math.cos(a),3),round(y+r*math.sin(a),3)
            if not safe(px,py,bound):continue
            ids.append(item(key,px,py,s,random.randrange(360),variable=True))
            footprints[-1]=(px,py,bound)
            break
        else: raise ValueError(('no free slot',x,y,key))
    groups.append(ids)


def safe(x,y,r):
    if max(abs(x),abs(y))>47 or not free(x,y,r+.38) or road_dist(x,y)<2.33+r:return False
    if bank(x,y)<1.86+r or ravine(x,y)[0]<3.32+r:return False
    if any(math.hypot(x-a,y-b)<r+d+.16 for a,b,d in footprints):return False
    if math.hypot(x-round(x/6)*6,y-round(y/6)*6)<1.1+r:return False
    if any(math.hypot(x-a,y-b)<r+2.9 for _,a,b,_ in EVIDENCE_SPOTS):return False
    if abs(x)<4+r and 14-r<y<30+r or 3.4-r<x<11.4+r and 18.4-r<y<26+r:return False
    if any(math.hypot(x-a,y-b)<r+3.26 for a,b in SITES.values()):return False
    if abs(x-32)<4 and -4<y<12 or abs(x+11)<2.6 and -6<y<6:return False
    if abs(x+30)<2 and -18<y<-10:return False
    if any(abs(height(x+dx,y+dy)-height(x,y))>.062 for dx,dy in [(r,0),(-r,0),(0,r),(0,-r)]):return False
    for g,name,(px,py,z),angle,scale,parts,go in u.nodes:
        if g=='Canvas' and math.hypot(x-px,y-py)<3.15+r:return False
        if name.startswith('Crate_') and math.hypot(x-px,y-py)<1.15+r:return False
        if g in ('Passages','Spawns','Traps','Evidence spots') and math.hypot(x-px,y-py)<1.95+r:return False
    return True


def populate():
    for key,x,y,s,z in [
        ('Kettle',2.084,26.047,.596,1.218),('Pan',1.948,26.435,.47,1.218),
        ('Boot',-1.144,24.345,.724,.3),('Pillow',-1.875,26.811,.69,1.04),
        ('Radio',.748,28.18,.543,1.47),('Lamp',-.941,26.692,.661,1.121),
        ('Toy',1.359,28.14,.596,2.833),('Quilt',-1.812,25.375,.624,.956),
        ('Planter',2.12,27.464,.515,1.218),('Mug',-.719,27.814,.442,1.205),
        ('Axe',12.867,17.392,.758,1.27),('Bucket',10.162,17.022,.98,None),
        ('Hammer',11.406,17.398,.72,1.27),('Tools',11.804,15.292,.863,None),
        ('Coil',10.072,18.041,.823,None),('Jack',13.218,16.133,1,None),
        ('Pot',-1.75,16.909,1,None),('Mug',1.18,16.113,.712,None),
        ('Seat',2.159,16.26,1,None),('Potatoes',3.65,17.272,1,None),
        ('Firewood',-3.417,15.821,1,None),('Flask',-1.804,14.694,1,None),
        ('Chair',-3.136,17.795,1,None),('Crate',3.72,15.69,.83,None),
        ('Tin',-1.2,16.504,.93,None),('Milk',-4.882,22.891,1,None),
        ('Basket',-4.883,21.951,1,None),('Drum',-3.89,21.992,.884,None),
        ('Dummy',-2.685,29.859,.805,None),('Grain',2.353,30.763,.872,None),
        ('Can',2.163,31.36,.651,None),('Greens',.537,30.077,.574,None),
        ('Straw',1.794,34.07,1,None),('Produce',-1.633,30.059,.846,None),
        ('Cart',31.12,3.027,.894,-1.56),('Helmet',32.94,5.034,.945,-1.56),
        ('Torch',33.031,2.437,1,-1.56),('Box',31.086,5.364,.674,-1.56),
        ('Hive',-25.525,8.925,.8,0),('Smoker',-26.39,11.115,1,.918),
        ('Honey',-27,10.994,1,.918),('Sawdust',21.321,-8.509,1,0),
        ('Axe',20.46,-5.87,.86,.959),('Tools',21.561,-5.966,.674,.959),
        ('Pail',-30.65,-15.235,.82,.10),('Net',-29.459,-13.21,.744,.10),
        ('Float',-30.48,-12.226,.784,.10),('Basket',-28.843,-9.865,1,0),
        ('Chair',-31.314,-10.475,.82,0),('Fuel',-1.21,-33.145,.89,0),
        ('Tyre',.471,-32.757,1,0),('Tank',-.754,-32.262,1,0),
        ('Battery',1.211,-32.047,1,0),('Traffic',2.067,-32.912,1,0),
        ('Pallet',-.417,-30.912,.924,0),('Drum',2.417,-29.159,.981,0),
        ('Pack',-12.323,4.729,.93,3),('Lantern',-9.413,3.313,.944,3),
        ('Case',-12.363,3.31,.739,3)]:
        item(key,x,y,s,z=z)
    for i in range(4):
        item('Pumpkin',-1.5+i*.032,30.992+i*.694,.872,z=.165)
        item('Cabbage',-.019,30.995+i*.694,.685,z=.163)
    for x,y in [(-31.84,-17.451),(-27.492,-15.8),(-34.81,-20.3),(-27.768,-22.356),(-26.94,-19.307)]:
        item('Lily',x,y,.77,z=-.317)
    for x,y in [(-36.36,-16.22),(-24.13,-14.92),(-32.68,-27.486),(-22.84,-21.145)]:
        item('Reed',x,y)
    for x,y in [(-19,16),(6,6),(13,-20)]:
        group(x,y,'Case Pack Lantern Fuel Crate Bedroll Tin Bucket',3.85,5.85)
    for x,y,keys in [
        (0,32,'Pumpkin Grain Can Produce Cabbage Greens'),
        (32,4,'Helmet Crate Torch Hammer Cart Traffic'),
        (-27,10,'Honey Hive Smoker Basket Box Milk'),
        (21,-7,'Sawdust Axe Firewood Tools Pallet Hammer'),
        (-30,-9.6,'Net Pail Float Basket Seat Chair'),
        (0,-31,'Tyre Battery Fuel Coil Jack Drum'),
        (-29,-2,'Cep Amanita Bloom Fern Cone Leaves'),
        (-11,4,'Toy Pack Box Lantern Firewood Case'),
        (12,18,'Hammer Tools Tank Jack Axe Coil'),
        (-35,32,'Leaves Knoll Twigs Cone Cep Fern')]:
        group(x,y,keys,3.86,6.45)
    # Permanent satellite clusters give every player predictable ability sources.
    for x,y in [(-30,-2),(-39,27),(-14,-16),(9,-24),(36,-9)]:
        for key in ['Driftwood','Leaves','Cep','Amanita','Fern','Bloom']:
            for i in range(450):
                px,py=x+random.uniform(-4,4),y+random.uniform(-4,4)
                if safe(px,py,.55):
                    item(key,px,py,.84,random.randrange(360))
                    break
    assert used==set(NAMES),set(NAMES)-used
    assert len(u.masks)<=300 and len(u.masks)-len(groups)>=250,len(u.masks)
    print(len(groups),'groups',sum(map(len,groups)),'variable slots',len(u.masks),'total')


def fields():
    fields='  _groups:\n'
    for group in groups:
        fields+='  - Items:\n'+''.join('    - '+v+'\n' for v in group)
        fields+='    Normals:\n'+''.join('    - '+normals[v]+'\n' for v in group)
    return fields
