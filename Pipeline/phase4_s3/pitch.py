# 2026-12-29：Codex の原案の「1ドットの大きさ」を測る。横と縦で、色の変わり目が、等しい間隔の線に乗る割合が、いちばん高い数を探す。
#   python pitch.py
from pathlib import Path
import numpy as np
from PIL import Image
A = Path(__file__).resolve().parents[2] / 'SourceArt/テクスチャ原案'
for k in ['caustic', 'foam', 'seabed', 'shelf']:
    a = np.asarray(Image.open(A / f'p4s3-{k}-codex-20261229.png').convert('RGB')).astype(float); n = a.shape[0]
    out = []
    for ax in (1, 0):
        d = np.abs(np.diff(a, axis=ax)).sum(2).sum(1 - ax); d = np.concatenate([[0], d]); d = np.minimum(d, np.percentile(d, 97)); d = (d - d.mean()) / d.std(); best = []
        x = np.arange(n)
        for m in np.arange(100, 260, 0.5):
            w = 2 * np.pi * x * m / n; c = np.hypot((d * np.cos(w)).sum(), (d * np.sin(w)).sum()) / n; best.append((c, m))
        best.sort(reverse=True); out.append([(m, round(c, 2)) for c, m in best[:5]])
    print(k, n, '横', out[0], '縦', out[1])
