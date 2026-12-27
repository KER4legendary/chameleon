"""Run with Python 3.10+ and NumPy to regenerate the authored Unity assets."""
from land import ground
from woods import banks, flora, scatter
from village import camp, tower, roadside
from props import crate, timber, movable, wild, traps
from unity_scene import finish

if __name__ == '__main__':
    camp()
    tower()
    roadside()
    traps()
    crate()
    timber()
    movable()
    wild()
    flora()
    banks()
    scatter()
    from undergrowth import grow
    grow()
    ground()
    finish()
    from eyes import generate
    generate()
