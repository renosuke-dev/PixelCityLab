# -*- coding: utf-8 -*-
"""
2026-12-17 Phase 2 自動販売機（軽い形＋ラッピング）：Codex の平らな絵を、軽い形（Unity の Sample4VendingLite が作るメッシュ）に貼る1枚の絵にする
（指示：Docs/指示_Phase2_自動販売機_ccの形とCodexのラッピング_20261217.md）。
割り付け（どの面が、絵のどこか）は vending_lite_layout.json の1つだけ。形の側（C#）と、このスクリプトが、同じ物を読む。

  1. ラッピング（--wrap）：濃い灰色の地の上の、大きい長方形＝4つの側面の帯（左 50・前 69・右 50・後ろ 69 ドット）、小さい長方形＝上の面。
     帯は、横の縮尺で縦も貼る（縦が足りない分は、いちばん下の行の色を足す）。縦の角の丸み（斜めの面 3ドット）の列は、帯の角の前後 2.1ドットずつを当てる
  2. 窓の中と小さい部品（--parts）：黄緑の地の上の、大きい長方形＝窓の中、右の6つ＝お札の入口・硬貨の入口・返却口・横長のボタン・丸いボタン・ふた。
     缶とボトルは、1本ずつ見つけて、決めた大きさ（ITEM）のドットに直す。小さい部品も、部品ごとに、決めた大きさに直す
  3. 1ドットを、絵の 8×8 の点の多数決で、色の組に分ける（GROUPS）。色は、その組の点だけの平均
  4. 色：AIの形と同じ作り（ai_pixel_vending.band_colors：組ごとにならす → 明暗 ×0.7 → 段。段の幅の下限 0.025）
柄違いを作るとき：--wrap の絵と --name だけを替える（形・窓・部品は、そのまま）。波でない柄は、WRAP_COLORS（柄の色の組）を、その柄の色に替える。

使い方（PixelCityLab のフォルダから）：
  blender --background --factory-startup --python Pipeline/blender/vending_lite_wrap.py -- --stage LITE --glb none \
    --wrap <ラッピングの絵> --parts <窓の中と部品の絵> --tex <書き出す PNG> --report <JSON>
"""
import os, sys, math, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
import ai_pixel_vending as V          # --stage LITE なので、AIの形の処理は動かない（関数だけ使う）
T3 = V.T3; AP = V.AP; L = V.L; A = V.A
R = V.R; R.clear(); R["script"] = "vending_lite_wrap.py"
LAY = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "vending_lite_layout.json"), encoding="utf-8"))
W, H, PAD = LAY["width"], LAY["height"], LAY["pad"]
RECT = {r["name"]: (r["x"], r["y"], r["w"], r["h"]) for r in LAY["rects"]}
SS = 8
hx = lambda s: np.array([int(s[i:i + 2], 16) for i in (1, 3, 5)], dtype=np.float32) / 255

# 色の組（段の数の上限 k・ならす回数は、AIの形と同じ）。init：絵の点を分けるときの、代表の色
G = [("塗装（白）", 5, 2, "#F0F0F0"), ("塗装（青）", 8, 2, "#006FCC"), ("塗装（水色）", 5, 2, "#75DFEA"), ("塗装（上の面の、うすい水色）", 4, 2, "#CDEEF5"),
     ("黒い樹脂（枠・脚・口）", 5, 2, "#505052"), ("窓の中の面", 4, 2, "#A2A4AE"), ("棚の板とふた", 3, 1, "#CFCED5"), ("窓の上の明るい帯", 1, 1, "#FFFFFF"),
     ("缶・ボトル（赤）", 4, 1, "#D84236"), ("缶・ボトル（橙）", 4, 1, "#E28228"), ("缶・ボトル（緑）", 4, 1, "#42A44F"), ("缶・ボトル（青）", 4, 1, "#3C6EC6"),
     ("棚の暗いボタン", 2, 1, "#4E4E50"), ("金属（ボタン・硬貨の入口）", 5, 1, "#CFCED5"), ("金属のくぼみ", 2, 1, "#9399A2"), ("黒い口（差し込み口・返却口・取り出し口の中）", 2, 1, "#000000"), ("取り出し口のふた", 3, 2, "#EFEFF1")]
WHITE, BLUE, CYAN, PALE, DARK, WALL, SHELF, LAMP, RED, ORANGE, GREEN, BBLUE, SBTN, METAL, METAL2, HOLE, LID = range(17)
INIT = np.array([hx(g[3]) for g in G])
V.GROUPS[:] = [dict(name=g[0], k=g[1], blur=g[2], slot="") for g in G]
WRAP_COLORS = (WHITE, BLUE, CYAN); TOP_COLORS = (WHITE, PALE)
# ★AIの形と同じ色にそろえる組（Codex の部品の絵の灰色は、AIの形より明るいため）。ほかの組は、Codex の絵の色のまま
FIXED = {DARK: hx("#303132"), SBTN: hx("#4C4D4E"), METAL: hx("#A6A8AD"), METAL2: hx("#82848B"), HOLE: hx("#1A1B1D")}
CUT = 3 / math.sqrt(2)                # 縦の角の丸み（斜めの面の幅 3ドット＝角から 2.12ドット。Sample4VendingLite と同じ）
BODY = (69, 50)                       # 幅・奥行き（ドット）
ITEM = dict(w=int(A.get("itemw", 6)), bottle=12, can=8)   # ★缶とボトルの大きさ（ドット）

role = np.full((H, W), -1, dtype=np.int32); col = np.zeros((H, W, 3), dtype=np.float32)


def load(path):
    a = AP.image_rgb(bpy.data.images.load(os.path.abspath(path)))
    return a[::-1]                    # 上の行から


def runs(m, gap=2, least=4):
    """True の続き（gap 以下の切れ目はつなぐ）。[(始め, 終わり)]"""
    i = np.where(m)[0]; out = []
    for k in i:
        if out and k - out[-1][1] <= gap:
            out[-1][1] = k
        else:
            out.append([k, k])
    return [(a, b + 1) for a, b in out if b + 1 - a >= least]


def nearest(px, ids):
    d = ((px[..., None, :] - INIT[list(ids)]) ** 2).sum(-1)
    return np.array(ids)[d.argmin(-1)]


def vote(img, xs, ys, ids, weight=None):
    """xs・ys：ドットごとの SS 点の、絵の上の位置（列 (w,SS)、行 (h,SS)。行は上から）。組の多数決と、その組の点の平均の色。"""
    h, w = len(ys), len(xs)
    yi = np.clip(ys.astype(int), 0, img.shape[0] - 1); xi = np.clip(xs.astype(int), 0, img.shape[1] - 1)
    px = img[yi.reshape(-1)][:, xi.reshape(-1)]; lab = nearest(px, ids)
    px = px.reshape(h, SS, w, SS, 3); lab = lab.reshape(h, SS, w, SS)
    cnt = np.stack([(lab == i).sum((1, 3)) * (weight or {}).get(i, 1.0) for i in ids], -1)
    r = np.array(ids)[cnt.argmax(-1)]
    s = lab == r[:, None, :, None]; c = (px * s[..., None]).sum((1, 3)) / np.maximum(s.sum((1, 3)), 1)[..., None]
    return r, c


def put(name, r, c, dx=0, dy=0):
    """上の行からの組と色を、割り付けの長方形（左下が原点）へ置く。dx, dy：左・下からのドット。"""
    x, y, w, h = RECT[name]; hh, ww = r.shape
    role[y + dy:y + dy + hh, x + dx:x + dx + ww] = r[::-1]; col[y + dy:y + dy + hh, x + dx:x + dx + ww] = c[::-1]


def fill(name, i, pad=PAD):
    x, y, w, h = RECT[name]; role[y - pad:y + h + pad, x - pad:x + w + pad] = i; col[y - pad:y + h + pad, x - pad:x + w + pad] = FIXED.get(i, INIT[i])


# ---------------------------------------------------------------- 1. ラッピング
def wrap():
    img = load(A["wrap"]); bg = img[:8, :8].reshape(-1, 3).mean(0); fg = np.abs(img - bg).max(-1) > 0.25
    ys = runs(fg.sum(1) > 60, 3, 40); boxes = []
    for a, b in ys:
        xs = runs(fg[a:b].mean(0) > 0.6, 3, 40); boxes.append((xs[0][0], a, xs[-1][1], b))
    boxes.sort(key=lambda q: -(q[2] - q[0]) * (q[3] - q[1])); belt, top = boxes[0], boxes[1]
    peri = 2 * (BODY[0] + BODY[1]); s = (belt[2] - belt[0] - 2) / peri; hd = RECT["WrapF"][3]
    R["wrap"] = {"image": os.path.basename(A["wrap"]), "belt_px": [int(v) for v in belt], "top_px": [int(v) for v in top], "px_per_dot": round(s, 3),
                 "belt_height_dots": round((belt[3] - belt[1]) / s, 1), "added_at_bottom_dots": round(hd - (belt[3] - belt[1]) / s, 1)}
    L.log("ラッピング：", R["wrap"])
    sub = (np.arange(SS) + 0.5) / SS
    need = int(math.ceil((hd + PAD + 1) * s)) - (belt[3] - 3 - belt[1])      # 足りない下の行は、下の端でいちばん多い色で足す
    last = nearest(img[belt[3] - 6, belt[0] + 3:belt[2] - 3], WRAP_COLORS); base = img[belt[3] - 6, belt[0] + 3:belt[2] - 3][last == np.bincount(last).argmax()]
    img = np.concatenate([img[:belt[3] - 3], np.tile(np.median(base, axis=0), (max(need, 0) + 4, img.shape[1], 1)), img[belt[3] - 3:]]) if need > 0 else img
    # 帯：左 0〜50、前 50〜119、右 119〜169、後ろ 169〜238（＝左の 0）
    rows = belt[1] + 1 + (np.arange(-PAD, hd + PAD)[:, None] + sub) * s; rows = np.maximum(rows, belt[1] + 2)
    start = dict(WrapL=0, WrapF=50, WrapR=119, WrapB=169)
    for n, st in start.items():
        w = RECT[n][2]; u = np.arange(-PAD, w + PAD)[:, None] + sub
        if n in ("WrapF", "WrapB"):   # 角の斜めの面（3ドット）に、帯の角の前後 CUT ずつを当てる
            lo = CUT - 3; hi = w - CUT
            u = np.where(u < lo, -CUT + (u - lo), np.where(u < CUT, -CUT + (u - lo) / 3 * 2 * CUT, np.where(u > hi + 3, w + CUT + (u - hi - 3), np.where(u > hi, hi + (u - hi) / 3 * 2 * CUT, u))))
        xs = belt[0] + 1 + np.mod(st + u, peri) * s
        put(n, *vote(img, xs, rows, WRAP_COLORS), dx=-PAD, dy=-PAD)
    # 上の面（--top があれば、その絵の大きい長方形を使う。長方形の中央から、上の面の縦横の比で切り取る）
    x, y, w, h = RECT["WrapT"]; e = 3
    if A.get("top"):
        img = load(A["top"]); bg = img[:8, :8].reshape(-1, 3).mean(0); fg = np.abs(img - bg).max(-1) > 0.25; b_ = runs(fg.mean(1) > 0.3, 3, 40)[0]; a_ = runs(fg[b_[0]:b_[1]].mean(0) > 0.6, 3, 40)[0]; top = [a_[0], b_[0], a_[1], b_[1]]
        R["top"] = {"image": os.path.basename(A["top"]), "px": [int(v) for v in top], "ratio_image": round((top[2] - top[0]) / (top[3] - top[1]), 3), "ratio_dots": round(w / h, 3)}
    tw, th = top[2] - top[0], top[3] - top[1]; k = min(tw / w, th / h); mx, my = (tw - k * w) / 2, (th - k * h) / 2; top = [top[0] + mx, top[1] + my, top[2] - mx, top[3] - my]
    xs = np.clip(top[0] + e + (np.arange(-PAD, w + PAD)[:, None] + sub) / w * (top[2] - top[0] - 2 * e), top[0] + e, top[2] - e - 1)
    yt = np.clip(top[1] + e + (np.arange(-PAD, h + PAD)[:, None] + sub) / h * (top[3] - top[1] - 2 * e), top[1] + e, top[3] - e - 1)
    r, c = vote(img, xs, yt, TOP_COLORS); put("WrapT", r, c, -PAD, -PAD)


def seams():
    """4つの角で、となり合う面の絵の、波の縁の高さの差（ドット）。形の上で接する列どうしを比べる。"""
    hd = RECT["WrapF"][3]
    def edges(name, u):
        x, y, w, h = RECT[name]; c = role[y:y + h, x + int(math.floor(u))]; d = np.where(np.diff(c) != 0)[0] + 1
        return [int(v) for v in d]
    lo, hiF, hiS = CUT - 3 + 1e-3, BODY[0] - CUT + 3 - 1e-3, BODY[1] - CUT - 1e-3
    pairs = [("左前の角（左｜前）", ("WrapL", hiS), ("WrapF", lo)), ("右前の角（前｜右）", ("WrapF", hiF), ("WrapR", CUT)), ("右後ろの角（右｜後ろ）", ("WrapR", hiS), ("WrapB", lo)), ("左後ろの角（後ろ｜左）", ("WrapB", hiF), ("WrapL", CUT))]
    R["seams"] = []
    for n, a, b in pairs:
        ea, eb = edges(*a), edges(*b); d = [abs(p - q) for p, q in zip(ea, eb)] if len(ea) == len(eb) else None
        R["seams"].append({"corner": n, "a": ea, "b": eb, "diff_dots": d})
    L.log("角のつなぎ目：", R["seams"])


# ---------------------------------------------------------------- 2. 窓の中と、小さい部品
def parts():
    img = load(A["parts"]); bg = np.median(img[:6].reshape(-1, 3), axis=0); fg = np.abs(img - bg).max(-1) > 0.22; sub = (np.arange(SS) + 0.5) / SS
    xr = runs(fg.mean(0) > 0.5, 3, 100)[0]; yr = runs(fg[:, xr[0]:xr[1]].mean(1) > 0.8, 3, 100)[0]
    # ---- 窓の中 ----
    x, y, w, h = RECT["Window"]; fill("Window", DARK); iw, ih = w - 6, h - 6
    win = np.full((ih, iw), WALL, dtype=np.int32); wc = np.tile(INIT[WALL], (ih, iw, 1))
    box = img[yr[0]:yr[1], xr[0]:xr[1]]; lab = nearest(box, (WALL, SHELF, LAMP, RED, ORANGE, GREEN, BBLUE, SBTN)); wc[:] = np.median(box[lab == WALL], axis=0)
    sat = np.isin(lab, (RED, ORANGE, GREEN, BBLUE)); hh, ww = lab.shape
    shelves = runs(np.isin(lab, (SHELF, SBTN)).mean(1) > 0.8, 3, 12); assert len(shelves) == 3, shelves
    cols = runs(sat.mean(0) > 0.10, 2, 30); assert len(cols) == 6, cols
    # ★ドットの格子へそろえる：棚の板は 3ドット、間隔は 17ドット。品物は 幅 ITEM.w、すき間は、残りを等しく分ける
    sh_top = [ih - 4 - 17 * (2 - i) for i in range(3)]      # 棚の板の上の端（窓の上から）
    pitch = 7; x0 = (iw - (pitch * 5 + ITEM["w"])) // 2; rec = []; items = []
    for i, (sa, sb) in enumerate(shelves):
        t = sh_top[i]; win[t:t + 3] = SHELF; wc[t:t + 3] = np.median(box[sa + 6:sb - 6][(lab == SHELF)[sa + 6:sb - 6]], axis=0)
        up = shelves[i - 1][1] if i else runs((lab == LAMP).mean(1) > 0.5, 3, 6)[0][1]
        for k, (ca, cb) in enumerate(cols):
            zone = lab[up + 2:sa, ca - 4:cb + 4]; body = np.isin(zone, (RED, ORANGE, GREEN, BBLUE, SHELF)); r = runs(body.sum(1) > 8, 4, 20)[-1]
            r0 = up + 2 + r[0]; can = (sa - r0) < 0.5 * (shelves[1][0] - shelves[0][0]); n = ITEM["can"] if can else ITEM["bottle"]
            main = int(np.bincount(zone[np.isin(zone, (RED, ORANGE, GREEN, BBLUE))]).argmax()); sel = lab[r0:sa, ca:cb]
            xs = (ca + (np.arange(ITEM["w"])[:, None] + sub) / ITEM["w"] * (cb - ca)).astype(int); ys = (r0 + (np.arange(n)[:, None] + sub) / n * (sa - r0)).astype(int)
            g = lab[ys.reshape(-1)][:, xs.reshape(-1)].reshape(n, SS, ITEM["w"], SS); cnt = np.stack([np.isin(g, q).sum((1, 3)) for q in ((WALL, LAMP, SBTN), (SHELF,), (main,))], -1).astype(float)
            items.append(dict(t=t, at=x0 + pitch * k, can=can, n=n, main=main, cnt=cnt + cnt[:, ::-1], cm=np.median(box[r0:sa, ca:cb][sel == main], axis=0), cc=np.median(box[r0:sa, ca:cb][sel == SHELF], axis=0)))
            b0 = x0 + pitch * k + (ITEM["w"] - 4) // 2; win[t + 1, b0:b0 + 4] = SBTN; rec.append([i, k, "缶" if can else "ボトル", G[main][0]])
    for can in (True, False):      # ★同じ種類は、全部の票を合わせて、左右対称の1つの形にする（1本ずつ決めると、肩の形が1ドットずつ違った）
        same = [q for q in items if q["can"] == can]; n = same[0]["n"]; c = sum(q["cnt"] for q in same); c[..., 1] *= 1.5; c[3:, :, 1] = 0; shp = c.argmax(-1)
        R.setdefault("item_shape", {})["缶" if can else "ボトル"] = ["".join(".=#"[v] for v in row) for row in shp]
        for q in same:
            sl = (slice(q["t"] - n, q["t"]), slice(q["at"], q["at"] + ITEM["w"])); win[sl] = np.where(shp == 0, WALL, np.where(shp == 1, SHELF, q["main"]))
            wc[sl] = np.where((shp == 0)[..., None], wc[sl], np.where((shp == 1)[..., None], q["cc"], q["cm"]))
    lt = [a for a in runs((lab == LAMP).mean(1) > 0.5, 3, 6)]
    if lt:
        win[1, 2:iw - 2] = LAMP; wc[1, 2:iw - 2] = INIT[LAMP]
    R["window"] = {"px": [int(v) for v in (*xr, *yr)], "px_per_dot": round((xr[1] - xr[0]) / iw, 2), "items": len(rec), "list": rec, "item_w": ITEM["w"], "gap": pitch - ITEM["w"], "margin": [x0, iw - x0 - pitch * 5 - ITEM["w"]]}
    put("Window", win, wc, 3, 3)
    # ---- 小さい部品（右の列。上から）----
    rx = xr[1] + 30; rows = runs(fg[:, rx:].any(1), 3, 20); assert len(rows) == 6, rows
    spec = [("Bill", DARK, (DARK, HOLE)), ("Coin", DARK, (DARK, METAL, METAL2, HOLE)), ("Return", DARK, (DARK, HOLE)), ("Plate", METAL, (METAL, METAL2)), ("Button", METAL, (METAL,)), ("Lid", LID, (LID,))]
    R["parts"] = []
    for (a, b), (n, base, ids) in zip(rows, spec):
        c = runs(fg[a:b, rx:].any(0), 3, 20)[0]; ca, cb = rx + c[0], rx + c[1]; w, h = RECT[n][2:]
        q = img[a:b, ca:cb].copy(); q[~fg[a:b, ca:cb]] = INIT[base]
        kx = (cb - ca) / w; hh = h if abs((b - a) / kx - h) < 1.2 else int(round((b - a) / kx)); d = (h - hh) // 2      # 比が合わない物（硬貨の入口）は、幅に合わせて、上下の余りを地の色に
        xs = (np.arange(w)[:, None] + sub) / w * (cb - ca); ys = (np.arange(hh)[:, None] + sub) / hh * (b - a)
        fill(n, base); rr, cc = vote(q, xs, ys, ids, {HOLE: 2.5})
        # ★丸いくぼみは、この細かさでは「＋」や「〃」の記号に見えたので、決まった形で置く：硬貨の入口の輪＝3×3 の明るい四角の中央に、少し暗い1ドット、横長のボタンのくぼみ＝横 2ドット
        if METAL2 in ids:
            ly, lx = np.where(nearest(q, ids) == METAL2); u, v = np.median(lx) / (cb - ca) * w, np.median(ly) / (b - a) * hh; rr = np.where(rr == METAL2, base, rr)
            if n == "Coin":
                i, j = int(round(v - 1.5)), int(round(u - 1.5)); i = max(i, 0); rr[i:i + 3, j - 1:j + 4] = DARK; rr[i:i + 3, j:j + 3] = METAL; rr[i + 1, j + 1] = METAL2
            else:
                rr[int(v), int(round(u - 1)):int(round(u - 1)) + 2] = METAL2
        put(n, rr, cc, 0, d)
        R["parts"].append({"name": n, "px": [int(ca), int(a), int(cb), int(b)], "ratio_image": round((cb - ca) / (b - a), 2), "ratio_dots": round(w / h, 2)})
    for n, i in (("LidEdge", LID), ("MetalEdge", METAL2), ("Leg", DARK), ("Dark", DARK), ("Cavity", HOLE)):
        fill(n, i)


def main():
    wrap(); seams(); parts()
    cov = role >= 0
    for i, c in FIXED.items():
        col[role == i] = c
    # ならすときの「近い点」：割り付けの長方形ごとに離す（となりの長方形の色を混ぜない）
    yy, xx = np.mgrid[0:H, 0:W]; pos = np.stack([xx / 64.0, yy / 64.0, np.zeros((H, W))], -1); nrm = np.zeros((H, W, 3)); nrm[..., 2] = 1
    for k, (x, y, w, h) in enumerate(RECT.values()):
        pos[y - PAD:y + h + PAD, x - PAD:x + w + PAD, 2] = k + 1
    tex, c2 = V.band_colors(col, role, cov, pos, nrm)
    out, _ = L.dilate_fill(tex, c2, steps=6); os.makedirs(os.path.dirname(os.path.abspath(A["tex"])), exist_ok=True)
    L.save_png(os.path.abspath(A["tex"]), out); R["texture"] = {"file": os.path.basename(A["tex"]), "size": [W, H]}
    L.write_json(os.path.abspath(A["report"]), R); L.log("色の数", R["colors_total"], "組", len(R["groups"]))


if A.get("stage") == "LITE":
    main()
