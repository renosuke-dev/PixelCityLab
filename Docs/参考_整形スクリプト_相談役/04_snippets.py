# 相談役が、その場で書いて実行した処理の写し（参考）。そのままでは動かない箇所がある。
# 目的は「何をしたか」を伝えること。道具にするときは、書き直してよい。
import numpy as np, colorsys
from PIL import Image

# --- 計算で作る芝生（ground_grass_02_fine.png、512x512、乱数の種11）
def make_grass(N=512, seed=11):
    rng=np.random.default_rng(seed)
    def lp(scale):  # 周期境界のなめらかなノイズ（FFTでぼかす）→ 継ぎ目が出ない
        f=np.fft.fft2(rng.standard_normal((N,N)))
        fy=np.fft.fftfreq(N)[:,None]; fx=np.fft.fftfreq(N)[None,:]
        x=np.real(np.fft.ifft2(f*np.exp(-((fx**2+fy**2)*(scale**2)*2*np.pi**2))))
        return (x-x.mean())/x.std()
    v=0.30*lp(40)+0.45*lp(9)+0.35*lp(1.6)          # 大きなむら・中くらい・細かい粒
    bl=np.zeros((N,N))
    for _ in range(26000):                           # 葉：縦に2〜4ドットの線。明るいものと暗いもの
        x=rng.integers(N); y=rng.integers(N); L=rng.integers(2,5)
        s=rng.choice([-1.0,1.0],p=[0.45,0.55])*rng.uniform(0.8,1.6)
        for k in range(L): bl[(y-k)%N,x]=s*(0.6+0.4*k/L)
        if rng.random()<0.35: bl[(y-L)%N,(x+rng.choice([-1,1]))%N]=s
    v=v+bl; v=(v-v.mean())/v.std()
    pal=np.array([(44,88,34),(54,102,36),(63,114,38),(72,126,40),(82,137,43),(93,147,47),(106,157,52),(122,168,58)],float)
    q=np.clip(((v+2.2)/4.4*len(pal)).astype(int),0,len(pal)-1)
    return pal[q].astype(np.uint8)

# --- 計算で作る車道（ground_road_02_fine.png、512x512、乱数の種5）
def make_road(N=512, seed=5):
    rng=np.random.default_rng(seed)
    def lp(scale):
        f=np.fft.fft2(rng.standard_normal((N,N))); fy=np.fft.fftfreq(N)[:,None]; fx=np.fft.fftfreq(N)[None,:]
        x=np.real(np.fft.ifft2(f*np.exp(-((fx**2+fy**2)*(scale**2)*2*np.pi**2)))); return (x-x.mean())/x.std()
    v=0.45*lp(45)+0.35*lp(10)+0.55*lp(1.2)
    ag=np.zeros((N,N))
    for _ in range(5200):                            # 小石の粒：1〜3ドット角
        x=rng.integers(N); y=rng.integers(N); k=rng.choice([1,2,2,3]); val=rng.choice([1.6,2.2,-1.4],p=[0.5,0.25,0.25])
        for dy in range(k):
            for dx in range(k if rng.random()<0.7 else max(1,k-1)): ag[(y+dy)%N,(x+dx)%N]=val
    v=v+ag
    for _ in range(7):                               # 細いひび
        x=rng.integers(N); y=rng.integers(N); L=rng.integers(18,50); dx,dy=rng.choice([-1,1]),rng.choice([-1,0,1])
        for k in range(L):
            v[y%N,x%N]=-3.2
            if rng.random()<0.6: x+=dx
            if rng.random()<0.5: y+=rng.choice([-1,1]) if dy==0 else dy
    v=(v-v.mean())/v.std()
    pal=np.array([(38,33,33),(52,46,45),(62,55,53),(70,63,60),(78,70,67),(87,79,75),(98,90,85),(116,108,101)],float)
    q=np.clip(((v+2.4)/4.8*len(pal)).astype(int),0,len(pal)-1)
    return pal[q].astype(np.uint8)

# --- 緑だけ、色相・彩度・明るさを動かす（花の白や黄色は動かさない）
def adjust_greens(path, out, dh=0.0, sat=1.0, val=1.0):
    a=np.array(Image.open(path).convert('RGBA')).astype(float); h,w,_=a.shape
    for y in range(h):
        for x in range(w):
            if a[y,x,3]==0: continue
            hh,ss,vv=colorsys.rgb_to_hsv(*(a[y,x,:3]/255))
            if 0.12<hh<0.45 and ss>0.15:
                hh=min(hh+dh,0.40); ss=min(ss*sat,1); vv=min(vv*val,1)
            a[y,x,:3]=np.array(colorsys.hsv_to_rgb(hh,ss,vv))*255
    Image.fromarray(a.round().clip(0,255).astype(np.uint8),'RGBA').save(out)
# 実際にかけた値（2回の合計）：
#   tree_clump_bright_01：1回目 彩度0.82・明るさ0.95 → dh=+0.03, sat0.85, val0.97 → sat0.90, val1.08
#   tree_clump_dark_01  ：val1.4 → 暗い所（v<0.35）だけ v=0.10+0.92v
#   grass_tuft_02       ：彩度0.9 → dh=+0.03, sat0.82, val0.95 → dh=+0.014, val1.06

# --- 屋根：瓦の左右の継ぎ目を弱める（重なりの下端の線は残す）
def soften_vertical_joints(img, tile=16):
    r=img.astype(float); H,W,_=r.shape; o=r.copy()
    for y in range(H):
        if y%tile==tile-1: continue
        sh=0 if (y//tile)%2==0 else tile//2
        for x in range(W):
            if (x-sh)%tile==tile-1: o[y,x]=0.7*r[y,(x-1)%W]+0.3*r[y,x]
    return o.round().clip(0,255).astype(np.uint8)

# --- 窓（32x48）とドア（32x64）は、原案の構成と色を見て、計算で描き直した。
#     原案をそのまま32ドット幅に縮めると、桟が欠け、ノブが消えたため。
#     窓：枠2ドット、桟は15〜16列目と16〜17行目・31〜32行目、ガラスは3段で上が明るく下が暗い。
#     ドア：枠2ドット、鏡板4枚（上の縁が暗く下の縁が明るい）、縦の木目、右の中ほどに3x3のノブ。
