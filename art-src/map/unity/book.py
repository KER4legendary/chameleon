"""Initial defaults only. Subsequent map builds preserve Inspector changes to PropBook."""
import re
import unity_scene as u
from expansion import tr
from collection import NAMES
from sites import SITES

CLASSES=[
    ('Маленький',.74,1.42,1.31,.445,.74,3,.6),
    ('Средний',1,1,1,.46,1.37,3,.92),
    ('Большой',.61,.81,.76,.79,1.8,6,1.25),
    ('Природный',.94,1.21,.61,.48,1.8,8,1.18),
    ('Особый',.87,1.13,1,.46,1.8,4,1)]
SKILLS=[
    ('Tyre','Укатиться',6,1.52,5.3),('Bucket Pail','Громкий звон',6,.58,1),
    ('Torch Lantern Lamp','Переключить свет',.68,5,3.8),('Leaves','Рассыпаться',6,1.3,1.7),
    ('Lily','Плыть по пруду',6,3,.82),('Amanita Cep Грибы','Прыжок',4,.58,3.56),
    ('Toy','Писк',4,.53,1),('Бревно','Перекат',7,1.82,4.14)]
TELLS=['Бочка Drum','Bucket Pail','Kettle','Cep Amanita Грибы','Potatoes Grain','Boot','Lamp Lantern Torch',
       'Pumpkin','Box Crate Сундук Produce Tools','Seat Chair Табурет','Pot Pan','Куст Fern Reed','Leaves','Pack','Tyre']


def rule(label):
    key=next((k for k,v in NAMES.items() if v==label),label)
    category=1
    if key in 'Boot Mug Tin Honey Cone Bloom Float Hammer Helmet Smoker Flask Radio Battery'.split():category=0
    if key in 'Бочка Ящик Плед Печь Сундук Бревно Телега Тачка Поленница Стог Лодка Валун Chair Seat Drum Pallet Tank Hive Dummy Cart Produce Straw Crate'.split():category=2
    if key in 'Берёза Ель Дерево Куст Пень Грибы Fern Leaves Reed Knoll Driftwood Twigs'.split():category=3
    reaction=next((i+1 for i,g in enumerate(TELLS) if key in g.split()),0)
    skill=next((i+1 for i,g in enumerate(SKILLS) if key in g[0].split()),0)
    _,hint,cd,duration,power=SKILLS[skill-1] if skill else ('','',1,1,0)
    return f"""  - Name: {label}
    Category: {4 if skill else category}
    Reaction: {reaction}
    Ability: {skill}
    Hint: {hint}
    Cooldown: {cd}
    Duration: {duration}
    Power: {power}
"""


def bind():
    labels=[]
    for group,name,pos,angle,scale,parts,go in u.nodes:
        for i,(tag,body) in enumerate(parts):
            if '_targetId:' not in body:continue
            label=re.search('_displayName: (.*)',body)[1]
            if label not in labels:labels.append(label)
            parts[i]=(tag,body+f'  _rule: {labels.index(label)}\n')
    path=u.P/'Configs/PropBook.asset'
    if path.exists():
        saved=re.findall('  - Name: (.*)',path.read_text())[len(CLASSES):]
        assert saved==labels, 'Check PropBook indices after changing the catalogue'
        return
    fields='  Classes:\n'
    for name,speed,move,idle,low,high,sway,volume in CLASSES:
        fields+=f"""  - Name: {name}
    Speed: {speed}
    Moving: {move}
    Resting: {idle}
    Minimum: {low}
    Maximum: {high}
    Sway: {sway}
    Volume: {volume}
"""
    fields+='  Rules:\n'+''.join(rule(label) for label in labels)
    fields+='  ReactionPeriod: 1.4\n  ReactionSeconds: 0.45\n  Hearing: 9\n  StillThreshold: 0.07\n  RollBrake: 9\n  SlopeGain: 3\n  ExitSeconds: 0.17\n  Control: 0.32\n'
    body=u.script('Camouflage/PropBook',fields)[1].replace('1545761934','0').replace('m_Name:\n','m_Name: PropBook\n')
    path.write_text(u.HEAD+'--- !u!114 &11400000\n'+body.replace("Hint: \n","Hint:\n"))
    u.meta(path,11400000)


def world():
    import placement
    fields=placement.fields()
    for k,names in [('_fixtures',['Wardrobe panel','Letter drawer 0','Letter drawer 1','Letter drawer 2','Sliding sash','Kitchen shutter']),
                    ('_hands',['Minute','Hour']),('_sites',SITES)]:
        fields+='  '+k+':\n'+''.join('  - '+tr(name)+'\n' for name in names)
    fields+='  _lights:\n'+''.join('  - '+u.local(row[-1]+2)+'\n' for row in u.nodes if row[1] in ('Opaline pendant','Desk lamp'))
    fields+='  _book: '+u.ref(u.P/'Configs/PropBook.asset',11400000)+'\n'
    return u.script('Camp/CampWorld',fields)
