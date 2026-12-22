"""Браконьер в костюме медведя для Blender 5.3.1.
Запуск в отдельном процессе из папки со скриптом
blender -b --factory-startup --python-exit-code 1 -P poacher.py -- --save-blend

FBX создаётся рядом со скриптом. Флаг --save-blend также сохраняет
Poacher_Rig.blend с отключаемым Subdivision для просмотра крупным планом.
Экспорт выполняется до добавления модификатора. Лицевая сторона -Y,
вверх +Z, правая рука -X. Единица длины равна одному метру.
"""
from pathlib import Path
from math import sin, cos, pi, radians
import sys
import bpy
from mathutils import Vector as V, Quaternion

OUT = Path(__file__).resolve().parent
TAU = 2*pi
FUR, BELLY, SKIN, HAIR, SOLE, METAL, WOOD, NET = range(8)
COLORS = [
    ('mat_bear_fur', '4A3728'), ('mat_bear_belly', 'C89B6D'),
    ('mat_skin', 'E8B99B'), ('mat_hair', '3B2A1E'),
    ('mat_boot_sole', '2E211A'), ('mat_net_metal', '8A8A8A'),
    ('mat_net_wood', '8B6B4A'), ('mat_net_mesh', '3E6B4F')]
SIDES = ((1, 'L'), (-1, 'R'))
GRIP = V((-.622, -.241, .773))
SHAFT = V((-.449, -.337, .829)).normalized()


def linear(hexcolor):
    def channel(i):
        c = int(hexcolor[i:i+2], 16)/255
        return c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4
    return tuple(channel(i) for i in (0, 2, 4)) + (1.,)


def material(i):
    name, code = COLORS[i]
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = linear(code)
    mat.metallic = .72 if i == METAL else 0
    mat.roughness = .36 if i == METAL else (.73 if i in (SKIN, WOOD) else .91)
    bs = mat.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Base Color'].default_value = mat.diffuse_color
    bs.inputs['Roughness'].default_value = mat.roughness
    bs.inputs['Metallic'].default_value = mat.metallic
    return mat


class Surface:
    """A ring is ordered CCW as seen from its positive axis."""
    def __init__(self):
        self.verts, self.groups, self.faces, self.ids = [], [], [], []
        self.region = 'body'

    def point(self, xyz):
        self.verts.append(tuple(xyz))
        self.groups.append(self.region)
        return len(self.verts)-1

    def face(self, indices, color):
        self.faces.append(tuple(indices))
        self.ids.append(color)

    def join(self, a, b, color):
        for i in range(len(a)):
            j = (i+1) % len(a)
            self.face((a[i], a[j], b[j], b[i]), color(i) if callable(color) else color)

    def loft(self, loops, color, caps=True):
        rings = [[self.point(p) for p in row] for row in loops]
        for a,b in zip(rings, rings[1:]):
            self.join(a, b, color)
        if caps:
            self.face(reversed(rings[0]), color)
            self.face(rings[-1], color)

    def stack(self, rows, n, color, phase=0):
        self.loft([[(x+rx*sin(t), y-ry*cos(t), z) for t in angles(n,phase)]
                   for z,x,y,rx,ry in rows], color)

    def oval(self, center, radii, color, n=8, m=5):
        x,y,z = center
        a,b,c = radii
        rings = []
        for j in range(1, m):
            p = pi*(j/m-.5)
            rings.append([self.point((x+a*cos(p)*sin(t), y-b*cos(p)*cos(t),
                                      z+c*sin(p))) for t in angles(n)])
        for a0,b0 in zip(rings,rings[1:]):
            self.join(a0,b0,color)
        for ring,h in [(rings[0][::-1],z-c), (rings[-1],z+c)]:
            k = self.point((x,y,h))
            for i,v in enumerate(ring):
                self.face((v,ring[(i+1)%n],k), color)

    def tube(self, rows, n, color, ref=(0,1,0)):
        """Rows contain centre, transverse radius and depth along ref."""
        points = [V(r[0]) for r in rows]
        loops = []
        for i,(p,rx,ry) in enumerate(rows):
            d = (points[min(i+1,len(rows)-1)]-points[max(0,i-1)]).normalized()
            u = V(ref).cross(d).normalized()
            v = d.cross(u)
            loops.append([points[i]+rx*sin(t)*u-ry*cos(t)*v for t in angles(n)])
        self.loft(loops, color)

    def object(self, name, coll, mats):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        slots = sorted(set(self.ids))
        for i in slots:
            mesh.materials.append(mats[i])
        for poly,i in zip(mesh.polygons,self.ids):
            poly.material_index = slots.index(i)
            poly.use_smooth = i != NET
        if mesh.validate():
            raise ValueError(f'{name}: invalid mesh')
        mesh.update()
        ob = bpy.data.objects.new(name,mesh)
        coll.objects.link(ob)
        return ob


def angles(n, phase=0):
    return [TAU*i/n+phase for i in range(n)]


def costume(g):
    # Shared topology for the sewn-in oval. Two close columns describe the welt.
    g.region = 'body'
    rows = [ # Z, Y, X radius, depth, half angle of bib
        (.564,.022,.158,.147,.44),
        (.603,.010,.275,.232,.44),
        (.641,-.016,.329,.28,.361),
        (.677,-.024,.353,.309,.585),
        (.726,-.048,.371,.342,.713),
        (.782,-.062,.375,.362,.76),
        (.855,-.066,.379,.372,.775),
        (.937,-.070,.361,.357,.786),
        (1.030,-.057,.325,.328,.764),
        (1.116,-.048,.296,.285,.682),
        (1.178,-.049,.293,.26,.471),
        (1.213,-.050,.306,.242,.252),
        (1.263,-.044,.326,.228,.171),
        (1.37,-.047,.335,.203,.64),
        (1.45,-.064,.257,.166,.71),
        (1.463,-.081,.131,.123,.87)]
    last = None
    for j,(z,y,rx,ry,w) in enumerate(rows):
        ts = [0,w*.34,w*.67,w,w+.066]+[w+.066+(pi-w-.066)*k/6 for k in range(1,7)]
        ring = []
        for i in range(-10,10):
            t = ts[abs(i)]*(1 if i>=0 else -1)
            welt = (0.008 if abs(i)<=3 else -.003 if abs(i)==4 else 0) if 2<=j<=11 else 0
            h = z
            if j in (2,11) and abs(i)<=3:
                h += (.032 if j==11 else -.019)*(1-(i/3)**2)
            if j in (13,14,15):
                h -= (.035,.047,.049)[j-13]*max(0,cos(t))**4
            if j in (3,4,5):
                # Small compression folds across the flanks, tapering into the bib.
                welt += (.007,-.009,.007)[j-3]*min(1,max(0,(abs(i)-3)*.65))
                h += .009*sin(3*t+.4*j)*min(1,abs(i)/4)
            ring.append(g.point(((rx+welt)*sin(t),y-(ry+welt)*cos(t),h)))
        if last:
            g.join(last,ring,lambda k: BELLY if 2<j<=11 and 7<=k<13 else FUR)
        else:
            g.face(reversed(ring),FUR)
        last = ring
    g.face(last,FUR)
    for s,side in SIDES:
        g.region = 'leg_'+side
        g.stack([(z,x*s,y,r,d) for z,x,y,r,d in [
            (.115,.193,.018,.112,.123),(.158,.194,.015,.151,.148),
            (.193,.193,.009,.166,.169),(.214,.194,.012,.147,.154),
            (.247,.19,.008,.159,.165),(.281,.19,.005,.154,.162),
            (.353,.185,-.011,.146,.155),(.414,.183,-.018,.154,.167),
            (.455,.181,-.012,.151,.165),(.535,.177,.006,.173,.188),
            (.641,.17,.011,.179,.213),(.714,.161,.008,.159,.178),
            (.751,.151,.006,.121,.136)]], 10, FUR)
        g.region = 'leg_'+side+'_foot'
        x = .195*s
        g.stack([(z,x,y,r,d) for z,y,r,d in [
            (0,-.067,.116,.17),(0,-.067,.142,.206),(.017,-.071,.16,.222),
            (.046,-.074,.167,.222),(.065,-.068,.163,.212)]],12,SOLE)
        g.stack([(z,x,y,r,d) for z,y,r,d in [
            (.042,-.063,.162,.213),(.087,-.065,.173,.217),
            (.142,-.039,.151,.178),(.182,.002,.123,.13)]],12,FUR)
        for k in (-1,0,1):
            g.oval((x+k*.095,-.229+.032*abs(k),.087),
                   (.068,.086-.009*abs(k),.068-.008*abs(k)),FUR,8,4)
        g.region = 'arm_'+side
        g.tube([((x*s,y,z),r,d) for x,y,z,r,d in [
            (.568,-.15,.85,.081,.09),(.559,-.14,.877,.122,.128),
            (.552,-.132,.902,.128,.136),(.54,-.122,.927,.118,.125),
            (.531,-.113,.951,.136,.143),(.513,-.096,.993,.142,.148),
            (.488,-.069,1.055,.129,.135),(.461,-.047,1.113,.119,.13),
            (.423,-.041,1.18,.134,.149),(.39,-.043,1.24,.146,.166),
            (.345,-.045,1.296,.145,.18),(.303,-.047,1.34,.126,.169),
            (.26,-.048,1.366,.091,.136),(.216,-.059,1.413,.054,.084)]],10,FUR)
        g.region = 'arm_'+side+'_hand'
        hands(g,s)
    g.region = 'neck'
    g.stack([(1.357,0,-.098,.124,.119),(1.412,0,-.103,.122,.118),
             (1.48,0,-.113,.119,.118),(1.534,0,-.114,.114,.117)],10,SKIN)


def hands(g,s):
    if s > 0:
        g.stack([(.734,.594,-.181,.037,.046),(.766,.599,-.183,.054,.064),
                 (.815,.591,-.174,.055,.061),(.889,.558,-.137,.045,.045)],9,SKIN)
        for k in range(4):
            y = -.226+.031*k
            z = .692+.009*abs(k-1)+.012*(k==3)
            g.tube([((.58,y,z),.009,.01),((.60,y,z+.016),.017,.017),
                    ((.614,y,.755),.019,.02),((.608,y,.777),.015,.016)],6,SKIN)
        g.tube([((.555,-.244,.746),.012,.013),((.571,-.243,.766),.024,.021),
                ((.587,-.213,.813),.025,.024)],7,SKIN)
    else:
        g.tube([((-.607,-.198,.696),.028,.028),((-.623,-.201,.714),.049,.049),
                ((-.628,-.201,.752),.061,.059),
                ((-.596,-.182,.823),.06,.057),((-.553,-.143,.881),.044,.045)],9,SKIN)
        for k in range(4):
            c = GRIP + SHAFT*(.046-.031*k)
            g.tube([(c+V(a),r,r) for a,r in [
                ((-.026,.025,-.009),.021),((-.036,-.017,-.015),.021),
                ((-.01,-.039,-.012),.020),((.014,-.03,-.004),.012)]],6,SKIN,ref=SHAFT)
        g.tube([((-.58,-.211,.81),.028,.026),((-.59,-.257,.804),.026,.025),
                ((-.624,-.286,.78),.02,.022),((-.633,-.285,.771),.012,.012)],7,SKIN)


def hair(g):
    # Tousled cap cut high over the forehead and low on the nape.
    loops = []
    for z,rx,ry,drop in [(1.675,.168,.168,.159),(1.72,.199,.184,.131),
                         (1.777,.185,.176,.041),(1.803,.107,.116,.008)]:
        row = []
        for a in angles(16):
            fringe = min(1., (1.-cos(a))*1.16)
            row.append((rx*sin(a)-.005,-.124-ry*cos(a),
                        z-fringe*drop+.006*sin(5*a+.75)))
        loops.append(row)
    g.loft(loops,HAIR)
    # Locks rise from the part, then fall over the temples.
    def lock(*parts):
        g.tube([((x,y,z),r,r*.76) for x,y,z,r in parts],5,HAIR)
    lock((.027,-.241,1.738,.041),(-.035,-.265,1.762,.051),
         (-.104,-.282,1.723,.042),(-.133,-.284,1.665,.026),(-.122,-.27,1.617,.002))
    lock((.004,-.217,1.746,.039),(.069,-.259,1.75,.057),
         (.139,-.255,1.7,.04),(.159,-.225,1.63,.002))
    lock((-.086,-.229,1.724,.037),(-.075,-.29,1.704,.026),
         (-.05,-.305,1.679,.016),(-.059,-.304,1.65,.002))
    lock((.027,-.149,1.765,.047),(-.042,-.16,1.801,.037),
         (-.103,-.136,1.833,.002))
    lock((-.033,-.126,1.756,.047),(.044,-.111,1.797,.033),
         (.108,-.075,1.807,.002))
    for s,_ in SIDES:
        lock((s*.115,-.182,1.722,.048),(s*.169,-.194,1.675,.042),
             (s*.161,-.181,1.569,.003))
        lock((s*.127,-.149,1.686,.048),(s*.179,-.132,1.713,.033),
             (s*.213,-.106,1.754 if s<0 else 1.736,.002))
        lock((s*.117,-.055,1.659,.045),(s*.167,-.055,1.614,.038),
             (s*.203,-.039,1.589,.003))


def face(g):
    g.region = 'head'
    # A narrow crease above the second chin, with full cheeks and a recessed brow.
    g.stack([(z,0,y,rx,ry) for z,y,rx,ry in [
        (1.412,-.155,.076,.085),(1.432,-.158,.122,.121),
        (1.462,-.16,.145,.143),(1.474,-.156,.15,.138),
        (1.488,-.161,.16,.154),(1.531,-.159,.18,.163),
        (1.56,-.156,.18,.159),(1.599,-.145,.17,.154),
        (1.64,-.14,.167,.16),(1.70,-.133,.166,.151),
        (1.754,-.12,.122,.127)]],20,SKIN)
    for s,_ in SIDES:
        g.oval((s*.172,-.147,1.55),(.032,.025,.047),SKIN,7,5)
        x = .067*s
        # Slightly offset gaze under an asymmetric pair of brows.
        g.oval((x-.003,-.292+s*.001,1.59),(.017,.012,.012 if s<0 else .019),SOLE,8,5)
        g.oval((x-.008,-.302+s*.001,1.594),(.004,.005,.004),SKIN,5,3)
        if s>0:
            pts = [(.027,1.637,.006),(.057,1.652,.010),(.087,1.651,.008),(.111,1.64,.002)]
        else:
            pts = [(.025,1.606,.005),(.053,1.611,.009),(.081,1.616,.008),(.108,1.617,.002)]
        g.tube([((s*a,-.302+3.1*a*a,z),r,r*1.35) for a,z,r in pts],5,HAIR)
    g.oval((0,-.309,1.56),(.042,.032,.024),SKIN,10,5)
    for s,_ in SIDES:
        g.oval((s*.019,-.332,1.55),(.006,.007,.0035),HAIR,5,3)
    # Crooked closed smile. Trace the cheek instead of drawing in a flat plane.
    g.tube([((x,-.322+2.67*x*x,z),r,r*1.62) for x,z,r in [
        (-.069,1.526,.001),(-.06,1.519,.004),(-.031,1.512,.0055),
        (.003,1.512,.005),(.039,1.517,.0045),(.069,1.53,.005),
        (.083,1.544,.001)]],6,HAIR)
    hair(g)


def prop(g):
    g.region = 'net_swing'
    top = GRIP + SHAFT*.64
    g.tube([(GRIP+SHAFT*t,r,r) for t,r in
            [(-.26,.013),(-.256,.017),(.632,.017),(.64,.013)]],8,WOOD)
    u = V((0,-1,0)).cross(SHAFT).normalized()
    v = SHAFT
    normal = u.cross(v)
    center = top+.16*v
    ring = []
    for t in angles(20):
        r = u*cos(t)+v*sin(t)
        ring.append([g.point(center+(.15+.009*cos(a))*r+.009*sin(a)*normal)
                     for a in angles(5)])
    for i,row in enumerate(ring):
        g.join(row,ring[i-1],METAL)
    g.tube([(top+v*t,r,r) for t,r in [(-.045,.019),(.007,.023),(.018,.021)]],8,METAL)
    # Close the tip and give the cloth an inside for engines with backface culling.
    rim = [g.point(center+.15*(cos(a)*u+sin(a)*v)) for a in angles(12)]
    for inside in (False, True):
        previous = rim
        for k,r in [(.42,.138),(.81,.085),(1,.028)]:
            p = center + V((.024*k,.228*k,-.316*k*k))
            if inside:
                p -= .004*normal
                r -= .003
            row = [g.point(p+r*(cos(a)*u+sin(a)*v)) for a in angles(12)]
            if inside:
                g.join(row,previous,NET)
            else:
                g.join(previous,row,NET)
            previous = row
        g.face(reversed(previous) if inside else previous, NET)


def viewport():
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.
    scene.view_settings.view_transform = 'Standard'
    for screen in ([bpy.context.screen] if bpy.context.screen else bpy.data.screens):
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            space = area.spaces.active
            space.overlay.show_overlays = False
            sh = space.shading
            sh.type = 'SOLID'
            sh.color_type = 'MATERIAL'
            sh.light = 'STUDIO'
            sh.studio_light = 'paint.sl'
            sh.show_cavity = True
            sh.cavity_type = 'WORLD'
            sh.cavity_valley_factor = 1.15
            sh.cavity_ridge_factor = .25
            sh.curvature_ridge_factor = .5
            sh.background_type = 'WORLD'
            rv = space.region_3d
            rv.view_perspective = 'ORTHO'
            rv.view_distance = 2.85
            rv.view_rotation = Quaternion((0,0,1),radians(-17)) @ Quaternion((1,0,0),radians(83))
            rv.view_location = (-.215,-.065,.91)
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.19,.23,.26)


def build():
    # A background run starts in an empty scene. Never discard an open .blend.
    if bpy.app.background and not bpy.data.filepath:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    if bpy.context.mode != 'OBJECT':
        raise RuntimeError('Запустите скрипт в Object Mode')
    if (bpy.data.collections.get('POACHER') or
        any(bpy.data.objects.get(n) for n in ('Poacher','PoacherRig','Net')) or
        any(bpy.data.materials.get(n) for n,_ in COLORS)):
        raise RuntimeError('Имена уже заняты. Запустите в новом файле Blender.')
    if bpy.context.scene.objects:
        # Keep any user objects (and the default cube) in their original scene.
        bpy.context.window.scene = bpy.data.scenes.new('Poacher')
    col = bpy.data.collections.new('POACHER')
    bpy.context.scene.collection.children.link(col)
    mats = [material(i) for i in range(len(COLORS))]
    body, net = Surface(), Surface()
    costume(body)
    face(body)
    prop(net)
    poacher = body.object('Poacher',col,mats)
    tool = net.object('Net',col,mats)
    viewport()
    bpy.context.view_layer.objects.active = poacher
    bpy.context.view_layer.update()
    return col,body,net,poacher,tool


def make_rig(col):
    data = bpy.data.armatures.new('PoacherRig')
    data.display_type = 'STICK'
    rig = bpy.data.objects.new('PoacherRig',data)
    col.objects.link(rig)
    rig.show_in_front = True
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bones = data.edit_bones

    def bone(name, a, b, parent, radius):
        eb = bones.new(name)
        eb.head, eb.tail = a, b
        if parent:
            eb.parent = bones[parent]
            eb.use_connect = (eb.parent.tail-eb.head).length < 1e-6
        eb.align_roll(V((0,-1,0)))
        eb.head_radius = eb.tail_radius = radius
        eb.envelope_distance = radius*.85
        eb.envelope_weight = 1.
        eb.use_deform = name != 'root'

    try:
        bone('root',(0,0,0),(0,0,.125),None,.05)
        bone('pelvis',(0,0,.629),(0,-.013,.807),'root',.37)
        bone('spine',(0,-.013,.807),(0,-.037,1.102),'pelvis',.365)
        bone('chest',(0,-.037,1.102),(0,-.082,1.389),'spine',.31)
        bone('neck',(0,-.082,1.389),(0,-.13,1.485),'chest',.135)
        bone('head',(0,-.13,1.485),(0,-.134,1.77),'neck',.215)
        for s,side in SIDES:
            a = 'arm_'+side+'_'
            shoulder, elbow = (.269*s,-.048,1.327), (.46*s,-.047,1.11)
            wrist = (.567*s,-.152,.85)
            bone(a+'upper',shoulder,elbow,'chest',.167)
            bone(a+'lower',elbow,wrist,a+'upper',.144)
            bone(a+'hand',wrist,(.605*s,-.21,.738),a+'lower',.085)
            k = 'leg_'+side+'_'
            hip = (.169*s,.01,.675)
            knee, ankle = (.182*s,-.019,.41), (.194*s,.012,.145)
            bone(k+'upper',hip,knee,'pelvis',.202)
            bone(k+'lower',knee,ankle,k+'upper',.175)
            bone(k+'foot',ankle,(.195*s,-.254,.075),k+'lower',.197)
        bone('net_swing',GRIP,GRIP+SHAFT*.64,'arm_R_hand',.024)
    finally:
        bpy.ops.object.mode_set(mode='OBJECT')
    rig.select_set(False)
    return rig


def envelope_weights(bones, region, p):
    """Bake Blender bone envelopes, masking adjacent limbs as in chameleon.
    Gate the joint overlap along the bone axis to keep the plush cuffs plump.
    All right/left transitions use the same distances, in metres.
    """
    if region in ('head','net_swing') or region.endswith(('_hand','_foot')):
        return {region:1.}
    if region == 'body':
        first = 'pelvis'
        joints = [('spine',.135),('chest',.137)]
    elif region == 'neck':
        first = 'chest'
        joints = [('neck',.054),('head',.065)]
    elif region.startswith('arm_'):
        first = 'chest'
        joints = [(region+'_upper',.105),(region+'_lower',.104),(region+'_hand',.054)]
    else:
        first = 'pelvis'
        joints = [(region+'_upper',.10),(region+'_lower',.103),(region+'_foot',.057)]

    def direction(bone):
        # Bone.vector is parent relative. Use armature space for both operands.
        return (bone.tail_local-bone.head_local).normalized()

    for second, half in joints:
        b = bones[second]
        if region in ('body','neck'):
            d = p.z-b.head_local.z
        else:
            # Bisect the rest bend, except at the wrist and ankle where the
            # direction of the incoming bone defines the line of the cuff.
            axis = direction(b)
            if second.endswith(('_hand','_foot')):
                axis = direction(bones[first])
            elif second.endswith('_lower'):
                axis = (axis+direction(bones[first])).normalized()
            d = (p-b.head_local).dot(axis)
        if d <= -half:
            break
        if d < half:
            t = (1+d/half)*.5
            t = t*t*(3-2*t)
            a = (1-t)*bones[first].evaluate_envelope(p)
            b = t*b.evaluate_envelope(p)
            if a+b < 1e-8:
                return {first:1-t,second:t}
            return {first:a/(a+b),second:b/(a+b)}
        first = second
    return {first:1.}


def bind(obj, geo, rig):
    obj.parent = rig
    groups = {}
    for vertex,region in zip(obj.data.vertices,geo.groups,strict=True):
        weights = envelope_weights(rig.data.bones,region,vertex.co)
        for name,weight in weights.items():
            if weight <= 0.:
                continue
            if name not in groups:
                groups[name] = obj.vertex_groups.new(name=name)
            groups[name].add([vertex.index],weight,'REPLACE')
    mod = obj.modifiers.new('Skin','ARMATURE')
    mod.object = rig
    mod.use_vertex_groups = True
    mod.use_bone_envelopes = False  # Already baked, so weights also work in FBX.


def export_fbx(rig, body, net):
    path = OUT/'poacher.fbx'
    with bpy.context.temp_override(selected_objects=[rig,body,net],active_object=rig):
        result = bpy.ops.export_scene.fbx(
            filepath=str(path), check_existing=False, use_selection=True,
            object_types={'ARMATURE','MESH'}, axis_forward='-Y', axis_up='Z',
            global_scale=1., apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            use_space_transform=True, bake_space_transform=True, use_mesh_modifiers=True,
            mesh_smooth_type='FACE', use_triangles=True, add_leaf_bones=False,
            use_armature_deform_only=False, bake_anim=False, use_custom_props=False,
            embed_textures=False)
    if 'FINISHED' not in result or not path.is_file() or path.stat().st_size == 0:
        raise RuntimeError(f'Export failed: {path}')
    print(f'FBX: {path}')


def check(rig,body,net):
    bones = rig.data.bones
    for name in ('root','net_swing','arm_L_hand','arm_R_hand'):
        if name not in bones:
            raise RuntimeError(f'Missing bone: {name}')
    if len(bones)!=19 or bones['net_swing'].parent.name!='arm_R_hand':
        raise RuntimeError('Incorrect bone hierarchy')
    if bones['root'].head_local.length > 1e-6:
        raise RuntimeError('Root is off the origin')
    for obj in (body,net,rig):
        if obj.matrix_world.translation.length>1e-6 or not obj.matrix_world.is_identity:
            raise RuntimeError(f'{obj.name}: unapplied transform or pivot off origin')
    zs = [v.co.z for v in body.data.vertices]
    h = max(zs)-min(zs)
    if abs(min(zs))>1e-6:
        raise RuntimeError('Soles must touch the ground')
    if not 1.75 <= h <= 1.85:
        print(f'WARNING: height {h:.4f} m outside [1.75, 1.85]')
    counts = []
    for obj in (body,net):
        obj.data.calc_loop_triangles()
        counts.append(len(obj.data.loop_triangles))
        for v in obj.data.vertices:
            if len(v.groups)>2 or abs(sum(g.weight for g in v.groups)-1)>1e-5:
                raise RuntimeError(f'{obj.name}: invalid weights on vertex {v.index}')
    # Every pair of neighbouring limb vertices should share some influence.
    # This catches isolated vertices mistakenly weighted to a distant joint.
    for e in body.data.edges:
        u,v = (body.data.vertices[i] for i in e.vertices)
        a = {g.group:g.weight for g in u.groups}
        shared = sum(min(a.get(g.group,0.),g.weight) for g in v.groups)
        if shared < .001:
            raise RuntimeError(f'Discontinuous weights on edge {u.index}-{v.index}')
    if set(net.vertex_groups.keys()) != {'net_swing'}:
        raise RuntimeError('Net must be rigidly bound to net_swing')
    if not 3500 <= sum(counts) <= 5000:
        raise RuntimeError(f'Triangle budget exceeded: {sum(counts)}')
    print(f'OK | height {h:.4f} m | floor {min(zs):.4f} | pivot (0,0,0) | '
          f'{len(bones)} bones | Poacher {counts[0]} + Net {counts[1]} = {sum(counts)} tris')


def main():
    col,geo,prop_geo,body,net = build()
    rig = make_rig(col)
    bind(body,geo,rig)
    bind(net,prop_geo,rig)
    bpy.context.view_layer.objects.active = body
    bpy.context.view_layer.update()
    check(rig,body,net)
    export_fbx(rig,body,net)
    # Non-destructive close-up preview only. The game FBX above is the base cage.
    sub = body.modifiers.new('Rounded preview - disable for game mesh','SUBSURF')
    sub.levels = sub.render_levels = 1
    bpy.context.view_layer.update()
    if bpy.app.background and '--save-blend' in sys.argv:
        bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Poacher_Rig.blend'))
    return body,net,rig


if __name__ == '__main__':
    main()
