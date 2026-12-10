# -*- coding: utf-8 -*-
"""
2026-12-10 スポーツ寄りの描き込み 塊C：高精細ドット絵の絵（スポーツ寄りの乗用車だけ。S["gloss"] があるとき car_paint が使う）。
いちばん大事なのは塗装のつや：つやのある塗装に、まわりの景色が帯になって映る様子を、面の向き（焼いた法線）と高さから決めて、
1ドット単位の段と細かい色の混ぜ（Bayer 4×4 のディザ）で描く。太陽の向きは使わない（どの時刻でも同じ絵）。
  - 上を向いた面（ボンネット・屋根・トランク）：空の明るい色。面の端へ向かって（法線が倒れるほど）段で暗くなる。
  - 横を向いた面（ドア・フェンダー・前後）：上から、明るい帯（空）→ 細くて鋭い、いちばん明るい線（肩の折れ目）→ その下の暗い1ドット
    → 中くらいの色（2段）→ 地平線で急に暗い帯（地面の映り込み）→ 下の縁の、少し明るい線 → 下へ回り込む暗い面。
    帯の高さは、面の上下の向きで曲げる（ふくらんだフェンダーのまわりで、帯が形に沿って曲がる）。
黒い樹脂・網目・ホイールの金属・ブレーキの円盤・キャリパー・ライト・テールランプ・ナンバーの台・ディフューザー・取り入れ口の口・
ドアの下の帯は、Codex の原案から作った部品の絵（Parts/s2_*）を、位置から 1m＝64ドットで貼る。
"""
import os, math
import numpy as np
import pcl_lib as L
import car_lib as C
import car_paint as P

R = C.R


HARD = [False]


def bands(x, edges, values, widths, bay):
    """x（画素ごとの連続の値）を、段の値にする。edges は昇順の境目、values は len(edges)+1。境目の幅 widths の中は Bayer で混ぜる（0 ならくっきり）。"""
    out = np.full(x.shape, values[0], dtype=np.float32)
    for i, e in enumerate(edges):
        w = 0 if HARD[0] else widths[i]
        if w <= 0:
            up = x >= e
        else:
            up = np.clip((x - (e - w / 2)) / w, 0, 1) > bay
        out = np.where(up, values[i + 1], out)
    return out


def seam_dither(val, cov):
    """段の境目だけを、2ドットの幅の市松模様で混ぜる（ドット絵の境目）。val：段の値（境目はくっきり）。"""
    H, W = val.shape
    chk = ((np.arange(H)[:, None] + np.arange(W)[None, :]) % 2 == 0)
    out = val.copy()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        nb = np.roll(np.roll(val, dy, 0), dx, 1); nbc = np.roll(np.roll(cov, dy, 0), dx, 1)
        diff = cov & nbc & (np.abs(nb - val) > 1e-4)
        out = np.where(diff & chk & (nb > val), nb, out)
        out = np.where(diff & ~chk & (nb < val), nb, out)
    return out


def blur_normals(nrm, cov, it=3):
    """焼いた法線を、島の中で少しならす（細かい揺れで、段の境目がぎざぎざの点にならないように）。"""
    n = np.where(cov[..., None], nrm, 0.0); c = cov.astype(np.float32)
    for _ in range(it):
        acc = n.copy(); w = c.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(np.roll(n, dy, 0), dx, 1); w += np.roll(np.roll(c, dy, 0), dx, 1)
        n = np.where(cov[..., None], acc / np.maximum(w, 1e-6)[..., None], 0.0)
    return n / np.maximum(1e-6, np.linalg.norm(n, axis=2, keepdims=True))


def tile_sample(img, a, b):
    """img（下の行から）を、座標 a・b（ドット）で並べて取る。"""
    th, tw = img.shape[:2]
    return img[np.mod(np.floor(b).astype(int), th), np.mod(np.floor(a).astype(int), tw)]


def planar(pos, nrm):
    """面の向きのいちばん大きい軸で、平面の座標（ドット）を選ぶ（横向き→(y,z)、前後向き→(x,z)、上下向き→(x,y)）。"""
    ax = np.argmax(np.abs(nrm), axis=2)
    a = np.where(ax == 0, pos[..., 1], pos[..., 0]) * 64.0
    b = np.where(ax == 2, pos[..., 1], pos[..., 2]) * 64.0
    return a, b


def env_color(G, nrm):
    """★まわりの景色の色（面の向きで決める。太陽の向きは使わない）：上＝空の青、前を向く面＝暖かいかすみ、後ろ＝冷たい空、横＝うすい灰青。"""
    nx, ny, nz = nrm[..., 0], nrm[..., 1], nrm[..., 2]
    up = np.clip(nz, 0, 1)[..., None]; fw = np.clip(ny, 0, 1)[..., None]; bw = np.clip(-ny, 0, 1)[..., None]; sd = np.clip(np.abs(nx), 0, 1)[..., None]
    w = up * 1.2 + fw + bw + sd * 0.8 + 1e-4
    c = (up * 1.2 * L.hexcol(G["env_up"]) + fw * L.hexcol(G["env_front"]) + bw * L.hexcol(G["env_back"]) + sd * 0.8 * L.hexcol(G["env_side"])) / w
    return c


def gloss_color(col, q, sky, white, deep):
    """塗装の色 col に、明るさ q（1＝塗装の色）を当てる。明るい所はまわりの景色の色（sky：画素ごと）へ、いちばん明るい所は白へ。暗い所は少し青く。"""
    col = np.asarray(col, dtype=np.float32); q = q[..., None]
    lite = col + (np.asarray(sky) - col) * np.clip((q - 1.0) * 2.2, 0, 1)
    lite = np.where(q >= 1.42, lite + (np.asarray(white) - lite) * 0.6, lite)
    dark = col * q * (1.0 + (1.0 - np.clip(q, 0, 1)) * (np.asarray(deep) - 1.0) * 1.6)
    return np.where(q < 1.0, dark, lite)


def compose_gloss(S, A, paint_hex, parts_dir, stage_prefix, load):
    G = S["gloss"]
    cov = A["cov"]; role = A["role"]; pos = A["pos"]; nrm = A["nrm"]; obj = A["obj"]
    H, W = cov.shape
    bay = L.bayer(H, W)
    yy, xx = np.mgrid[0:H, 0:W]
    x, y, z = pos[..., 0], pos[..., 1], pos[..., 2]
    nrm = blur_normals(nrm, cov, G.get("nrm_blur", 3))
    nx, ny, nz = nrm[..., 0], nrm[..., 1], nrm[..., 2]
    HARD[0] = G.get("hard_bands", True)   # ★段はくっきり切り、境目の2ドットだけ市松模様で混ぜる
    paint = L.hexcol(paint_hex)
    ao = A["ao"]
    # ★焼いた AO のノイズ（Cycles の標本の数による）を、島の中で少しならす（段の境目が細かい点にならないように）
    _a = np.where(cov, ao, 0.0); _c = cov.astype(np.float32)
    for _ in range(G.get("ao_blur", 3)):
        acc = _a.copy(); w = _c.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            acc += np.roll(np.roll(_a, dy, 0), dx, 1); w += np.roll(np.roll(_c, dy, 0), dx, 1)
        _a = np.where(cov, acc / np.maximum(w, 1e-6), 0.0)
    ao = _a
    aoT = (1.0 - S.get("sh_ao", 0.6)) + S.get("sh_ao", 0.6) * ao ** 1.4
    aoQ = bands(aoT, [0.55, 0.68, 0.80, 0.91], [0.50, 0.62, 0.75, 0.87, 1.0], [0.05, 0.05, 0.05, 0.04], bay)   # すき間の暗さも段に
    convex = np.clip((A["pointy"] - 0.53) * 8.0, 0, 1) * np.clip((A["edge"] - 0.02) * 10.0, 0, 1)   # ★はっきり出っ張った角だけ（細かい点にならないように）
    out = np.zeros((H, W, 3), dtype=np.float32)
    f = C.Shape(S).f
    ysl = np.linspace(S["y_rear"], S["y_front"], 400)
    zb = np.interp(y, ysl, [f["bottom"](v) for v in ysl]); zbelt = np.interp(y, ysl, [f["belt"](v) for v in ysl])
    body = obj <= 2   # 車体とミラー
    # ---------------- 1) 塗装のつや（帯の映り込み）
    pm = cov & (role == R["Paint"])
    ze = z + G["bend"] * nz                         # 帯を、面の上下の向きで曲げる
    dtop = zbelt - ze; dbot = ze - zb
    hz = G["horizon"] * (zbelt - zb)               # 地平線の高さ（下の縁から）
    # ★地平線に、遠くの建物と木の並び（スカイライン）が映る：長さの向きに 4〜11ドットの区切りで、地平線の高さを 0〜3ドット上げる（位置で決まる。左右は同じ）
    seg_id = np.floor((y + 3.0) * 64.0 / 7.0).astype(np.int64)
    sk = P.hash01(seg_id, np.zeros_like(seg_id), 21)
    sky_h = np.where(sk > 0.55, np.floor((sk - 0.55) / 0.45 * 4.0) / 64.0, 0.0)
    hz = hz + sky_h
    # 横の面：上から（dtop が小さいほど上）
    # 細い線（肩の折れ目・その下の暗い1ドット・下の縁の線）は、あとでくっきり重ねる（境目の市松模様を掛けない）
    Eu = bands(dtop, [G["crease"][1] + 1.0 / 64] + G["mid_edges"], [G["sky_band"]] + G["mid_vals"], [0] + [0.04] * len(G["mid_edges"]), bay)
    crease_m = (dtop >= G["crease"][0]) & (dtop < G["crease"][1])
    under_m = (dtop >= G["crease"][1]) & (dtop < G["crease"][1] + 1.0 / 64)
    Ed = bands(dbot - hz, G["ground_edges"], G["ground_vals"], G["ground_w"], bay)
    Eside = np.where(dbot - hz > 0.0, Eu, np.minimum(Ed, 1.0))
    Eside = np.where(dbot < G["bot_line"][0], G["under"], Eside)
    botl_m = (dbot >= G["bot_line"][0]) & (dbot < G["bot_line"][1])
    # 上の面：法線が上を向くほど明るい空。端へ段で暗く
    Etop = bands(nz, G["top_edges"], G["top_vals"], [0.03] * len(G["top_edges"]), bay)
    # ★上の面の、左右と前後の傾きによる帯（ボンネットの中央の盛り上がり、屋根の前後の丸み）：中央の稜線は明るく、左右へ倒れると一段暗い。前へ倒れる面は暗く、後ろへ倒れる面は明るい
    Etop = Etop + bands(ny, [-0.25, 0.22], [0.07, 0.0, -0.09], [0.04, 0.04], bay)
    Etop = Etop + bands(np.abs(nx), G.get("top_lat_edges", [0.12, 0.26]), G.get("top_lat_vals", [0.07, 0.0, -0.06]), [0, 0], bay)   # ★屋根の丸みとボンネットの縁：左右へ倒れるほど一段暗い（小さい傾きは使わない。細かい揺れで点になったため）
    top = nz > G["top_nz"]
    E = np.where(top, Etop, Eside)
    if HARD[0]:
        E = seam_dither(np.where(pm, E, 0.0), pm)
        aoQ = seam_dither(aoQ, cov)
    side_m = ~top
    E = np.where(side_m & crease_m, G["crease_v"], E)
    E = np.where(side_m & under_m, G["under_crease"], E)
    E = np.where(side_m & botl_m, G["bot_v"], E)
    # 面の折れ目（プレスの線）：明るい線と暗い線の組（★下のプレスの線、ボンネットの左右の折れ目）
    for bl in G.get("press", []):
        if "z" in bl:
            d = (z - bl["z"]) * 64.0
            m1 = pm & (np.abs(nx) > 0.5) & (y <= bl["y"][0]) & (y >= bl["y"][1])
        else:
            d = (np.abs(x) - bl["x"]) * 64.0 * (1 if bl.get("out", True) else -1)
            m1 = pm & (nz > 0.5) & (y <= bl["y"][0]) & (y >= bl["y"][1])
        E = np.where(m1 & (d >= 0) & (d < 1), E * bl.get("hi", 1.2), E)
        E = np.where(m1 & (d >= -1) & (d < 0), E * bl.get("lo", 0.78), E)
    sP = E * aoQ + G.get("edge", 0.18) * convex
    # 細かい明暗の点（つやの中の粒）と、ゆっくり変わるむら
    k = 1.0 + 0.025 * np.sin(x * 9.0 + y * 3.1) * np.sin(y * 5.3 - z * 7.0) + G.get("grain", 0.03) * (P.hash01(xx, yy, 3) * 2 - 1)
    fl = P.hash01(xx, yy, 7)
    k = np.where(fl < G.get("flake", 0.035), k * (1 + G.get("flake_amp", 0.12)), np.where(fl > 1.0 - G.get("flake", 0.035), k * (1 - G.get("flake_amp", 0.12)), k))
    stage_bands = None
    cP = gloss_color(paint, sP * k, env_color(G, nrm), L.hexcol(G["white"]), G["deep"])
    gm = np.clip((0.72 - sP * k) / 0.2, 0, 1)[..., None] * G.get("ground_mix", 0.18)   # いちばん暗い帯は、地面の色を少し混ぜる
    cP = cP * (1 - gm) + L.hexcol(G["env_ground"]) * (paint.mean() * 0.6 + 0.2) * gm
    # ★地平線の下の暗い帯に、遠くの物（れんがの建物・灰色の建物・木）の色を、区切りごとに少し混ぜる（映り込み。位置で決まる）
    kind = np.floor(P.hash01(seg_id, np.ones_like(seg_id), 23) * len(G["skyline_cols"])).astype(int)
    kcol = np.array([L.hexcol(c) for c in G["skyline_cols"]], dtype=np.float32)[np.clip(kind, 0, len(G["skyline_cols"]) - 1)]
    kcol_all = kcol
    refl_m = (~top) & (dbot - hz < 0.0) & (dbot >= G["bot_line"][1])
    mixk = np.where(refl_m, G.get("skyline_mix", 0.28), 0.0)[..., None]
    cP = cP * (1 - mixk) + kcol * (cP.mean(axis=2, keepdims=True) / np.maximum(1e-3, kcol.mean(axis=1)[..., None] if kcol.ndim == 2 else kcol.mean(axis=2, keepdims=True))) * mixk
    # 中くらいの帯の下のほう（地平線の上）は、夕方のかすみの暖かい色を少し
    warm = (~top) & (dbot - hz >= 0.0) & (dbot - hz < 0.06)
    cP = np.where(warm[..., None], cP * 0.92 + L.hexcol(G["env_front"]) * cP.mean(axis=2, keepdims=True) * 0.08 / 0.8, cP)
    out[pm] = cP[pm]
    # ---------------- 1b) ほかの役割の元の色（あとで部品の絵が上に重なる）。めっきは上を向くほど明るい段
    base = {"Light": "#2A2E34", "Chrome": "#B4BAC0", "Rim": "#B8BEC6", "Brake": "#84888C", "Wheel": "#2A2B2E"}
    for rn, hx in base.items():
        m = cov & (role == R[rn])
        if not m.any():
            continue
        c = L.hexcol(hx) * aoQ[..., None]
        if rn == "Chrome":
            cb = bands(nz, [-0.3, 0.3, 0.75], [0.55, 0.85, 1.12, 1.3], [0.1, 0.1, 0.08], bay)
            c = np.minimum(1.0, L.hexcol(hx) * cb[..., None] * aoQ[..., None] + 0.12 * convex[..., None])
        out[m] = c[m]
    # ---------------- 2) 黒い樹脂（Trim・Bumper・Under）：ざらつきの絵、明るい縁、上を向く面は少し明るい
    resin = load("s2_resin")[..., :3]
    pa, pb = planar(pos, nrm)
    rt = tile_sample(resin, pa, pb)
    for rn, base_k in (("Trim", 1.0), ("Bumper", 1.0), ("Under", 0.55)):
        m = cov & (role == R[rn])
        if not m.any():
            continue
        c = rt * base_k * (0.55 + 0.45 * aoQ[..., None]) + (0.10 * convex + 0.05 * np.clip(nz, 0, 1) * (aoQ > 0.8))[..., None]
        # ★黒い樹脂にも映り込み：上を向く面は空の青、前を向く面は暖かいかすみを、うすく（段）
        up_ = bands(nz, [0.45, 0.8], [0.0, 0.10, 0.18], [0, 0], bay)[..., None]
        c = c + (env_color(G, nrm) * 0.42 - c) * up_
        c = np.where((z < 0.24)[..., None] & (nz < 0.3)[..., None], c * 0.85 + L.hexcol("#4A3E34") * 0.15, c)   # 下のほうは土の色が少し
        out[m] = c[m]
    # 網目（グリルと開口の奥）
    mesh = load("s2_mesh")[..., :3]
    for mr in S.get("mesh_regions", []):
        for sx in ((1, -1) if mr.get("mirror", True) and abs(mr["x"]) > 1e-6 else (1,)):
            cx = sx * mr["x"]
            m = cov & (role == R["Bumper"]) & (np.abs(x - cx) <= mr["hw"]) & (np.abs(z - mr["z"]) <= mr["hh"]) & ((nrm @ np.array(mr["n"], dtype=np.float32)) > 0.6)
            m &= ((y - mr["face"]) * mr["n"][1] < -0.012)   # 面より奥だけ（へこみの中）
            mt = tile_sample(mesh, x * 64.0, z * 64.0)
            c = mt * (0.5 + 0.5 * aoQ[..., None])
            out[m] = c[m]
    # ---------------- 3) ガラス：不透明の暗いガラス。上から下へ、段で明るくなる映り込み、斜めの明るい線、縁の暗い1ドット
    g = cov & (role == R["Glass"])
    if g.any():
        side = np.abs(nx) > 0.5
        wtop = np.interp(y, ysl, [f["wintop"](v) for v in ysl])
        hgt = np.where(side, np.clip((z - zbelt) / np.maximum(0.05, wtop - zbelt), 0, 1), np.clip((z - zbelt) / 0.42, 0, 1))
        refl = bands(1.0 - hgt, G.get("glass_edges", [0.30, 0.55, 0.78]), G.get("glass_vals", [0.0, 0.12, 0.24, 0.38]), [0.06, 0.06, 0.05, 0.05, 0.05][:len(G.get("glass_edges", [0, 0, 0]))], bay)
        if HARD[0]:
            refl = seam_dither(np.where(g, refl, 0.0), g)
        gt = tile_sample(load("mat_glass")[..., :3], np.where(side, y, x) * 64.0, z * 64.0 * np.where(side, 1.0, 1.6))
        base = L.hexcol(G["glass"]) * 0.75 + gt * 0.25
        haze = L.hexcol(G["glass_haze"]) * 0.6 + env_color(G, nrm) * 0.4 * 0.75   # 映り込みの色も、面の向きで少し変える
        gl = base + (haze - base) * refl[..., None]
        # ★横の窓の下のほうに、遠くの建物と木の並び（スカイライン）の暗い映り込み
        sl = side & (hgt < 0.16 + sky_h * 3.0)
        gk = kcol_all * (gl.mean(axis=2, keepdims=True) / np.maximum(1e-3, kcol_all.mean(axis=2, keepdims=True)))   # 映り込む物の色（明るさは窓に合わせる）
        gl = np.where(sl[..., None], (gl * 0.55 + gk * 0.45) * 0.78, gl)
        # 前後の窓：上のほうに、空の明るい帯（2段）
        fr = (~side) & (hgt > 0.72)
        gl = np.where(fr[..., None], gl + (env_color(G, nrm) * 0.85 - gl) * np.where(hgt > 0.86, 0.30, 0.18)[..., None], gl)
        u_ = np.where(side, y, x) * 64.0; v_ = z * 64.0
        diag = np.mod(np.floor(u_ * np.where(side, 1.0, 0.8) - v_ * 1.3), G.get("glass_period", 46))
        gl = np.where(((diag >= 0) & (diag < 2))[..., None], gl + (L.hexcol("#AFC4D8") - gl) * 0.55, gl)
        gl = np.where(((diag >= 6) & (diag < 7))[..., None], gl + (L.hexcol("#AFC4D8") - gl) * 0.35, gl)
        ed = L.edge_distance(g, 2)
        gl = np.where((ed == 0)[..., None], gl * 0.55, gl)
        out[g] = gl[g]
    stage_bands = out.copy()
    # 途中の絵（2）：部品の絵（Codex の黒い樹脂・網目）を入れない、平らな元の色にしておく
    for rn, hx in (("Trim", "#26282C"), ("Bumper", "#2A2C30"), ("Under", "#141517")):
        m = cov & (role == R[rn])
        stage_bands[m] = (L.hexcol(hx) * aoQ[..., None])[m]
    # ---------------- 4) 部品の絵（Codex の原案の部品）
    def decal(name, center, u, v, n, roles=None, mirror=True, depth=0.12, extra=None):
        img = load(name)
        cnt = 0
        for sx in ((1, -1) if mirror and abs(center[0]) > 1e-6 else (1,)):
            c = (sx * center[0], center[1], center[2])
            uu = np.array(u, dtype=np.float32); vv = np.array(v, dtype=np.float32); nn = np.array(n, dtype=np.float32)
            if sx < 0:
                uu = uu * np.array([-1, 1, 1]); vv = vv * np.array([-1, 1, 1]); nn = nn * np.array([-1, 1, 1])
            cnt += P.decal(out, A, img, c, uu, vv, nn, roles, "over", depth, mask_extra=extra)
        return cnt
    for d in S.get("gloss_decals", []):
        ex = None
        if d.get("obj") is not None:
            ex = (obj == d["obj"])
        decal(d["img"], d["c"], d["u"], d["v"], d["n"], d.get("roles"), d.get("mirror", True), d.get("depth", 0.12), ex)
    # ナンバー（前：開口の奥から出た板。後ろ：へこみの奥の台の上）
    for pl in S.get("plates", []):
        m = cov & (role == R["Bumper"]) & (np.abs(x) <= pl["hw"]) & (np.abs(z - pl["z"]) <= pl["hh"]) & ((nrm @ np.array(pl["n"], dtype=np.float32)) > 0.7) & ((y - pl["face"]) * pl["n"][1] < -0.01)
        if m.any():
            face = (y[m] * pl["n"][1]).max() * pl["n"][1]
            decal("ca_plate", (0.0, face, pl["z"]), (pl["n"][1] * -1, 0, 0), (0, 0, 1), pl["n"], ["Bumper"], False, 0.006)
    # ---------------- 5) 灯り（形で足した物）：レンズ、横の開口の灯り、尾灯の光る線、後ろの中央の赤い灯り
    lm = cov & (role == R["Light"]) & body
    for ln in S.get("lenses", []):
        for sx in (1, -1):
            cx = sx * ln["c"][0]
            d2 = np.sqrt((x - cx) ** 2 + (z - ln["c"][2]) ** 2)
            m = lm & (d2 <= ln["r"] + 0.004) & ((nrm @ np.array(ln["n"], dtype=np.float32)) > 0.3) & (np.abs(y - ln["c"][1]) < 0.15)
            ring = d2 > ln["r"] - 1.2 / 64
            c = np.where(ring[..., None], L.hexcol(ln.get("ring", "#7E8A96")), L.hexcol(ln["color"]))
            c = np.where(((d2 < ln["r"] * 0.45) & ~ring)[..., None], np.minimum(1.0, L.hexcol(ln["color"]) * 1.08 + 0.04), c)
            out[m] = c[m]
    for tl in S.get("light_lines", []):
        for sx in (1, -1):
            cx = sx * tl["x"]
            reg = lm & (np.abs(x - cx) <= tl["hw"]) & (np.abs(z - tl["z"]) <= tl["hh"]) & ((nrm @ np.array(tl["n"], dtype=np.float32)) > 0.6)
            if not reg.any():
                continue
            back = (y[reg] * tl["n"][1]).min() * tl["n"][1]       # 奥の面（いちばん奥）
            m = reg & ((y - back) * tl["n"][1] > 0.006)
            ln = np.where(P.hash01(xx, yy, 13) > 0.5, 1.0, 0.0)[..., None]
            c = L.hexcol(tl["color"]) * (1 - ln) + L.hexcol(tl["color2"]) * ln
            out[m] = c[m]
    for sp in S.get("spot_lights", []):
        m = lm & (np.abs(x - sp["c"][0]) <= sp["hw"]) & (np.abs(z - sp["c"][2]) <= sp["hh"]) & (np.abs(y - sp["c"][1]) < 0.06)
        top_ = z > sp["c"][2] + sp["hh"] * 0.3
        c = np.where(top_[..., None], L.hexcol(sp["hi"]), L.hexcol(sp["color"]))
        out[m] = c[m]
    # ---------------- 6) 車輪：ホイールの金属（スポークの明るい面と暗い面、奥の筒）、ハブ、タイヤの側面の細い線、接地面の溝
    wh = cov & (obj == 3)
    metal = load("s2_metal")[..., :3]; side_s = load("s2_sidewall")[..., :3]; tread = load(S["wheel"]["tread"])[..., :3]
    Wd = S["wheel"]
    for (ya, rr) in S["axles"]:
        hw = f["hw"](ya) + C.Shape(S).flare(ya)
        for sx in (1, -1):
            wx = sx * (hw - Wd["inset"] - Wd["width"] / 2)
            sel = wh & (np.abs(y - ya) < Wd["r"] + 0.02) & (np.abs(x - wx) < Wd["width"] / 2 + 0.03)
            if not sel.any():
                continue
            dy = y - ya; dz = z - Wd["r"]; rad = np.sqrt(dy ** 2 + dz ** 2); ang = np.arctan2(dz, dy)
            outward = nx * sx
            # 金属（Rim）
            rim = sel & (role == R["Rim"])
            mt = tile_sample(metal, dy * 64.0, dz * 64.0)
            facef = np.where(outward > 0.7, 1.0, np.where(outward > 0.3, 0.80, 0.52))               # 外を向く面は明るく、スポークの横は暗く
            barrel = (np.abs(rad - (Wd["rim_r"] - Wd.get("barrel_in", 0.014))) < 0.01) & (np.abs(outward) < 0.5)
            facef = np.where(barrel, 0.36, facef)
            lip = (rad > Wd["rim_r"] - 0.006) & (outward > 0.3)
            c = mt * facef[..., None] * (0.55 + 0.45 * aoQ[..., None])
            c = np.where(lip[..., None], np.minimum(1.0, mt * 1.18 + 0.05), c)
            out[rim] = c[rim]
            # タイヤ（Wheel）：側面に細い線の帯、接地面に溝
            tyre = sel & (role == R["Wheel"])
            sw = tyre & (np.abs(outward) > 0.5)
            rr_ = np.clip((rad - Wd["rim_r"]) / (Wd["r"] - Wd["rim_r"]) * side_s.shape[0], 0, side_s.shape[0] - 1)
            c = tile_sample(side_s, ang * rad * 64.0, rr_) * (0.7 + 0.3 * aoQ[..., None])
            dust = (rad > Wd["r"] - 1.6 / 64)   # ★タイヤの外の縁に、うすい土ぼこり（1ドット）
            c = np.where(dust[..., None], c * 0.7 + L.hexcol("#5A4C40") * 0.3, c)
            out[sw] = c[sw]
            tr = tyre & (np.abs(outward) <= 0.5)
            th_, tw_ = tread.shape[:2]
            vv = np.mod(np.floor(ang * Wd["r"] * 64.0).astype(int), th_)
            uu = np.clip(np.floor((np.abs(x - wx) + Wd["width"] / 2) / Wd["width"] * tw_).astype(int), 0, tw_ - 1)
            c = tread[vv, uu] * (0.75 + 0.25 * aoQ[..., None])
            out[tr] = c[tr]
            # ハブのふた（Codex の絵）
            P.decal(out, A, load("s2_hub"), (wx + sx * (Wd["width"] / 2 + 0.002), ya, Wd["r"]), np.array((0, sx, 0), dtype=np.float32), np.array((0, 0, 1), dtype=np.float32), np.array((sx, 0, 0), dtype=np.float32), ["Rim"], "over", 0.05, mask_extra=sel)
            # ブレーキ（回らない別の物）：円盤（Codex の絵）と、色の付いた部品（Codex の絵。部品の傾きに合わせる）
            bsel = cov & (obj == 4) & (np.abs(y - ya) < Wd["r"]) & (np.abs(x - wx) < Wd["width"])
            disc = bsel & (role == R["Brake"])
            dfc = disc & (np.abs(nx) > 0.5)
            P.decal(out, A, load("s2_disc"), (wx, ya, Wd["r"]), np.array((0, sx, 0), dtype=np.float32), np.array((0, 0, 1), dtype=np.float32), np.array((sx, 0, 0), dtype=np.float32), ["Brake"], "over", 0.2, mask_extra=dfc)
            de = disc & ~dfc
            out[de] = (L.hexcol("#5A5E62") * (0.6 + 0.4 * aoQ[..., None]))[de]
            B = S["brake"]; a = math.radians(B.get("caliper_deg", 35.0)); cr = B["disc_r"] - B["cal_h"] * 0.25
            cc = (wx + sx * (B["disc_x"] + B.get("cal_dx", 0.012) - Wd["width"] * 0 ), ya - math.sin(a) * cr, Wd["r"] + math.cos(a) * cr)
            cal = bsel & (role == R["Light"])
            u_c = np.array((0, math.cos(a) * sx, math.sin(a) * sx * 0 + math.sin(a)), dtype=np.float32)
            u_c = np.array((0, math.cos(a), math.sin(a)), dtype=np.float32) * (1 if sx > 0 else -1)
            v_c = np.array((0, -math.sin(a), math.cos(a)), dtype=np.float32)
            out[cal] = (L.hexcol("#A82A24") * (0.55 + 0.45 * aoQ[..., None]))[cal]
            P.decal(out, A, load("s2_caliper"), cc, u_c * -1, v_c, np.array((sx, 0, 0), dtype=np.float32), ["Light"], "over", 0.2, mask_extra=cal)
    # ---------------- 7) 線：合わせ目（暗い線と、その横の明るい線）、ドアの取っ手の影
    for sm in S.get("seams", []):
        path, ndir = sm[0], sm[1]
        Pp = np.array(path); nd = np.array(ndir)
        seg_mask = np.zeros(cov.shape, dtype=bool); hi_mask = np.zeros(cov.shape, dtype=bool)
        for i in range(len(Pp) - 1):
            a_, b_ = Pp[i], Pp[i + 1]
            ab = b_ - a_; L2 = float(ab @ ab)
            if L2 < 1e-8:
                continue
            t = np.clip(((pos - a_) @ ab) / L2, 0, 1)
            near = a_ + t[..., None] * ab
            d = pos - near
            d -= (d @ nd)[..., None] * nd
            dist = np.linalg.norm(d, axis=2)
            seg_mask |= dist < 0.55 / 64.0
            hi_mask |= (dist >= 0.55 / 64.0) & (dist < 1.6 / 64.0) & ((d @ np.cross(ab / math.sqrt(L2), nd)) > 0)
        on = cov & np.isin(role, [R["Paint"], R["Under"]]) & ((nrm @ nd) > 0.3)
        out[seg_mask & on] *= 0.45
        out[hi_mask & on & ~seg_mask] = np.minimum(1.0, out[hi_mask & on & ~seg_mask] * 1.15 + 0.03)
    for hd in S.get("handle_shadows", []):
        for sx in (1, -1):
            m = pm & (nx * sx > 0.5) & (np.abs(y - hd["y"]) <= hd["hw"]) & (z < hd["z"] - hd["hh"]) & (z >= hd["z"] - hd["hh"] - 2.0 / 64)
            out[m] *= 0.62
    # ---------------- 8) うすい汚れ（控えめ）：下まわりと、車輪のうしろ
    dirt_amt = np.clip((S.get("dirt_z", 0.40) - z) / 0.24, 0, 1) * S.get("dirt", 0.4)
    for (ya, rr) in S["axles"]:
        behind = np.clip(1.0 - np.abs(y - (ya - rr - 0.12)) / 0.26, 0, 1) * np.clip((0.55 - z) / 0.3, 0, 1)
        dirt_amt = np.maximum(dirt_amt, behind * 0.5)
    dirt_amt *= 0.6 + 0.4 * (P.noise2(y * 3, z * 9, 5) * 0.5 + 0.5)
    speck = P.hash01(xx, yy, 11) < dirt_amt * 0.5
    dm = cov & speck & body & np.isin(role, [R["Paint"], R["Bumper"], R["Trim"]]) & (nz < 0.6)
    out[dm] = out[dm] * 0.55 + L.hexcol("#6E604E") * 0.45
    stages = None
    if stage_prefix:
        n_img = np.clip(nrm * 0.5 + 0.5, 0, 1)
        stages = (n_img, stage_bands, out.copy())
    return out, stages
