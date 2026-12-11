# -*- coding: utf-8 -*-
"""
2026-12-12 作り込みの見本：車の4枚比べ（スポーツ寄りの青い車）。car_sport.py（Sport01_B ＝ A）を写して、別の名前で作る。今の Sport01_B の出力は変えない。
  --variant B：形は A のまま、絵だけ直す（Sport01_S4B）
  --variant C：絵は A の作り方のまま、形だけ直す（Sport01_S4C）
  --variant D：C の形に、B の絵（Sport01_S4D。白も作る）
実在の車種に似せない。エンブレム・文字・車名・メーカー名は入れない（A と同じ）。
"""
import os, sys, copy
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import pcl_lib as L
import car_lib as C
import car_sport as SP

VARIANT = L.parse_args().get("variant", "C").upper()
S = copy.deepcopy(SP.S)
S["name"] = "Sport01_S4" + VARIANT
S["colors"] = [("Blue", "#244C94")] + ([("White", "#E4E6E4")] if VARIANT == "D" else [])


def shape(S):
    """C の形（★数字。大きな前後関係を3つ。1m＝64ドット）：
    ① 左右の前照灯を、車体からへこんだ浅い受けの奥に置く：へこみ 3.5cm → 10cm（約6ドット）。レンズは面へ投影するので、一緒に奥へ動く。
    ② 中央のグリル（上の細いグリルと、下の大きな開口）を奥に置く：3cm → 10cm、4.5cm → 12cm。横の小さな開口も 3.5cm → 8cm。
       前のナンバーは、開口の奥から 13cm 出して、表の面を前の面の 1cm 前に（ナンバーが穴に沈まないように）。
    ③ 下のバンパー（黒い樹脂の張り出し）を前へ：出 4.2cm → 11cm、高さ 3cm → 6cm。
    """
    for rc in S["recesses"]:
        n = rc["name"]
        if n == "前照灯": rc["depth"] = 0.10
        elif n == "上のグリル": rc["depth"] = 0.10
        elif n == "下の大きな開口": rc["depth"] = 0.12
        elif n == "横の小さな開口": rc["depth"] = 0.08
    for p in S["patches"]:
        n = p["name"]
        if n == "前のナンバー": p["out"] = 0.13
        elif n == "黒い樹脂の張り出し（前）":
            p["outline"] = C.rounded_rect(1.60, 0.06, 0.015, 2); p["out"] = 0.11; p["c"] = (0.0, p["c"][1], 0.225)
    # 網目（グリルと開口の奥の絵）は「前の面より 1.2cm 以上奥」に貼るので、深くしてもそのまま奥に付く


def picture(S):
    """B の絵（★）：①側面の映り込みの帯を弱める（空の帯 1.36→1.16、肩の明るい線 1.60→1.30、地面の暗い帯 4段→2段・0.56→0.78）。
    ②市松模様の境目をやめる（段の境目と、くぼみの暗さの境目のディザを使わない）。③細かい明るい点をなくす（むら・粒・汚れの点）。
    ④最後に、役割ごとに色の段をまとめる（塗装 6、窓 4、黒い樹脂 4、タイヤ 3、灯り 6、めっき・ホイール・ブレーキ 4）。まわりに同じ色のない1画素は、となりの色にする。
    """
    G = S["gloss"]
    G.update({
        "sky_band": 1.16, "crease_v": 1.30, "under_crease": 0.88,
        "mid_edges": [0.14, 0.26], "mid_vals": [1.08, 1.00, 0.93],
        "ground_edges": [-0.10, 0.0], "ground_vals": [0.86, 0.78, 1.0], "ground_w": [0.0, 0.0],
        "under": 0.66, "top_edges": [0.80, 0.92], "top_vals": [1.00, 1.08, 1.15],
        "press": [dict(z=0.40, y=(0.98, -0.95), hi=1.10, lo=0.86), dict(x=0.68, y=(2.10, 1.02), hi=1.08, lo=0.88), dict(x=0.66, y=(-1.78, -2.18), hi=1.08, lo=0.88)],
        "edge": 0.12, "grain": 0.0, "flake": 0.0, "flake_amp": 0.0, "skyline_mix": 0.0, "ground_mix": 0.10,
        "glass_edges": [0.45, 0.78], "glass_vals": [0.0, 0.14, 0.28],
    })
    S["dirt"] = 0.12
    import car_gloss as GL
    GL.seam_dither = lambda val, cov: val
    orig = GL.compose_gloss

    def compose_flat(S_, A, hexv, parts_dir, stage, load):
        out, stages = orig(S_, A, hexv, parts_dir, stage, load)
        return flatten(out, A), stages
    GL.compose_gloss = compose_flat


GROUPS = [(["Paint"], 6), (["Glass"], 4), (["Trim", "Bumper", "Under"], 4), (["Wheel"], 3), (["Light"], 6), (["Chrome", "Rim", "Brake"], 4)]  # 灯りは別の組（めっきと同じ組では、尾灯の赤が灰色にまとまった）


def kmeans(x, k, it=12):
    """x：(N,3)。明るさの分位から始める k平均。返り値：(ラベル, 中心)。"""
    lum = x @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    order = np.argsort(lum)
    cen = x[order[np.linspace(0, len(x) - 1, k).astype(int)]].copy()
    for _ in range(it):
        d = ((x[:, None, :] - cen[None, :, :]) ** 2).sum(-1)
        lab = d.argmin(1)
        for j in range(k):
            m = lab == j
            if m.any():
                cen[j] = x[m].mean(0)
    return lab, cen


def flatten(out, A):
    cov = A["cov"]; role = A["role"]
    H, W, _ = out.shape
    lab = np.full((H, W), -1, dtype=np.int32)
    pal = []
    for gi, (names, k) in enumerate(GROUPS):
        m = cov & np.isin(role, [C.R[n] for n in names])
        if not m.any():
            continue
        x = out[m].astype(np.float32)
        l, cen = kmeans(x, min(k, len(x)))
        lab[m] = len(pal) + l
        pal.extend(list(cen))
    pal = np.array(pal, dtype=np.float32)
    grp = np.full((H, W), -1, dtype=np.int32)
    base = 0
    for gi, (names, k) in enumerate(GROUPS):
        m = cov & np.isin(role, [C.R[n] for n in names])
        grp[m] = gi
    # まわり（上下左右）に同じ色がない1画素を、となりにいちばん多い色にする（同じ役割の組の中だけ）。市松模様が残らないよう、偶数と奇数の画素を順に
    yy, xx = np.mgrid[0:H, 0:W]
    for parity in (0, 1, 0, 1):
        nb = [np.roll(lab, s, a) for (s, a) in ((1, 0), (-1, 0), (1, 1), (-1, 1))]
        ng = [np.roll(grp, s, a) for (s, a) in ((1, 0), (-1, 0), (1, 1), (-1, 1))]
        same = np.zeros((H, W), dtype=bool)
        for n_ in nb:
            same |= n_ == lab
        cand = (lab >= 0) & ~same & (((yy + xx) % 2) == parity)
        best = lab.copy(); bestc = np.zeros((H, W), dtype=np.int32)
        for i in range(4):
            c = np.zeros((H, W), dtype=np.int32)
            for j in range(4):
                c += ((nb[j] == nb[i]) & (ng[j] == grp)).astype(np.int32)
            ok = (ng[i] == grp) & (c > bestc)
            best = np.where(ok, nb[i], best); bestc = np.where(ok, c, bestc)
        lab = np.where(cand & (bestc > 0), best, lab)
    res = out.copy()
    m = lab >= 0
    res[m] = pal[lab[m]]
    return res


if VARIANT in ("C", "D"):
    shape(S)
if VARIANT in ("B", "D"):
    picture(S)

if __name__ == "__main__":
    C.run(S, __file__)
