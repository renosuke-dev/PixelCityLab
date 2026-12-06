import sys; sys.path.insert(0,'/home/claude/work')
import numpy as np
from PIL import Image
from proc import *
def minima(p, mind, thr):
    p=np.convolve(p,np.ones(3)/3,mode='same'); idx=[]
    for i in np.argsort(p):
        if p[i]>thr: break
        if all(abs(i-j)>=mind for j in idx): idx.append(i)
    return sorted(idx)
def resynth(path, bw, bh, C, mind_r, mind_c, pr=15, pc=12, ncol=16, mirror=False):
    a=np.array(Image.open(path).convert('RGB')).astype(float); H,W,_=a.shape
    lum=a.mean(axis=2); rp=lum.mean(axis=1)
    hm=minima(rp,mind_r,np.percentile(rp,pr)); print('h lines',len(hm),np.diff(hm))
    rows=[(hm[k],hm[k+1]) for k in range(len(hm)-1)]
    if hm[0]>mind_r: rows=[(hm[-1]-H,hm[0])]+rows
    data=[]
    for (y0,y1) in rows:
        h=y1-y0
        band=lum[np.arange(int(y0+h*0.3),int(y0+h*0.75))%H].mean(axis=0)
        vm=minima(band,mind_c,np.percentile(band,pc)); xs=vm+[vm[0]+W]; cells=[]
        for j in range(len(vm)):
            x0,x1=xs[j],xs[j+1]; w=x1-x0
            cell=np.zeros((bh-1,bw-1,3))
            for sy in range(bh-1):
                for sx in range(bw-1):
                    ya=int(y0+3+(h-6)*sy/(bh-1))+1; yb=int(y0+3+(h-6)*(sy+1)/(bh-1))
                    xa=int(x0+3+(w-6)*sx/(bw-1))+1; xb=int(x0+3+(w-6)*(sx+1)/(bw-1))
                    cell[sy,sx]=np.median(a[np.ix_(np.arange(ya,max(yb,ya+1))%H,np.arange(xa,max(xb,xa+1))%W)].reshape(-1,3),axis=0)
            cells.append(cell)
        data.append(cells)
    print('rows',len(data),[len(c) for c in data])
    # mortar colour: pixels on detected lines
    mortar=np.median(np.concatenate([a[y%H].reshape(-1,3) for y in hm]),axis=0); print('mortar',mortar.round())
    NR=len(data)-(len(data)%2)
    img=np.zeros((NR*bh,C*bw,3)); img[:]=mortar
    for k in range(NR):
        shift=0 if k%2==0 else bw//2
        for j in range(C):
            c=data[k][j%len(data[k])]
            for sy in range(bh-1):
                img[k*bh+sy,[(j*bw+sx+shift)%(C*bw) for sx in range(bw-1)]]=c[sy]
    return quant(img,ncol)
if __name__=='__main__':
    O='out/'
    s=resynth(U+'858b17cf-image.png',16,8,8,60,120); Image.fromarray(s).save(O+'ground_sidewalk_01.png'); print(s.shape)
    t=resynth(U+'d12263a8-image.png',16,8,8,60,120,pr=12,pc=10); Image.fromarray(t).save(O+'stone_block_01.png'); print(t.shape)
    r=fit_fixed(U+'95dd1ee9-image.png',128,ncol=12)[...,:3]; Image.fromarray(r).save(O+'ground_road_01.png')
    sh=Image.new('RGB',(1560,520),(40,40,40))
    for k,f in enumerate(['ground_sidewalk_01.png','stone_block_01.png','ground_road_01.png']):
        im=Image.open(O+f); tt=Image.new('RGB',(im.size[0]*2,im.size[1]*2)); [tt.paste(im,(i*im.size[0],j*im.size[1])) for i in (0,1) for j in (0,1)]
        sh.paste(tt.resize((512,512),Image.NEAREST),(5+k*520,4))
    sh.save('prev3.png')
