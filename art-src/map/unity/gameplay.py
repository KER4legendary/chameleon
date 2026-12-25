"""Week 2 interaction markers, crossing limits and authored cage hierarchy."""
from math import atan2, degrees, hypot, ceil
import re
import unity_scene as scene
from land import height, gully, creek, road


def config(name):
    return scene.ref(scene.P / 'Configs' / (name + '.asset'), 11400000)


def barriers(label, curve, spans):
    for index, (start, end) in enumerate(spans):
        count = ceil((end - start) / 1.5)
        for step in range(count):
            x, z = curve(start + step * (end - start) / count)
            u, v = curve(start + (step + 1) * (end - start) / count)
            length = hypot(u - x, v - z)
            scene.node('Crossings', f'{label}_{index+1}_{step+1:02}', ((x + u)/2, (z + v)/2, 0),
                       angle=degrees(atan2(v - z, u - x)), collider=[((0, 0, 0), (length + .08, .24, 9))])


def routes():
    barriers('Ravine', lambda z: (gully(z), z), [(-5, 5.65), (8.35, 29.65), (32.35, 45)])
    barriers('Stream', lambda x: (x, creek(x)), [(-23, -20.1), (-17.9, -12.56), (-11.44, 9.9), (12.1, 26)])
    water = next(row[-2] for row in scene.nodes if row[1] == 'KingfisherBrook')
    water.append(scene.script('Players/WaterZone', '  _pond: '+scene.vec((-30,-20,-.32))+
                              '\n  _radius: 8.6\n  _halfWidth: 1.8\n  _line:\n'+
                              ''.join('  - '+scene.vec((x, creek(x), -.32))+'\n' for x in range(-30, 28))))
    for label, x, z, direction in [('WestFord', -19, creek(-19), 0), ('Bridge', -12, -30, 0),
                                   ('EastFord', 11, creek(11), 0), ('SouthPass', gully(7), 7, 1),
                                   ('NorthPass', gully(31), 31, 1)]:
        path = (lambda t: (gully(t), t)) if direction else (lambda t: (t, creek(t)))
        t = z if direction else x
        a, b = path(t-.05)
        c, d = path(t+.05)
        scene.node('Passages', label, (x, z, .19 if label == 'Bridge' else height(x,z)),
                   angle=degrees(atan2(d-b, c-a)))
    # A longer route screened by the pond bank. The direct road stays open.
    trail = [(30,-37.1), (19,-33), (-9,-28), (-12,-30), (-15,-32), (-28,-30),
             (-39,-21), (-30,-4), (-6,18), (0,20)]
    for i, (x,z) in enumerate(trail):
        scene.node('MailboxTrail', f'Trail_{i+1:02}', (x,z,.19 if x == -12 else height(x,z)))
    scene.node('Views', 'TowerSight', (31.15,33.15,15.85))
    route = [('Camp', -2, 20), ('South', road(9), 9), ('Bend', road(-6), -6),
             ('Road', road(-18), -18), ('Gate', road(-31), -31), ('Mailbox', 30, -36.5),
             ('Hay', 23, -26), ('EastBank', -9, -28), ('Bridge', -12, -30),
             ('WestBank', -15, -32), ('SouthShore', -28, -30), ('Pond', -40, -21),
             ('Burrow', -35, 4), ('CampReturn', -6, 18), ('Pass', gully(31), 31),
             ('Ridge', 25, 30), ('Tower', 30, 28), ('Watch', 32, 34),
             ('Descent', 30, 28), ('PassReturn', gully(31), 31), ('Cabin', 5, 27)]
    for i, (name, x, z) in enumerate(route):
        y = 14.15 if name == 'Watch' else .19 if name == 'Bridge' else height(x, z)
        scene.node('Patrol', f'Patrol_{i+1:02}_{name}', (x, z, y))


def cage(go, pos, angle, parts, parent):
    # The scene copy has an independent NGO scene ID. Both are generated from these blocks.
    network = (scene.P/'Prefabs/Player.prefab').read_text().split('--- !u!114 &1892868082582810135\n')[1].split('--- !u!')[0]
    network = network.replace('286378384048290371', '1545761934')
    network = network.replace('  AutoObjectParentSync: 1', '  AutoObjectParentSync: 0')
    assert go == 20040 and len(parts) == 3
    import expansion
    door, seat = 49000, 49020
    seats = [(-.72,.59),(.72,.59),(-.72,-.59),(.72,-.59)]
    exits = [(-.68,-1.92),(.68,-1.92),(-1.92,-.42),(-1.92,.42),
             (.72,1.98),(-.72,1.98),(-1.36,-1.99),(.05,-2.36)]
    def links(base, points):
        return ''.join('  - '+scene.local(base+i*10+1)+'\n' for i in range(len(points)))
    def anchors(base, label, points, y):
        return ''.join(scene.entry(base+i*10, label+str(i+1),(x,z,y),180,1,[],go+1)
                       for i,(x,z) in enumerate(points))
    scene.node('Camp', 'Door', model='CageDoor', shadows=False)
    door_parts = scene.nodes.pop()[-2]
    door_parts[1] = (23, door_parts[1][1].replace('m_CastShadows: 0','m_CastShadows: 1'))
    behaviour = scene.script('Cage/Cage', f'''  _config: {config('Cage')}
  _events: {config('CaptureEvents')}
  _door: {scene.local(door+1)}
  _seat: {scene.local(seat+1)}
  _extraSeats:
{links(49100,seats)}  _exits:
{links(49200,exits)}''')
    def hierarchy(in_scene):
        # XXH32 of GlobalObjectId_V1-2 (scene) / V1-3 (prefab), fileID 20045.
        key = 2732981466 if in_scene else 2978857938
        obj = re.sub(r'  GlobalObjectIdHash: \d+', f'  GlobalObjectIdHash: {key}', network)
        if in_scene: obj = obj.replace('  m_InScenePlaced: 0', '  m_InScenePlaced: 1')
        root = scene.entry(go, 'Iron cage' if in_scene else 'Cage', pos if in_scene else (0,0,0),
                           angle if in_scene else 0, 1, parts + [(114,obj),behaviour] + (expansion.scripts() if in_scene else []),
                           parent if in_scene else 0, [door+1, seat+1] + [49101+i*10 for i in range(len(seats))] +
                           [49201+i*10 for i in range(len(exits))])
        return (root + scene.entry(door, 'Door', (-.66,-1.23,0), 0, 1, door_parts, go+1)
                + scene.entry(seat, 'Seat', (0,0,.19), 180, 1, [], go+1)
                + anchors(49100, 'Crew', seats, .19) + anchors(49200, 'Exit', exits, .09))
    prefab = scene.P/'Prefabs/Cage.prefab'
    prefab.write_text(scene.HEAD + ''.join(line.rstrip()+'\n' for line in hierarchy(False).splitlines()))
    scene.meta(prefab)
    return hierarchy(True)
