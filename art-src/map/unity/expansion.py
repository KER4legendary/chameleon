"""Static art and Inspector wiring for the evidence round and practice scenes."""
from math import cos, sin, tau, pi
import re
from geometry import Mesh, turn
from land import height, place
from village import box_collider, FRONT, BEAM, IRON, GOLD
import unity_scene as u


# Clear, level spots shared by the safe and the clue board. Both face local -Z in Unity.
EVIDENCE_SPOTS = [
    ('Cabin', 4.85, 25.2, 70),
    ('West tent', -19, 12, 24),
    ('Old oak', -35.5, 5, 58),
    ('Green tent', 9.7, 4.5, 80),
    ('Ridge', 22, 15, -45),
    ('South tent', 13.8, -24, 35),
]


def note(m,x,y,h):
    m.box((x,y,h),(.41,.026,.29),'ffedbf',.012)
    for i in range(3):
        m.box((x-.025,y-.018,h+.035-.055*i),(.29-.045*i,.014,.016),'70482f',.004)
    m.ball((x,y-.025,h+.118),(.031,.029,.03),'dc482c',8)


def dial(m):
    # Seven-segment enamel numerals around the wheel.
    bars=[(0,.034,.036,.008),(.02,.017,.007,.034),(.02,-.017,.007,.034),
          (0,-.034,.036,.008),(-.02,-.017,.007,.034),(-.02,.017,.007,.034),(0,0,.036,.008)]
    for i,mask in enumerate([63,6,91,79,102,109,125,7,127,111]):
        a=tau*i/10
        x,z=.353*sin(a),.61+.353*cos(a)
        for j,(dx,dz,w,h) in enumerate(bars):
            if (1<<j)&mask: m.box((x+dx,-.703,z+dz),(w,.014,h),'ffeab7',.002,glow=60)
    m.box((0,-.72,.918),(.035,.035,.043),'dc482c')
    note(m,0,-.605,1.209)


def tent(color,trim):
    m=Mesh()
    for sign in (-1,1):
        m.box((sign*.94,0,1.065),(2.98,3.8,.12),color,.04,turn(0,sign*.84))
        m.box((sign*.94,-1.89,1.065),(2.99,.16,.17),trim,.04,turn(0,sign*.84))
        for z in [.25,.7,1.15,1.6,2.05]:
            width=(2.39-z)*.78
            m.box((sign*width/2,1.78,z),(width,.08,.51),'422f30',.02)
        m.bar((sign*1.86,-1.88,.03),(.13*sign,-1.88,2.24),.135,BEAM)
        m.beam((0,-1.84*sign,2.18),(2.12*sign,-2.61*sign,.03),.025,'ddbf8a')
        m.box((2.12*sign,-2.61*sign,.056),(.12,.12,.32),IRON)
        m.box((1.91*sign,0,.026),(.16,3.83,.2),trim)
    m.beam((0,-2.09,2.2),(0,2.09,2.2),.093,BEAM)
    m.box((0,-1.93,1.7),(.26,.26,.4),'ffb84c',.06,glow=190)
    for h in (1.51,1.91):m.box((0,-1.93,h),(.32,.33,.06),IRON)
    from quarters import tent_kit
    tent_kit(m,trim)
    return m


def add_world():
    f=Mesh()
    f.box((0,0,1.04),(1.2,1.04,2.06),'5b9792',.13)
    for z,h in ((.74,1.36),(1.755,.61)):
        f.box((0,-.538,z),(1.19,.152,h),'88c9bb',.07)
        f.box((-.416,-.658,z+.07),(.086,.112,.29),'f8d098')
    for s in (-1,1):
        f.box((s*.39,0,.015),(.14,.81,.19),IRON)
    f.box((0,-.642,1.83),(.25,.041,.065),IRON)
    place('Evidence','Fridge',-3.98,23.76,f,angle=-12,collider=box_collider(1.2,1.24,2.1))
    for i,(x,z,yaw,base,trim) in enumerate([(-19,16,24,'a44232','edaf63'),(6,6,-29,'387a6d','edd69b'),
                                             (13,-20,42,'bd8736','773727')]):
        place('Canvas',f'CanvasTent{i+1}',x,z,tent(base,trim),yaw,collider=[
            ((s*1.384,0,.999),(1.07,3.79,2.1)) for s in (-1,1)]+[((0,1.78,1),(3.8,.17,2.1))])
    m=Mesh()
    for i in range(60):
        a,b=i*tau/60,(i+.72)*tau/60
        def p(t):
            dx,dz=8*cos(t),8*sin(t)
            return (dx,dz,height(dx,dz+18)+.115)
        m.beam(p(a),p(b),.069,'53ddfc' if i%2 else 'fff0b0',n=6,glow=228)
    place('Evidence','Police ring',0,18,m,z=0,shadows=False)
    m=Mesh()
    m.beam((0,0,.03),(0,0,.96),.11,BEAM)
    m.profile((0,0,.94),[(0,.33),(.16,.29),(.34,.14),(.48,.27)],GOLD)
    m.ball((0,0,1.79),(.34,.31,.414),'ffbc30',12,glow=180)
    for s in (-1,1):
        m.ball((.37*s,0,1.97),(.27,.066,.36),'ecffd6',10,turn(0,s*.69),glow=120)
        m.ball((.157*s,-.239,1.86),(.14,.105,.15),IRON)
    place('Evidence','Golden bait',-2,18,m,shadows=False)
    for name in ['Apple','Carrot','Bread']:
        m=Mesh()
        if name=='Apple':
            m.ball((0,0,0),(.143,.148,.144),'d63a31',12)
            m.beam((0,0,.092),(.042,0,.22),.017,BEAM)
            m.ball((-.048,0,.164),(.079,.042,.024),'74bd3a',8,turn(0,-.4))
        elif name=='Carrot':
            m.beam((0,0,-.26),(0,0,.17),.017,'ef7832',.108)
            for s in (-1,0,1):m.beam((0,0,.147),(s*.074,0,.318),.024,'83b638',.046)
        else:
            m.ball((0,0,0),(.248,.119,.13),'c37f33',12)
            for x in (-.127,0,.127):m.ball((x,0,.105-abs(x)*.18),(.036,.065,.028),'ffdc85')
        place('Snacks',name,0,0,m,z=-16,shadows=False)


def evidence():
    for label,x,z,yaw in EVIDENCE_SPOTS:
        place('Evidence spots','Spot '+label,x,z,angle=yaw)
    board=Mesh()
    board.box((0,0,.68),(.18,.18,1.56),BEAM,.025)
    board.box((0,-.1,1.08),(1.04,.14,.77),'ad6635',.045)
    board.box((0,-.1,1.49),(1.16,.27,.12),BEAM,.03)
    paper=Mesh()
    note(paper,0,0,0)
    board.put(paper,(0,-.2,1.08),scale=2.1)
    _,x,z,yaw=EVIDENCE_SPOTS[1]
    place('Evidence','Clue board',x,z,board,angle=yaw,collider=box_collider(1.05,.45,1.54),bake_shadow=False)


def config(key):
    return u.ref(u.P/'Configs'/(key+'.asset'),11400000)


def tr(name):
    return u.local(next(row[-1] for row in u.nodes if row[1]==name)+1)


def recorder():
    # A shared, collider-free prop rendered at each authoritative recorder position.
    m=Mesh()
    m.box((0,0,.043),(.19,.32,.086),'213840',.021)
    m.box((0,-.04,.086),(.15,.16,.012),'9eb5b2')
    m.box((0,-.019,.096),(.11,.07,.012),'1c3439')
    for s in (-1,1):
        m.ball((.036*s,-.02,.1),(.021,.021,.005),'66e9d8',10,glow=100)
        m.box((.055*s,.106,.08),(.045,.065,.028),'c3cbc0')
    m.ball((0,-.098,.1),(.022,.022,.008),'ff5931',8,glow=185)
    for i in range(5):
        m.box((0,.062+i*.017,.094),(.05,.009,.009),'789996')
    u.asset('Recorder',m)


def scripts():
    import book, effects
    import insects
    recorder()
    spots=''.join('  - '+tr('Spot '+label)+'\n' for label,*_ in EVIDENCE_SPOTS)
    fields=f"""  _events: {config('CaptureEvents')}
  _config: {config('Round')}
  _safe: {tr('Safe')}
  _clue: {tr('Clue board')}
  _evidenceSpots:
{spots}  _mail: {tr('Police mailbox')}
  _fridge: {tr('Fridge')}
  _van: {tr('Overgrown van')}
  _zone: {tr('Police ring')}
  _lure: {tr('Golden bait')}
  _food:
  - {tr('Apple')}
  - {tr('Carrot')}
  - {tr('Bread')}
"""
    controls=f"""  _feed: {config('RoundFeed')}
  _flight: {config('FlightFeed')}
  _camera: {{fileID: 1707069598}}
  _flightScene: Minigame_SpaceWar
  _recorder: {u.assets['Recorder']}
  _paint: {u.material('Paint')}
"""
    def clip(name):
        return u.ref(u.P/'Audio'/(name+'.wav'),8300000,3)
    sound=f"""  _music: {clip('Pursuit')}
  _step: {clip('Steps')}
  _twitch: {clip('Twitch')}
  _cues:
"""+''.join('  - '+clip(name)+'\n' for name in ['Shutter','Deposit','Key','Food','Siren','Knock','Safe','Launch','Explosion','CabinHinge'])
    return [u.script('Core/RoundDirector',fields),u.script('Core/RoundClient',controls),
            u.script('UI/RoundHud','  _feed: '+config('RoundFeed')+'\n'),u.script('Camp/CampSound',sound),
            u.script('Core/LobbySync',''),
            u.script('Camp/CabinDoor',f"  _hinge: {tr('Cabin Door')}\n"),insects.script(),book.world(),effects.script()]


def scenes():
    # Keep Boot unchanged for the existing week-one checks.
    body,roots=u.BOOT.split('--- !u!1660057539')
    body=body.replace('Chameleon.Core.GameNetworkUI\n','Chameleon.Core.GameNetworkUI\n  _sessionTitle: Поляна\n')
    body=body.replace('m_Name: Ground','m_Name: Glade')
    rootids=[]
    m=Mesh()
    m.profile((0,0,0),[(0,.27),(.04,.28),(.54,.34),(.57,.34)],'5a8082')
    m.hoop((0,0,.56),.34,.035,'f1bc53')
    m.beam((-.33,0,.48),(0,0,.846),.023,IRON)
    m.beam((.33,0,.48),(0,0,.846),.023,IRON)
    u.asset('Pail',m)
    options=[('Pail',.73,.85,'Ведро','PailSteel','5a8082',1),('PackingCrate',1.33,1.2,'Ящик','OakWood','a86638',1),
             ('cover_rock_07',2.4,1.45,'Валун','Stone','8d847b',.65),('Stump',1.2,.83,'Пень','OakWood','a86638',1),
             ('CooperBarrel',1.05,1.52,'Бочка','OakWood','a86638',1),('Hazel1',1.45,1.48,'Куст','Leaf','669331',1)]
    for i in range(18):
        key,w,h,title,skin,hexcode,scale=options[i%6]
        a=tau*(i%9)/9+(.32 if i>=9 else 0)
        r=9 if i>=9 else 3.27
        name='Practice_'+str(i+1)
        u.node('Practice',name,(r*sin(a),r*cos(a),0),key,scale=scale,angle=i*47,
               collider=box_collider(w,w,h),mask=(title,skin,hexcode))
        _,name,pos,angle,scale,parts,go=u.nodes.pop()
        u.masks.pop()
        go=60000+i*20
        part=parts[-1]
        parts[-1]=(part[0],re.sub(r'_targetId: \d+',f'_targetId: {500000+i}',part[1]))
        body+=u.entry(go,name,pos,angle,scale,parts)
        rootids.append(go+1)
    body+='--- !u!1660057539'+roots.rstrip()+'\n'+''.join('  - '+u.local(i)+'\n' for i in rootids)
    save('Glade',body)
    body=u.BOOT.split('--- !u!1 &')[0]
    feed='  _feed: '+config('FlightFeed')+'\n'
    body+=u.entry(73000,'Cage trials',(0,0,0),0,1,[u.script('Minigames/SpaceWar/SpaceWarView',feed),
                    u.script('Minigames/ArcadeView',feed)])
    body+='--- !u!1660057539 &9223372036854775807\nSceneRoots:\n  m_ObjectHideFlags: 0\n  m_Roots:\n  - {fileID: 73001}\n'
    save('Minigame_SpaceWar',body)


def save(name,body):
    path=u.P/'Scenes'/(name+'.unity')
    path.write_text(''.join(line.rstrip()+'\n' for line in body.splitlines()))
    u.meta(path)
