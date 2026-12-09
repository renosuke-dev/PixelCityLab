using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// 2026-12-09 人物と車の直し 塊G：高低差のある街の候補（NewTown_G）の、地面の高さの決まり（位置を入れると高さが返る）。
    /// Unity に依存しない（テストと、エディタの作り方と、街の暮らしの画面が、同じ式を使う）。単位はマス（1マス＝4m）、高さもマス。
    /// - 道の高さ Road：街の中心（南）を 0 に、北へゆるく上る（z 14〜36 で +0.6、36〜60 で +0.36）、東（川の側）へ少し下る（−0.25）、マップの外の北は丘と山のふもとへ続けて上る、
    ///   南西（海の側。x＋z が小さい所）は海沿いの遊歩道（x＋z＝−18.5）で −0.5、海の水面 −0.65 へ下る。学校（校舎・前庭・運動場）は、まわりより 0.25（1m）高い平らな台地。
    /// - 地面の高さ Ground：道の高さに、川の溝を足す。川（x＝RiverX の南北の流れ）の水面は、岸の高さより 0.4（1.6m）低く、水面の幅の半分 RiverHalf、両岸は BankW の土手で下りる。
    ///   道が川を渡る所は、橋（Bridges）。橋の上は道の高さのまま（溝を足さない）。
    /// - 交差点：中（半径−0.3）では坂を 6割ゆるめ、2.5 の幅で元の坂へつなぐ（★完全に平らにすると、交差点の間の短い道が 8% を超えるため）。
    /// - 坂の傾き：歩く網と車の経路の上で最大 約 7%（100m で 7m）。指示の目安（8%）以内。
    /// </summary>
    public sealed class TownHeights
    {
        public double RiverX = 44.6, RiverHalf = 1.6, BankW = 1.0, RiverDepth = 0.4, BedBelowWater = 0.12;
        public double SchoolX0 = -15.6, SchoolX1 = -1.2, SchoolZ0 = 27.25, SchoolZ1 = 41.0, SchoolRise = 0.25, SchoolEdge = 0.3;
        public double SeaLevel = -0.65;
        /// <summary>地形の上り下り（マス）：北へ（z 14〜36、36〜60）、マップの外の北（70〜110）、東の川の側へ（x 26〜40）、南西の海へ（x＋z −4〜−18.5 で遊歩道まで、−18.5〜−23.5 で水面まで）。</summary>
        public double NorthRise1 = 0.6, NorthRise2 = 0.36, FarRise = 0.6, EastDrop = 0.25, SeaDrop1 = 0.5, SeaDrop2 = 0.15;
        /// <summary>交差点：中心と半径。中心から半径＋JunctionFlat までは中心の高さで平ら、そこから JunctionBlend の幅で、まわりの坂へつなぐ。</summary>
        public readonly List<(Vec2 c, double r)> Junctions = new List<(Vec2, double)>();
        public double JunctionFlat = -0.3, JunctionBlend = 2.5; // ★2026-12-09：交差点の中を完全に平らにすると、交差点の間の短い道が 8% を超えるため、坂を 6割ゆるめる（JunctionStrength 0.6）
        /// <summary>橋（道が川を渡る所）：中心、道の向き（単位ベクトル）、長さの半分、幅の半分。</summary>
        public readonly List<(Vec2 c, Vec2 dir, double half, double width)> Bridges = new List<(Vec2, Vec2, double, double)>();

        public static double Smooth(double a, double b, double x)
        {
            double t = (x - a) / (b - a); if (t < 0) t = 0; if (t > 1) t = 1;
            return t * t * (3 - 2 * t);
        }

        /// <summary>学校の台地を入れる前の、地形の高さ（道の高さの元）。</summary>
        public double Base(double x, double z)
        {
            double h = NorthRise1 * Smooth(14, 36, z) - EastDrop * Smooth(26, 40, x) + NorthRise2 * Smooth(36, 60, z) + FarRise * Smooth(70, 110, z);
            double s = x + z;
            h += -SeaDrop1 * Smooth(-4, -18.5, s) - SeaDrop2 * Smooth(-18.5, -23.5, s);
            return h;
        }

        /// <summary>交差点をゆるめた地形の高さ：交差点の中（半径＋JunctionFlat）では、坂を JunctionStrength の割合だけ中心の高さへ寄せる（1 で平ら）。そこから JunctionBlend の幅で元の坂へ。重なる所は重みで平均。</summary>
        public double JunctionStrength = 0.6;
        public double Flat(double x, double z)
        {
            double b = Base(x, z); if (Junctions.Count == 0) return b;
            double acc = 0, sw = 0;
            foreach (var (c, r) in Junctions)
            {
                double dx = x - c.X, dz = z - c.Z; double r0 = Math.Max(0, r + JunctionFlat), r1 = r0 + JunctionBlend;
                if (dx * dx + dz * dz >= r1 * r1) continue;
                double w = 1 - Smooth(r0, r1, Math.Sqrt(dx * dx + dz * dz)); if (w <= 0) continue;
                acc += w * (Base(c.X, c.Z) - b); sw += w;
            }
            if (sw <= 0) return b;
            return b + JunctionStrength * acc / Math.Max(1, sw);
        }

        /// <summary>学校の台地の重み（中で 1、外へ SchoolEdge で 0）。</summary>
        public double SchoolWeight(double x, double z)
        {
            double dx = Math.Max(Math.Max(SchoolX0 - x, x - SchoolX1), 0), dz = Math.Max(Math.Max(SchoolZ0 - z, z - SchoolZ1), 0);
            double d = Math.Sqrt(dx * dx + dz * dz);
            return 1 - Smooth(0, SchoolEdge, d);
        }

        public double SchoolLevel => Base((SchoolX0 + SchoolX1) * 0.5, SchoolZ0) + SchoolRise;

        /// <summary>道（車道・歩道・広場・建物の敷地）の高さ。川の溝は足さない（橋の上もこの高さ）。</summary>
        public double Road(double x, double z)
        {
            double w = SchoolWeight(x, z);
            double b = Flat(x, z);
            return b + (SchoolLevel - b) * w;
        }

        /// <summary>川の水面の高さ（岸の高さより RiverDepth 低い。南へ下る）。海の水面より下がらない（下流で海と同じ高さになる）。</summary>
        public double RiverWater(double z) => Math.Max(Road(RiverX + RiverHalf + BankW, z) - RiverDepth, SeaLevel);

        /// <summary>川の溝の重み（水面の所で 1、土手の上の端で 0）。</summary>
        public double ChannelWeight(double x) => 1 - Smooth(RiverHalf, RiverHalf + BankW, Math.Abs(x - RiverX));

        /// <summary>地面（芝・土・砂）の高さ：道の高さに川の溝を足す。</summary>
        public double Ground(double x, double z)
        {
            double r = Road(x, z);
            double w = ChannelWeight(x);
            if (w <= 0) return r;
            double bed = RiverWater(z) - BedBelowWater;
            return r + (bed - r) * w;
        }

        public bool InRiverCorridor(double x) => Math.Abs(x - RiverX) < RiverHalf + BankW;

        /// <summary>点が橋の上（橋の長さと幅の中）か。</summary>
        public bool OnBridge(Vec2 p, double margin = 0)
        {
            foreach (var (c, d, half, width) in Bridges)
            {
                var v = p - c; double along = v.X * d.X + v.Z * d.Z, across = -v.X * d.Z + v.Z * d.X;
                if (Math.Abs(along) <= half + margin && Math.Abs(across) <= width + margin) return true;
            }
            return false;
        }

        /// <summary>道の線分（a〜b）が、川の溝を渡る所を求める（橋の置き場所）。返すのは、川の中心線との交点と、道の向き。</summary>
        public bool CrossesRiver(Vec2 a, Vec2 b, out Vec2 at, out Vec2 dir)
        {
            at = default; dir = default;
            if ((a.X - RiverX) * (b.X - RiverX) > 0) return false;
            double t = (RiverX - a.X) / (b.X - a.X);
            at = Vec2.Lerp(a, b, t); var d = b - a; double len = d.Length; dir = new Vec2(d.X / len, d.Z / len);
            return true;
        }

        /// <summary>街の暮らしの定義（交差点と道の線分）から、高さの決まりを作る（交差点をゆるめ、橋を架ける）。テストと、エディタの作り方が使う。</summary>
        public static TownHeights ForTown(TownSpec spec, double sideWalk = 0.0625 + 0.5)
        {
            var h = new TownHeights();
            h.Junctions.AddRange(spec.Junctions);
            h.BuildBridges(spec.RoadSegs, sideWalk);
            return h;
        }

        /// <summary>道の線分の一覧から、橋を作る（同じ所の重複は1つにまとめる）。橋の長さの半分は、溝の幅を道の向きに沿って測り、両岸へ 0.3 足す。</summary>
        public void BuildBridges(IEnumerable<(Vec2 a, Vec2 b, double half)> roadSegs, double sideWalk)
        {
            Bridges.Clear();
            foreach (var (a, b, half) in roadSegs)
            {
                if (!CrossesRiver(a, b, out var at, out var dir)) continue;
                bool dup = false; foreach (var br in Bridges) if (Vec2.Distance(br.c, at) < 1.0) dup = true;
                if (dup) continue;
                double cos = Math.Abs(dir.X); if (cos < 0.2) cos = 0.2;
                double halfLen = (RiverHalf + BankW) / cos + 0.3;
                Bridges.Add((at, dir, halfLen, half + sideWalk));
            }
            // 2回目：道の帯（中心線から左右に幅の半分＋歩道）が溝にかかる所を、すべて橋の長さに入れる（斜めに渡る道・曲がる道で、橋の端が足りなくならないように）
            var segs = new List<(Vec2 a, Vec2 b, double half)>(roadSegs);
            for (int k = 0; k < Bridges.Count; k++)
            {
                var (c, d, halfLen, width) = Bridges[k]; double need = halfLen;
                foreach (var (a, b, half) in segs)
                {
                    var ab = b - a; double len = ab.Length; if (len < 1e-9) continue;
                    var nrm = new Vec2(-ab.Z / len, ab.X / len); int n = (int)Math.Ceiling(len / 0.1);
                    for (int i = 0; i <= n; i++)
                        for (int j = -4; j <= 4; j++)
                        {
                            var p = Vec2.Lerp(a, b, (double)i / n) + nrm * ((half + sideWalk) * j / 4.0);
                            if (!InRiverCorridor(p.X)) continue;
                            var v = p - c; double along = v.X * d.X + v.Z * d.Z, across = -v.X * d.Z + v.Z * d.X;
                            if (Math.Abs(across) > width + 1.0) continue;
                            need = Math.Max(need, Math.Abs(along) + 0.3);
                        }
                }
                Bridges[k] = (c, d, need, width);
            }
        }
    }
}
