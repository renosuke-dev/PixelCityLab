using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 2026-12-10（指示：海辺の町 段1 塊A-3・塊B-1）：海辺の町の海抜の関数。位置（マス。1マス＝4m、地図は x 0〜200・z 0〜225）を入れると、海抜（m）が返る。
    /// Unity の高さ（マス）は UnityY（海抜）＝（海抜 − 4.5m）÷4（前回の NewTown_Sea と同じ。街の物が y 0 の近くになる）。
    /// 決める順番（指示の B-1）：①海岸線（JSON の海岸の線をなめらかにした1本の曲線。海面 0m）→ ②川（JSON の中心の線に、ゆるい曲がりを足す。水面は上流から河口へ一度も上らない）
    /// → ③川のまわり（街のそばは護岸と河川敷の草の坂、上流と河口は自然の岸と谷）→ ④森の丘（森の縁から北へ、12m → 北の端で約 40m。尾根と谷）→ ⑤街の土地。
    /// 街の土地：海岸通り（3.5〜3.8m、ほぼ水平）を基準に、北へ「海岸通りからの距離」でゆるく上がる（噴水広場 約 5m、山の手 7〜7.5m、登山口の駐車場 約 10.5m、森の縁 約 12m）。
    /// 東岸は、西岸の上がり方の 85%（少し低く、平ら）。海岸通りの南は、海の側へゆるく下がり（〜2.6m）、遊歩道（2.5m）と砂浜（0〜1.8m）へ。
    /// 敷地（学校・競技場・広場・駐車場・建物の置き場・段2の敷地）は水平の台（Pads）。道の高さ（RoadLand）は台を含まない。
    /// 純粋な C#（Unity に依存しない）。テストとエディタの作り方が使う。
    /// </summary>
    public sealed class SeasideElevation
    {
        public const double MPU = 4.0, RefMeters = 4.5;
        public static double UnityY(double meters) => (meters - RefMeters) / MPU;
        public static double Smooth(double a, double b, double x) { double t = (x - a) / (b - a); if (t < 0) t = 0; if (t > 1) t = 1; return t * t * (3 - 2 * t); }
        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        public readonly SeasideLayout L;

        // ---- 海 ----
        /// <summary>なめらかにした海岸の曲線（マス。西 → 南東。両端は地図の外へ延ばした）。左（北東）が陸。</summary>
        public readonly List<Vec2> CoastLine = new List<Vec2>();
        public const double PromLevel = 2.5, SandTop = 1.8;                            // 遊歩道の高さ、砂浜のいちばん上（m）
        public static double SandEnd => SeasideLayout.SandEndM / MPU;                    // 堤防の砂浜の側（マス）
        public static double WallTop => SeasideLayout.WallTopM / MPU;                    // 堤防の上の手すりの壁の内の縁
        public static double PromIn => SeasideLayout.PromInM / MPU;                      // 遊歩道の内の縁

        // ---- 海岸通り ----
        readonly double[] roadX, roadZ;

        // ---- 川 ----
        public readonly List<(double x, double z)> Line = new List<(double, double)>();
        public readonly List<double> LineS = new List<double>();
        readonly List<double> lineHalf = new List<double>();
        public readonly List<(double s, double water)> Profile = new List<(double, double)>();
        public readonly List<(double s, string kind)> Steps = new List<(double, string)>();
        public double Length => LineS[LineS.Count - 1];
        public double MouthS { get; private set; }
        public double TownReachS0 { get; private set; }
        public double TownReachS1 { get; private set; }
        /// <summary>街のそばの、川の中心から河川敷の上の縁（川沿いの道）までの距離（マス）。</summary>
        public const double TownEdge = 6.0;

        // ---- 台（水平の敷地） ----
        public sealed class Pad { public string name; public Vec2 c; public double ax, hx, hz, level, blend; public double cos, sin; public double minX, maxX, minZ, maxZ; }
        public readonly List<Pad> Pads = new List<Pad>();

        public SeasideElevation(SeasideLayout layout)
        {
            L = layout;
            BuildCoast();
            var r1 = L.Road("R1").pts.OrderBy(p => p.X).ToList(); roadX = r1.Select(p => p.X).ToArray(); roadZ = r1.Select(p => p.Z).ToArray();
            BuildRiver();
            BuildProfile();
            BuildPads();
        }

        // ================= ① 海岸線 =================
        static List<Vec2> CatmullRom(IList<Vec2> ctrl, double step)
        {
            var o = new List<Vec2>();
            for (int i = 0; i + 1 < ctrl.Count; i++)
            {
                var p0 = ctrl[Math.Max(0, i - 1)]; var p1 = ctrl[i]; var p2 = ctrl[i + 1]; var p3 = ctrl[Math.Min(ctrl.Count - 1, i + 2)];
                int n = Math.Max(2, (int)Math.Ceiling(Vec2.Distance(p1, p2) / step));
                for (int k = 0; k < n; k++)
                {
                    double t = (double)k / n, t2 = t * t, t3 = t2 * t;
                    double x = 0.5 * (2 * p1.X + (-p0.X + p2.X) * t + (2 * p0.X - 5 * p1.X + 4 * p2.X - p3.X) * t2 + (-p0.X + 3 * p1.X - 3 * p2.X + p3.X) * t3);
                    double z = 0.5 * (2 * p1.Z + (-p0.Z + p2.Z) * t + (2 * p0.Z - 5 * p1.Z + 4 * p2.Z - p3.Z) * t2 + (-p0.Z + 3 * p1.Z - 3 * p2.Z + p3.Z) * t3);
                    o.Add(new Vec2(x, z));
                }
            }
            o.Add(ctrl[ctrl.Count - 1]); return o;
        }

        void BuildCoast()
        {
            // JSON の海岸の点（約 2m おき）を 10 点おきに間引き、なめらかな曲線（Catmull-Rom）でつなぐ（波打ち際の細かいぎざぎざを作らない。ゆるい弓なり）
            var src = L.Coast; var ctrl = new List<Vec2>();
            for (int i = 0; i < src.Count; i += 10) ctrl.Add(src[i]);
            if (ctrl[ctrl.Count - 1].X != src[src.Count - 1].X) ctrl.Add(src[src.Count - 1]);
            var c = CatmullRom(ctrl, 0.5);
            // 両端を地図の外へ延ばす（端の向きのまま 80 マス）
            var d0 = c[0] - c[3]; d0 = d0 * (1 / d0.Length); var d1 = c[c.Count - 1] - c[c.Count - 4]; d1 = d1 * (1 / d1.Length);
            CoastLine.Add(c[0] + d0 * 80); CoastLine.AddRange(c); CoastLine.Add(c[c.Count - 1] + d1 * 80);
        }

        /// <summary>海岸線からの距離（マス。陸の側が正）。</summary>
        public double CoastDistance(double x, double z)
        {
            double best = 1e18, sign = 1;
            for (int i = 0; i + 1 < CoastLine.Count; i++)
            {
                var a = CoastLine[i]; var b = CoastLine[i + 1];
                double vx = b.X - a.X, vz = b.Z - a.Z, l2 = vx * vx + vz * vz;
                double t = ((x - a.X) * vx + (z - a.Z) * vz) / l2; if (t < 0) t = 0; if (t > 1) t = 1;
                double px = a.X + vx * t - x, pz = a.Z + vz * t - z, d2 = px * px + pz * pz;
                if (d2 < best) { best = d2; sign = vx * (z - a.Z) - vz * (x - a.X) >= 0 ? 1 : -1; }
            }
            return Math.Sqrt(best) * sign;
        }

        /// <summary>海岸の曲線に沿った位置 u（曲線の始まりからの長さ。マス）の点と、陸へ向かう向き。</summary>
        public (Vec2 p, Vec2 inland) CoastAt(double u)
        {
            double acc = 0;
            for (int i = 0; i + 1 < CoastLine.Count; i++)
            {
                var a = CoastLine[i]; var b = CoastLine[i + 1]; double l = Vec2.Distance(a, b);
                if (acc + l >= u || i + 2 == CoastLine.Count) { double t = Math.Max(0, Math.Min(1, (u - acc) / l)); var d = (b - a) * (1 / l); return (Vec2.Lerp(a, b, t), new Vec2(-d.Z, d.X)); }
                acc += l;
            }
            return (CoastLine[CoastLine.Count - 1], new Vec2(0, 1));
        }
        public double CoastLength { get { double l = 0; for (int i = 1; i < CoastLine.Count; i++) l += Vec2.Distance(CoastLine[i - 1], CoastLine[i]); return l; } }

        // ================= ② 川 =================
        void BuildRiver()
        {
            // JSON の中心の線は河口 → 源。源 → 河口の順にする
            var ax = Enumerable.Reverse(L.RiverAxis).ToList(); var wb = Enumerable.Reverse(L.WestBank).ToList(); var eb = Enumerable.Reverse(L.EastBank).ToList();
            int n = ax.Count; var s0 = new double[n]; for (int i = 1; i < n; i++) s0[i] = s0[i - 1] + Vec2.Distance(ax[i - 1], ax[i]);
            var half0 = new double[n]; for (int i = 0; i < n; i++) half0[i] = Vec2.Distance(wb[i], eb[i]) * 0.5;
            // ★ゆるい曲がりを足す：中心の線を横へ A·sin(2πs/λ) ずらす（橋の前後 8〜16マス・源と河口の近くは 0。街のそばは 1マス、森の中は 1.6マス）
            double zB1 = SeasideCompact.Zu(278), zB2 = SeasideCompact.Zu(474), sEnd = s0[n - 1]; // 段1b：もとの m を、つめた位置へ
            var off = new List<Vec2>();
            for (int i = 0; i < n; i++)
            {
                var p = ax[i]; var d = ax[Math.Min(n - 1, i + 1)] - ax[Math.Max(0, i - 1)]; d = d * (1 / d.Length); var nn = new Vec2(-d.Z, d.X);
                double amp = Lerp(1.0, 1.6, Smooth(SeasideCompact.Zu(600), SeasideCompact.Zu(700), p.Z));
                double w = Smooth(8, 16, Math.Abs(p.Z - zB1)) * Smooth(8, 16, Math.Abs(p.Z - zB2)) * Smooth(0, 12, s0[i]) * (1 - Smooth(sEnd - 40, sEnd - 22, s0[i]));
                off.Add(p + nn * (amp * w * Math.Sin(2 * Math.PI * s0[i] / 46.0 + 0.6)));
            }
            var ctrl = new List<Vec2>(); for (int i = 0; i < n; i += 6) ctrl.Add(off[i]); if (ctrl[ctrl.Count - 1].Z != off[n - 1].Z) ctrl.Add(off[n - 1]);
            var c = CatmullRom(ctrl, 0.5);
            // 河口の先を、海の中へ 14 マス延ばす
            var de = c[c.Count - 1] - c[c.Count - 6]; de = de * (1 / de.Length);
            for (int k = 1; k <= 28; k++) c.Add(c[c.Count - 1] + de * 0.5);
            double acc = 0;
            for (int i = 0; i < c.Count; i++)
            {
                if (i > 0) acc += Vec2.Distance(c[i - 1], c[i]);
                Line.Add((c[i].X, c[i].Z)); LineS.Add(acc);
            }
            // 幅：JSON の両岸の間の半分（長さの割合で対応させ、なめらかに）
            double total0 = s0[n - 1], total = LineS[Line.Count - 1] - 14;
            for (int i = 0; i < Line.Count; i++)
            {
                double f = Math.Min(1.0, LineS[i] / total) * total0; int j = 0; while (j < n - 2 && s0[j + 1] < f) j++;
                double t = Math.Max(0, Math.Min(1, (f - s0[j]) / Math.Max(1e-9, s0[j + 1] - s0[j])));
                lineHalf.Add(Lerp(half0[j], half0[j + 1], t) * (LineS[i] > total ? 1 + 0.25 * Smooth(total, total + 14, LineS[i]) : 1));
            }
            var sm = new List<double>(lineHalf);
            for (int i = 0; i < Line.Count; i++) { double a = 0; int k = 0; for (int j = Math.Max(0, i - 8); j <= Math.Min(Line.Count - 1, i + 8); j++) { a += lineHalf[j]; k++; } sm[i] = a / k; }
            lineHalf.Clear(); lineHalf.AddRange(sm);
        }

        public double SAtZ(double z) { double best = 0, bd = 1e9; for (int i = 0; i < Line.Count; i++) { double d = Math.Abs(Line[i].z - z); if (d < bd) { bd = d; best = LineS[i]; } } return best; }

        /// <summary>水面の高さ（m）：源（北の端）27m → 滝の上 20.5m（★滝は段3で作る。落差 4m を見込む）→ 森の縁 11.6m → 街の北 4.6m → 人の橋 3.2m → 車道の橋 1.7m → 河口 0m。一度も上らない。</summary>
        void BuildProfile()
        {
            MouthS = Length;
            for (int i = 0; i < Line.Count; i++) if (CoastDistance(Line[i].x, Line[i].z) < 0) { MouthS = LineS[i]; break; }
            double sFall = SAtZ(SeasideCompact.Zu(763));
            var pts = new List<(double s, double w)>
            {
                (0, 27.0), (SAtZ(SeasideCompact.Zu(790)), 21.5), (sFall - 0.01, 20.5), (sFall + 0.01, 16.5), (SAtZ(SeasideCompact.Zu(720)), 13.4), (SAtZ(SeasideCompact.Zu(700)), 11.6),
                (SAtZ(SeasideCompact.Zu(650)), 8.6), (SAtZ(SeasideCompact.Zu(600)), 6.0), (SAtZ(SeasideCompact.Zu(560)), 4.6), (SAtZ(SeasideCompact.Zu(474)), 3.2), (SAtZ(SeasideCompact.Zu(380)), 2.2), (SAtZ(SeasideCompact.Zu(278)), 1.4),
                (SAtZ(SeasideCompact.Zu(150)), 0.6), (MouthS, 0.0), (Length + 1, 0.0),
            };
            Profile.Clear(); Profile.AddRange(pts.OrderBy(p => p.s));
            if (Mouth)
            {
                // 2026-12-22（河口の直し）：前は、河口の手前の約 8m で水面が 0.6m 下がり、岸の砂より水面が高い所があった。河口の手前 56m から、なだらかに 0m へ
                double a = MouthS + MouthUp, w0 = At(a).water; Profile.RemoveAll(p => p.s > a - 1e-6 && p.s < MouthS - 1e-6); Profile.AddRange(new[] { (a, w0), (MouthS - 8, 0.36), (MouthS - 3, 0.06) }); Profile.Sort((x, y) => x.s.CompareTo(y.s));
            }
            Steps.Clear(); Steps.Add((sFall, "滝（段3で作る。落差 4m を見込んだ段）"));
            TownReachS0 = SAtZ(SeasideCompact.Zu(580)); TownReachS1 = SAtZ(SeasideCompact.Zu(230));
        }

        public double HalfAt(double s)
        {
            if (s <= 0) return lineHalf[0];
            for (int i = 1; i < Line.Count; i++) if (LineS[i] >= s) { double t = (s - LineS[i - 1]) / Math.Max(1e-9, LineS[i] - LineS[i - 1]); return Lerp(lineHalf[i - 1], lineHalf[i], t); }
            return lineHalf[lineHalf.Count - 1];
        }

        public (double water, double half) At(double s)
        {
            double half = HalfAt(s);
            if (s <= Profile[0].s) return (Profile[0].water, half);
            for (int i = 0; i + 1 < Profile.Count; i++)
                if (s <= Profile[i + 1].s) { double t = (s - Profile[i].s) / Math.Max(1e-9, Profile[i + 1].s - Profile[i].s); return (Lerp(Profile[i].water, Profile[i + 1].water, t), half); }
            return (Profile[Profile.Count - 1].water, half);
        }

        public (double x, double z) PointAt(double s)
        {
            if (s <= 0) return Line[0];
            for (int i = 1; i < Line.Count; i++) if (LineS[i] >= s) { double t = (s - LineS[i - 1]) / Math.Max(1e-9, LineS[i] - LineS[i - 1]); return (Lerp(Line[i - 1].x, Line[i].x, t), Lerp(Line[i - 1].z, Line[i].z, t)); }
            return Line[Line.Count - 1];
        }
        public (double x, double z) DirAt(double s)
        {
            int i = 1; while (i < Line.Count - 1 && LineS[i] < s) i++;
            double dx = Line[i].x - Line[i - 1].x, dz = Line[i].z - Line[i - 1].z, l = Math.Sqrt(dx * dx + dz * dz); return (dx / l, dz / l);
        }

        /// <summary>中心の線にいちばん近い点：川に沿った距離 s、横の距離 d（下流へ向いて左＝東の側が正）、曲がり（左へ曲がると正）、中心の点。</summary>
        public (double s, double d, double curve, double x, double z) Nearest(double x, double z)
        {
            double bestD2 = 1e18; int bi = 0; double bt = 0;
            for (int i = 0; i + 1 < Line.Count; i++)
            {
                var a = Line[i]; var b = Line[i + 1];
                if (Math.Abs(a.z - z) > 60 && Math.Abs(b.z - z) > 60 && Math.Abs(a.x - x) > 60) continue;
                double vx = b.x - a.x, vz = b.z - a.z, len2 = vx * vx + vz * vz;
                double t = len2 > 0 ? ((x - a.x) * vx + (z - a.z) * vz) / len2 : 0; if (t < 0) t = 0; if (t > 1) t = 1;
                double px = a.x + vx * t, pz = a.z + vz * t, d2 = (x - px) * (x - px) + (z - pz) * (z - pz);
                if (d2 < bestD2) { bestD2 = d2; bi = i; bt = t; }
            }
            if (bestD2 > 1e17) return (Length, -1e9, 0, Line[Line.Count - 1].x, Line[Line.Count - 1].z);
            var A = Line[bi]; var B = Line[bi + 1]; double dx = B.x - A.x, dz = B.z - A.z, len = Math.Sqrt(dx * dx + dz * dz); dx /= len; dz /= len;
            double cx = A.x + (B.x - A.x) * bt, cz = A.z + (B.z - A.z) * bt;
            double side = -dz * (x - cx) + dx * (z - cz);
            int i0 = Math.Max(0, bi - 6), i1 = Math.Min(Line.Count - 2, bi + 6);
            double ax2 = Line[i0 + 1].x - Line[i0].x, az2 = Line[i0 + 1].z - Line[i0].z, bx2 = Line[i1 + 1].x - Line[i1].x, bz2 = Line[i1 + 1].z - Line[i1].z;
            double curve = Math.Atan2(ax2 * bz2 - az2 * bx2, ax2 * bx2 + az2 * bz2);
            return (LineS[bi] + len * bt, Math.Sqrt(bestD2) * (side >= 0 ? 1 : -1), curve, cx, cz);
        }

        /// <summary>街のそば（護岸と河川敷）の重み。前後 4 マスで、なめらかに変わる。</summary>
        public double TownWeight(double s) => Smooth(TownReachS0 - 4, TownReachS0 + 4, s) * (1 - Smooth(TownReachS1 - 4, TownReachS1 + 4, s));
        public bool TownReach(double s) => TownWeight(s) > 0.5;

        (double bankTop, double bankW, double valleyW) Shape(double s, double water, double half, bool outer, double curve, double z)
        {
            double tw = TownWeight(s);
            double bankTop = water + Lerp(1.0, 1.1, tw);
            double bankW = Lerp(outer ? 0.5 : 2.0, 0.1, tw);                                                // 護岸は立った壁、外側は急、内側はゆるい州
            double valleyW = Lerp(4.0 + 7.0 * Smooth(SeasideCompact.Zu(640), SeasideCompact.Zu(800), z), Math.Max(1.5, TownEdge - half - bankW), tw); // 街のそばは、河川敷の草の坂（川沿いの道まで）
            return (bankTop, bankW, valleyW);
        }

        /// <summary>③川の谷を入れた地面（m）。land＝その所の、川がないときの地面。</summary>
        public double RiverGround(double land, double s, double d, double curve, double z)
        {
            var (water, half) = At(s); double ad = Math.Abs(d); double tw = TownWeight(s);
            bool outer = Math.Abs(curve) > 0.12 && Math.Sign(d) == -Math.Sign(curve);
            double depth = Lerp(0.6, 0.9, tw) + (1 - tw) * (outer ? 0.5 * Smooth(0.12, 0.6, Math.Abs(curve)) : -0.3 * Smooth(0.12, 0.6, Math.Abs(curve)));
            double bed = water - Math.Max(0.2, depth) * (1 - Math.Pow(Math.Min(1, ad / half), 2)) - 0.1;
            var (bankTop, bankW, valleyW) = Shape(s, water, half, outer, curve, z);
            // 河口の砂の州（右の岸寄り＝西。水面から 15cm ほど出る）
            double bar = Smooth(MouthS - 12, MouthS - 7, s) * (1 - Smooth(MouthS - 1.5, MouthS + 1.5, s)); double u = d / half + 0.42;
            if (bar > 0 && Math.Abs(u) < 0.3) bed = Math.Max(bed, water - 0.35 + 0.5 * bar * (1 - (u / 0.3) * (u / 0.3)));
            if (ad <= half) return bed;
            if (ad <= half + bankW) { double tb = (ad - half) / bankW; return Lerp(water - 0.1, Math.Min(bankTop, Math.Max(land, water + 0.2)), 1 - (1 - tb) * (1 - tb)); }
            return Lerp(Math.Min(bankTop, Math.Max(land, water + 0.2)), land, Smooth(half + bankW, half + bankW + valleyW, ad));
        }

        /// <summary>川の谷が地面を変える幅（中心の線から。マス）。</summary>
        public double RiverReach(double s, double z) { var (w, half) = At(s); var (_, bw, vw) = Shape(s, w, half, false, 0, z); return half + Math.Max(bw, 0.5) + vw; }

        /// <summary>川の水面の高さ（m）。川の外は NaN。</summary>
        public double RiverWater(double x, double z) { var (s, d, _, _, _) = Nearest(x, z); var (w, h) = At(s); return Math.Abs(d) <= h + 0.3 && s <= MouthS + 6 ? w : double.NaN; }

        // ================= ⑤ 街の土地（先に、海岸通りの高さ） =================
        /// <summary>海岸通りの中心の z（マス）。</summary>
        public double ZRoad(double x)
        {
            if (x <= roadX[0]) return roadZ[0];
            for (int i = 1; i < roadX.Length; i++) if (roadX[i] >= x) { double t = (x - roadX[i - 1]) / Math.Max(1e-9, roadX[i] - roadX[i - 1]); return Lerp(roadZ[i - 1], roadZ[i], t); }
            return roadZ[roadZ.Length - 1];
        }
        /// <summary>海岸通りの高さ（m）：3.6m のまわりを ±0.12m でゆるく。</summary>
        /// <summary>車道の橋（JSON の B1）の中心の x（マス）。</summary>
        public static double BridgeX => SeasideCompact.Xu((432.04 + 480.85) / 2); // 段1b：つめた位置
        public static double RoadLevel(double x) => 3.6 + 0.12 * Math.Sin(x * 0.05 + 0.4);

        /// <summary>海岸通りから北への距離（m）ごとの上がり方（m）。なめらかな単調の曲線（点の間は単調な3次）。</summary>
        static readonly (double zr, double h)[] RisePts = { (0, 0), (90, 0.6), (180, 1.4), (260, 2.9), (300, 4.2), (350, 7.1), (400, 8.6), (500, 10.4), (700, 12.0) };
        /// <summary>★段1b：つめると、山の手の坂が 1.2〜1.5倍になるので、上がり方をなだらかに（登山口への道の坂 8% 以内。高さの目安は段1のまま：山の手 7〜9m、駐車場 10〜12m）。</summary>
        static readonly (double zr, double h)[] RisePts1b = { (0, 0), (90, 0.6), (180, 1.4), (260, 2.9), (300, 4.4), (350, 6.6), (400, 8.4), (500, 10.2), (700, 12.0) };
        public static double Rise(double zr)
        {
            if (zr <= 0) return 0;
            var P = SeasideCompact.On ? RisePts1b : RisePts; int n = P.Length;
            if (zr >= P[n - 1].zr) return P[n - 1].h + 0.008 * (zr - P[n - 1].zr);
            int k = 0; while (zr > P[k + 1].zr) k++;
            double Sl(int i) => (P[i + 1].h - P[i].h) / (P[i + 1].zr - P[i].zr);
            double M(int i) { if (i == 0) return Sl(0); if (i == n - 1) return Sl(n - 2); double a = Sl(i - 1), b = Sl(i); return a * b <= 0 ? 0 : 2 / (1 / a + 1 / b); }
            double h = P[k + 1].zr - P[k].zr, t = (zr - P[k].zr) / h, t2 = t * t, t3 = t2 * t;
            return (2 * t3 - 3 * t2 + 1) * P[k].h + (t3 - 2 * t2 + t) * h * M(k) + (-2 * t3 + 3 * t2) * P[k + 1].h + (t3 - t2) * h * M(k + 1);
        }

        /// <summary>川の東の側の重み（東岸 1、西岸 0。川の中心の線の左右で、6 マスの幅でなめらかに）。</summary>
        public double EastWeight(double x, double z) { var (_, d, _, _, _) = Nearest(x, z); return Smooth(-3, 3, d); }

        /// <summary>道（車道・縁石・歩道）の高さ（m）：台と森の丘を含まない街の土地。海岸の近くは、遊歩道の高さへ下がる。</summary>
        public double RoadLand(double x, double z)
        {
            double zr = SeasideCompact.ZmOrig(z) - SeasideCompact.ZmOrig(ZRoad(x)), rl = RoadLevel(x), h; // 段1b：上がり方は、もとの距離（m）で決める（つめても、同じ所は同じ高さ）
            if (zr >= 0) h = rl + Rise(zr) * (1 - 0.15 * EastWeight(x, z));
            else h = rl - 1.0 * Smooth(0, 200, -zr);
            // ★車道の橋のまわりは、海岸通りを 0.6m 高く（橋げたの下と水面の差を広げる。坂は 1% まで）。海岸通りから 20〜60m で元へ
            h += 0.6 * Math.Exp(-Math.Pow((x - BridgeX) / 14.0, 2)) * (1 - Smooth(20, 60, Math.Abs(zr)));
            h += BridgeCamber(x, z); // 段1b 塊B：車道の橋の床の反り（道・人・車が同じ高さを通る）
            double dc = CoastDistance(x, z);
            double bw = SeasideCompact.On ? 1.5 : 4.0; // ★段1b：海岸通りの西の端が海岸に近い（33m）ので、遊歩道へ下がる草の坂を狭く（道は下げない）
            if (dc < PromIn + bw) h = Lerp(PromLevel, h, Smooth(PromIn, PromIn + bw, dc));
            return h;
        }

        // ================= 段1b 塊B：橋の床の高さ =================
        /// <summary>★車道の橋の床の反り（m）：中央で +0.30m、両端で 0（(1−u²)^1.5。坂は 2.2% まで）。橋の床の幅の中だけ。つめた形だけ。</summary>
        public const double RoadCamberM = 0.30, FootArchM = 1.0;
        (Vec2 c, Vec2 dir, double half, double hw) Span(bool foot) { var b = L.Bridges.First(q => q.foot == foot); var d = b.b - b.a; double len = d.Length; return ((b.a + b.b) * 0.5, d * (1 / len), len * 0.5, b.deckWidth * 0.5); }
        (double u, double lat) OnSpan(bool foot, double x, double z) { var (c, dir, half, _) = Span(foot); double px = x - c.X, pz = z - c.Z; return ((px * dir.X + pz * dir.Z) / half, Math.Abs(-px * dir.Z + pz * dir.X)); }
        public double BridgeCamber(double x, double z)
        {
            if (!SeasideCompact.On || L.Bridges.Count == 0) return 0;
            var (u, lat) = OnSpan(false, x, z); var hw = Span(false).hw; if (Math.Abs(u) >= 1 || lat > hw + 0.8) return 0;
            return RoadCamberM * Math.Pow(1 - u * u, 1.5) * (1 - Smooth(hw + 0.3, hw + 0.8, lat));
        }
        /// <summary>★人の橋の床の高さ（m）：両端の土地の高さ（＋30cm。段1の形は＋8cm）をつなぐ線に、中央で +1.0m の反り（(1−u²)^1.4。太鼓橋のゆるい形。坂は 6% まで）。橋の外は NaN。段1は反りなし。</summary>
        public double FootDeck(double x, double z)
        {
            var (u, lat) = OnSpan(true, x, z); var (c, dir, half, hw) = Span(true); if (Math.Abs(u) > 1.0001 || lat > hw + 0.05) return double.NaN;
            var a = c - dir * half; var b = c + dir * half; double up = SeasideCompact.On ? 0.30 : 0.08, y0 = Land(a.X, a.Z) + up, y1 = Land(b.X, b.Z) + up; // 段1b：両端は土地より 30cm 高く（たもとに石の段 2）
            return Lerp(y0, y1, (Math.Max(-1, Math.Min(1, u)) + 1) * 0.5) + (SeasideCompact.On ? FootArchM * Math.Pow(Math.Max(0, 1 - u * u), 1.4) : 0);
        }

        // ================= ④ 森の丘 =================
        /// <summary>森の縁の z（マス）。森の縁は z 650〜700m のあたりで、ゆるく波打つ（西の学校の北は少し南へ）。</summary>
        public static double ForestEdge(double x)
        {
            double xm = SeasideCompact.XmOrig(x); // 段1b：もとの x（m）で決めて、つめた位置へ
            return SeasideCompact.Zu(690 + 12 * Math.Sin(xm * 0.011 + 0.7) + 8 * Math.Sin(xm * 0.027 + 2.0) - 26 * Math.Exp(-Math.Pow((xm - 190) / 95, 2)));
        }
        /// <summary>④森の丘（m。土地に足す）：森の縁から北へ、地図の北の端で +16〜36m。南へ下る尾根と、その間の谷。</summary>
        public double Hills(double x, double z)
        {
            double v = z - ForestEdge(x); if (v <= 0) return 0;
            v = (SeasideCompact.ZmOrig(z) - SeasideCompact.ZmOrig(ForestEdge(x))) / MPU; // 段1b：尾根と谷の形は、もとの距離で
            double up = Smooth(0, 55, v) * (SeasideCompact.On ? 0.45 : 1.0); // ★段1b：奥行きが短いので、丘を 45% に（北の端の地面で 25〜30m）
            double u = SeasideCompact.XmOrig(x) / MPU - 0.25 * SeasideCompact.ZmOrig(z) / MPU;
            double r1 = 1 - Math.Abs(Math.Sin(u * 0.075 + 0.8 * Math.Sin(v * 0.035)));
            double r2 = 1 - Math.Abs(Math.Sin(u * 0.16 + 1.3 + 0.6 * Math.Sin(v * 0.05)));
            return up * 36 * (0.45 + 0.4 * r1 + 0.15 * r2);
        }

        // ================= 台（水平の敷地） =================
        public Pad AddPad(string name, Vec2 c, double angDeg, double sx, double sz, double level, double blend = 1.5)
        {
            var p = new Pad { name = name, c = c, ax = angDeg * Math.PI / 180, hx = sx * 0.5, hz = sz * 0.5, level = level, blend = blend };
            p.cos = Math.Cos(p.ax); p.sin = Math.Sin(p.ax); double r = Math.Sqrt(p.hx * p.hx + p.hz * p.hz) + blend;
            p.minX = c.X - r; p.maxX = c.X + r; p.minZ = c.Z - r; p.maxZ = c.Z + r; Pads.Add(p); return p;
        }
        /// <summary>台の中なら 0、外へ出た距離（マス）。</summary>
        public static double PadOutside(Pad p, double x, double z)
        {
            double dx = x - p.c.X, dz = z - p.c.Z; double lx = dx * p.cos + dz * p.sin, lz = -dx * p.sin + dz * p.cos;
            double ox = Math.Max(0, Math.Abs(lx) - p.hx), oz = Math.Max(0, Math.Abs(lz) - p.hz); return Math.Sqrt(ox * ox + oz * oz);
        }
        public Pad PadAt(double x, double z, double margin = 0)
        {
            foreach (var p in Pads) { if (x < p.minX || x > p.maxX || z < p.minZ || z > p.maxZ) continue; if (PadOutside(p, x, z) <= margin) return p; }
            return null;
        }
        /// <summary>台を入れる前の土地（道の高さ＋森の丘）。</summary>
        public double Natural(double x, double z) => RoadLand(x, z) + Hills(x, z);

        void BuildPads()
        {
            Pads.Clear();
            var s01 = L.SiteOf("S01"); var s03 = L.SiteOf("S03");
            // 学校と競技場：それぞれ水平。間（学校の南の縁）は 2マスの草の坂（★学校 6.0m、競技場 4.6m）
            AddPad("学校の敷地", new Vec2(s01.pos.X, s01.pos.Z + 0.5), 0, s01.sx, s01.sz - 1.0, 6.0, 1.5);
            AddPad("陸上競技場の敷地", new Vec2(s03.pos.X, s03.pos.Z - 0.5), 0, s03.sx, s03.sz - 1.0, 4.6, 1.5);
            var plaza = L.SiteOf("S07"); AddPad("噴水広場", plaza.pos, 0, plaza.sx, plaza.sz, RoadLand(plaza.pos.X + plaza.sx * 0.5, plaza.pos.Z), 1.2);
            var park = L.SiteOf("S11"); AddPad("登山口の駐車場", park.pos, 0, park.sx, park.sz, RoadLand(SeasideCompact.Xu(340), (park.pos.Z - park.sz * 0.5)), 1.5);
            var sp = SeasideLayout.SeaParkingM; AddPad("海辺の駐車場", sp.c * (1 / MPU), 0, sp.sx / MPU, sp.sz / MPU, RoadLand(sp.c.X / MPU, (sp.c.Z + sp.sz * 0.5) / MPU), 1.5);
            // 段2の建物の敷地（商店・集会所・料金所・森の小屋・農具小屋）は、敷地の大きさで水平に
            foreach (var id in new[] { "S08", "S09", "S13", "S14", "S19" }) { var s = L.SiteOf(id); AddPad(s.name + "の敷地（段2）", s.pos, 0, s.sx, s.sz, Natural(s.pos.X, s.pos.Z), 1.5); }
            // 2026-12-11 段2：駐車場のトイレの敷地（駐車場 S11 の南の外。2.6×2.0マス）。高さは駐車場の南の縁の高さ
            { var p = L.SiteOf("S11"); var c = new Vec2(p.pos.X + 2.0, p.pos.Z - p.sz * 0.5 - 1.1); AddPad("駐車場のトイレの敷地（段2）", c, 0, 2.6, 2.0, RoadLand(p.pos.X + 2.0, p.pos.Z - p.sz * 0.5), 1.5); } // ★駐車場の南の外（東は登山口への道）
            // 2026-12-11 段2：灯台と付属の建物の敷地（岬の印 S20 から陸へ寄せた所。灯台の西に付属の建物）。6.5×3.5マス
            { var s = L.SiteOf("S20"); var c = new Vec2(s.pos.X + 1.46 - 1.2, s.pos.Z + 7.02); AddPad("灯台の敷地（段2）", c, 0, 6.5, 3.5, Natural(s.pos.X + 1.46, s.pos.Z + 7.02), 1.5); }
            // 住宅（JSON の屋根の大きさ＋まわり 1マス）。台の高さは、その所の道の高さ
            foreach (var h in L.Houses) AddPad("住宅の置き場 " + h.id, h.center, h.rotDeg, h.sx + 2, h.sz + 2, RoadLand(h.center.X, h.center.Z), 1.5);
            foreach (var b in SeasideLayout.Buildings) { var c = b.cM * (1 / MPU); AddPad(b.label, c, b.frontDeg, 6.5, 6.5, RoadLand(c.X, c.Z), 1.5); }
        }

        /// <summary>土地（m）：台を入れた土地。芝・建物・街の物の高さ（学校と競技場の台、建物の置き場を含む）。川の谷と海岸は入らない。</summary>
        public double Land(double x, double z)
        {
            double n = Natural(x, z); Pad best = null; double bw = 0;
            foreach (var p in Pads)
            {
                if (x < p.minX || x > p.maxX || z < p.minZ || z > p.maxZ) continue;
                double w = 1 - Smooth(0, p.blend, PadOutside(p, x, z)); if (w > bw) { bw = w; best = p; }
            }
            return best == null ? n : n + (best.level - n) * bw;
        }

        /// <summary>海抜（m）。地面（芝・土・砂・森の地面・川底・海底）の高さ。</summary>
        public double Ground(double x, double z)
        {
            double g = Land(x, z);
            var (s, d, curve, _, _) = Nearest(x, z);
            if (Math.Abs(d) < RiverReach(s, z)) g = RiverGround(g, s, d, curve, z);
            double dc = CoastDistance(x, z); g = Coast(g, dc);
            if (Mouth) { double w = MouthWeight(s, d, dc); if (w > 0) g = Lerp(g, MouthGround(g, Land(x, z), s, d, dc), w); }
            return g;
        }

        // ================= 河口の浜（2026-12-22。つめた形だけ） =================
        /// <summary>河口の浜の形を使うか（前の形と比べるときだけ false にして、作り直す）。</summary>
        public static bool MouthOn = true;
        public static bool Mouth => MouthOn && SeasideCompact.On;
        /// <summary>河口の浜の始まり（河口から上流へ。マス）と、横の広さ（川の縁から。この間で、まわりの形へなめらかに移る）。</summary>
        public const double MouthUp = -14.0, MouthSideA = 6.0, MouthSideB = 8.5, MouthReach = 3.5;
        /// <summary>河口からの、川に沿った位置（マス。上流が負）。川の曲がりの内側（東岸）では、いちばん近い川の点が上流へ飛ぶので、海岸からの距離でも決める（大きい方）。</summary>
        public double MouthAlong(double s, double dc) => Math.Max(s - MouthS, -dc - 0.5);
        /// <summary>その所の水面の高さ（m）：川の縁の近くは川の水面、離れると海面 0m。</summary>
        public double MouthLevel(double s, double d) => At(s).water * (1 - Smooth(1.0, 4.0, Math.Abs(d) - HalfAt(s)));
        public double MouthWeight(double s, double d, double dc) { double ad = Math.Abs(d) - HalfAt(s); return ad > MouthSideB ? 0 : Smooth(MouthUp + 0.5, MouthUp + 4.5, MouthAlong(s, dc)) * (1 - (dc < ShoreW ? Smooth(MouthSideB - 1.4, MouthSideB - 0.7, ad) : Smooth(MouthSideA, MouthSideB, ad))); } // 水ぎわ（海岸から 4.8m まで）は、つなぎの幅を短く。1.2マスより上は、前の砂浜と同じ高さなので段は出ない
        /// <summary>河口の水ぎわ：海岸から 1.2マス（4.8m）までは、一定の坂（1マスで約 0.2m。1.3 乗の式は水ぎわで傾きが 0 になり、水ぎわの線が網目ごとに波打つ）。</summary>
        const double ShoreW = 1.2; static readonly double ShoreLine = SandTop * Math.Pow(ShoreW / SandEnd, 1.3) / ShoreW;
        /// <summary>なめらかな最小（差が k より小さい所で、角を丸める）。</summary>
        static double SMin(double a, double b, double k) { double h = Math.Max(0, k - Math.Abs(a - b)) / k; return Math.Min(a, b) - h * h * k * 0.25; }
        /// <summary>★河口の浜の高さ（m）：海の側の坂（今の砂浜と同じ）と、川の側の坂（水面から 13%）の、低い方。2つが出会う岬の角は、丸くする。堤防の先（川の縁から 14m より内）は、砂浜の上から芝の高さへ、ゆるい坂で上がる（遊歩道の端との段は、端の石が受ける）。</summary>
        double MouthGround(double orig, double land, double s, double d, double dc)
        {
            var (water, half) = At(s); double rb = Math.Abs(d) - half;
            double reach = MouthReach + 3.0 * Smooth(7.4, 9.5, dc); double nu = Smooth(0, 3.2, reach - rb);
            double hc = dc < 0 ? Lerp(ShoreLine * dc, Coast(land, dc), Smooth(0.3, 1.5, -dc)) : dc < ShoreW ? ShoreLine * dc : dc < SandEnd ? SandTop * Math.Pow(dc / SandEnd, 1.3) : Lerp(SandTop, land, Smooth(SandEnd, 7.5, dc));
            if (dc < 0) orig = hc; else if (rb < MouthReach) orig = Lerp(hc, orig, Smooth(7.0, 8.0, dc)); // 堤防と遊歩道の先（端の石の外）
            if (nu <= 0) return orig;
            double hr = rb >= 0 ? SMin(water + 0.52 * rb, land, 0.4) : water - 0.75 * (1 - Math.Exp(0.52 * rb / 0.75)); // 水ぎわの前後で、坂が同じ（水ぎわの線が、升ごとに波打たない）
            return Lerp(orig, SMin(hc, hr, 0.95), nu);
        }
        /// <summary>①海岸：海（沖へ深く）、砂浜（波打ち際 0m → 堤防の下 1.8m）、堤防と遊歩道（2.5m）。</summary>
        public static double Coast(double g, double dc)
        {
            if (dc < 0) return Math.Min(g, -0.5 * Smooth(0, 1.5, -dc) - Math.Min(6, -dc * 0.3));
            if (dc < SandEnd) return Math.Min(g, SandTop * Math.Pow(dc / SandEnd, 1.3));
            if (dc < PromIn) return Math.Min(g, PromLevel);
            return g;
        }
    }
}
