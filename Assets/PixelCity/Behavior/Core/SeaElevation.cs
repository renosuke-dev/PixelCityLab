using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 2026-12-10（指示：海抜から作る地形）：位置（マス。1マス＝4m）を入れると、海抜（m）が返る関数。Unity の高さ（マス）は UnityY（海抜）＝（海抜 − 4.5m）÷4（街の土地が y 0 の近くになる）。
    /// 決める順番は、水が先、地面があと（相談役のメモ 3-1）：①海岸線（海面＝0m）→ ②川の道筋と水面の高さ → ③川のまわりの谷 → ④森の丘 → ⑤街の土地。
    /// - 海岸線：南西。x＋z が CoastLine の線の南西が海（ゆるく波打つ）。沖へゆるく深くなる。陸の側は、砂浜（0→1.5m）、堤防と遊歩道（3m）。
    /// - 川：北東の森の谷の源から、街の東の縁を回り、南へ下って、南西の海へ注ぐ。中心の線は、点を通るなめらかな曲線（Catmull-Rom）。幅は上流で細く、河口で広い。
    ///   水面は上流から河口へ、一度も上らずに下がる。途中に段（森の中の早瀬、街の北の堰）。曲がりの外側は深く岸が急、内側は浅い州。
    /// - 街：川と海の間の、ほぼ平らな土地（海抜 3.5〜6m。道の坂は 2% まで）。学校と運動場は西の外周の、1m 高い平らな土地。
    /// - 森の丘：北から北東。尾根と谷。川の上流は、その谷から出てくる。いちばん遠い尾根は北の遠く。
    /// 純粋な C#（Unity に依存しない）。テストとエディタの作り方が使う。
    /// </summary>
    public sealed class SeaElevation
    {
        public const double MetersPerUnit = 4.0;
        public const double RefMeters = 4.5;
        public static double UnityY(double meters) => (meters - RefMeters) / MetersPerUnit;

        // ---- 海 ----
        public double CoastLine = -30;                       // x＋z の値（この線より南西が海）
        public double PromLine = -18.5;                      // 遊歩道の内の縁（x＋z）
        /// <summary>2026-12-10 塊D：堤防の線と、遊歩道の内の縁（海岸線からの距離。マス）。</summary>
        public const double WallDc = 6.8, PromDc = 8.4;
        public double BeachTop = 1.5, PromHeight = 3.0;      // 砂浜のいちばん上、遊歩道の高さ（m）

        // ---- 街の土地 ----
        public double TownLow = 3.5, TownHigh = 6.0;         // 海の近くと、北東の端（m）
        public double SchoolX0 = -19.5, SchoolX1 = -1.5, SchoolZ0 = 26.5, SchoolZ1 = 42.0, SchoolRise = 1.0, SchoolEdge = 1.2;

        // ---- 森の丘 ----
        public double ForestStartZ = 62, ForestPeak = 34;    // 丘が始まる所、尾根のいちばん高い所（m）

        // ---- 川 ----
        /// <summary>川の中心の点（上流の源 → 河口の先）。x, z（マス）。</summary>
        public readonly List<(double x, double z)> RiverPts = new List<(double, double)>
        {
            (96, 136), (88, 124), (91, 111), (81, 101), (78, 89), (68, 81), (64, 69), (57, 57), (53, 44), (56, 30), (51, 15), (46, 1), (48, -13), (42, -28), (35, -42), (27, -54), (20, -66), (13, -77),
        };
        /// <summary>川に沿った距離（マス）ごとの、水面の高さ（m）と、川幅の半分（マス）。点の間は直線。段＝同じ所に2つの値。</summary>
        public readonly List<(double s, double water, double half)> Profile = new List<(double, double, double)>();
        public readonly List<(double s, string kind)> Steps = new List<(double, string)>();
        public readonly List<(double x, double z)> Line = new List<(double, double)>(); // なめらかにした中心の線（約 0.5 マスおき）
        public readonly List<double> LineS = new List<double>();
        public double Length => LineS.Count > 0 ? LineS[LineS.Count - 1] : 0;
        public double MouthS { get; private set; }
        public double TownReachS0 { get; private set; }  // 街のそば（護岸）の始まりと終わり
        public double TownReachS1 { get; private set; }

        public SeaElevation() { BuildLine(); BuildProfile(); }

        public static double Smooth(double a, double b, double x) { double t = (x - a) / (b - a); if (t < 0) t = 0; if (t > 1) t = 1; return t * t * (3 - 2 * t); }
        static double Lerp(double a, double b, double t) => a + (b - a) * t;

        void BuildLine()
        {
            Line.Clear(); LineS.Clear();
            for (int i = 0; i + 1 < RiverPts.Count; i++)
            {
                var p0 = RiverPts[Math.Max(0, i - 1)]; var p1 = RiverPts[i]; var p2 = RiverPts[i + 1]; var p3 = RiverPts[Math.Min(RiverPts.Count - 1, i + 2)];
                double seg = Math.Sqrt((p2.x - p1.x) * (p2.x - p1.x) + (p2.z - p1.z) * (p2.z - p1.z)); int n = Math.Max(2, (int)Math.Ceiling(seg / 0.5));
                for (int k = 0; k < n; k++)
                {
                    double t = (double)k / n, t2 = t * t, t3 = t2 * t;
                    double x = 0.5 * (2 * p1.x + (-p0.x + p2.x) * t + (2 * p0.x - 5 * p1.x + 4 * p2.x - p3.x) * t2 + (-p0.x + 3 * p1.x - 3 * p2.x + p3.x) * t3);
                    double z = 0.5 * (2 * p1.z + (-p0.z + p2.z) * t + (2 * p0.z - 5 * p1.z + 4 * p2.z - p3.z) * t2 + (-p0.z + 3 * p1.z - 3 * p2.z + p3.z) * t3);
                    Add(x, z);
                }
            }
            var last = RiverPts[RiverPts.Count - 1]; Add(last.x, last.z);
            void Add(double x, double z)
            {
                if (Line.Count > 0) { var q = Line[Line.Count - 1]; LineS.Add(LineS[LineS.Count - 1] + Math.Sqrt((x - q.x) * (x - q.x) + (z - q.z) * (z - q.z))); }
                else LineS.Add(0);
                Line.Add((x, z));
            }
        }

        /// <summary>水面の高さと幅：源（s＝0）20m・半幅 0.6 マス（幅 4.8m）、森の出口 7m・0.8、街のそば 3〜3.6m・1.5（幅 12m）、河口 0m・2.9（幅 23m）。段：森の中の早瀬（−1.6m）、街の北の堰（−0.6m）。</summary>
        void BuildProfile()
        {
            double L = Length;
            MouthS = L;
            for (int i = 0; i < Line.Count; i++) if (CoastDistance(Line[i].x, Line[i].z) < 0) { MouthS = LineS[i]; break; }
            double sForestExit = SAtZ(ForestStartZ + 4), sRapids = SAtZ(96), sWeir = SAtZ(46);
            TownReachS0 = SAtZ(ForestStartZ - 2); TownReachS1 = SAtZ(-26);
            Profile.Clear(); Steps.Clear();
            Profile.Add((0, 20.0, 0.6));
            Profile.Add((sRapids - 0.01, 14.2, 0.65)); Profile.Add((sRapids + 0.01, 12.6, 0.7)); Steps.Add((sRapids, "早瀬（石を並べた段）"));
            Profile.Add((sForestExit, 6.8, 0.85));
            Profile.Add((sWeir - 0.01, 3.6, 1.45)); Profile.Add((sWeir + 0.01, 3.0, 1.5)); Steps.Add((sWeir, "堰（石を積んだ段）"));
            Profile.Add((MouthS - 16, 1.0, 2.1));
            Profile.Add((MouthS, 0.0, 2.9));
            Profile.Add((L + 1, 0.0, 3.4));
        }

        public double SAtZ(double z) { double best = 0, bd = 1e9; for (int i = 0; i < Line.Count; i++) { double d = Math.Abs(Line[i].z - z); if (d < bd) { bd = d; best = LineS[i]; } } return best; }

        public (double water, double half) At(double s)
        {
            if (s <= Profile[0].s) return (Profile[0].water, Profile[0].half);
            for (int i = 0; i + 1 < Profile.Count; i++)
                if (s <= Profile[i + 1].s) { double t = (s - Profile[i].s) / Math.Max(1e-9, Profile[i + 1].s - Profile[i].s); return (Lerp(Profile[i].water, Profile[i + 1].water, t), Lerp(Profile[i].half, Profile[i + 1].half, t)); }
            var l = Profile[Profile.Count - 1]; return (l.water, l.half);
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

        /// <summary>中心の線にいちばん近い点：川に沿った距離 s、横の距離 d（下流へ向いて左が正）、その所の曲がり（左へ曲がると正）、中心の点。</summary>
        public (double s, double d, double curve, double x, double z) Nearest(double x, double z)
        {
            double bestD2 = 1e18; int bi = 0; double bt = 0;
            for (int i = 0; i + 1 < Line.Count; i++)
            {
                var a = Line[i]; var b = Line[i + 1];
                double minx = Math.Min(a.x, b.x) - 40, maxx = Math.Max(a.x, b.x) + 40; if (x < minx || x > maxx) continue;
                double vx = b.x - a.x, vz = b.z - a.z, len2 = vx * vx + vz * vz;
                double t = len2 > 0 ? ((x - a.x) * vx + (z - a.z) * vz) / len2 : 0; if (t < 0) t = 0; if (t > 1) t = 1;
                double px = a.x + vx * t, pz = a.z + vz * t, d2 = (x - px) * (x - px) + (z - pz) * (z - pz);
                if (d2 < bestD2) { bestD2 = d2; bi = i; bt = t; }
            }
            if (bestD2 > 1e17) return (Length, 1e9, 0, Line[Line.Count - 1].x, Line[Line.Count - 1].z);
            var A = Line[bi]; var B = Line[bi + 1]; double dx = B.x - A.x, dz = B.z - A.z, len = Math.Sqrt(dx * dx + dz * dz); dx /= len; dz /= len;
            double cx = A.x + (B.x - A.x) * bt, cz = A.z + (B.z - A.z) * bt;
            double side = -dz * (x - cx) + dx * (z - cz);
            int i0 = Math.Max(0, bi - 6), i1 = Math.Min(Line.Count - 2, bi + 6);
            double ax = Line[i0 + 1].x - Line[i0].x, az = Line[i0 + 1].z - Line[i0].z, bx = Line[i1 + 1].x - Line[i1].x, bz = Line[i1 + 1].z - Line[i1].z;
            double curve = Math.Atan2(ax * bz - az * bx, ax * bx + az * bz);
            return (LineS[bi] + len * bt, Math.Sqrt(bestD2) * (side >= 0 ? 1 : -1), curve, cx, cz);
        }

        /// <summary>海岸線からの距離（マス。陸の側が正）。線は、ゆるく波打つ。</summary>
        public double CoastDistance(double x, double z) => (x + z - CoastLine) / Math.Sqrt(2) + 0.8 * Math.Sin(0.11 * (x - z));

        public double SchoolWeight(double x, double z)
        {
            double dx = Math.Max(Math.Max(SchoolX0 - x, x - SchoolX1), 0), dz = Math.Max(Math.Max(SchoolZ0 - z, z - SchoolZ1), 0);
            return 1 - Smooth(0, SchoolEdge, Math.Sqrt(dx * dx + dz * dz));
        }

        /// <summary>⑤街の土地（川と海と丘を除いた、ゆるい傾きの土地。m）。芝・建物の高さはこれ（学校の台地を含む）。</summary>
        public double Land(double x, double z) => RoadLand(x, z) + SchoolRise * SchoolWeight(x, z);

        /// <summary>道（車道・縁石・歩道）の高さ（m）：街の土地から、学校の台地を除いた物。学校のまわりの道に、台地の縁の坂が入らないように（2026-12-10 塊B）。</summary>
        public double RoadLand(double x, double z)
        {
            double t = Lerp(TownLow, TownHigh, Smooth(-20, 130, x + z));
            double c = x + z;
            // 街から離れた所は、ゆるい起伏（長いまっすぐな等高線にしない。街のまわり 12 マスと、海の近くは平らのまま）
            double away = Math.Max(0, Math.Sqrt((x - 18.5) * (x - 18.5) + (z - 18) * (z - 18)) - 26); // 街の真ん中からの距離（丸く）
            t += Smooth(12, 30, away) * Smooth(PromLine + 4, PromLine + 18, c) * 0.9 * Math.Sin(x * 0.07 + 0.5) * Math.Sin(z * 0.05 + 1.1);
            if (c < PromLine) t = Lerp(PromHeight, t, Smooth(PromLine - 0.6, PromLine + 2.5, c));
            return t;
        }

        /// <summary>④森の丘（m。Land に足す）：北から北東へ高くなる。尾根の線と、その間の谷。</summary>
        public double Hills(double x, double z)
        {
            double v = z + 0.25 * (x - 30);   // 上りの向き
            double up = Smooth(ForestStartZ, ForestStartZ + 70, v);
            if (up <= 0) return 0;
            double u = x - 0.25 * z;            // 等高線の向き
            // 尾根と谷：下りの向き（南西）へ伸びる尾根と、その間の谷（斜面を下る水が作る形）。卵のパックのような丸い山の並びにしない
            double r1 = 1 - Math.Abs(Math.Sin(u * 0.075 + 0.8 * Math.Sin(v * 0.035)));
            double r2 = 1 - Math.Abs(Math.Sin(u * 0.16 + 1.3 + 0.6 * Math.Sin(v * 0.05)));
            double ridge = 0.45 + 0.4 * r1 + 0.15 * r2;
            double far = Smooth(150, 185, z) * 22 * (0.85 + 0.15 * Math.Sin(x * 0.05));
            return up * ForestPeak * ridge + far;
        }

        /// <summary>川の横の断面の決まり（s の所）：護岸（街のそば）か、曲がりの外側か。</summary>
        public bool TownReach(double s) => TownWeight(s) > 0.5;
        /// <summary>街のそば（護岸）の重み。始まりと終わりの前後 4 マスで、なめらかに変わる（岸の形が段にならないように）。</summary>
        public double TownWeight(double s) => Smooth(TownReachS0 - 4, TownReachS0 + 4, s) * (1 - Smooth(TownReachS1 - 4, TownReachS1 + 4, s));

        /// <summary>③川の谷を入れた地面（m）。land＝その所の、川がないときの地面。</summary>
        public double RiverGround(double land, double s, double d, double curve, double z)
        {
            var (water, half) = At(s); double ad = Math.Abs(d);
            double tw = TownWeight(s);
            bool outer = Math.Abs(curve) > 0.12 && Math.Sign(d) == -Math.Sign(curve); // 曲がりの外側（左へ曲がるとき、右の岸）
            double depth = Lerp(0.6, 0.9, tw); depth += (1 - tw) * (outer ? 0.5 * Smooth(0.12, 0.6, Math.Abs(curve)) : -0.3 * Smooth(0.12, 0.6, Math.Abs(curve)));
            double bed = water - Math.Max(0.2, depth) * (1 - Math.Pow(Math.Min(1, ad / half), 2)) - 0.1;
            double bankTop = water + Lerp(1.0, 1.6, tw);
            double bankW = Lerp(outer ? 0.5 : 2.0, 0.12, tw);          // 護岸は立った壁、外側は急、内側はゆるい州
            double valleyW = Lerp(7.0 + 5.0 * Smooth(ForestStartZ, ForestStartZ + 40, z), 2.5, tw);
            // 河口の砂の州（左の岸寄り。水面から 15cm ほど出る）
            double bar = Smooth(MouthS - 10, MouthS - 6, s) * (1 - Smooth(MouthS - 1.5, MouthS + 1, s)); double u = d / half - 0.45;
            if (bar > 0 && Math.Abs(u) < 0.32) bed = Math.Max(bed, water - 0.35 + 0.5 * bar * (1 - (u / 0.32) * (u / 0.32)));
            if (ad <= half) return bed;
            if (ad <= half + bankW) { double tb = (ad - half) / bankW; return Lerp(water - 0.1, bankTop, 1 - (1 - tb) * (1 - tb)); } // 水ぎわで、すぐ水面より上へ（水があふれない）
            return Lerp(bankTop, land, Smooth(half + bankW, half + bankW + valleyW, ad));
        }

        /// <summary>川の谷が地面を変える幅（中心の線から。マス）。</summary>
        public double RiverReach(double s, double z) { var (_, half) = At(s); double tw = TownWeight(s); return half + Lerp(2.0, 0.12, tw) + Lerp(12.0, 2.5, tw); }

        /// <summary>海抜（m）。地面（芝・土・砂・森の地面・川底・海底）の高さ。</summary>
        public double Ground(double x, double z)
        {
            double g = Land(x, z) + Hills(x, z);
            var (s, d, curve, _, _) = Nearest(x, z);
            if (Math.Abs(d) < RiverReach(s, z)) g = RiverGround(g, s, d, curve, z);
            // ①海：海岸線から沖へ深く。陸の側は、砂浜（0 → BeachTop）、そのあと堤防の坂で遊歩道の高さへ
            // 2026-12-10 塊D：砂浜（波打ち際 0m → 砂浜のいちばん上 1.5m）、堤防（海岸線から WallDc。石の壁）、遊歩道（WallDc〜PromDc、3m）
            double dc = CoastDistance(x, z);
            if (dc < WallDc) g = Math.Min(g, dc < 0 ? -0.5 - Math.Min(6, -dc * 0.3) : BeachTop * Smooth(0, WallDc - 0.4, dc));
            else if (dc < PromDc) g = Math.Min(g, PromHeight + Math.Max(0, g - PromHeight) * Smooth(PromDc - 0.6, PromDc, dc));
            return g;
        }

        /// <summary>川の水面の高さ（m）。川の外は NaN。</summary>
        public double RiverWater(double x, double z) { var (s, d, _, _, _) = Nearest(x, z); var (w, h) = At(s); return Math.Abs(d) <= h + 0.3 && s <= MouthS + 6 ? w : double.NaN; }
    }
}
