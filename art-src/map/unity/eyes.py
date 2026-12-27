"""Generate shared solid meshes for the independently articulated observation eyes."""
import numpy as np
from geometry import Mesh, rings, strips
import unity_scene as u


def generate():
    shell=Mesh()
    shell.ball((0,-.17,0),1.04,'6ab342',20)
    shell.ball((0,.12,0),.96,'fff2c2',22)
    pupil=Mesh()
    pupil.ball((0,.967,0),(.543,.185,.548),'eb9f28',20)
    pupil.ball((0,1.083,0),(.407,.122,.443),'151028',20)
    pupil.ball((-.124,1.198,.151),.113,'ffffff',12,glow=236)
    pupil.ball((.146,1.189,-.132),.049,'fff5ca',10,glow=155)
    lid=Mesh()
    lat=np.linspace(0,np.pi/2,10)
    p=rings(24)[None,:,:]*np.cos(lat)[:,None,None]
    p[:,:,2]=np.sin(lat)[:,None]
    p=p.reshape(-1,3)
    lid.add(1.113*p,strips(24,len(lat)),'79be43',p)
    lid.hoop((0,0,0),1.11,.039,'285034',n=24,sides=6)
    for name,m in [('Watch shell',shell),('Watch pupil',pupil),('Watch lid',lid)]:
        u.asset(name,m)


if __name__=='__main__':generate()
