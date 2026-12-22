"""Лагерь браконьера. Blender 5.3.1, без аддонов и внешних пакетов.

blender --background --factory-startup --python-exit-code 1 --python map.py

Строит новую сцену. Запускайте в отдельном процессе. Результаты рядом со скриптом.
План (X, Z) Unity -> (X, Y) Blender, север +Y, высота Z. Единица = метр.
"""
from collections import Counter
from math import atan, atan2, cos, dist, hypot, pi, radians, sin, sqrt, tau
from pathlib import Path
from random import Random

import bpy
import bmesh
from mathutils import Euler, Vector

OUT = Path(__file__).resolve().parent
PLAY = 100
BORDER = 5
EDGE = PLAY / 2 + BORDER
WATER = -0.3
CAMP = (0, 20)
CABIN = (0, 25)
MAILBOX = (30, -38)
EXIT = (38, -45)
BRIDGE = (-12, -30)
ROAD = [EXIT, (25, -25), (5, -10), (-5, 10), (-10, 25), (-20, 40)]
SPAWNS = [(-30, 35), (-35, -15), (-36, -36), (28, -32), (33, 28), (0, 23)]
TRAPS = [(-6, 18), (3, 10.5), (9, 15), ROAD[1], ROAD[2], (29, -37), (-27, -17)]
EXPECTED = dict(bush=25, stump=10, log=8, rock=8, barrel=4, hay=3, wheelbarrow=2,
                cart=1, boat=1, mushrooms=5, woodpile=2, tree=35, trap=7, spawn=6)
# Центр, ширина, материал. Для органичного контура используем суперэллипс.
ZONES = {
    'camp': (CAMP, 25, 'earth'),
    'grove': ((-30, 30), 25, 'grove'),
    'ridge': ((30, 30), 30, 'ridge'),
    'pond': ((-30, -20), 28, 'wetland'),
    'hayfield': ((25, -25), 28, 'meadow'),
}
PALETTE = {
    'grass': '7DA35B', 'earth': 'A98157', 'road': 'A98157', 'track': '956940',
    'grove': '709849', 'ridge': '829848', 'meadow': '8F994F', 'wetland': '5E915E',
    'bank': 'C4A263', 'cliff': '996D4E', 'soil': '785038', 'water': '4E7FA8',
    'wood': '8B5E3C', 'bark': '68422A', 'cut': 'E8B26C', 'timber': 'BE813F',
    'roof': 'AE4931', 'metal': '6E7075', 'safe': '9AA0A6', 'iron': '41444D',
    'dark': '2E2321', 'van': '7C6A4F', 'mail': 'C0392B', 'stone': '918D82',
    'granite': '77747B', 'birch': 'E8E4D8', 'birch_leaf': 'B4C943',
    'leaf': '699735', 'lime': '92B536', 'moss': '517F37', 'spruce': '286347',
    'bush': '417B31', 'hay': 'F4B642', 'cap': 'D64D32', 'trap': '392E32',
    'chameleon': '25FFF2', 'poacher': 'FF6738',
}
MATS = {}
COUNTS = Counter()
rng = Random(63)


def rgb(code):
    def linear(channel):
        c = channel / 255
        return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return tuple(linear(c) for c in bytes.fromhex(code))


def setup():
    global scene, collection
    rng.seed(63)
    COUNTS.clear()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.name = 'Лагерь браконьера'
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1
    scene['playable_size_m'] = PLAY
    scene['north'] = '+Y'
    collection = bpy.data.collections.new('MAP')
    scene.collection.children.link(collection)
    for name, code in PALETTE.items():
        mat = bpy.data.materials.new('mat_' + name)
        alpha = .63 if name in ('chameleon', 'poacher') else 1
        mat.diffuse_color = (*rgb(code), alpha)
        mat.roughness = .86
        mat.specular_intensity = .18
        MATS[name] = mat


def mesh_object(name, origin, verts, faces, materials, indices=None):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    for mat in materials:
        data.materials.append(MATS[mat])
    if indices is not None:
        data.polygons.foreach_set('material_index', indices)
    data.shade_smooth()
    data.update()
    obj = bpy.data.objects.new(name, data)
    collection.objects.link(obj)
    obj.location = origin
    return obj


def smooth(a, b, x):
    u = min(1., max(0., (x - a) / (b - a)))
    return u * u * (3 - 2 * u)


def stream_y(x):
    # Синусоиды обнуляются у пруда и ровно под мостом.
    t = (x + 30) / 18
    return -20 - 10*t + 1.95*sin(pi*t) - .8*sin(tau*t)


def shore(x, y):
    """Знаковое расстояние до уреза. Отрицательно под водой."""
    pond = hypot(x + 30, y + 20) - 8
    if x < -30:
        return pond
    slope = (stream_y(x + .01) - stream_y(x - .01)) / .02
    channel = abs(y - stream_y(x)) / hypot(1, slope) - 1.25
    return min(pond, channel)


def gorge(x, y):
    # Закруглённые концы на оси (10,-5) — (18,45). Две седловины для перехода.
    v = min(45, max(-5, y))
    t = (v + 5) / 50
    axis = 10 + 8*t + .78*sin(tau*2*t) - .33*sin(tau*4*t)
    # Отвод бровки к востоку оставляет место верстаку и бочке.
    axis += 2.45 * (1 - smooth(0, 10, abs(v - 17)))
    width = hypot(x - axis, y - v)
    saddle = smooth(.8, 2.7, min(abs(v - 7), abs(v - 31)))
    return width, .06 + .94*saddle


def height(x, y):
    hill_r = hypot(x - 32, y - 34)
    # Сплющенный купол с ровной площадкой под ногами вышки.
    hill = 6 * (1 - smooth(2.4, 18, hill_r))
    waves = (.28*sin(.24*x + .07*y)*cos(.19*y) + .18*sin(.13*y - .17*x)
             + .085*cos(.48*x + .31*y)*sin(.28*y))
    waves *= smooth(9, 18, hypot(x, y - 20)) * smooth(3, 12, hill_r)
    waves *= smooth(2.8, 6, hypot(x + 38, y + 38))
    waves *= smooth(3.2, 6, hypot(x + 39, y - 6))
    waves *= smooth(1.9, 4, hypot(x - 12, y - 18))
    z = waves + hill
    if 7 < x < 21 and -8 < y < 48:
        d, depth = gorge(x, y)
        z -= 2.5 * depth * (1 - smooth(.28, 2, d))
    if y < -9:
        d = shore(x, y)
        if d < 3:
            # Прибрежная полоса на нулевой отметке. Два мелких брода.
            ford = smooth(.95, 2.5, min(abs(x + 19), abs(x - 13)))
            z = z*smooth(.65, 3, d) - .6*(1 - smooth(-.68, .68, d))
            z += .19*(1 - ford)*(1 - smooth(-.7, 0, d))
    return z


def zone_distance(x, y, center, size):
    u, v = x - center[0], y - center[1]
    a = atan2(v, u)
    wobble = .035*sin(5*a) + .019*sin(8*a) - .014*sin(3*a) - .013
    return (abs(u)**3 + abs(v)**3)**(1/3) - size/2 * (1 + sin(2*a)**2*wobble)


def fields(x, y):
    """Границы грунтов. Геометрию разрезаем в самих ячейках, без наложений."""
    d, strength = gorge(x, y)
    return (shore(x, y) - .6, d*d - 1.88**2*(strength-.18)/.82,
            *(zone_distance(x, y, c, w) for c, w, _ in ZONES.values()))


def clip(poly, slot):
    inside, outside = [], []
    prev = poly[-1]
    for cur in poly:
        a, b = prev[slot], cur[slot]
        if (a < 0) != (b < 0):
            t = a/(a-b)
            p = tuple(u + (v-u)*t for u, v in zip(prev, cur))
            inside.append(p)
            outside.append(p)
        (inside if b < 0 else outside).append(cur)
        prev = cur
    return inside, outside


class Patch:
    """Соседние участки имеют общую кромку. Pivot каждой зоны в её центре."""
    def __init__(self, x, y):
        self.center = (x, y, 0)
        self.index = {}
        self.verts = []
        self.faces = []

    def vertex(self, p):
        x, y = p[:2]
        key = (round(x, 6), round(y, 6))
        if key not in self.index:
            self.index[key] = len(self.verts)
            self.verts.append((x-self.center[0], y-self.center[1], height(x, y)))
        return self.index[key]

    def add(self, poly):
        face = tuple(dict.fromkeys(self.vertex(p) for p in poly))
        if len(face) >= 3:
            self.faces.append(face)


def landscape():
    regions = dict(bank=((-30, -20), 0, 'bank'), ravine=((14, 20), 4, 'cliff'),
                   **ZONES, ground=((0, 0), 2*EDGE, 'grass'))
    patches = [Patch(*c) for c, _, _ in regions.values()]
    n = 352

    def point(i, j):
        x, y = EDGE*(2*i/n-1), EDGE*(2*j/n-1)
        # Скруглённые углы подложки за пределами игровой зоны.
        u, v = max(0, abs(x)-50), max(0, abs(y)-50)
        if u*v:
            factor = max(u, v)/hypot(u, v)
            x = (50 + factor*u) * (1 if x > 0 else -1)
            y = (50 + factor*v) * (1 if y > 0 else -1)
        return (x, y, *fields(x, y))

    rows = [[point(i, j) for i in range(n+1)] for j in range(n+1)]
    for row, nxt in zip(rows, rows[1:]):
        for i in range(n):
            poly = [row[i], row[i+1], nxt[i+1], nxt[i]]
            for k, patch in enumerate(patches[:-1]):
                slot = k + 2
                if any(v[slot] < 0 for v in poly):
                    part, poly = clip(poly, slot)
                    patch.add(part)
                    if not poly:
                        break
            if poly:
                patches[-1].add(poly)
    for (name, (_, size, mat)), patch in zip(regions.items(), patches):
        obj = mesh_object('zone_' + name, patch.center, patch.verts, patch.faces, [mat])
        if size:
            obj['size_m'] = size

    # Скругление торца макета вниз. На юге ручей выходит за край.
    ring = rows[0][:-1] + [r[-1] for r in rows[:-1]]
    ring += rows[-1][:0:-1] + [r[0] for r in rows[:0:-1]]
    verts, faces, ids = [], [], []
    for layer, (inset, drop) in enumerate([(0, 0), (0, .35), (0, 1.2), (.09, 1.4), (.27, 1.5)]):
        for i, (x, y, *_) in enumerate(ring):
            f = 1 - inset / EDGE
            z = height(x, y) if layer == 0 else (min(height(x, y)-drop, -.36) if layer == 1 else -drop)
            verts.append((x*f, y*f, z))
            if layer:
                a = (layer-1)*len(ring) + i
                b = (layer-1)*len(ring) + (i+1) % len(ring)
                faces.append((a, a+len(ring), b+len(ring), b))
                ids.append(int(layer > 1))
    mesh_object('zone_edge', (0, 0, 0), verts, faces, ['grass', 'soil'], ids)

    # Единая горизонтальная поверхность под прудом и руслом. Берег задаётся дном.
    water = Patch(-30, -20)
    for i, row in enumerate(rows[:-1]):
        for j in range(n):
            quad = [row[j], row[j+1], rows[i+1][j+1], rows[i+1][j]]
            if min(v[2] for v in quad) < 0:
                water.add(quad)
    mesh_object('zone_water', (-30, -20, WATER), [(x, y, 0) for x, y, _ in water.verts],
                water.faces, ['water'])


def spline(points, i, t):
    """Catmull–Rom через все поворотные точки дороги."""
    a, b, c, d = (Vector(points[max(0, min(len(points)-1, k))]) for k in range(i-1, i+3))
    return b + .5*t*((c-a) + t*((2*a - 5*b + 4*c - d) + t*(3*b - a - 3*c + d)))


def road():
    axis = [spline(ROAD, i, j/96) for i in range(len(ROAD)-1) for j in range(96)]
    axis.append(Vector(ROAD[-1]))
    verts, faces, ids = [], [], []
    across = [-1.5, -.98, -.66, 0, .66, .98, 1.5]
    n = len(across)
    for i, p in enumerate(axis):
        u = (axis[min(i+1, len(axis)-1)] - axis[max(i-1, 0)]).normalized()
        side = Vector((-u.y, u.x))
        fade = .015 + .985*smooth(0, 5, (p-axis[-1]).length)**.33
        fade *= .08 + .92*smooth(0, 1.6, (p-axis[0]).length)**.38
        for j, offset in enumerate(across):
            x, y = p + side*(offset*fade*(1 + .038*sin(i*.091) + .025*sin(i*.21)))
            verts.append((x, y, height(x, y) + .028))
            if i and j:
                a = i*n+j
                faces.append((a-n-1, a-1, a, a-n))
                ids.append(int(j in (2, 5)))
    mesh_object('zone_road', (0, 0, 0), verts, faces, ['road', 'track'], ids)


def look(shading):
    shading.light = 'STUDIO'
    shading.studio_light = 'outdoor.sl'
    shading.use_world_space_lighting = True
    shading.studiolight_rotate_z = 1.6
    shading.color_type = 'TEXTURE'
    shading.show_cavity = True
    shading.cavity_type = 'BOTH'
    shading.cavity_ridge_factor = .5
    shading.cavity_valley_factor = 2.1
    shading.curvature_ridge_factor = .55
    shading.curvature_valley_factor = .8
    shading.show_object_outline = False
    shading.show_specular_highlight = False
    shading.show_shadows = True
    shading.shadow_intensity = .32
    shading.background_type = 'WORLD'


def workbench():
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.exposure = .72
    scene.world = bpy.data.worlds.new('Backdrop')
    scene.world.color = rgb('223831')
    scene.display.render_aa = '16'
    scene.display.matcap_ssao_distance = 1.25
    scene.display.matcap_ssao_samples = 32
    scene.display.light_direction = (-.6, .84, .39)
    scene.display.shadow_shift = .04
    scene.display.shadow_focus = .15
    look(scene.display.shading)
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGB'
    scene.render.resolution_percentage = 100
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            space = area.spaces.active
            space.overlay.show_overlays = False
            space.shading.type = 'SOLID'
            look(space.shading)
            view = space.region_3d
            view.view_perspective = 'ORTHO'
            view.view_rotation = Euler((radians(45), 0, 0)).to_quaternion()
            view.view_location = (0, 0, 0)
            view.view_distance = 82


class Model:
    """Примитивы одной игровой точки объединены в один редактируемый меш."""
    def __init__(self, name, xy, z=None, yaw=0):
        self.name = name
        self.origin = (*xy, height(*xy) if z is None else z)
        self.yaw = radians(yaw)
        self.verts, self.faces, self.materials, self.indices = [], [], [], []

    def add(self, verts, faces, mat, center=(0, 0, 0), rot=(0, 0, 0)):
        if mat not in self.materials:
            self.materials.append(mat)
        index = self.materials.index(mat)
        base = len(self.verts)
        rotation = Euler(rot).to_matrix()
        offset = Vector(center)
        self.verts.extend(tuple(rotation @ Vector(v) + offset) for v in verts)
        for face in faces:
            self.faces.append(tuple(i+base for i in face))
            self.indices.append(index)

    def finish(self):
        obj = mesh_object(self.name, self.origin, self.verts, self.faces,
                          self.materials, self.indices)
        obj.rotation_euler.z = self.yaw
        return obj

    def solid(self, points, faces, mat, radius, center=(0, 0, 0), rot=(0, 0, 0)):
        bm = bmesh.new()
        vertices = [bm.verts.new(p) for p in points]
        for face in faces:
            bm.faces.new([vertices[i] for i in face])
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bmesh.ops.bevel(bm, geom=list(bm.verts)+list(bm.edges), offset=radius,
                       segments=4, profile=.5, affect='EDGES', clamp_overlap=True)
        bm.verts.index_update()
        self.add([v.co for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces],
                 mat, center, rot)
        bm.free()

    def box(self, center, size, mat, radius=.1, rot=(0, 0, 0)):
        x, y, z = (s/2 for s in size)
        verts = [(a, b, c) for c in (-z, z) for a, b in ((-x,-y), (x,-y), (x,y), (-x,y))]
        self.solid(verts, [(3,2,1,0), (4,5,6,7), (0,1,5,4), (1,2,6,5), (2,3,7,6),
                           (3,0,4,7)], mat, min(radius, .98*min(x, y, z)), center, rot)


    def lathe(self, center, profile, mat, rot=(0, 0, 0), scale=(1, 1, 1), sides=24,
              loop=False, end_mat=None):
        """Профиль от нижнего торца к верхнему. Для колеса профиль замкнут."""
        verts, faces, rings = [], [], []
        for r, z in profile:
            ring = []
            for j in range(1 if r < 1e-6 else sides):
                a = tau*j/sides
                ring.append(len(verts))
                verts.append((r*cos(a)*scale[0], r*sin(a)*scale[1], z*scale[2]))
            rings.append(ring)
        for lower, upper in zip(rings, rings[1:] + (rings[:1] if loop else [])):
            for j in range(sides):
                k = (j+1) % sides
                if len(lower) == 1:
                    faces.append((lower[0], upper[k], upper[j]))
                elif len(upper) == 1:
                    faces.append((lower[j], lower[k], upper[0]))
                else:
                    faces.append((lower[j], lower[k], upper[k], upper[j]))
        if not loop:
            if len(rings[0]) > 1:
                faces.append(rings[0][::-1])
            if len(rings[-1]) > 1:
                faces.append(rings[-1])
        self.add(verts, faces, mat, center, rot)
        if end_mat:
            if end_mat not in self.materials:
                self.materials.append(end_mat)
            self.indices[-2:] = [self.materials.index(end_mat)]*2

    def ball(self, center, radii, mat, rot=(0, 0, 0), half=False):
        start = 0 if half else -7
        self.lathe(center, [(cos(pi*i/14), sin(pi*i/14)) for i in range(start, 8)],
                   mat, rot, radii)

    def cylinder(self, center, r, h, mat, rot=(0, 0, 0), end_mat=None):
        b = min(.08, r*.24, h*.26)
        arc = [(r-b+b*cos(i*pi/6), h/2-b+b*sin(i*pi/6)) for i in range(4)]
        self.lathe(center, [(u, -v) for u, v in arc[::-1]] + arc, mat, rot, end_mat=end_mat)

    def beam(self, a, b, r, mat):
        direction = Vector(b)-Vector(a)
        self.cylinder((Vector(a)+Vector(b))*.5, r, direction.length, mat,
                      direction.to_track_quat('Z', 'Y').to_euler())

    def ring(self, center, r, tube, mat, rot=(0, 0, 0)):
        profile = [(r+tube*cos(i*tau/10), tube*sin(i*tau/10)) for i in range(10)]
        self.lathe(center, profile, mat, rot, loop=True)


def cover(kind, xy, **kwargs):
    COUNTS[kind] += 1
    return Model(f'cover_{kind}_{COUNTS[kind]:02}', xy, **kwargs)


def recess(obj, cutter):
    """Делаем проём с тёмными внутренними гранями, не оставляя резак в MAP."""
    tool = cutter.finish()
    cut = obj.modifiers.new('Opening', 'BOOLEAN')
    cut.object = tool
    cut.operation = 'DIFFERENCE'
    cut.solver = 'EXACT'
    cut.material_mode = 'TRANSFER'
    rim = obj.modifiers.new('Soft rim', 'BEVEL')
    rim.width = .05
    rim.segments = 3
    rim.limit_method = 'ANGLE'
    rim.angle_limit = radians(35)
    depsgraph = bpy.context.evaluated_depsgraph_get()
    result = bpy.data.meshes.new_from_object(obj.evaluated_get(depsgraph))
    result.shade_smooth()
    obj.modifiers.clear()
    original, temp = obj.data, tool.data
    obj.data = result
    bpy.data.objects.remove(tool, do_unlink=True)
    bpy.data.meshes.remove(temp)
    bpy.data.meshes.remove(original)
    result.name = obj.name


def camp():
    # Ниша крыльца освобождает точку спавна (0, 23) прямо под свесом.
    m = Model('poi_cabin', CABIN)
    m.box((0, .7, 1.75), (6, 3.6, 3.5), 'wood', .22)
    for s in (-1, 1):
        m.box((s*2.08, -1.73, 1.75), (1.84, 1.54, 3.5), 'wood', .18)
    m.box((0, -1.11, 1.1), (1.6, .18, 2.2), 'bark', .085)
    m.box((0, -2.05, .085), (2.55, 2.05, .17), 'timber', .08)
    # Двускатная крыша с треугольным фронтоном.
    gable = [(-3.42, 3.22), (3.42, 3.22), (3.42, 3.65), (0, 5.35), (-3.42, 3.65)]
    m.solid([(x, y, z) for y in (-2.85, 2.85) for x, z in gable],
            [tuple(range(5)), tuple(range(5, 10))] +
            [(j, (j+1)%5, (j+1)%5+5, j+5) for j in range(5)], 'roof', .19)
    m.cylinder((-1.83, .96, 4.92), .44, 2.12, 'granite')
    m.finish()
    m = Model('poi_safe', (3.5, 24))
    m.box((0, 0, .5), (1, 1, 1), 'safe', .13)
    m.finish()
    m = Model('poi_cage', (7, 22))
    m.cylinder((0, 0, .08), 1.2, .16, 'metal')
    m.ring((0, 0, 2.41), 1.11, .09, 'metal')
    for j in range(10):
        a = tau*j/10
        m.cylinder((1.1*cos(a), 1.1*sin(a), 1.25), .069, 2.38, 'metal')
    m.finish()
    m = Model('poi_firepit', (0, 18))
    for j in range(8):
        a = tau*j/8
        m.ball((cos(a), sin(a), .17), (.28, .38, .25),
               'stone' if j%2 else 'granite', (0, 0, a))
    for j in range(3):
        a = tau*j/3 + pi/2
        m.beam((1.25*cos(a), 1.25*sin(a), 0), (0, 0, 2.48), .078, 'bark')
    m.beam((0, 0, 1.33), (0, 0, 2.4), .043, 'iron')
    m.ball((0, 0, 1.03), (.48, .48, .41), 'iron')
    m.ring((0, 0, 1.29), .38, .068, 'metal')
    m.finish()
    m = Model('poi_workbench', (12, 18))
    m.box((0, 0, .5), (2, 1, 1), 'timber', .11)
    m.finish()
    m = Model('poi_dryer', (-8, 28))
    for s in (-1, 1):
        m.cylinder((s*1.72, 0, 1.1), .125, 2.28, 'wood')
    m.beam((-1.89, 0, 2.08), (1.89, 0, 2.08), .095, 'bark')
    m.finish()


def tower():
    m = Model('poi_tower', (32, 34), yaw=-24)
    half = 1.24
    for s in (-half, half):
        for t in (-half, half):
            m.cylinder((s, t, 4), .21, 8, 'wood')
            m.cylinder((s, t, 9.36), .12, 2.48, 'timber')
        m.beam((-half, s, .45), (half, s, 7.65), .112, 'timber')
        m.beam((half, s, .45), (-half, s, 7.65), .112, 'timber')
        m.beam((s, -half, 9.12), (s, half, 9.12), .095, 'wood')
    m.box((0, 0, 8), (3, 3, .36), 'timber', .12)
    m.box((0, -2.62, 3.93), (1.06, .23, 8.53), 'wood', .1, (-.294, 0, 0))
    m.solid([(-2,-2,10.43), (2,-2,10.43), (2,2,10.43), (-2,2,10.43), (0,0,12.41)],
            [(0,1,2,3), (0,1,4), (1,2,4), (2,3,4), (3,0,4)], 'roof', .14)
    m.finish()


def landmarks():
    camp()
    tower()
    slope = (stream_y(-11.99) - stream_y(-12.01))/.02
    angle = atan(slope) + pi/2
    landing = height(BRIDGE[0]+1.5*cos(angle), BRIDGE[1]+1.5*sin(angle))
    m = Model('poi_bridge', BRIDGE, z=landing-.05)
    m.yaw = angle
    m.box((0, 0, .105), (3, 1, .21), 'cut', .055)
    m.finish()
    m = Model('poi_van', (-38, -38), yaw=-32)
    m.box((0, 0, 1.43), (5, 2.2, 2.2), 'van', .47)
    m.box((1.53, 0, 1.78), (1.8, 2.23, .86), 'iron', .24)
    for x in (-1.53, 1.53):
        for y in (-1, 1):
            m.cylinder((x, y, .49), .49, .35, 'dark', (pi/2, 0, 0))
    m.finish()
    m = Model('poi_dugout', (-40, 5), yaw=-18)
    m.ball((0, 0, 0), (2, 1.5, 1.5), 'moss', half=True)
    door = Model('poi_cut', (-40, 5), yaw=-18)
    door.box((0, -1.38, .565), (1.05, 1.36, 1.10), 'dark', .22)
    recess(m.finish(), door)
    m = Model('poi_hollow_tree', (-38.5, 6.5), yaw=32)
    m.cylinder((0, 0, 2.5), 1, 5, 'bark', end_mat='cut')
    hollow = Model('poi_cut', (-38.5, 6.5), yaw=32)
    hollow.ball((0, -.87, 2.05), (.57, .81, 1.08), 'dark')
    recess(m.finish(), hollow)
    m = Model('poi_mailbox', MAILBOX)
    m.cylinder((0, 0, .5), .09, 1, 'wood')
    m.box((0, 0, 1.2), (.4, .4, .4), 'mail', .1)
    m.finish()
    # Просвет помечен пустышкой без геометрии.
    marker = bpy.data.objects.new('poi_exit', None)
    collection.objects.link(marker)
    marker.location = (*EXIT, height(*EXIT))
    marker.empty_display_size = 1.5



def camera(name, tilt, scale, center_z=0):
    data = bpy.data.cameras.new(name)
    data.type = 'ORTHO'
    data.ortho_scale = scale
    data.clip_end = 450
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.rotation_euler = (radians(tilt), 0, 0)
    obj.location = Vector((0, 0, center_z)) + obj.rotation_euler.to_matrix() @ Vector((0, 0, 200))
    return obj


def frame(cam, path, width, height_px):
    scene.camera = cam
    scene.render.filepath = str(path)
    scene.render.resolution_x = width
    scene.render.resolution_y = height_px
    bpy.ops.render.render(write_still=True)


def forest():
    # Группы заданы точками, чтобы кроны не закрывали мост, дом и проход на ЮВ.
    birches = [(-40, 35), (-36, 39), (-34, 30), (-29, 27), (-27, 38),
               (-23, 31), (-20, 23), (-39, 23)]
    firs = [(-14, 45), (21, 41), (42, 18), (47, 12), (-46, -26), (-36, -47)]
    deciduous = [
        (-47, 45), (-33, 46), (-46, 26), (-15, 13), (-4, 45), (8, 39),
        (25, 47), (46, 37), (-48, 9), (-24, 4), (27, 3), (46, -1),
        (-45, -12), (-16, -14), (3, -23), (38, -15), (47, -28),
        (-47, -40), (-22, -39), (-4, -46), (10, -48)]
    for kind, points in [('birch', birches), ('spruce', firs), ('deciduous', deciduous)]:
        for i, p in enumerate(points):
            m = cover('tree', p)
            r = rng.uniform(1.82, 2.24) if kind == 'birch' else rng.uniform(1.92, 2.5)
            h = rng.uniform(2.62, 3)
            z = rng.uniform(3.08, 3.5)
            m.cylinder((0, 0, h/2-.07), .28 if kind == 'birch' else .42, h,
                       'birch' if kind == 'birch' else 'bark')
            if kind == 'spruce':
                # Два мягких конуса с закруглёнными вершинами.
                profile = [(.68, -1), (.93, -.95), (1, -.83), (.97, -.68),
                           (.15, .87), (.085, .96), (0, 1)]
                for size, offset in ((1, -.45), (.76, .86)):
                    m.lathe((0, 0, z+offset), profile, 'spruce', scale=(r*size, r*size, r*.88))
            else:
                leaf = 'birch_leaf' if kind == 'birch' else ('leaf', 'lime', 'moss')[i%3]
                m.ball((0, 0, z), (r, r, r), leaf)
            m.finish()['species'] = kind
    bushes = [
        (-4, 30.9), (-49, 37), (-41, 46), (-24, 44), (-19, 34), (-29, 17),
        (-45, 15), (-19, 8), (-7, 37), (5, 48), (13, 35), (24, 22), (48, 28),
        (36, 10), (16, -4), (47, -10), (42, -24), (26, -42), (10, -33),
        (-10, -41), (-26, -48), (-33, -39), (-48, -32), (-41, -21), (-49, -3)]
    for i, p in enumerate(bushes):
        m = cover('bush', p)
        r = rng.uniform(.86, 1.2)
        m.cylinder((0, 0, .23), .16, .56, 'bark')
        m.ball((0, 0, r+.105), (r, r, r), 'bush' if i%3 else 'leaf')
        m.finish()
    for p in [(-37, 28), (-25, 21), (-20, 37), (-31, 32),
              (17, -15), (34, -22), (23, -35), (-16, -4), (4, 35), (-33, -31)]:
        m = cover('stump', p)
        m.cylinder((0, 0, .19), .5, .4, 'wood', end_mat='cut')
        m.finish()
    for p, count in zip([(-45, 19), (-31, 41), (-26, -6), (3, 42), (43, -19)], [5, 4, 6, 5, 4]):
        m = cover('mushrooms', p)
        for i in range(count):
            angle = tau*i/count
            x, y = (.77*cos(angle), .77*sin(angle)) if i else (0, 0)
            z = height(p[0]+x, p[1]+y) - m.origin[2]
            h = rng.uniform(.34, .58)
            m.cylinder((x, y, z + h/2), .114, h, 'birch')
            m.ball((x, y, z + h-.04), (.3, .3, .235), 'cap', half=True)
        m.finish()



def props():
    for x, y, angle in [
        (-33, 22, 21), (-24, 28, -35), (22, 34, 72), (39, 26, -34), (31, 18, 15),
        (-13, -21, -36), (-4, -5, -23), (-40, -7, 37)
    ]:
        length = rng.uniform(2.15, 3)
        u, v = cos(radians(angle))*length/2, sin(radians(angle))*length/2
        a, b = height(x-u, y-v), height(x+u, y+v)
        m = cover('log', (x, y), z=(a+b)/2, yaw=angle)
        m.cylinder((0, 0, .33), .35, length, 'wood', (0, pi/2-atan((b-a)/length), 0), 'cut')
        m.finish()
    for i, (x, y, r) in enumerate([
        (22, 28, 1.74), (26, 26, 1.18), (30, 21, 1.45), (36, 22, 1.8),
        (42, 33, 1.67), (38, 42, 1.28), (-34, -10, 1.4), (7, -34, 1.65)
    ]):
        m = cover('rock', (x, y), yaw=rng.uniform(-85, 85))
        m.ball((0, 0, .24*r), (r, .85*r, .72*r), 'granite' if i%3 == 0 else 'stone',
               (.05, rng.uniform(-.25, .25), 0))
        m.finish()
    for p in [(12, 17), (-20, -18), (-13.3, 27), (8.5, -15.5)]:
        m = cover('barrel', p)
        m.cylinder((0, 0, .55), .4, 1.1, 'wood')
        for z in (.19, .9):
            m.ring((0, 0, z), .395, .037, 'metal')
        m.finish()
    for p in [(24, -16), (29, -17.5), (28, -13.1)]:
        m = cover('hay', p)
        m.ball((0, 0, .84), (1.5, 1.5, 1.24), 'hay')
        m.finish()
    for p, yaw in [((-3.75, 24), 0), ((14, -28), 48)]:
        m = cover('woodpile', p, yaw=yaw)
        for row in range(3):
            for j in range(3-row):
                m.cylinder(((j - 1 + .5*row)*.51, 0, .245 + row*.443), .255, 2.45,
                           'wood', (pi/2, 0, 0), 'cut')
        m.finish()
    for i, p in enumerate([(42, 24), (6.6, -5)]):
        m = cover('wheelbarrow', p, yaw=(27, -32)[i])
        # Наклоняем кузов и колесо вместе, на гребне тачка лежит на боку.
        m.box((0, 0, .56), (1, .7, .6), 'timber', .115)
        m.ring((.59, 0, .31), .245, .066, 'iron', (pi/2, 0, 0))
        for s in (-1, 1):
            m.beam((-.98, s*.24, .45), (-.34, s*.24, .4), .051, 'bark')
        if i == 0:
            m.verts = [(x, .5-z, y+.35) for x, y, z in m.verts]
        m.finish()
    m = cover('cart', (19, -29), yaw=-22)
    m.box((0, 0, 1.02), (2.5, 1.2, .8), 'timber', .135)
    for s in (-1, 1):
        m.ring((.14, s*.69, .58), .485, .098, 'bark', (pi/2, 0, 0))
    m.finish()
    # Радиус до центра пруда 8 м. Капсула вытянута вдоль касательной.
    m = cover('boat', (-23.6, -24.8), z=WATER, yaw=41)
    bow = [(.6*cos(i*pi/12), .9+.6*sin(i*pi/12)) for i in range(7)]
    m.lathe((0, 0, .27), [(r, -z) for r, z in bow[::-1]]+bow,
            'timber', (0, pi/2, 0), scale=(2/3, 1, 1))
    m.ball((0, 0, .62), (1.16, .4, .11), 'bark')
    m.finish()


def markers():
    for i, p in enumerate(TRAPS, 1):
        # Одна ловушка задана внутри пруда. Показываем её на уровне воды.
        z = max(WATER, height(*p)) + (.033 if p in ROAD else .006)
        m = Model(f'trap_{i:02}', p, z=z)
        m.cylinder((0, 0, .034), .4, .068, 'trap')
        m.finish()
    for i, p in enumerate(SPAWNS, 1):
        who = 'poacher' if i == 6 else 'chameleon'
        m = Model(f'spawn_{who}_{i:02}', p, z=.17 if i == 6 else max(WATER, height(*p)))
        m.cylinder((0, 0, .25), .61, .5, who)
        m.finish()



def self_check(files):
    bpy.context.view_layer.update()
    ground = collection.objects['zone_ground']
    width, length = (v - 2*BORDER for v in ground.dimensions.xy)
    print(f'\n[MAP] Blender {bpy.app.version_string} | {width:.1f} x {length:.1f} m '
          f'(+ {BORDER} m border, ground {ground.dimensions.x:g} x {ground.dimensions.y:g} m)')
    assert abs(width-100) < .01 and abs(length-100) < .01
    covers = [o for o in collection.objects if o.name.startswith('cover_')]
    counts = Counter(o.name.split('_')[1] for o in covers)
    for name in ('trap', 'spawn'):
        counts[name] = sum(o.name.startswith(name+'_') for o in collection.objects)
    print('[MAP] ' + ', '.join(f'{key}={counts[key]}' for key in EXPECTED))
    trees = Counter(o['species'] for o in covers if 'species' in o)
    print(f'[MAP] Morph points={len(covers)} | ' + ', '.join(f'{k}={v}' for k, v in trees.items()))
    assert counts == EXPECTED, (counts, EXPECTED)
    assert trees == dict(birch=8, spruce=6, deciduous=21)
    assert len(covers) == 104
    for zone, expected in {
        'grove': dict(tree=8, log=2, stump=4),
        'ridge': dict(rock=6, log=3, wheelbarrow=1),
        'hayfield': dict(hay=3, stump=3, cart=1, woodpile=1),
        'pond': dict(barrel=1, boat=1),
    }.items():
        center, width, _ = ZONES[zone]
        actual = Counter(o.name.split('_')[1] for o in covers
                         if all(abs(a-b) <= width/2 for a, b in zip(o.location.xy, center)))
        assert all(actual[key] == n for key, n in expected.items()), (zone, actual)

    camp_center = collection.objects['zone_camp'].location.xy

    def in_camp(obj):
        return dist(obj.location.xy, camp_center) <= 12

    near = [o for o in covers if in_camp(o)]
    print(f'[MAP] Camp covers (r <= 12 m)={len(near)} | ' + ', '.join(
        f'{o.name} ({dist(o.location.xy, camp_center):.2f} m)' for o in near))
    barrel = collection.objects['cover_barrel_01']
    print(f'[MAP] Barrel (12, 17) to camp center={dist(barrel.location.xy, camp_center):.2f} m')
    assert len(near) == 2
    assert sum(in_camp(o) for o in collection.objects if o.name.startswith('trap_')) == 3
    assert all(dist(o.location.xy, EXIT) > 8 for o in covers if 'species' in o)
    distance = dist(collection.objects['poi_mailbox'].location.xy,
                    collection.objects['poi_cabin'].location.xy)
    print(f'[MAP] Mailbox -> cabin: {distance:.2f} m (68 +/- 5 m)')
    assert abs(distance - 68) <= 5
    for path in files:
        assert path.is_file() and path.stat().st_size > 0, path
        print('[MAP] Created:', path)
    print('[MAP] PASS', flush=True)


def main():
    setup()
    landscape()
    road()
    landmarks()
    forest()
    props()
    markers()
    workbench()
    top = camera('Camera_Top', 0, 112.5)
    aerial = camera('Camera_Aerial_45', 45, 145, -.75)
    plan = OUT / 'preview_top.png'
    overview = OUT / 'preview_aerial.png'
    blend = OUT / 'map-greybox.blend'
    frame(top, plan, 1600, 1600)
    frame(aerial, overview, 1920, 1080)
    scene.render.filepath = '//' + overview.name
    bpy.ops.wm.save_as_mainfile(filepath=str(blend), compress=True, relative_remap=False)
    self_check([blend, overview, plan])


if __name__ == '__main__':
    main()

