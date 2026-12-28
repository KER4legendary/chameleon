"""Foliage silhouettes, the forest edge and small ground details."""
from geometry import Mesh, turn, pick, rand, rng, tint, cos, sin, tau, pi, hypot, V
from land import place, free, height, road_dist, road, bank, creek, ravine, gully, RAVINE_RAILS
from unity_scene import asset

BARK='77462c'
BIRCH='efe3be'
LEAF=['739528','618735','779831','809d2e']
ROCK=['94857b','806e69','a0998b','a18e78','81766d']


def lobes(m,p,r,c,detail=1):
    m.ball(p,(r,r,r*.91),c,11,rough=.068)
    for i in range(7):
        a=i*tau/7
        u=r*rand(.49,.67)
        pos=V(p)+[cos(a)*r*.69,sin(a)*r*.69,rand(-.28,.34)*r]
        m.ball(pos,(u,u,.96*u),tint(c,rand(.91,1.14)),9,rough=.08)
    for i in range(4 if detail else 1):
        a=i*tau/4+.5
        pos=V(p)+[cos(a)*r*.4,sin(a)*r*.4,.66*r]
        m.ball(pos,r*rand(.46,.64),tint(c,1.13),9,rough=.066)


def tree(kind,index):
    m=Mesh()
    birch=kind=='Birch'
    r=.32 if birch else .49
    h=rand(3.2,4.4)
    if kind=='OldOak': r,h=1.36,5.25
    r*=1+.09*sin(index*3.6)
    wood=BIRCH if birch else BARK
    m.profile((0,0,0),[(-.5,r*1.58),(.12,r*1.48),(.47,r*1.12),(h*.6,r*.81),(h,r*.62)],wood)
    for i in range(6):
        a=tau*i/6+rand(-.25,.25)
        m.beam((cos(a)*r*.64,sin(a)*r*.64,1.12),(cos(a)*r*2.35,sin(a)*r*2.35,-.11),r*.54,wood,.095,6)
    for i in range(3):
        a=i*1.1+index
        m.ball((r*1.26*cos(a),r*1.26*sin(a),.16),(.38*r,.67*r,.23),'628637',7,turn(a),.13)
    if index%2==0:
        m.beam((0,0,h*.45),(.95,.11,h*.61),.106,BARK,.036)
        m.beam((.61,.07,h*.55),(.78,-.2,h*.67),.046,BARK,.012)
    if kind=='Fir':
        for j,(z,radius) in enumerate([(1.35,2.38),(2.93,2.02),(4.33,1.56),(5.63,1.14)]):
            m.profile((0,0,z),[(0,.68*radius),(.25,radius),(.43,.98*radius),
                (1.55,radius*.53),(2.76,.11),(2.87,.045)],['28553e','316b4d','437d54','599156'][j],
                25,turn(j*.59),ripple=.25)
        return m
    if birch:
        for i in range(6):
            a=rand(0,tau)
            z=.43+i*.51
            m.ball((.265*cos(a),.265*sin(a),z),(.057,.2,rand(.045,.109)),'504138',7,turn(a))
    c='a0b933' if birch else LEAF[index%4]
    size=1.84 if birch else rand(2.18,2.65)
    if kind=='OldOak': size=3.78
    for i in range(4):
        a=i*pi/2+.63*index
        u=size*.73
        b=(cos(a)*u,sin(a)*u,h+.25*rand(-1,1))
        m.beam((0,0,h*.53),b,r*.62,wood,r*.38)
        m.ball(b,(size*.69,size*.68,size*.69),tint(c,rand(.81,1.06)),9,rough=.09)
    lobes(m,(0,0,h+size*.51),size,c)
    if kind=='OldOak':
        m.ball((.18,-1.15,2.03),(.79,.24,1.46),'452818',12)
        m.ball((.18,-1.29,2.02),(.65,.19,1.23),'241817',12)
        for i in range(3):
            m.ball((-1.15,-.54,1.68+.54*i),(.49,.48,.21),'d28937')
    return m


from sites import building

def trunk(name, model):
    # The trunk and six tapered roots are the first seven pieces of every tree.
    # Preserve the vertex colours and the lean applied to each specific variant.
    solid = Mesh()
    solid.parts = model.parts[:7]
    asset(name + ' trunk', solid)
    asset(name, model)


def flora():
    for k,n in [('Birch',3),('Oak',5),('Fir',1)]:
        for j in range(n):
            tree_mesh=tree(k,j)
            for p,n,c,f in tree_mesh.parts:
                p[:,0]+=p[:,2]*.046*sin(j+1)
            trunk(k+str(j),tree_mesh)
    for i in range(5):
        b=Mesh()
        b.beam((0,0,-.17),(0,0,.7),.12,BARK)
        lobes(b,(0,0,.8),1.01,LEAF[i%4])
        asset('Hazel'+str(i),b)
    trunk('OldOak',tree('OldOak',2))
    place('West','OldOak',-38.5,6.5,'OldOak',angle=31,collider='trunk',r=1.75)
    birches=[(-39,34),(-36,39),(-33,30),(-28,26),(-27,37),(-22,31),(-21,22),(-39,22)]
    firs=[(-14,45),(21,42),(42,18),(48,12),(-46,-26),(-36,-47)]
    oaks=[(-47,45),(-33,46),(-46,26),(-15,13),(-4,45),(8,39),(25,47),(46,37),
          (-48,9),(-24,4),(27,3),(46,-1),(-45,-12),(-16,-14),(3,-23),(38,-15),
          (47,-28),(-47,-40),(-22,-39),(-4,-46),(10,-48)]
    for i,(x,y) in enumerate(birches+firs+oaks):
        kind='Birch' if i<8 else 'Fir' if i<14 else 'Oak'
        k=i%3 if i<8 else 0 if i<14 else i%5
        place('Trees',f'cover_tree_{i+1:02}',x,y,kind+str(k),rand(-180,180),rand(.86,1.14),
              'trunk',('Берёза' if i<8 else 'Ель' if i<14 else 'Дерево',
              'BirchBark' if i<8 else 'Bark',BIRCH if i<8 else BARK),r=2)
    bushes=[(-8.9,13),(-49,37),(-41,46),(-24,44),(-19,34),(-29,17),(-45,15),
            (-19,8),(-7,37),(5,47),(12,35),(24,22),(48,28),(36,10),(16,-4),
            (47,-10),(42,-24),(26,-42),(10,-33),(-10,-41),(-26,-48),(-33,-39),
            (-48,-32),(-41,-21),(-49,-3)]
    for i,(x,y) in enumerate(bushes):
        place('Shrubs',f'cover_bush_{i+1:02}',x,y,'Hazel'+str(i%5),rand(-180,180),rand(.85,1.3),
              [((0,0,.76),(1.6,1.6,1.58))],('Куст','Leaf','669331'),r=1.24)
    # Backdrop forest beyond the playable area, with the road corridors left open.
    for i in range(3):
        for j in range(4):
            for k in range(20):
                u=rand(-1.6,1.6)+k*5.8-55
                v=rand(52.4,55)+i*6.2
                x,y=[(u,v),(v,-u),(-u,-v),(-v,u)][j]
                if road_dist(x,y)<4 or bank(x,y)<1: continue
                place('Forest edge',f'Edge_{i}_{j}_{k}',x,y,pick(['Fir0','Oak0','Oak1','Oak2','Oak3','Oak4']),
                      rand(-180,180),rand(.85,1.32),r=2.6)
    # Clumps and satellite groves. These are scenery, not extra morph points.
    for i,(x,y) in enumerate([(-44,40),(-18,43),(-9,33),(3,37),(13,46),(40,43),(48,21),
                              (-48,18),(-34,13),(-19,1),(-44,-3),(-38,-10),(-13,-7),
                              (30,-5),(37,-2),(45,-19),(48,-34),(-49,-19),(-44,-34),
                              (-29,-44),(-18,-46),(-10,-36),(4,-41),(21,-46),(48,5),
                              (-5,-15),(25,12),(37,14),(1,49),(9,2)]):
        if not free(x,y,1.35) or bank(x,y)<1: continue
        place('Understory',f'Sapling_{i}',x,y,pick(['Oak2','Oak0','Fir0','Oak4']),rand(-180,180),
              rand(.69,.94),'trunk',r=1.86)
    for i in range(260):
        x,y=rand(-52,52),rand(-52,52)
        if hypot(x,y-20)<14 or bank(x,y)<.76 or road_dist(x,y)<2.65 or ravine(x,y)[0]<2.5 or not free(x,y,1.6): continue
        # Keep the original distribution stream and obstacle budget for later batches.
        angle,scale=rand(-180,180),rand(.37,.78)
        if building(x,y):
            from land import OBSTACLES
            OBSTACLES.append((x,y,.75))
        else:
            place('Understory',f'Fern_{i}',x,y,'Hazel'+str(i%5),angle,scale,r=.75)


def stone(m,p,r,c=None):
    m.ball(p,(r,r*rand(.71,.97),r*rand(.62,.95)),c or pick(ROCK),9,turn(rand(0,tau),rand(-.36,.3)),.14)


def banks():
    g=Mesh()
    for i in range(65):
        y=rand(-4.9,45)
        x=gully(y)+pick([-1,1])*rand(.42,2.25)
        if ravine(x,y)[1]<.81 or not free(x,y,.76):continue
        r=rand(.18,.48)
        stone(g,(x,y,height(x,y)-.12),r)
    for i in range(100):
        y=rand(-5,45)
        x=gully(y)+pick([-1,1])*rand(1.61,2.34)
        if ravine(x,y)[1]>.8 and free(x,y,.6):
            stone(g,(x,y,height(x,y)-.08),rand(.15,.36))
    for rail in RAVINE_RAILS:
        for x,y in rail:
            h=height(x,y)
            g.box((x,y,h+.51),(.24,.24,1.32),BARK,.035)
            if (x,y) in (rail[0],rail[-1]):
                g.box((x,y,h+1.12),(.28,.28,.14),'ffc45e',.025)
        for (x,y),(u,v) in zip(rail,rail[1:]):
            for h in (.38,.91):
                g.bar((x,y,height(x,y)+h),(u,v,height(u,v)+h),.15,'ac6b3b')
    place('Ridge','ExposedRock',0,0,g,z=0)
    reeds=Mesh()
    lilies=Mesh()
    shore=Mesh()
    for i in range(125):
        a=rand(0,tau)
        x,y=-30+8.45*cos(a),-20+8.45*sin(a)
        if i>=66:
            x=rand(-21,30)
            y=creek(x)+pick([-1,1])*rand(1.7,2.15)*hypot(1,5*(creek(x+.1)-creek(x-.1)))
        if not free(x,y,.37) or bank(x,y)<-.6 or abs(x+12)<1.9: continue
        z=height(x,y)
        # Leave the hut entrance, jetty and mooring clear. Preserve the random stream
        # so the rest of the existing shoreline and forest do not move.
        clear = -33.8<x<-28.1 and -17.5<y<-8
        target = Mesh() if clear else reeds
        if i%2==0:
            stone(Mesh() if clear else shore,(x,y,z),rand(.31,.98))
            continue
        for j in range(9):
            b=rand(0,tau)
            u,v=x+rand(-.42,.42),y+rand(-.42,.42)
            h=rand(.68,1.69)
            tip=(u+.29*cos(b),v+.29*sin(b),z+h)
            if j<2:
                target.beam((u,v,z-.35),tip,.036,'788537',n=5)
                target.beam(tip,(tip[0],tip[1],tip[2]+.39),.097,'92472b',n=6)
            else:
                target.ball((u,v,z+.32*h),(.127,.096,h*.63),pick(['76922f','91ae37','4c792e']),6,turn(b,.43))
    for i in range(22):
        x,y=-30+rand(-6,6),-20+rand(-6,6)
        if bank(x,y)>-1.42: continue
        lilies.ball((x,y,-.277),(.54*(1+.25*sin(i)),.44*(1+.25*sin(i)),.067),pick(['95b533','86aa39','8ca731']),10)
        if i%3==0:
            for j in range(7):
                a=tau*j/7
                lilies.ball((x+.16*cos(a),y+.16*sin(a),-.143),(.22,.102,.094),'fff2d2',6,turn(a,-.42))
            lilies.ball((x,y,-.11),.116,'ffb32a',7)
    for key,m in [('Cattails',reeds),('Lilies',lilies),('ShoreBoulders',shore)]:
        place('Pond',key,0,0,m,z=0)


def scatter():
    # Keep batches spatially local so Unity can frustum-cull the meadow.
    for tx in range(-2,2):
        for ty in range(-2,2):
            grass=Mesh()
            for i in range(406):
                x,y=tx*26+rand(0,26),ty*26+rand(0,26)
                if bank(x,y)<.53 or ravine(x,y)[0]<2.42 or road_dist(x,y)<2 or hypot(x,y-20)<11.8 or not free(x,y,.06): continue
                z=height(x,y)
                before,size=len(grass.parts),grass.size
                if i%12==0:
                    for j in range(3):
                        u,v=x+rand(-.39,.39),y+rand(-.38,.38)
                        h=height(u,v)+rand(.19,.42)
                        grass.ball((u,v,h-.18),(.028,.029,.22),'678629',5)
                        for k in range(5):
                            a=tau*k/5
                            grass.ball((u+.108*cos(a),v+.108*sin(a),h),(.107,.075,.05),'fff5ce',5,turn(a))
                        grass.ball((u,v,h+.04),.084,'ffb425',5)
                else:
                    for j in range(7):
                        b=rand(0,tau)
                        r=rand(.19,.52)
                        a=V([x+rand(-.29,.29),y+rand(-.28,.28),z-.058])
                        w=V([-.074*sin(b),.074*cos(b),0])
                        p=a+[r*.24*cos(b),r*.24*sin(b),r*.72]
                        q=a+[r*.84*cos(b),r*.84*sin(b),r]
                        ps=V([a-w,a+w,p+.64*w,p-.64*w,q])
                        fs=[(0,1,2),(0,2,3),(3,2,4)]
                        c=pick(['a6bc43','b9c84e','749231','94ad3a'])
                        grass.add(ps,fs,[tint(c,.6),tint(c,.6),tint(c,1),tint(c,1),tint(c,1.22)])
                        grass.add(ps,V(fs)[:,::-1],c)
                if building(x,y):
                    del grass.parts[before:]
                    grass.size=size
            place('Wildflowers',f'Meadow_{tx+2}{ty+2}',0,0,grass,z=0,shadows=False)
    m=Mesh()
    for i in range(680):
        y=rand(-51,50)
        x=road(y)+rand(-2.2,2.2)
        r=rand(.045,.18)
        if i%41==0:
            m.ball((x,y,height(x,y)+.006),(.38,.87,.024),'968570',10,turn(.65))
        else:
            m.ball((x,y,height(x,y)),(r,r*.71,r*.41),pick(['77553c','94704f','cc9f70']),5)
    place('Landscape','Road gravel',0,0,m,z=0,shadows=False)
