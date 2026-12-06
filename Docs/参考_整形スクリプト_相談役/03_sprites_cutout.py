import numpy as np
from PIL import Image
from scipy import ndimage
U='/mnt/user-data/uploads/'
def fit_key(path,N,ncol=20):
    a=np.array(Image.open(path).convert('RGB')).astype(int); H,W,_=a.shape
    mask=(a[...,2]>110)&(a[...,1]<150)&(a[...,0]>120)
    src=a.copy(); src[mask]=src[~mask].mean(axis=0)
    q=Image.fromarray(src.astype(np.uint8)).quantize(colors=ncol,method=Image.MEDIANCUT,dither=Image.NONE)
    P=np.array(q); pal=np.array(q.getpalette()[:ncol*3]).reshape(-1,3)
    e=np.round(np.arange(N+1)*W/N).astype(int); out=np.zeros((N,N,4),np.uint8)
    for i in range(N):
        for j in range(N):
            y0,y1,x0,x1=e[i]+1,max(e[i+1]-1,e[i]+2),e[j]+1,max(e[j+1]-1,e[j]+2)
            m=mask[y0:y1,x0:x1].ravel()
            if m.mean()>0.5: continue
            cell=P[y0:y1,x0:x1].ravel()[~m]
            out[i,j,:3]=pal[np.bincount(cell,minlength=ncol).argmax()]; out[i,j,3]=255
    return out
def split(img, n=4, minpix=40):
    lab,k=ndimage.label(img[...,3]>0, structure=np.ones((3,3)))
    sizes=ndimage.sum(img[...,3]>0,lab,range(1,k+1))
    keep=[i+1 for i in np.argsort(-sizes)[:n]]
    # attach small stray components (flowers etc.) to nearest big one by quadrant
    N=img.shape[0]; parts=[]
    for q in range(4):
        y0=(q//2)*N//2; x0=(q%2)*N//2
        sub=img[y0:y0+N//2+ (N%2 if q//2 else 0), x0:x0+N//2+(N%2 if q%2 else 0)]
        parts.append(sub)
    return parts
def tidy(sub):
    al=sub[...,3]>0
    lab,k=ndimage.label(al,structure=np.ones((3,3)))
    if k>1:
        sizes=ndimage.sum(al,lab,range(1,k+1))
        for i,s in enumerate(sizes):
            if s<4: sub[lab==i+1]=0
    al=sub[...,3]>0; ys,xs=np.where(al)
    return sub[ys.min():ys.max()+1, xs.min():xs.max()+1]
def pack(parts, cell, align='center'):
    sheet=np.zeros((cell,cell*len(parts),4),np.uint8)
    for k,p in enumerate(parts):
        h,w=p.shape[:2]; assert h<=cell and w<=cell,(h,w,cell)
        x=k*cell+(cell-w)//2; y=(cell-h) if align=='bottom' else (cell-h)//2
        sheet[y:y+h,x:x+w]=p
    return sheet
