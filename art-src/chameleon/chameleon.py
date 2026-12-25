"""Хамелеон для Blender 5.3.1. Один метр = 1 BU. Вперёд -Y, вверх Z, слева +X.

blender --background --factory-startup --python-exit-code 1 --python chameleon.py
Или python chameleon.py в окружении с официальным модулем bpy.
Для просмотра при сохранении этого файла в Windows запустите Open_Live.cmd.

chameleon.fbx — игровая сетка. chameleon_smooth.fbx — вариант для крупных планов.
В Blender отключите модификатор Subdivision, чтобы увидеть игровую сетку.
Скрипт заменяет только свои объекты при повторном запуске.
"""

from math import cos, sin, pi, tau
from pathlib import Path

import bpy
import bmesh
from mathutils import Quaternion, Vector

OUT = Path(__file__).resolve().with_name("chameleon.fbx")
COLLECTION = "CHAMELEON"
MESH = "Chameleon"
RIG = "Chameleon_Rig"
TAG = "generated_by_chameleon_py"
PALETTE = {
    "mat_body": "7CB518",
    "mat_belly": "F4E04D",
    "mat_crest": "FF9F1C",
    "mat_eye_white": "FFFFFF",
    "mat_eye_pupil": "1B512D",
    "mat_mouth": "FF7B89",
}
GREEN, YELLOW, ORANGE, WHITE, DARK, PINK = range(6)
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
SIDES = (("L", 1), ("R", -1))
EYE_R = .053
TAIL_NAMES = [f"tail_{i:02}" for i in range(1, 7)]


def linear(hex_color):
    """Blender хранит RGB в линейном пространстве, палитра задана в sRGB."""
    def channel(i):
        c = int(hex_color[i:i + 2], 16) / 255
        return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return (channel(0), channel(2), channel(4), 1.0)


def material(name, color):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat[TAG] = True
    rgba = linear(color)
    mat.diffuse_color = rgba
    if bpy.app.version < (5, 0, 0):
        mat.use_nodes = True
    bsdf = next(node for node in mat.node_tree.nodes if node.type == 'BSDF_PRINCIPLED')
    bsdf.inputs["Base Color"].default_value = rgba
    rough = {"mat_eye_white": .31, "mat_eye_pupil": .30, "mat_mouth": .45}
    bsdf.inputs["Roughness"].default_value = rough.get(name, .64)
    return mat


def envelope(s, first, transitions):
    """Плавные нормированные веса вдоль оси сегмента. Максимум две кости.

    Каждый переход задаёт центр сустава, полуширину зоны и следующую кость.
    Раздельные области влияния исключают утечку весов на соседние детали.
    """
    for center, width, second in transitions:
        t = (s - center + width) / (2 * width)
        if t <= 0:
            break
        if t < 1:
            t = t * t * (3 - 2 * t)
            return {first: 1 - t, second: t}
        first = second
    return {first: 1.0}


def torso_weights(z):
    return envelope(z, "pelvis", [
        (.321, .047, "spine"), (.415, .046, "chest"), (.523, .027, "neck"),
        (.567, .016, "head"),
    ])


def basis(normal, ref=X):
    """Базис поперечного сечения с фиксированным ориентиром для шва."""
    n = normal.normalized()
    v = n.cross(ref).normalized()
    return v.cross(n), v


class Geometry:
    def __init__(self):
        self.points = []
        self.faces = []
        self.colors = []
        self.weights = []
        self.parts = {}

    def vertex(self, point, weights):
        index = len(self.points)
        self.points.append(tuple(point))
        self.weights.append({weights: 1.0} if isinstance(weights, str) else weights)
        return index

    def face(self, ids, color):
        self.faces.append(tuple(ids))
        self.colors.append(color)

    def ring(self, c, u, v, n, weights):
        return [self.vertex(c + cos(tau*i/n)*u + sin(tau*i/n)*v, weights)
                for i in range(n)]

    def join(self, a, b, color):
        """Соединяет два сечения или сечение и полюс."""
        n = max(len(a), len(b))
        for i in range(n):
            j = (i + 1) % n
            if len(a) == 1:
                f = (a[0], b[j], b[i])
            elif len(b) == 1:
                f = (a[i], a[j], b[0])
            else:
                f = (a[i], a[j], b[j], b[i])
            self.face(f, color(i) if callable(color) else color)

    def scale_patch(self, corners, size):
        """Ромб на спине вписан в грань, его края следуют за кожей."""
        p = [Vector(self.points[i]) for i in corners]
        center = sum(p, Vector()) / 4
        inset = []
        for i in range(4):
            point = center.lerp((p[i-1]+p[i])/2, size)
            inset.append(self.vertex(point, torso_weights(point.z)))
        for i in range(4):
            self.face((corners[i-1], corners[i], inset[i]), GREEN)
            self.face((corners[i], inset[(i+1) % 4], inset[i]), GREEN)
        self.face(inset, YELLOW)

    def tube(self, rows, n, color, ref=X):
        """Ряд (точка, радиус U, радиус V, веса). Нулевые радиусы на концах."""
        centers = [row[0] for row in rows]
        for k, (p, rx, ry, w) in enumerate(rows):
            if rx == 0:
                section = [self.vertex(p, w)]
            else:
                u, v = basis(centers[k+1] - centers[k-1], ref)
                section = self.ring(p, u * rx, v * ry, n, w)
            if k:
                self.join(last, section, color(k) if callable(color) else color)
            last = section

    def lathe(self, c, axis, profile, n, w, ref=X):
        """Тело вращения. В профиле заданы смещение, радиус и цвет полосы."""
        u, v = basis(axis, ref)
        for k, (d, radius, col) in enumerate(profile):
            p = c + d * axis
            section = (self.ring(p, u*radius, v*radius, n, w) if radius
                       else [self.vertex(p, w)])
            if k:
                self.join(last, section, col)
            last = section

    def spot(self, c, normal, width, height, col, w, n=7):
        """Низкая гранёная выпуклость с утопленной тыльной стороной."""
        normal = normal.normalized()
        v, u = basis(normal, Z)
        rim = self.ring(c, u*width, v*height, n, w)
        self.join([self.vertex(c - .003*normal, w)], rim, col)
        self.join(rim, [self.vertex(c + .0016*normal, w)], col)

    def mesh_data(self):
        mesh = bpy.data.meshes.new(MESH)
        mesh.from_pydata(self.points, [], self.faces)
        for name, hex_color in PALETTE.items():
            mesh.materials.append(material(name, hex_color))
        mesh.polygons.foreach_set("material_index", self.colors)
        # У зеркальных половин противоположный обход. Все оболочки замкнуты.
        bm = bmesh.new()
        bm.from_mesh(mesh)
        # Фиксируем разбиение вогнутых граней ладоней до экспорта.
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.shade_smooth()
        # Центры подошв остаются точно на плоскости пола даже после Subdivision.
        crease = mesh.attributes.new("crease_vert", 'FLOAT', 'POINT')
        for i in self.parts["soles"]:
            crease.data[i].value = 1.0
        for i in self.parts["spikes"]:
            crease.data[i].value = .62
        mesh.update()
        if mesh.validate(verbose=True):
            raise RuntimeError("Blender обнаружил ошибку в топологии")
        return mesh


def body(g):
    # z, центр по Y, полуширина, глубина спереди и сзади, полуугол грудки.
    # Центральная ось уходит вперёд на 52 мм за 37 см высоты.
    rows = [
        (.227,  .020, .054, .063, .056, 26),
        (.249,  .017, .085, .098, .083, 46),
        (.294,  .011, .105, .121, .106, 56),
        (.351,  .003, .110, .133, .114, 59),
        (.409, -.006, .101, .124, .110, 56),
        (.460, -.013, .089, .109, .099, 49),
        (.494, -.018, .081, .090, .089, 45),
        (.518, -.022, .067, .075, .074, 42),
        (.539, -.026, .054, .062, .061, 44),
        (.561, -.029, .054, .064, .061, 48),
        (.580, -.032, .046, .057, .054, 42),
    ]
    last = [g.vertex((0, .020, .214), "pelvis")]
    for band, (z, cy, rx, front, back, angle) in enumerate(rows):
        a = angle * pi / 180
        ring = []
        for i in range(-8, 8):
            k = abs(i)
            t = a*k/3 if k <= 3 else a + (pi - a)*(k-3)/5
            x = sin(t) * rx * (-1 if i < 0 else 1)
            y = cy - cos(t) * (front if t < pi/2 else back)
            ring.append(g.vertex((x, y, z), torso_weights(z)))
        if band == 0:
            g.join(last, ring, lambda i: YELLOW if 5 <= i < 11 else GREEN)
        else:
            for i in range(16):
                j = (i + 1) % 16
                quad = (last[i], last[j], ring[j], ring[i])
                if 3 <= band <= 6 and i in (1, 14):
                    g.scale_patch(quad, (.34, .63, .82, .54)[band-3])
                else:
                    g.face(quad, YELLOW if 5 <= i < 11 else GREEN)
        last = ring
    g.join(last, [g.vertex((0, -.032, .591), "head")], GREEN)

    # Шесть зубцов с общей линией основания по силуэту спины.
    def back_at(z):
        for lo, hi in zip(rows, rows[1:]):
            if lo[0] <= z <= hi[0]:
                t = (z - lo[0]) / (hi[0] - lo[0])
                return (lo[1] + lo[4])*(1-t) + (hi[1] + hi[4])*t
        raise ValueError(z)

    g.parts["spikes"] = []
    for i, size in enumerate((.023, .026, .029, .030, .029, .026)):
        z = .347 + i * .032
        a, b = z - .020, z + .020
        base = [g.vertex((s*.016, back_at(h)-.009, h), torso_weights(h))
                for h, s in ((a, -1), (a, 1), (b, 1), (b, -1))]
        tip = g.vertex((0, back_at(z)+size, z-.009), torso_weights(z))
        g.parts["spikes"].append(tip)
        g.face(base, ORANGE)
        g.join(base, [tip], ORANGE)


def head(g):
    # Горизонтальные сечения. Линии губ встроены в поверхность морды.
    # Число в конце поднимает уголки рта относительно кончика носа.
    rows = [
        (.510, -.094, .070, .109, .086, .004),
        (.528, -.089, .098, .146, .111, .007),
        (.545, -.088, .107, .156, .126, .022),
        (.550, -.088, .109, .157, .127, .019),
        (.558, -.088, .110, .157, .128, .014),
        (.563, -.088, .111, .158, .129, .011),
        (.581, -.087, .114, .155, .131, .005),
        (.601, -.084, .114, .134, .125, .000),
        (.625, -.078, .103, .109, .114, .000),
        (.647, -.066, .085, .087, .095, .000),
        (.659, -.051, .059, .070, .075, .000),
        (.671, -.042, .037, .048, .052, .000),
    ]
    last = [g.vertex((0, -.089, .508), "head")]
    for j, (z, cy, rx, front, back, lift) in enumerate(rows):
        section = []
        for i in range(-10, 10):
            t = i*pi/10
            c = cos(t)
            height = z + lift * min(1.0, abs(i/4)**2)
            if 2 <= j <= 5:
                # Тонкие уголки и чуть приоткрытая середина рта.
                factor = (1.32, 1.27, .91, .55, .25)[min(4, abs(i))]
                mid = .554 + .017*min(1.0, abs(i/4)**2)
                height = mid + (height - mid) * factor
                height += .004 * sin(t) * max(0, c)
            # На затылке раздвигаем петли губ, чтобы не образовалась складка.
            depth = front if c > 0 else back
            if c < 0 and 1 <= j <= 6:
                w = min(1.0, -c * 2.4)
                h_back, rear = ((.530, .019), (.541, .030), (.551, .037),
                                (.562, .041), (.572, .043), (.582, .044))[j-1]
                height += w*(h_back - height)
                depth += w*(rear - cy - back)
            p = (sin(t)*rx*(1 - .16*max(0, c)), cy - c*depth, height)
            section.append(g.vertex(p, "head"))

        def color(i):
            d = abs(i - 9.5)
            if j <= 2 and d < 4:
                return YELLOW
            if 3 <= j <= 5 and d < 4:
                return DARK
            return GREEN

        g.join(last, section, color)
        last = section
    g.join(last, [g.vertex((0, -.040, .675), "head")], GREEN)

    # Высокий шлем с изломом у задней кромки, наклонённый назад.
    profile = [
        (.628, -.049, .055, .097),
        (.649, -.040, .056, .096),
        (.680, -.018, .043, .078),
        (.718,  .023, .025, .049),
        (.743,  .053, .012, .023),
    ]
    last = [g.vertex((0, -.056, .610), "head")]
    for z, y, rx, ry in profile:
        ring = g.ring(Vector((0, y, z)), X*rx, Y*ry, 8, "head")
        g.join(last, ring, ORANGE)
        last = ring
    g.join(last, [g.vertex((0, .077, .755), "head")], ORANGE)

    for _, s in SIDES:
        g.spot(Vector((s*.030, -.227, .587)), Vector((s*.40, -.72, .62)),
               .006, .0045, DARK, "head", 7)
    # Крошечный зуб выглядывает из-под верхней губы.
    last = [g.vertex((-.022, -.238, .570), "head")]
    for z, x, y, w, h in ((.568, -.022, -.241, .011, .004),
                          (.565, -.022, -.242, .012, .004),
                          (.553, -.020, -.243, .011, .004),
                          (.551, -.019, -.243, .009, .003)):
        ring = [g.vertex((x + w*u, y + h*v - .002*u, z + .001*u), "head")
                for u, v in ((-1,-.7), (-.8,-1), (.8,-1), (1,-.7),
                             (1,.7), (.8,1), (-.8,1), (-1,.7))]
        g.join(last, ring, WHITE)
        last = ring
    g.join(last, [g.vertex((-.019, -.243, .550), "head")], WHITE)


def tongue(g):
    """Мягкая лента с загнутым вбок кончиком. Корень спрятан внутри улыбки."""
    path = [
        (.012, -.215, .552, 0, 0),
        (.016, -.233, .552, .022, .007),
        (.021, -.248, .552, .025, .009),
        (.030, -.263, .550, .026, .010),
        (.042, -.273, .537, .027, .012),
        (.051, -.277, .518, .028, .012),
        (.060, -.280, .504, .026, .013),
        (.068, -.281, .494, .018, .010),
        (.074, -.282, .488, 0, 0),
    ]
    centers = [Vector(row[:3]) for row in path]
    last = [g.vertex(centers[0], "tongue")]
    for k in range(1, len(path)-1):
        u, v = basis(centers[k+1]-centers[k-1])
        w, h = path[k][3:]
        # Небольшая продольная бороздка плавно сходит на нет к кончику.
        ring = g.ring(centers[k], u*w, v*h, 12, "tongue")
        groove = (.001, .004, .006, .006, .005, .003, .001)[k-1]
        g.points[ring[3]] = tuple(centers[k] + v*(h-groove))
        g.join(last, ring, PINK)
        last = ring
    g.join(last, [g.vertex(centers[-1], "tongue")], PINK)


def eyeball(g, name, center, look, s):
    # Воронка принадлежит голове. Шарик, зрачок и блик вращаются как одно целое.
    socket = Vector((s*.61, -.79, .12)).normalized()
    g.lathe(center, socket, [
        (-.089, 0, GREEN), (-.062, .068, GREEN), (-.036, .071, GREEN),
        (-.021, .065, YELLOW), (-.005, .058, YELLOW),
        (-.003, .049, YELLOW), (-.029, 0, YELLOW),
    ], 12, "head", Z)

    # Маленькие приподнятые дуги вдоль верхнего края воронок.
    up, across = basis(socket, Z)
    brow = []
    for a, radius in ((-.91, 0), (-.68, .006), (-.32, .007),
                      (.06, .0058), (.36, .004), (.54, 0)):
        a += .14*s
        p = center - .011*socket + .061*(cos(a)*up - s*sin(a)*across)
        brow.append((p, radius, radius, "head"))
    g.tube(brow, 5, DARK, ref=socket)

    start = len(g.points)
    profile = [(-EYE_R, 0, WHITE)]
    for deg in (149, 119, 90, 67, 48, 30, 16):
        a = deg*pi/180
        profile.append((EYE_R*cos(a), EYE_R*sin(a), DARK if deg < 30 else WHITE))
    profile.append((EYE_R, 0, DARK))
    g.lathe(center, look, profile, 16, name, Z)
    # Два блика движутся вместе со зрачком при слежении за целью.
    right, up = basis(look)
    for dx, dz, r in ((-.18, .22, .0098), (.19, -.10, .004)):
        n = (look + dx*right + dz*up).normalized()
        g.lathe(center, n, [(.042, 0, WHITE), (.053, r, WHITE),
                            (.055, 0, WHITE)], 7, name)
    g.parts[name] = range(start, len(g.points))


def skeleton():
    """name -> (начало, конец, родитель). Координаты в системе меша."""
    bones = {}
    spine = [Vector(p) for p in [
        (0, 0, 0), (0, 0, .258), (0, .013, .321), (0, -.007, .415),
        (0, -.025, .523), (0, -.044, .567), (0, -.107, .651),
    ]]
    parent = None
    for i, name in enumerate(("root", "pelvis", "spine", "chest", "neck", "head")):
        bones[name] = (spine[i], spine[i+1], parent)
        parent = name
    for side, s in SIDES:
        center = Vector((s*.099, -.157, .629))
        # Зеркальные точки вращения. Один глаз следит за языком, другой отвлёкся.
        gaze = Vector((-.20, -1, -.29) if s > 0 else (.25, -1, .46)).normalized()
        bones["eye_"+side] = (center, center + .046*gaze, "head")
        for part, parent, names, coords in [
            ("arm", "chest", ("upper", "lower", "hand"), [
                (.078, -.025, .488), (.137, .001, .380),
                (.154, -.075, .292), (.164, -.117, .229)]),
            ("leg", "pelvis", ("upper", "lower", "foot"), [
                (.057, .010, .283), (.081, -.011, .154),
                (.090, .001, .042), (.109, -.129, .014)]),
        ]:
            joints = [Vector((s*x, y, z)) for x, y, z in coords]
            for i, ending in enumerate(names):
                name = f"{part}_{side}_{ending}"
                bones[name] = (joints[i], joints[i+1], parent)
                parent = name
    bones["tongue"] = (Vector((.012,-.215,.552)), Vector((.074,-.282,.488)), "head")
    return bones


def limb(g, bones, side, s, leg=False):
    """Единая оболочка от сустава до запястья или щиколотки."""
    prefix = ("leg" if leg else "arm") + "_" + side + "_"
    a, b = prefix+"upper", prefix+"lower"
    c = prefix + ("foot" if leg else "hand")
    p, q, parent = bones[a]
    r = bones[b][1]
    # Параметр длины равен 0, 1, 2 в трёх суставах.
    if leg:
        profile = [
            (-.22, 0), (-.08, .036), (.20, .051), (.47, .049),
            (.81, .033), (1, .030), (1.19, .031), (1.42, .036),
            (1.73, .028), (1.98, .020), (2.16, .017), (2.27, 0),
        ]
    else:
        profile = [
            (-.17, 0), (-.04, .025), (.14, .032), (.38, .027),
            (.82, .020), (1, .021), (1.16, .021), (1.46, .025),
            (1.80, .018), (2.03, .014), (2.14, 0),
        ]
    sections = []
    for t, radius in profile:
        pos = p.lerp(q, t) if t <= 1 else q.lerp(r, t-1)
        w = envelope(t, parent, [(-.05, .26, a), (1, .31, b), (2, .22, c)])
        sections.append((pos, radius, radius*(1.08 if leg else 1), w))
    g.tube(sections, 8, GREEN, ref=X*s)
    if leg:
        foot(g, c, r, s)
    else:
        hand(g, c, r, bones[c][1], s)


def hand(g, name, wrist, end, s):
    # Контур двух групп пальцев (2 + 3). Впадина между ними проходит насквозь.
    # Размеры плоского контура заданы в миллиметрах.
    outline = [
        (-12, 0), (-23, 12), (-29, 29), (-29, 51), (-25, 65),
        (-21, 70), (-18, 66), (-14, 68), (-10, 63), (-12, 52),
        (-8, 41), (-4, 33), (1, 31), (7, 42), (13, 57),
        (10, 73), (13, 78), (16, 75), (20, 79), (23, 75),
        (27, 75), (32, 63), (34, 41), (29, 21), (14, 4), (7, -3),
    ]
    d = (end - wrist).normalized()
    u, n = basis(d, Vector((s*.78, .62, 0)))
    for layer, depth in enumerate((-.012, 0, .012)):
        section = []
        for x, y in outline:
            # Скруглённые рёбра ладони и более тонкие кончики.
            scale = 1 if not depth else .86
            x, y = x*scale, 32 + (y-32)*scale
            h = depth * (1.18 - max(0, y-18)*.009)
            section.append(g.vertex(wrist + u*x*.001 + d*y*.001 + n*h, name))
        if layer:
            g.join(last, section, lambda i: PINK if 8 <= i <= 14 else GREEN)
        if layer != 1:
            g.face(section, GREEN)
        last = section


def foot(g, name, ankle, s):
    # Пятка, подушечка и четыре расходящихся цепких пальца на уровне пола.
    origin = Vector((ankle.x, ankle.y, 0))
    forward = Vector((s*.15, -1, 0)).normalized()
    out = Vector((s, .15, 0)).normalized()
    last = [g.vertex(origin + forward*.021, name)]
    g.parts.setdefault("soles", []).append(last[0])
    for z, shift, w, length in [
        (0, .024, .041, .063), (.010, .025, .049, .071),
        (.024, .020, .045, .062), (.040, .004, .031, .043),
    ]:
        ring = g.ring(origin + forward*shift + Z*z, out*w, forward*length, 10, name)
        g.join(last, ring, YELLOW)
        last = ring
    g.join(last, [g.vertex(origin + .053*Z, name)], YELLOW)

    for i, length in zip((-1.5, -.5, .5, 1.5), (.114, .142, .145, .121)):
        start = origin + out*(i*.018) + forward*.041
        end = origin + out*(i*.039) + forward*length
        u = Z.cross(end-start).normalized()
        last = [g.vertex(start + .012*Z, name)]
        for t, w, h in ((.22, .015, .014), (.68, .013, .010), (.89, .012, .008)):
            c = start.lerp(end, t) + Z*h
            ring = g.ring(c, Z*h, u*w, 6, name)
            g.join(last, ring, YELLOW)
            last = ring
        g.join(last, [g.vertex(end + Z*.004, name)], YELLOW)


def tail(g, bones):
    # Плоскость витка развёрнута относительно сагиттальной плоскости.
    # Сбоку виден просвет между витками, сзади читается спираль.
    h = Vector((.76, .65, 0)).normalized()
    center = Vector((.026, .187, .194)) + h*.067
    path = [
        (Vector((0, .075, .303)), 0),
        (Vector((0, .084, .303)), .041),
        (Vector((0, .118, .294)), .037),
        (Vector((.004, .148, .277)), .031),
        (Vector((.014, .172, .251)), .026),
        (Vector((.024, .185, .221)), .022),
    ]
    for j in range(29):
        f = j/28
        a = pi + tau * 1.35 * f
        r = .067 - .055*f
        pos = center + r*(cos(a)*h + sin(a)*Z)
        path.append((pos, .019 - .014*f))
    path.append((path[-1][0] + (path[-1][0]-path[-2][0]).normalized()*.004, 0))

    # Кости идут по хордам, автопривязка по длине дуги непрерывной спирали.
    joints = [1, 4, 8, 14, 20, 27, len(path)-1]
    dist = [0.]
    for (p, _), (q, _) in zip(path, path[1:]):
        dist.append(dist[-1] + (q-p).length)
    transitions = []
    parent = "pelvis"
    for i, name in enumerate(TAIL_NAMES):
        a, b = joints[i:i+2]
        bones[name] = (path[a][0], path[b][0], parent)
        half = min(dist[b]-dist[a], dist[a]-dist[joints[i-1]])*.46 if i else .027
        transitions.append((dist[a], half, name))
        parent = name
    sections = [(p, r, r, envelope(d, "pelvis", transitions))
                for (p, r), d in zip(path, dist)]
    # Один и тот же ориентир поперёк плоскости витка исключает поворот шва.
    g.tube(sections, 8, lambda k: YELLOW if k >= 31 else GREEN, ref=h.cross(Z))


def build():
    g = Geometry()
    bones = skeleton()
    body(g)
    head(g)
    tongue(g)
    for side, s in SIDES:
        eye = "eye_"+side
        p, q, _ = bones[eye]
        eyeball(g, eye, p, (q-p).normalized(), s)
        limb(g, bones, side, s)
        start = len(g.points)
        limb(g, bones, side, s, leg=True)
        g.parts["leg_"+side] = range(start, len(g.points))
    start = len(g.points)
    tail(g, bones)
    g.parts["tail"] = range(start, len(g.points))
    return g, bones


def collection_for_model():
    """Повторный запуск сохраняет посторонние данные открытой сцены."""
    scene = bpy.context.scene
    col = bpy.data.collections.get(COLLECTION)
    if col is None:
        col = bpy.data.collections.new(COLLECTION)
    if col not in scene.collection.children_recursive:
        scene.collection.children.link(col)
    for name in (MESH, RIG):
        obj = bpy.data.objects.get(name)
        if obj and not obj.get(TAG):
            raise RuntimeError(f"Имя {name} занято. Запустите в чистой сцене.")
    for name in PALETTE:
        mat = bpy.data.materials.get(name)
        if mat and not mat.get(TAG):
            raise RuntimeError(f"Материал {name} уже существует. Нужна чистая сцена.")
    for name in (MESH, RIG):
        obj = bpy.data.objects.get(name)
        if obj:
            data = obj.data
            bpy.data.objects.remove(obj, do_unlink=True)
            if data.users == 0:
                (bpy.data.meshes if name == MESH else bpy.data.armatures).remove(data)
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    return col


def new_object(col, name, data):
    obj = bpy.data.objects.new(name, data)
    obj[TAG] = True
    col.objects.link(obj)
    return obj


def armature(col, bones):
    rig = new_object(col, RIG, bpy.data.armatures.new(RIG))
    rig.data.display_type = 'STICK'
    # EditBone создаются только в EDIT. Область экрана и 3D View не нужны.
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    try:
        edit = rig.data.edit_bones
        for name, (start, end, parent) in bones.items():
            b = edit.new(name)
            b.head, b.tail = start, end
            if parent:
                b.parent = edit[parent]
                b.use_connect = (b.head - b.parent.tail).length < 1e-6 and parent != "root"
            if name.startswith("eye_"):
                b.align_roll(Z)  # Локальная Y смотрит по центру зрачка, Z вверх.
            elif name.startswith("tail_"):
                b.align_roll(Vector((.65, -.76, 0)))
            else:
                b.align_roll(-Y)
    finally:
        bpy.ops.object.mode_set(mode='OBJECT')
    return rig


def bind(obj, rig, weights):
    obj.parent = rig
    groups = {bone.name: obj.vertex_groups.new(name=bone.name)
              for bone in rig.data.bones if bone.name != "root"}
    for i, row in enumerate(weights):
        for name, weight in row.items():
            groups[name].add([i], weight, 'REPLACE')
    mod = obj.modifiers.new("Skin", 'ARMATURE')
    mod.object = rig
    mod.use_vertex_groups = True
    mod.use_bone_envelopes = False  # Оболочки уже пересчитаны в веса для FBX.


def export_fbx(obj, rig, path):
    # Обе матрицы единичные. Единицы хранятся в метаданных FBX, без x100 на риге.
    with bpy.context.temp_override(selected_objects=[obj, rig], active_object=rig):
        result = bpy.ops.export_scene.fbx(
            filepath=str(path), check_existing=False,
            use_selection=True, object_types={'MESH', 'ARMATURE'},
            global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            axis_forward='-Y', axis_up='Z', use_space_transform=True,
            bake_space_transform=True, add_leaf_bones=False, bake_anim=False,
            use_triangles=True, use_mesh_modifiers=True, mesh_smooth_type='FACE',
            use_custom_props=False, embed_textures=False,
        )
    if 'FINISHED' not in result or not path.is_file():
        raise RuntimeError(f"Экспорт {path} не выполнен")


def test_stance(rig, arm_angle, leg_angle):
    """Направляем сегменты в пространстве рига, компенсируя поворот родителя."""
    for side, s in SIDES:
        arm = Vector((s*cos(arm_angle), 0, -sin(arm_angle)))
        leg = Vector((s*sin(leg_angle), 0, -cos(leg_angle)))
        for chain, targets in (("arm", (arm, arm, arm)), ("leg", (leg, leg, None))):
            parent_delta = Quaternion()
            tip = "hand" if chain == "arm" else "foot"
            for suffix, target in zip(("upper", "lower", tip), targets):
                b = rig.pose.bones[f"{chain}_{side}_{suffix}"]
                rest = b.bone.matrix_local.to_quaternion()
                delta = (rest @ Y).rotation_difference(target) if target else Quaternion()
                b.rotation_quaternion = rest.inverted() @ parent_delta.inverted() @ delta @ rest
                parent_delta = delta


def check_poses(obj, rig, parts):
    """Проверка зазора в трёх позах на вычисленном меше, без ключей."""
    saved = [(b, b.rotation_quaternion.copy()) for b in rig.pose.bones
             if b.name.startswith(("arm_", "leg_"))]
    deps = bpy.context.evaluated_depsgraph_get()
    legs = [i for side, _ in SIDES for i in parts["leg_"+side]]
    try:
        for label, angles in (("REST", None), ("T", (0, 0)), ("A", (pi/4, pi/15))):
            if angles:
                test_stance(rig, *angles)
            bpy.context.view_layer.update()
            evaluated = obj.evaluated_get(deps)
            verts = evaluated.data.vertices
            # Строгое разделение ВСЕХ вершин плоскостью Y = const гарантирует,
            # что и треугольники ног и хвоста не могут пересекаться.
            gap = min(verts[i].co.y for i in parts["tail"]) - max(verts[i].co.y for i in legs)
            if gap <= 0:
                raise RuntimeError(f"{label}: нет гарантированного зазора хвост/ноги")
            print(f"{label}: tail/legs Y gap >= {gap*1000:.2f} mm")
    finally:
        for b, q in saved:
            b.rotation_quaternion = q
        bpy.context.view_layer.update()


def check(obj, rig, g, bones):
    data = obj.data
    data.calc_loop_triangles()
    triangles = len(data.loop_triangles)
    z = [(obj.matrix_world @ v.co).z for v in data.vertices]
    height = max(z) - min(z)
    if not .70 <= height <= .80:
        print(f"WARNING: высота {height:.4f} м вне 0.70–0.80 м")
    if not 2500 <= triangles <= 4000:
        raise RuntimeError(f"Нарушен бюджет треугольников: {triangles}")
    actual = rig.data.bones
    for name in ("eye_L", "eye_R", "tail_06"):
        if name not in actual:
            raise RuntimeError(f"Не найдена кость {name}")
    if set(actual.keys()) != set(bones):
        raise RuntimeError("Набор костей не совпадает с заданным")
    for name, (p, q, parent) in bones.items():
        b = actual[name]
        if (b.parent.name if b.parent else None) != parent:
            raise RuntimeError(f"Неверный родитель {name}")
        if (b.head_local - p).length > 1e-6 or (b.tail_local - q).length > 1e-6:
            raise RuntimeError(f"Смещение кости {name}")
    for side, _ in SIDES:
        eye = "eye_"+side
        for i in g.parts[eye]:
            weights = data.vertices[i].groups
            if (len(weights) != 1 or obj.vertex_groups[weights[0].group].name != eye
                    or abs(weights[0].weight - 1) > 1e-6):
                raise RuntimeError(f"Нарушена независимая привязка {eye}")
    if any(abs(sum(vg.weight for vg in v.groups)-1) > 1e-5 for v in data.vertices):
        raise RuntimeError("Веса не нормированы")
    if (max(obj.matrix_world.translation.length, rig.matrix_world.translation.length,
            actual["root"].head_local.length, abs(min(z))) > 1e-6):
        raise RuntimeError("Pivot должен совпадать с (0, 0, 0) на уровне пола")
    check_poses(obj, rig, g.parts)
    return triangles, len(actual), min(z), max(z)


def main():
    g, bones = build()
    col = collection_for_model()
    rig = armature(col, bones)
    obj = new_object(col, MESH, g.mesh_data())
    bind(obj, rig, g.weights)
    bpy.context.view_layer.update()
    triangles, count, low, high = check(obj, rig, g, bones)
    export_fbx(obj, rig, OUT)
    # Оставляем базовую топологию и веса доступными для редактирования.
    # Вторая копия FBX содержит уже вычисленную поверхность.
    sub = obj.modifiers.new("Subdivision", 'SUBSURF')
    sub.levels = sub.render_levels = 2
    bpy.context.view_layer.update()
    detailed = obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    dense_tris = len(detailed.loop_triangles)
    if abs(min(v.co.z for v in detailed.vertices)) > 1e-6:
        raise RuntimeError("После сглаживания ступни потеряли контакт с полом")
    if OUT.stem != "chameleon_live":
        export_fbx(obj, rig, OUT.with_stem(OUT.stem + "_smooth"))
    print(f"Subdivision: {dense_tris} triangles")
    print(f"FBX: {OUT}")
    print(f"Triangles: {triangles} | Bones: {count} | "
          f"BBox Z: [{low:.4f}, {high:.4f}] m | Height: {high-low:.4f} m")
    return obj, rig


if __name__ == "__main__":
    main()
