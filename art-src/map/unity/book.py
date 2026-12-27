"""Initial defaults only. Subsequent map builds preserve Inspector changes to PropBook."""
import re
import unity_scene as u
from expansion import tr
from sites import SITES

# Local Unity metres. Start at the rim, cap, pocket, face or trunk. The runtime
# intersects the actual mesh along the emergence axis for procedural variants.
# x, y, z, radius, style (rim, foliage, side, under cap, low).
SOCKETS = {
    'Пень': (0,.81,-.24,.104,0), 'Бревно': (.36,.85,0,.098,0),
    'Поленница': (0,1.62,-.54,.106,0), 'Бочка': (0,1.52,-.51,.112,0),
    'Тачка': (.34,1.19,-.37,.095,0), 'Телега': (0,1.52,-1,.106,2),
    'Лодка': (0,.91,-.77,.099,0), 'Валун': (0,1,-1.7,.11,2),
    'Грибы': (0,.62,-.84,.077,3), 'Стог': (0,1.18,-1.5,.117,2),
    'Берёза': (0,.84,-.29,.092,2), 'Ель': (0,.76,-.38,.096,2),
    'Дерево': (0,.91,-.4,.102,2), 'Куст': (0,1.08,-1.12,.1,1),
    'Плед': (0,.6,-.49,.082,0), 'Печь': (0,1.23,-.52,.083,2),
    'Табурет': (0,.58,-.12,.072,0), 'Сундук': (-.22,.85,-.27,.09,0),
    'Чайник': (0,.48,-.093,.065,0), 'Кастрюля': (0,.46,-.21,.074,0),
    'Сапог': (0,.49,.056,.067,0), 'Подушка': (0,.26,-.04,.071,0),
    'Радио': (-.075,.4,-.067,.064,0), 'Настольная лампа': (0,.67,-.05,.069,0),
    'Игрушечный робот': (0,.7,-.14,.067,2), 'Свёрнутый плед': (0,.53,0,.07,0),
    'Горшок': (0,.5,-.21,.07,0), 'Кружка': (0,.5,-.21,.067,0),
    'Топор': (-.21,.13,0,.059,4), 'Ведро': (0,.5,-.245,.071,0),
    'Молоток': (-.22,.14,0,.056,4), 'Ящик инструментов': (0,.42,-.19,.07,0),
    'Катушка провода': (0,.55,0,.072,0), 'Домкрат': (0,.45,0,.059,0),
    'Котелок': (0,.46,-.23,.068,0), 'Складной стул': (0,1.05,.28,.074,0),
    'Мешок картошки': (0,.74,-.11,.082,0), 'Связка дров': (0,.56,-.1,.07,0),
    'Термос': (0,.57,0,.052,0), 'Стул': (0,1.04,.28,.078,0),
    'Ящик': (0,.5,-.25,.081,0), 'Консервы': (0,.34,-.03,.057,0),
    'Бидон': (0,.72,0,.072,0), 'Корзина': (0,.48,-.28,.071,0),
    'Стальная бочка': (0,1.03,-.31,.092,0), 'Пугало': (0,1.42,-.21,.071,2),
    'Мешок зерна': (0,.7,-.12,.07,0), 'Лейка': (0,.45,-.18,.067,0),
    'Корзина овощей': (0,.53,-.25,.075,0), 'Тюк соломы': (0,.64,-.21,.079,0),
    'Ящик овощей': (0,.51,-.24,.079,0), 'Вагонетка': (0,.8,-.25,.082,0),
    'Каска': (0,.41,-.09,.075,0), 'Фонарь': (0,.56,-.114,.061,0),
    'Коробка': (0,.5,-.14,.076,0), 'Улей': (0,.96,-.24,.087,0),
    'Дымарь': (0,.59,-.067,.06,0), 'Банка мёда': (0,.37,0,.062,0),
    'Опилки': (0,.35,-.1,.08,4), 'Рыболовное ведро': (0,.51,-.24,.077,0),
    'Сеть': (0,.49,.08,.07,0), 'Поплавок': (0,.63,0,.049,0),
    'Канистра': (0,.63,-.04,.066,0), 'Покрышка': (0,.285,-.092,.062,4),
    'Баллон': (0,1.02,0,.068,0), 'Аккумулятор': (0,.36,-.09,.068,0),
    'Дорожный конус': (0,.56,0,.058,0), 'Поддон': (0,.21,-.31,.079,4),
    'Рюкзак': (0,.67,-.206,.073,0), 'Походный фонарь': (0,.65,-.13,.062,0),
    'Чемодан': (0,.52,-.12,.073,0), 'Тыква': (.14,.56,-.13,.069,0),
    'Капуста': (0,.57,-.06,.073,0), 'Кувшинка': (-.21,.07,-.12,.07,4),
    'Камыш': (0,.83,-.18,.078,1), 'Спальный мешок': (0,.31,.52,.082,0),
    'Белый гриб': (0,.32,-.22,.065,3), 'Мухомор': (0,.32,-.22,.065,3),
    'Цветок': (0,.65,-.14,.06,1), 'Папоротник': (0,.39,-.27,.068,1),
    'Шишка': (0,.37,0,.055,0), 'Куча листьев': (0,.33,-.08,.08,4),
    'Кочка': (0,.34,0,.076,4), 'Куча веток': (0,.14,-.04,.075,4),
    'Коряга': (.09,.35,0,.076,0),
}


def rule(label):
    x,y,z,r,style=SOCKETS[label]
    rows=f'  - Name: {label}\n    Sockets:\n'
    side=style in (1,2,3)
    turns=4 if side and label not in ('Печь','Пугало','Игрушечный робот') else 1
    if label in ('Бочка','Стальная бочка','Пень','Улей','Ящик','Ведро','Кастрюля','Тюк соломы'):turns=4
    for i in range(turns):
        dx,dz=[(0,-1),(1,0),(0,1),(-1,0)][i]
        position=u.vec((x-z*dx,-z*dz,y))
        direction=u.vec((dx,dz,0) if side else (0,0,1))
        rows+=f"""    - Position: {position}
      Direction: {direction}
      Radius: {r}
      Spacing: {2.15*r:.5g}
      Extension: {1.55*r:.5g}
      Turn: {79 if side else 155}
      HeightLimit: {1.62 if label in ('Берёза','Ель','Дерево') else 2.45}
      Style: {style}
"""
    return rows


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
        saved=re.findall('  - Name: (.*)',path.read_text())
        assert saved==labels, 'Check PropBook indices after changing the catalogue'
        return
    fields='  Rules:\n'+''.join(rule(label) for label in labels)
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
