# SPDX-License-Identifier: CC0-1.0
"""Outdoor steps. Run in a NEW background Blender process.
blender --background --factory-startup --python-exit-code 1 --python stair_kit.py -- --out Models --render
Pure geometry, atlas and OBJ export also run in plain Python 3.10+ without packages.
Local coordinates here are right handed (east, north, up). All lengths in metres.
"""
from pathlib import Path
from collections import Counter, defaultdict
from math import atan2, pi, sin, cos, sqrt, hypot, ceil, isfinite, tan
import argparse, json, sys, struct, zlib, binascii, hashlib

HERE = Path(__file__).resolve().parent
def require(ok, msg):
    if not ok:
        raise ValueError(msg)

def add(a,b): return tuple(x+y for x,y in zip(a,b))
def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def mul(a,s): return tuple(x*s for x in a)
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def size(a): return sqrt(dot(a,a))
def unit(a): return mul(a,1/size(a))
def cross(a,b):
    x,y,z=a
    i,j,k=b
    return (y*k-z*j,z*i-x*k,x*j-y*i)
def objxyz(p): return (-p[0],p[2],p[1]) # determinant +1
def unity(p): return [round(p[0],8),round(p[2],8),round(p[1],8)]
def num(x): return '%.8f'%(x if abs(x)>=0.5e-8 else 0.)
def vec(p): return ' '.join(num(v) for v in p)
def write_json(p,obj):
    p.write_bytes((json.dumps(obj,sort_keys=True,indent=2,ensure_ascii=False,allow_nan=False)+'\n').encode('utf8'))

# UV origin is the bottom left. Flat material strips are reused intentionally.
W=512
H=512
STONE=[(99,94,86),(143,136,122),(184,174,153),(218,211,190)]
STEEL=[(26,42,48),(44,69,76),(64,95,101),(102,133,134)]
PAINT=[(99,110,104),(151,163,152),(194,201,183),(238,231,201)]
BRASS=[(100,68,41),(148,99,50),(198,143,67),(237,185,99)]
PALETTES=[STONE,STEEL,PAINT,BRASS]
# bottom-left, usable width/height in pixels. Surface families are separated by gutters.
CHARTS={'tread':(8,6,240,32),'entry':(8,48,240,32),'rise':(8,90,240,22),
        'side':(8,124,240,88),'upper':(8,218,240,32),'base':(264,6,240,240)}
for mat in range(1,4):
    for level in range(4):
        CHARTS[(mat,level)]=(8,274+((mat-1)*4+level)*20,240,14)
def speck(u,v):
    return ((u*137+v*997+(u*v%127)*113+(u*u+17*v*v)%131*197) % 317)
def stone_tile(key,u,v):
    r=speck(u,v)
    if key in ('entry','tread','upper'):
        q=2
        if u%27==0:q=1
        elif u%27==1 and r<133:q=3
        elif r<11:q=1
        elif r>301:q=3
        if key in ('tread','upper'):
            if v==0:q=3
            if v==2 and u%27!=0:q=1
            if key=='tread' and v>=10:q=min(q,1)
            if key=='upper' and v==14:q=min(q,1)
        elif v%16==8:q=min(q,1)
    elif key=='rise':
        q=0 if v==0 else (2 if v>=4 else 1)
        if r<23 or u%27==0:q=max(0,q-1)
    elif key=='side':
        q=1 if v<6 else 2
        if v%9==5 or (u+(v//9)*13)%27==0:q=max(0,q-1)
        elif r<17:q=1
        elif r>306:q=min(q+1,3)
    else:q=0
    return STONE[q]

def atlas(dst):
    # Fixed raw DEFLATE blocks keep the PNG independent of the compressor version.
    im=[bytearray(STONE[1]*W) for _ in range(H)]
    for key,(x,y,w,h) in CHARTS.items():
        for v in range(-3,h+3):
            for u in range(-3,w+3):
                if isinstance(key,str):
                    col=stone_tile(key,max(0,min(w-1,u)),max(0,min(h-1,v)))
                else:
                    col=PALETTES[key[0]][key[1]]
                k=(x+u)*3
                im[y+v][k:k+3]=bytes(col)
    rgb=b''.join(b'\0'+row for row in reversed(im))
    data=bytearray(b'\x78\x01')
    for i in range(0,len(rgb),65535):
        seg=rgb[i:i+65535]
        data+=struct.pack('<BHH',int(i+len(seg)==len(rgb)),len(seg),65535-len(seg))+seg
    data+=struct.pack('>I',zlib.adler32(rgb)&0xffffffff)
    def chk(k,payload):
        return struct.pack('>I',len(payload))+k+payload+struct.pack('>I',binascii.crc32(k+payload)&0xffffffff)
    dst.write_bytes(b'\x89PNG\r\n\x1a\n'+chk(b'IHDR',struct.pack('>IIBBBBB',W,H,8,2,0,0,0))+
                    chk(b'IDAT',bytes(data))+chk(b'IEND',b''))
    return len(set(tuple(row[x:x+3]) for row in im for x in range(0,len(row),3)))

class Mesh:
    def __init__(self):
        self.v=[]; self.f=[]; self.uv=[]; self.roles=[]
        self.part=[]; self.name=''; self.worst=0.0
    def new(self,name): self.name=name
    def vertex(self,p):
        self.v.append(tuple(p))
        return len(self.v)-1
    def tri(self,ids,key,uv=None):
        ps=[self.v[j] for j in ids]
        if uv is None: # Place a metric triangle in an intentionally shared flat-color strip.
            best=max(range(3),key=lambda j:size(sub(ps[j],ps[(j+1)%3])))
            ids=list(ids[best:])+list(ids[:best])
            a,b,c=[self.v[j] for j in ids]
            u=unit(sub(b,a)); d=sub(c,a)
            uv=[(0.,0.),(size(sub(b,a)),0.),(dot(u,d),size(cross(u,d)))]
        dpm=32 if isinstance(key,str) else 64
        x,y,w,h=CHARTS[key]
        for a,b in uv:
            require(-1.e-6<=a*dpm<=w+1.e-6 and -1.e-6<=b*dpm<=h+1.e-6,
                    f'{self.name} cannot fit chart {key}. Split the chart, do not rescale UV.')
        for j in range(3):
            err=abs(size(sub(self.v[ids[j]],self.v[ids[j-1]]))-size(sub(uv[j],uv[j-1])))
            self.worst=max(err,self.worst)
        self.f.append(tuple(ids));self.roles.append(key);self.part.append(self.name)
        self.uv.append([((x+a*dpm)/W,(y+b*dpm)/H) for a,b in uv])
    def quad(self,ids,key,coords=None):
        for idx in [(0,1,2),(0,2,3)]:
            self.tri([ids[i] for i in idx],key,[coords[i] for i in idx] if coords else None)
    def normals(self):
        for f in self.f:
            a,b,c=(self.v[i] for i in f)
            yield unit(cross(sub(b,a),sub(c,a)))
    def check(self):
        edges=Counter(); volume=defaultdict(float)
        require(len(set(tuple(round(q,7) for q in v) for v in self.v))==len(self.v),'Duplicate vertex')
        for f,uv,part in zip(self.f,self.uv,self.part):
            a,b,c=[self.v[i] for i in f]
            require(size(cross(sub(b,a),sub(c,a)))>1.e-10,'Degenerate geometry '+part)
            volume[part]+=dot(a,cross(b,c))/6
            for j in range(3): edges[(f[j-1],f[j])]+=1
            p,q=sub(uv[1],uv[0]),sub(uv[2],uv[0])
            require(abs(p[0]*q[1]-p[1]*q[0])>1.e-13,'Zero-area UV')
        require(all(count==1 and edges[(b,a)]==1 for (a,b),count in edges.items()),'Open or reversed edge')
        require(all(v>0.0 for v in volume.values()),'Inside-out solid: '+str([k for k,v in volume.items() if v<=0]))
        require(self.worst<1.e-6,'UV density error')
        return dict(closed_shells=len(volume),positions=len(self.v),triangles=len(self.f),
                    min_xyz=unity([min(a) for a in zip(*self.v)]),max_xyz=unity([max(a) for a in zip(*self.v)]),
                    max_metric_uv_error_m=round(self.worst,10),
                    open_or_inconsistent_edges=0,degenerate_triangles=0,duplicate_xyz_7dp=0)

def validate(cfg):
    require(cfg['schema']==1 and cfg['units']=='m' and cfg['axes']=='X_east_Y_up_Z_north','Unexpected schema, axis or unit')
    require([cfg['body_px_per_m'],cfg['rail_px_per_m']]==[32,64],'This atlas only supports 32/64')
    n=cfg['risers']; orig=cfg['origin']; upper=cfg['upper']
    require(len(orig)==len(upper)==3 and abs(upper[0]-orig[0])<1e-7,'This test expects a northbound flight')
    run=round(upper[2]-orig[2],9);height=round(upper[1]-orig[1],9)
    require(type(n) is int and 3<=n<=14,'risers out of range')
    require(all(isfinite(v) for v in orig+upper+[cfg[k] for k in ('clear_width','side_margin','landing','base_depth','rail_height')]),'Non-finite input')
    require(.10<=height/n<=.19 and .25<=run/(n-1)<=.45,'Outside test range')
    require(1.5<=cfg['clear_width']<=5.5 and .19<=cfg['side_margin']<=.28,'Width or fixing margin out of range')
    require(.55<=cfg['landing']<=.95 and .10<=cfg['base_depth']<=.30 and .75<=cfg['rail_height']<=1.15,'Landing/base/rail outside test range')
    return n,run,height

def build(cfg,far=False):
    n,run,Ht=validate(cfg)
    r=Ht/n; t=run/(n-1); pad=cfg['landing']; depth=cfg['base_depth']
    clear=cfg['clear_width']; margin=cfg['side_margin']; hw=clear/2+margin
    body=Mesh();body.new('steps')
    # A single stepped prism with flat landings. In the Y/Z plane this profile is clockwise.
    section=[(-pad,-depth),(-pad,0.)]
    tags=['side']
    for j in range(n):
        section.extend([(j*t,j*r),(j*t,(j+1)*r)])
        tags.extend(['entry' if j==0 else 'tread','rise'])
    section.extend([(run+pad,Ht),(run+pad,-depth)])
    tags.extend(['upper','side','base'])
    left=[body.vertex((-hw,y,z)) for y,z in section]
    right=[body.vertex((hw,y,z)) for y,z in section]
    for j,role in enumerate(tags):
        k=(j+1)%len(section)
        y,z=section[j]; Y,Z=section[k]; delta=hypot(Y-y,Z-z)
        # Cross(X, profile tangent) points out. The hidden base uses a flat material.
        ids=[left[j],right[j],right[k],left[k]]
        body.quad(ids,role,[(0,0),(2*hw,0),(2*hw,delta),(0,delta)])
    for j in range(len(section)-2):
        for row,order in [(left,[j,j+1,-1]),(right,[j+1,j,-1])]:
            body.tri([row[i] for i in order],'side',[(section[i][0]+pad,section[i][1]+depth) for i in order])
    metal=Mesh()
    def connect_rings(rings,material,shade):
        m=len(rings[0])
        for j in range(len(rings)-1):
            key=material[j] if isinstance(material,list) else material
            for k in range(m):
                a,b=rings[j],rings[j+1]
                metal.quad([a[k-1],a[k],b[k],b[k-1]],(key,shade(k,m,j)))
        for k in range(1,m-1):
            for row,idx,sh in [(rings[0],(0,k+1,k),1),(rings[-1],(0,k,k+1),3)]:
                mat=material[0 if sh==1 else -1] if isinstance(material,list) else material
                metal.tri([row[i] for i in idx],(mat,sh))
    def post(name,x,y,levels,mats,sides=10):
        metal.new(name)
        rings=[]
        for z,rad in levels:
            rings.append([metal.vertex((x+rad*cos(2*pi*k/sides),y+rad*sin(2*pi*k/sides),z)) for k in range(sides)])
        def shade(k,m,j):
            if j==0:return 0
            if levels[j+1][1]<levels[j][1]:return 3
            return 2 if k%3 else 1
        connect_rings(rings,mats,shade)
        return rings
    def tube(name,x,path,radius,mat,sides=10):
        # path consists of centers in the north/up plane. Constant perpendicular section.
        metal.new(name)
        rings=[]
        for j,(y,z) in enumerate(path):
            if j==0:d=unit(sub(path[1],path[0]))
            elif j==len(path)-1:d=unit(sub(path[-1],path[-2]))
            else:d=unit(add(unit(sub(path[j],path[j-1])),unit(sub(path[j+1],path[j]))))
            rings.append([metal.vertex((x+radius*cos(2*pi*k/sides),
                 y+d[1]*radius*sin(2*pi*k/sides),z-d[0]*radius*sin(2*pi*k/sides))) for k in range(sides)])
        connect_rings(rings,mat,lambda k,m,j:1 if sin(2*pi*(k-.5)/m)>.4 else (3 if sin(2*pi*(k-.5)/m)<-.47 else 2))
    railH=cfg['rail_height']; slope=r/t
    def grade(y):return r+slope*y
    def blend_polyline(points,rad):
        out=[points[0]]
        for i in range(1,len(points)-1):
            pt=points[i];a=unit(sub(pt,points[i-1]));b=unit(sub(points[i+1],pt))
            ang=atan2(a[0]*b[1]-a[1]*b[0],dot(a,b))
            if abs(ang)<1e-8:out.append(pt);continue
            u=abs(rad*tan(ang/2));start=sub(pt,mul(a,u))
            normal=mul((-a[1],a[0]),rad if ang>0 else -rad)
            cen=add(start,normal);v=mul(normal,-1.)
            steps=max(2,ceil(abs(ang)/(pi/8)))
            for k in range(steps+1):
                ca,sa=cos(ang*k/steps),sin(ang*k/steps)
                out.append(add(cen,(ca*v[0]-sa*v[1],sa*v[0]+ca*v[1])))
        out.append(points[-1]);return out
    posts=[]; fastener=None
    spans=max(1,ceil(run/1.18))
    js=sorted(set(round((n-2)*i/spans) for i in range(spans+1)))
    for sign in (-1,1):
        x=sign*(clear/2+margin/2)
        prefix='west' if sign<0 else 'east'
        for j in js:
            y=(j+.5)*t;z=(j+1)*r
            top=grade(y)+railH
            tag=f'{prefix}_post_{j}'
            if far:
                post(tag,x,y,[(z,.030),(top,.030)],[1],6)
                posts.append(unity((x,y,z)))
                continue
            post(tag,x,y,[(z,.081),(z+.016,.081),(z+.024,.068),(z+.025,.045),
                      (z+.104,.045),(z+.115,.035),(z+.116,.028),
                      (top-.089,.028),(top-.086,.034),(top-.065,.034),
                      (top-.060,.025),(top,.025)],[1,1,1,1,3,1,1,3,3,3,1],12)
            posts.append(unity((x,y,z)))
            for dx in [-.042,.042]:
                for dy in [-.042,.042]:
                    post(tag+f'_{dx}_{dy}',x+dx,y+dy,[(z+.019,.008),(z+.030,.008),(z+.032,.006)],[1,2],6)
            if sign==1 and j==0:
                # The small bronze fitting is the asymmetric import-check landmark.
                rim=post('east_fastener',x+.031,y,[(z+.213,.013),(z+.231,.013),(z+.234,.011)],[3,3],8)
                fastener=metal.v[rim[-1][0]]
        start=grade(0)+railH;end=grade(run)+railH
        nodes=[(-.34,start-.17),(-.34,start),(0.,start)]
        nodes.extend((run*i/spans,grade(run*i/spans)+railH) for i in range(1,spans))
        nodes.extend([(run,end),(run+.34,end),(run+.34,end-.17)])
        if far:
            tube(prefix+'_cap',x,nodes[1:-1],.035,2,6)
            continue
        tube(prefix+'_cap',x,blend_polyline(nodes,.095),.035,2,12)
        stations=[(j+.5)*t for j in js]
        tube(prefix+'_middle',x,[(q,grade(q)+railH*.47) for q in stations],.018,1,8)
    require(min(abs(v[0]) for v in metal.v)>=clear/2 and max(abs(v[0]) for v in metal.v)<=hw,'Rail intrudes or misses step')
    require(max(abs(p[1]-r*(int(p[2]/t)+1)) for p in posts)<1e-6,'Base is off the tread')
    if far:
        metal.check()
        return metal
    manifest=dict(schema=1,units='m',axis='Unity local XYZ = east,up,north',worldOrigin=cfg['origin'],
        clearWidth=clear,bodyWidth=2*hw,rise=r,going=t,risers=n,treads=n-1,run=run,height=Ht,
        landing=pad,posts=posts,marker=unity(fastener),upperNose=[0,Ht,run],
        lowerJoin=[0.,0.,-pad],upperJoin=[0.,Ht,run+pad],
        checkBody=[unity(body.v[left[1]]),unity(body.v[right[-2]]),unity(body.v[right[3]])],
        checkMetal=[unity(fastener),unity(metal.v[0]),unity(metal.v[-1])],
        viewTests='The single bronze fitting is on the first east post. +Z goes uphill.',
        contact='Separate closed shells, intentional intersections at fixings. No global union.',
        uv='Repeated UV0 islands are intentional. Not a lightmap UV set.')
    manifest['body']=body.check();manifest['rails']=metal.check()
    return body,metal,manifest

def save_obj(path, meshes):
    # One material and one object per exported file. Vertex order never depends on bpy.
    lines=['# north ascending, Y-up OBJ, source metre','mtllib Steps.mtl','o '+path.stem,'usemtl Steps','s off']
    offsets=[]; tex_ids={}; norm_ids={}; tris=[];total=0
    for m in meshes:
        offsets.append(total)
        lines.extend('v '+vec(objxyz(v)) for v in m.v)
        total+=len(m.v)
    for m,ofs in zip(meshes,offsets):
        for ids,uv,n in zip(m.f,m.uv,m.normals()):
            ns=vec(objxyz(n))
            ni=norm_ids.setdefault(ns,len(norm_ids)+1)
            parts=[]
            for j,t in zip(ids,uv):
                ts=vec(t);ti=tex_ids.setdefault(ts,len(tex_ids)+1)
                parts.append(f'{ofs+1+j}/{ti}/{ni}')
            tris.append('f '+' '.join(parts))
    lines.extend('vt '+q for q in tex_ids)
    lines.extend('vn '+q for q in norm_ids)
    lines.extend(tris)
    path.write_bytes(('\n'.join(lines)+'\n').encode('ascii'))
    return len(tris)

def blender_checks(out,body,metal,do_render,do_save):
    import bpy,bmesh
    from mathutils import Vector
    require(bpy.app.background,'Launch in background mode in a separate process.')
    # Isolate the demonstration scene. No input .blend is read, edited or overwritten.
    scene=bpy.data.scenes.new('StepsPreview')
    img=bpy.data.images.load(str(out/'Steps.png'))
    img.colorspace_settings.name='sRGB'
    mat=bpy.data.materials.new('Steps')
    if not mat.use_nodes:mat.use_nodes=True
    nodes=mat.node_tree.nodes
    shader=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    shader.inputs['Roughness'].default_value=.76
    tex=nodes.new('ShaderNodeTexImage')
    tex.location=(-530,300);tex.image=img;tex.interpolation='Closest'
    mat.node_tree.links.new(tex.outputs['Color'],shader.inputs['Base Color'])
    for label,model in [('Body',body),('Rails',metal)]:
        mesh=bpy.data.meshes.new(label)
        mesh.from_pydata(model.v,[],model.f);mesh.update()
        require(not mesh.validate(verbose=False),'Mesh required repair '+label)
        uv=mesh.uv_layers.new(name='UVMap')
        points=[vec for triplet in model.uv for vec in triplet]
        require(len(points)==len(mesh.loops),'Bad loop count')
        if hasattr(uv,'uv'):
            for i,p in enumerate(points):uv.uv[i].vector=p
        else:
            for i,p in enumerate(points):uv.data[i].uv=p
        mesh.materials.append(mat);mesh.calc_loop_triangles()
        require(len(mesh.loop_triangles)==len(model.f),'Triangle count changed')
        bm=bmesh.new()
        try:
            bm.from_mesh(mesh)
            require(all(e.is_manifold and e.is_contiguous for e in bm.edges),'Bad edge in '+label)
            require(all(v.is_manifold for v in bm.verts),'Non-manifold vertex in '+label)
            require(bm.calc_volume(signed=True)>0,'Inside out '+label)
        finally:bm.free()
        ob=bpy.data.objects.new(label,mesh)
        scene.collection.objects.link(ob)
        print('Checked:',label,len(mesh.loop_triangles),'triangles')
    if not (do_render or do_save):return
    def face(ob,pos,target):
        ob.location=pos;ob.rotation_euler=(Vector(target)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
        scene.collection.objects.link(ob)
    # Presentation ground, lights and cameras are deliberately absent from the game OBJ.
    floor_mesh=bpy.data.meshes.new('PreviewFloor')
    floor_mesh.from_pydata([(-200,-200,-.181),(200,-200,-.181),(200,200,-.181),(-200,200,-.181)],[],[(0,1,2,3)])
    floor_mat=bpy.data.materials.new('PreviewFloor');floor_mat.diffuse_color=(.165,.224,.205,1.)
    floor_mesh.materials.append(floor_mat)
    floor=bpy.data.objects.new('PreviewFloor',floor_mesh)
    scene.collection.objects.link(floor)
    scene.world=bpy.data.worlds.new('Evening')
    scene.world.color=(.30,.37,.48)
    sun=bpy.data.lights.new('EveningSun','SUN');sun.energy=4.0
    sun.color=(1.,.785,.56);sun.angle=.08
    face(bpy.data.objects.new('EveningSun',sun),(6.,-3.3,5.6),(0.,0.,0.))
    sky=bpy.data.lights.new('Softbox','AREA');sky.energy=470;sky.shape='DISK';sky.size=5
    sky.color=(.72,.86,1.)
    face(bpy.data.objects.new('Softbox',sky),(-3.5,0,6.),(0.,1.,.7))
    scene.render.engine='CYCLES';scene.cycles.device='CPU'
    scene.cycles.samples=24;scene.cycles.max_bounces=3
    scene.cycles.use_denoising=False;scene.cycles.seed=22
    scene.render.resolution_x=1120;scene.render.resolution_y=800
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.image_settings.color_mode='RGB'
    scene.view_settings.view_transform='AgX'
    mx=max(v[1] for v in body.v);mn=min(v[1] for v in body.v);mz=max(v[2] for v in metal.v)
    mxw=max(v[0] for v in body.v)
    center=(0.,(mx+mn)*.5,mz*.46)
    scale=max((mx-mn+2*mxw)*.91,mz*2.25)
    for label,offset,k in [('Overview',(5.6,-8.,8.5),1.14),('Near',(6.8,-8.,4.5),1.07),('Eye',(.92,-5.5,1.5-center[2]),1.0)]:
        camera=bpy.data.cameras.new(label)
        ob=bpy.data.objects.new(label,camera)
        if label=='Eye':
            camera.lens=32
            offset=(.92,-scale*.85,offset[2])
        else:
            camera.type='ORTHO';camera.ortho_scale=scale*k
        face(ob,add(center,offset),center)
        scene.camera=ob
        if do_render:
            scene.render.filepath=str(out/(label+'.png'))
            bpy.ops.render.render(write_still=True,scene=scene.name)
    if do_save:
        # Save only copies in this output folder. Remove the startup scene in this process.
        if bpy.context.window is not None:bpy.context.window.scene=scene
        for sc in list(bpy.data.scenes):
            if sc!=scene:bpy.data.scenes.remove(sc)
        img.pack();scene.camera=scene.objects['Near']
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(out/'StepsPreview.blend'),check_existing=False,copy=True)

def main():
    inside='bpy' in sys.modules
    if not inside:
        try:
            import bpy
            inside=True
        except ImportError:pass
    ap=argparse.ArgumentParser()
    ap.add_argument('--config',type=Path,default=HERE/'site.json')
    ap.add_argument('--out',type=Path,default=HERE/'Models')
    ap.add_argument('--render',action='store_true')
    ap.add_argument('--blend',action='store_true')
    a=ap.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ([] if inside else sys.argv[1:]))
    if a.blend or a.render: require(inside,'Use Blender for --render and --blend')
    if inside:
        import bpy
        require(bpy.app.background and not bpy.data.filepath,'Use --background --factory-startup, no input .blend')
    data=json.loads(a.config.read_text(encoding='utf-8-sig'))
    body,metal,spec=build(data);low=build(data,far=True)
    out=a.out.resolve();out.mkdir(parents=True,exist_ok=True)
    spec['colors']=atlas(out/'Steps.png')
    (out/'Steps.mtl').write_bytes(b'newmtl Steps\nKd 1 1 1\nKs 0 0 0\nd 1\nillum 1\nmap_Kd Steps.png\n')
    files={'StairFull':[body,metal],'StairBody':[body],'RailPair':[metal],'RailPairFar':[low]}
    for stem,meshes in files.items():spec['triangles'+stem]=save_obj(out/(stem+'.obj'),meshes)
    spec['config']=data
    spec['far']=low.check()
    spec['hashes']={f:hashlib.sha256((out/f).read_bytes()).hexdigest() for f in [name+'.obj' for name in files]+['Steps.mtl','Steps.png']}
    if inside:blender_checks(out,body,metal,a.render,a.blend)
    write_json(out/'Steps.json',spec)
    print('PASS:',spec['trianglesStairFull'],'tri, rails:',spec['trianglesRailPair'],'=>',spec['trianglesRailPairFar'],'far.',out)
if __name__=='__main__':main()
