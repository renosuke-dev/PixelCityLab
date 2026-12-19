# 2026-12-19 PixelCityLab（指示：陸上競技場 その1b）：ChatGPT が書いた tent_study.py（SourceArt/3D原案/設備_本部テント/ の ZIP の中）の写し。
# 変えた所は1つだけ：妻の絵の「文字のように見える四角の列」を描く1行（元の 68行目 if 94<x<136 and 13<=y<17 ...）を外した。V4（Sea2_HqTentV4）は、これを Blender 5.2.5 で --out <新しいフォルダ> --leg 0.070 --hem 0.18 で動かした物。
# 2026-12-19（陸上競技場その3 待機のテント）：天幕の色見本（4段）だけを替える --canvas を足した（形と絵の作りは同じ。指定しなければ、前と同じ青で、同じファイルになる）。
#   待機のテント（Sea2_WaitTent）は --canvas 4A161C,6E2229,92343A,B85A5C（えんじ）で動かした絵だけを使う（形は V4 の OBJ を共有）。
"""Create a freestanding, original practice tent, without add-ons or external input.
blender -b --factory-startup --python-exit-code 1 -P tent_study.py -- --out trial
No scene reset. Writes only into a new output set, refuses to replace existing files.
Coordinates for OBJ are X width, Y up, Z depth, in metres. Pivot at ground centre.
"""
import argparse
from collections import Counter
from pathlib import Path
import binascii
import json
import math
import struct
import sys
import zlib
import bpy
import bmesh
from mathutils import Vector

ap=argparse.ArgumentParser()
ap.add_argument('--out',required=True)
ap.add_argument('--leg',type=float,default=.070)
ap.add_argument('--hem',type=float,default=.180)
ap.add_argument('--foot-bevel',type=float,default=0.)
ap.add_argument('--canvas',default='')  # 2026-12-19: four hex swatches for the canvas, dark to light (default: the blue below)
args=ap.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
if not (.035<=args.leg<=.095 and .08<=args.hem<=.22 and 0<=args.foot_bevel<=.015):
    ap.error("leg .035 to .095, hem .08 to .22, foot bevel 0 to .015 (metres)")
out=Path(args.out).expanduser().resolve()
out.mkdir(parents=True,exist_ok=True)
if any((out/k).exists() for k in ('Tent.obj','Tent.mtl','TentAtlas.png','counts.json')):
    raise FileExistsError("Choose a fresh --out directory")

# This palette is the unlit albedo only. Four ordered swatches per surface family.
colors=[
    ('213653','355479','496B94','7695B6'), # blue canvas
    ('736956','B6A587','E5D5B0','FFF2D0'), # light cloth
    ('303D47','637787','9AACB4','D9E2DE'), # steel
    ('192129','2A343D','425058','5E7078')  # joint / base
]
if args.canvas:
    sw=tuple(args.canvas.split(','))
    if len(sw)!=4 or any(len(h)!=6 for h in sw): ap.error("--canvas needs four hex swatches, dark to light")
    colors[0]=sw
pal=[[bytes.fromhex(s) for s in row] for row in colors]
W,H=512,256
pixels=[[pal[0][2] for u in range(W)] for v in range(H)]
# UV coordinates are measured from the bottom left. Extend surrounding texels.
def zone(x,y,w,h,fn,pad=5):
    for j in range(-pad,h+pad):
        for i in range(-pad,w+pad):
            pixels[y+j][x+i]=fn(min(w-1,max(i,0)),min(h-1,max(j,0)))
def fabric(x,y):
    # Four sewn widths. No direction-dependent cast shadow on the cloth.
    seam=min(abs(x-j) for j in (0,86,173,259,345))
    if y<2 or y>=124 or seam==0: return pal[0][1]
    if y==3 or seam==1: return pal[0][3]
    # Large sparse tension folds radiating from the fixing points.
    for support in (3,173,342):
        dx=abs(x-support)
        if y<22 and dx<26 and y>3:
            if dx<3 and y<10: return pal[0][1]
            if (y*3//4<=dx<=y*3//4+(17-y)//6 and y<16): return pal[0][1]
            if (dx==y*3//4-1 and y<13): return pal[0][3]
    if y==121 and x%10<5: return pal[0][1]
    if 5<=y<=7 and x%17<8: return pal[0][2]
    return pal[0][2]
zone(8,8,346,127,fabric)
def gable(x,y):
    if y<2: return pal[1][1]
    if abs(x-115)<1: return pal[1][1]
    if x==116 or y==3: return pal[1][3]
    if 0 < (y-7) and 0<(abs(x-115)+2.2*(y-6)-99)<2: return pal[1][1]
    return pal[1][2]
zone(8,150,231,54,gable)
hem_dots=round(args.hem*64)
def edge(x,y):
    if y in (0,hem_dots-1): return pal[0][0]
    if y in (1,2): return pal[1][2]
    if y==hem_dots-2: return pal[0][3]
    if x%86 in (0,1): return pal[0][1]
    return pal[0][2]
zone(8,224,346,hem_dots,edge)
leg_dots=round(args.leg*64)
def post(x,y):
    if y in (72,76): return pal[3][1]
    if 72<y<76: return pal[2][3 if y==75 else 1]
    if x==leg_dots//2 and y in (62,65,68): return pal[2][1]
    return pal[2][1 if y<5 or y>136 else 3 if x==0 else 2]
zone(388,8,leg_dots,146,post)
def cell(f,s): return (421+23*s,12+23*f)
for f in range(4):
    for s in range(4):
        u,v=cell(f,s)
        zone(u-10,v-10,21,21,lambda x,y:pal[f][s],0)
# Lossless true-colour PNG, generated from swatches with Python's standard library.
def chunk(tag,b):
    return struct.pack(">I",len(b))+tag+b+struct.pack(">I",binascii.crc32(tag+b)&0xffffffff)
raw=b''.join(b'\0'+b''.join(row) for row in reversed(pixels))
(out/'TentAtlas.png').write_bytes(b'\x89PNG\r\n\x1a\n'+
    chunk(b'IHDR',struct.pack('>2I5B',W,H,8,2,0,0,0))+
    chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))

# Closed prisms. Coordinates are in Blender space until export.
V=[]; F=[]; counts=Counter()
def add(part,points,polys,style):
    pts=list(map(Vector,points)); base=len(V); V.extend(pts)
    center=sum(pts,Vector())/len(pts)
    for ids in polys:
        ids=list(ids)
        a,b,c=[pts[i] for i in ids[:3]]
        n=(b-a).cross(c-a).normalized()
        if n.dot(a-center)<0: ids.reverse(); n=-n
        uv=[]
        for i in ids:
            x,y,z=pts[i]
            if style=='roof' and n.z>.78:
                u=8+(x+2.7)*64; v=8+(1.8-abs(y))*127/1.8
            elif style=='roof' and n.z<-.78:
                u,v=cell(0,3)
                u+=x*2
                v+=y*2
            elif style=='gable' and abs(n.x)>.95:
                u=8+(y+1.8)*64; v=150+(z-2.265)*64
            elif style=='hem' and abs(n.z)<.2:
                u=8+((x+2.7) if abs(n.y)>.5 else (y+1.8))*64
                v=224+(z-(2.272-args.hem))*64
            elif style=='leg' and abs(n.z)<.2:
                u=388+((x-center.x if abs(n.y)>.5 else y-center.y)/args.leg+.5)*leg_dots
                v=8+z*64
            else:
                f,s={'roof':(0,1),'gable':(1,1),'hem':(0,1),'leg':(2,2)}.get(style,style)
                s=max(0,min(3,s+(1 if n.z>.45 else -1 if n.z<-.45 else 0)))
                u,v=cell(f,s)
                # Keep even solid UV faces non-degenerate within one colour swatch.
                axis=max(range(3),key=lambda j:abs(n[j]))
                u+=(pts[i][(axis+1)%3]-center[(axis+1)%3])*2
                v+=(pts[i][(axis+2)%3]-center[(axis+2)%3])*2
            assert 0<=u<W and 0<=v<H
            uv.append((u/W,v/H))
        for j in range(1,len(ids)-1):
            ii=(0,j,j+1)
            F.append(([base+ids[k] for k in ii],[uv[k] for k in ii],n.copy()))
            counts[part]+=1

def prism(part,ring,delta,style):
    m=len(ring); pts=[Vector(a) for a in ring]
    sides=[(j,(j+1)%m,(j+1)%m+m,j+m) for j in range(m)]
    add(part,pts+[a+Vector(delta) for a in pts],
        [list(range(m)),list(range(m,m*2))]+sides,style)
def block(part,ctr,size,style):
    x,y,z=ctr; a,b,h=size
    prism(part,[(x+i*a*.5,y+j*b*.5,z-h*.5) for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))],(0,0,h),style)
def bar(part,start,end,thick,style=(2,2)):
    d=Vector(end)-Vector(start)
    p=d.cross(Vector((0,0,1))).normalized()*thick*.5
    q=d.cross(p).normalized()*thick*.5
    assert p.length>0
    prism(part,[Vector(start)+i*p+j*q for i,j in ((-1,-1),(1,-1),(1,1),(-1,1))],d,style)
def foot_profile():
    # Use a live Blender modifier once, then reuse its evaluated geometry six times.
    bm=bmesh.new()
    bmesh.ops.create_cube(bm,size=1)
    bmesh.ops.scale(bm,vec=(.18,.18,.045),verts=list(bm.verts))
    mesh=bpy.data.meshes.new('PadTemporary')
    bm.to_mesh(mesh); bm.free()
    obj=bpy.data.objects.new('PadTemporary',mesh)
    bpy.context.scene.collection.objects.link(obj)
    if args.foot_bevel>0:
        m=obj.modifiers.new('Edge','BEVEL')
        m.width=args.foot_bevel; m.segments=1; m.limit_method='ANGLE'
    dep=bpy.context.evaluated_depsgraph_get()
    obj2=obj.evaluated_get(dep); result=obj2.to_mesh()
    verts=[v.co.copy() for v in result.vertices]
    faces=[list(f.vertices) for f in result.polygons]
    obj2.to_mesh_clear()
    bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.meshes.remove(mesh)
    return verts,faces


# Assembled size is 5.40 x 3.60 m, with the feet inside the roof footprint.
pad,pad_faces=foot_profile()
N=2.59; B=1.69
for sign in (-1,1):
    prism("canvas",[(-2.7,0,3.12),(2.7,0,3.12),(2.7,1.8*sign,2.3),
          (-2.7,1.8*sign,2.3)],(0,0,-.028),"roof")
    prism("ends",[(sign*2.67,-1.797,2.27),(sign*2.67,1.797,2.27),(sign*2.67,0,3.092)],
          (sign*.024,0,0),"gable")
    block("hem",(0,sign*1.787,2.272-args.hem/2),(5.4,.026,args.hem),"hem")
    block("hem",(sign*2.687,0,2.272-args.hem/2),(.026,3.548,args.hem),"hem")
    block("frame",(0,sign*B,2.198),(5.24,.063,.077),(2,2))
block("ridge",(0,0,3.11),(5.4,.125,.074),(0,2))
block("frame",(0,0,3.02),(5.24,.056,.073),(2,2))
for x in (-N,0,N):
    block('frame',(x,0,2.213),(.06,3.38,.065),(2,2))
    for sign in (-1,1):
        y=sign*B
        add('pads',[v+Vector((x,y,.0225)) for v in pad],pad_faces,(3,1))
        block("leg",(x,y,1.129),(args.leg,args.leg,2.18),"leg")
        block("socket",(x,y,.12),(args.leg+.034,args.leg+.034,.16),(3,2))
        block("socket",(x,y,2.15),(args.leg+.043,args.leg+.043,.145),(2,1))
        bar("brace",(x,y,1.865),(x,y-sign*.385,2.21),.044)
        bar("frame",(x,y,2.265),(x,0,3.045),.052)
        if x: bar("brace",(x,y,1.8),(x-math.copysign(.44,x),y,2.20),.043)

# Keep all families in one material, per-corner UVs and flat per-face normals.
to_obj=lambda p:(p[0],p[2],-p[1])
def fmt(v):return " ".join(f"{k:.8f}" for k in v)
lines=['# original practice tent, in metres, Y up','mtllib Tent.mtl','o PracticeTent']
lines.extend("v "+fmt(to_obj(p)) for p in V)
for indices,st,norm in F:
    lines.extend("vt "+fmt(uv) for uv in st)
lines.extend("vn "+fmt(to_obj(t[2])) for t in F)
lines+=['usemtl TentAtlas','s off']
edges=Counter()
for i,(tri,st,norm) in enumerate(F):
    a,b,c=(V[k] for k in tri)
    assert (b-a).cross(c-a).dot(norm)>1e-8
    for k in range(3): edges[(tri[k],tri[(k+1)%3])]+=1
    lines.append('f '+' '.join(f'{idx+1}/{3*i+j+1}/{i+1}' for j,idx in enumerate(tri)))
assert all(count==1 and edges[(b,a)]==1 for (a,b),count in edges.items())
(out/'Tent.obj').write_text('\n'.join(lines)+'\n',encoding='ascii')
(out/'Tent.mtl').write_text("newmtl TentAtlas\nKd 1.0 1.0 1.0\nKs 0 0 0\nillum 1\nmap_Kd TentAtlas.png\n",encoding='ascii')
dims=[round(max(v[i] for v in V)-min(v[i] for v in V),4) for i in (0,2,1)]
meta=dict(blender=bpy.app.version_string,dimensions_m_width_height_depth=dims,
    leg_m=args.leg,hem_m=args.hem,foot_bevel_m=args.foot_bevel,triangles=len(F),
    triangles_by_part=dict(counts),material_slots=1,outline_triangles=0,
    palette_srgb=colors,closed_parts=True,ground_y_min_m=round(min(p.z for p in V),5))
(out/'counts.json').write_text(json.dumps(meta,indent=2)+'\n',encoding='ascii')
print(json.dumps(meta))

