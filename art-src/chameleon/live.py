"""Живой просмотр в отдельном экземпляре Blender, запущенном через Open_Live.cmd."""
import shutil
import sys
import tempfile
import traceback
from datetime import datetime
from pathlib import Path
from types import ModuleType

import bpy
from mathutils import Vector


HERE = Path(__file__).resolve().parent
WINDOWS_DIR = Path(r"C:\Users\lugov\Desktop\модели")
FILES = ("chameleon.py", "chameleon.blend", "chameleon.fbx", "chameleon_smooth.fbx",
         "live.py", "Open_Live.cmd")
INTERVAL = 0.6


def install(source, target):
    """При запуске вне целевой папки скопировать комплект, не затирая файлы."""
    if source == target or (target == source.parent and source.name.startswith("Chameleon_")):
        return source
    target.mkdir(parents=True, exist_ok=True)
    if any((target / name).exists() for name in (*FILES, "chameleon_live.fbx")):
        if all((target / name).is_file()
               and (target / name).read_bytes() == (source / name).read_bytes()
               for name in FILES):
            return target
        target = Path(tempfile.mkdtemp(prefix="Chameleon_", dir=target))
    for name in FILES:
        with (source / name).open("rb") as src, (target / name).open("xb") as dst:
            shutil.copyfileobj(src, dst)
    return target


def configure_view():
    for area in bpy.context.screen.areas:
        if area.type != "VIEW_3D":
            continue
        view = area.spaces.active
        view.shading.type = 'SOLID'
        view.shading.color_type = 'MATERIAL'
        view.shading.show_cavity = True
        view.shading.cavity_type = 'WORLD'
        view.shading.cavity_ridge_factor = .3
        view.shading.cavity_valley_factor = .45
        view.overlay.show_floor = False
        view.overlay.show_axis_x = view.overlay.show_axis_y = False
        view.overlay.show_overlays = False
        view.clip_start = .001
        region = view.region_3d
        region.view_perspective = 'ORTHO'
        region.view_location = (.02, 0, .38)
        region.view_distance = max(.93, .69 * area.width / max(1, area.height))
        region.view_rotation = Vector((-.49, .87, -.15)).to_track_quat('-Z', 'Y')


def rebuild(script, source, output):
    # Всегда читать текст из файла, включая несколько быстрых сохранений подряд.
    module = ModuleType("chameleon_preview")
    module.__file__ = str(script)
    exec(compile(source, str(script), 'exec'), module.__dict__)
    with tempfile.TemporaryDirectory(dir=script.parent) as tmp:
        module.OUT = Path(tmp) / output.name
        mesh, rig = module.main()
        module.OUT.replace(output)
    rig.select_set(False)
    bpy.context.view_layer.objects.active = mesh
    return len(mesh.data.loop_triangles)


def preview(folder):
    script = folder / "chameleon.py"
    output = folder / "chameleon_live.fbx"
    scene = bpy.context.scene
    current = pending = None

    def status(text):
        msg = f"{text}   |   {script}"
        print(msg, flush=True)
        bpy.context.workspace.status_text_set(msg)
        for area in bpy.context.screen.areas:
            area.tag_redraw()

    def update():
        nonlocal current, pending
        if bpy.context.scene != scene or bpy.context.mode != 'OBJECT':
            return INTERVAL
        try:
            source = script.read_bytes()
        except OSError:
            return INTERVAL
        if source == current:
            pending = None
            return INTERVAL
        if current is not None and pending != source:
            pending = source
            return INTERVAL
        first = current is None
        current, pending = source, None
        try:
            count = rebuild(script, source, output)
            if first:
                configure_view()
            status(f"LIVE   {datetime.now():%H:%M:%S}   |   {count} tris")
        except Exception as exc:
            traceback.print_exc()
            status(f"Ошибка сборки: {str(exc)[:96]}")
        return INTERVAL

    return update


def main():
    if bpy.data.filepath or "--factory-startup" not in sys.argv or "--chameleon-live" not in sys.argv:
        raise RuntimeError("Откройте просмотр через Open_Live.cmd в отдельном окне.")
    folder = install(HERE, WINDOWS_DIR) if sys.platform == "win32" else HERE
    bpy.ops.wm.read_factory_settings(use_empty=True)
    tick = preview(folder)
    if bpy.app.background:
        tick()
    else:
        bpy.app.timers.register(tick, first_interval=.4)


if __name__ == "__main__":
    main()
