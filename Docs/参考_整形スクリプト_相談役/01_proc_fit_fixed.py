import numpy as np
from PIL import Image, ImageFilter
U='/mnt/user-data/uploads/'
def quant(arr, ncol):
    im=Image.fromarray(arr.astype(np.uint8)).quantize(colors=ncol,method=Image.MEDIANCUT,dither=Image.NONE)
    return np.array(im.convert('RGB'))
def fit_fixed(path,N,ncol=14,key=False):
    im=Image.open(path).convert('RGB'); a=np.array(im).astype(int); H,W,_=a.shape
    mask=None
    if key:
        mask=(a[...,0]>150)&(a[...,2]>150)&(a[...,1]<110)&(np.abs(a[...,0]-a[...,2])<70)
    src=a.copy()
    if key: src[mask]=src[~mask].mean(axis=0)
    P=np.array(Image.fromarray(src.astype(np.uint8)).quantize(colors=ncol,method=Image.MEDIANCUT,dither=Image.NONE))
    pal=np.array(Image.fromarray(src.astype(np.uint8)).quantize(colors=ncol,method=Image.MEDIANCUT,dither=Image.NONE).getpalette()[:ncol*3]).reshape(-1,3)
    e=np.round(np.arange(N+1)*W/N).astype(int)
    out=np.zeros((N,N,4),np.uint8)
    for i in range(N):
        for j in range(N):
            y0,y1,x0,x1=e[i]+1,max(e[i+1]-1,e[i]+2),e[j]+1,max(e[j+1]-1,e[j]+2)
            cell=P[y0:y1,x0:x1].ravel()
            if key:
                m=mask[y0:y1,x0:x1].ravel()
                if m.mean()>0.5: continue
                cell=cell[~m]
            out[i,j,:3]=pal[np.bincount(cell,minlength=ncol).argmax()]; out[i,j,3]=255
    return out
def adjust(rgb, sat=1.0, val=1.0, hue_to=None, mix=0.0):
    a=rgb.astype(float); g=a.mean(axis=-1,keepdims=True)
    a=g+(a-g)*sat; a*=val
    if hue_to is not None:
        m=a.reshape(-1,3).mean(axis=0); t=np.array(hue_to,float); t=t*(m.mean()/t.mean())
        a=a+(t-m)*mix
    return a.round().clip(0,255).astype(np.uint8)
