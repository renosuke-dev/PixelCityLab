using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-2 の街の定義（2026-12-08 まとめ作業 塊F）。32棟の標準の街（StandardTownLayout）から、エディタの処理が書き出した文字の表
    /// （Assets/PixelCity/Behavior/Town/TownSpec_StandardTown.txt）を読む。シーン・テスト・行動の記録は、この同じ定義から作る。
    /// Unity に依存しない（思考のコードと同じく、テストで確かめられるように）。
    /// 1行1項目、タブ区切り：
    ///   size	幅	奥行き
    ///   roadx	x（南北の道路の中心）   roadz	z（東西の道路の中心）
    ///   signal	x	z（信号機のある交差点）
    ///   place	名前	種類（home/work/restaurant）	定員	中心x	中心z	幅	奥行き	高さ	入口x	入口z	外向きx	外向きz	営業時間（7:30-10:30,11:30-14:00。空はいつでも）	Prefab
    /// </summary>
    public sealed class TownSpec
    {
        public double Width, Depth;
        public readonly List<double> RoadX = new List<double>(), RoadZ = new List<double>();
        public readonly List<Vec2> Signals = new List<Vec2>();
        public readonly List<PlaceSpec> Places = new List<PlaceSpec>();
        /// <summary>行き先の席（2026-12-08 塊E）：公園と広場のベンチ、カフェのテラスと屋上の席、公園の小道。</summary>
        public readonly List<SpotSpec> Spots = new List<SpotSpec>();

        /// <summary>
        /// 席1つ分。kind：bench（座る）、cafe（テーブルを囲んで座る。営業時間は hoursOf の建物）、park（立つ）。
        /// 位置 x・z、高さ y（屋上）、向き（座った人が向く向き。cafe はテーブルの椅子が並ぶ向き）、席の数と間隔。
        /// </summary>
        public sealed class SpotSpec
        {
            public string Name, Kind, HoursOf;
            public Vec2 Position, Facing;
            public double Elevation, Spacing;
            public int Seats;
        }

        public sealed class PlaceSpec
        {
            public string Name, Prefab, Hours;
            public PlaceKind Kind;
            public int Capacity;
            public Vec2 Center, Size, Door, Outward;
            public double Height;
        }

        static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        static double D(string s) => double.Parse(s, Ci);
        static string F(double v) => v.ToString("0.#####", Ci);

        public bool IsSignal(double x, double z)
        {
            foreach (var s in Signals) if (Math.Abs(s.X - x) < 0.01 && Math.Abs(s.Z - z) < 0.01) return true;
            return false;
        }

        public static TownSpec Parse(string text)
        {
            var spec = new TownSpec();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var p = line.Split('\t');
                switch (p[0])
                {
                    case "size": spec.Width = D(p[1]); spec.Depth = D(p[2]); break;
                    case "wnode": case "wedge": case "pnode": case "snode": case "bstop": case "route": case "rstop": case "car": case "rseg": case "jct": spec.ParseNet(p); break;
                    case "roadx": spec.RoadX.Add(D(p[1])); break;
                    case "roadz": spec.RoadZ.Add(D(p[1])); break;
                    case "signal": spec.Signals.Add(new Vec2(D(p[1]), D(p[2]))); break;
                    case "spot":
                        spec.Spots.Add(new SpotSpec
                        {
                            Name = p[1], Kind = p[2], Position = new Vec2(D(p[3]), D(p[4])), Elevation = D(p[5]), Facing = new Vec2(D(p[6]), D(p[7])),
                            Seats = int.Parse(p[8], Ci), Spacing = D(p[9]), HoursOf = p.Length > 10 ? p[10] : "",
                        });
                        break;
                    case "place":
                        spec.Places.Add(new PlaceSpec
                        {
                            Name = p[1],
                            Kind = p[2] == "home" ? PlaceKind.Home : p[2] == "work" ? PlaceKind.Work : PlaceKind.Restaurant,
                            Capacity = int.Parse(p[3], Ci),
                            Center = new Vec2(D(p[4]), D(p[5])), Size = new Vec2(D(p[6]), D(p[7])), Height = D(p[8]),
                            Door = new Vec2(D(p[9]), D(p[10])), Outward = new Vec2(D(p[11]), D(p[12])),
                            Hours = p.Length > 13 ? p[13] : "", Prefab = p.Length > 14 ? p[14] : "",
                        });
                        break;
                }
            }
            return spec;
        }

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("# B-2 の街の定義（StandardTownLayout から書き出した。手で直さない）\n");
            sb.Append("size\t").Append(F(Width)).Append('\t').Append(F(Depth)).Append('\n');
            foreach (var x in RoadX) sb.Append("roadx\t").Append(F(x)).Append('\n');
            foreach (var z in RoadZ) sb.Append("roadz\t").Append(F(z)).Append('\n');
            foreach (var s in Signals) sb.Append("signal\t").Append(F(s.X)).Append('\t').Append(F(s.Z)).Append('\n');
            foreach (var p in Places)
            {
                string kind = p.Kind == PlaceKind.Home ? "home" : p.Kind == PlaceKind.Work ? "work" : "restaurant";
                sb.Append("place\t").Append(p.Name).Append('\t').Append(kind).Append('\t').Append(p.Capacity.ToString(Ci)).Append('\t')
                  .Append(F(p.Center.X)).Append('\t').Append(F(p.Center.Z)).Append('\t').Append(F(p.Size.X)).Append('\t').Append(F(p.Size.Z)).Append('\t')
                  .Append(F(p.Height)).Append('\t').Append(F(p.Door.X)).Append('\t').Append(F(p.Door.Z)).Append('\t')
                  .Append(F(p.Outward.X)).Append('\t').Append(F(p.Outward.Z)).Append('\t').Append(p.Hours ?? "").Append('\t').Append(p.Prefab ?? "").Append('\n');
            }
            foreach (var s in Spots)
                sb.Append("spot\t").Append(s.Name).Append('\t').Append(s.Kind).Append('\t').Append(F(s.Position.X)).Append('\t').Append(F(s.Position.Z)).Append('\t')
                  .Append(F(s.Elevation)).Append('\t').Append(F(s.Facing.X)).Append('\t').Append(F(s.Facing.Z)).Append('\t').Append(s.Seats.ToString(Ci)).Append('\t')
                  .Append(F(s.Spacing)).Append('\t').Append(s.HoursOf ?? "").Append('\n');
            WriteNet(sb);
            return sb.ToString();
        }


        // ---- 2026-12-08 Phase 2 光の反映と街角の作り込み 塊E：格子でない街（T2 を直した物）の網と車の経路 ----
        // エディタの処理（TownShapeLifeExport）が、街の道路の形から作って書き出す。あれば、TownWorld と Traffic は格子の代わりにこれを使う。
        //   wnode	x	z                              歩く網の点
        //   wedge	a	b	cross（1＝横断歩道）            歩く網の線
        //   pnode	建物の番号	点                        建物の入口の点（place の順の番号）
        //   snode	席の番号	点                          席の点（spot の順の番号）
        //   bstop	名前	x	z	外向きx	外向きz	点        バス停
        //   route	名前	loop（1＝周回）	x,z;x,z;…        車の経路（車線の上の折れ線。左側通行）
        //   rstop	経路の番号	s	信号機の番号（-1＝一時停止）	組（0・1）	交差点x	交差点z   停止線
        //   car	種類	経路の番号	s	長さ	bus（1＝バス）       車
        //   rseg	x1	z1	x2	z2	車道の幅の半分                 車道（人が道路の上にいるかの判定）
        //   jct	x	z	半径                               交差点（同じく）
        public readonly List<Vec2> WalkNodes = new List<Vec2>();
        public readonly List<(int a, int b, bool cross)> WalkEdges = new List<(int, int, bool)>();
        public readonly Dictionary<int, int> PlaceNodes = new Dictionary<int, int>(), SpotNodes = new Dictionary<int, int>();
        public readonly List<(string name, Vec2 pos, Vec2 outward, int node)> BusStops = new List<(string, Vec2, Vec2, int)>();
        public readonly List<(string name, bool loop, List<Vec2> pts)> Routes = new List<(string, bool, List<Vec2>)>();
        public readonly List<(int route, double s, int signal, int group, Vec2 c)> RouteStops = new List<(int, double, int, int, Vec2)>();
        public readonly List<(string kind, int route, double s, double length, bool bus)> Cars = new List<(string, int, double, double, bool)>();
        public readonly List<(Vec2 a, Vec2 b, double half)> RoadSegs = new List<(Vec2, Vec2, double)>();
        public readonly List<(Vec2 c, double r)> Junctions = new List<(Vec2, double)>();
        public bool HasNetwork => WalkNodes.Count > 0;

        /// <summary>人が車道の上にいるか（車道の折れ線から幅の半分＋0.05 以内か、交差点の中）。</summary>
        public bool OnRoadNetwork(Vec2 p)
        {
            foreach (var (c, r) in Junctions) if (Vec2.Distance(p, c) < r) return true;
            foreach (var (a, b, half) in RoadSegs)
            {
                var ab = b - a; double l2 = ab.X * ab.X + ab.Z * ab.Z; if (l2 < 1e-9) continue;
                double t = Math.Max(0, Math.Min(1, ((p.X - a.X) * ab.X + (p.Z - a.Z) * ab.Z) / l2));
                if (Vec2.Distance(p, a + ab * t) < half + 0.05) return true;
            }
            return false;
        }

        void ParseNet(string[] p)
        {
            switch (p[0])
            {
                case "wnode": WalkNodes.Add(new Vec2(D(p[1]), D(p[2]))); break;
                case "wedge": WalkEdges.Add((int.Parse(p[1], Ci), int.Parse(p[2], Ci), p[3] == "1")); break;
                case "pnode": PlaceNodes[int.Parse(p[1], Ci)] = int.Parse(p[2], Ci); break;
                case "snode": SpotNodes[int.Parse(p[1], Ci)] = int.Parse(p[2], Ci); break;
                case "bstop": BusStops.Add((p[1], new Vec2(D(p[2]), D(p[3])), new Vec2(D(p[4]), D(p[5])), int.Parse(p[6], Ci))); break;
                case "route":
                {
                    var pts = new List<Vec2>();
                    foreach (var xz in p[3].Split(';')) { if (xz.Length == 0) continue; var q = xz.Split(','); pts.Add(new Vec2(D(q[0]), D(q[1]))); }
                    Routes.Add((p[1], p[2] == "1", pts)); break;
                }
                case "rstop": RouteStops.Add((int.Parse(p[1], Ci), D(p[2]), int.Parse(p[3], Ci), int.Parse(p[4], Ci), new Vec2(D(p[5]), D(p[6])))); break;
                case "car": Cars.Add((p[1], int.Parse(p[2], Ci), D(p[3]), D(p[4]), p[5] == "1")); break;
                case "rseg": RoadSegs.Add((new Vec2(D(p[1]), D(p[2])), new Vec2(D(p[3]), D(p[4])), D(p[5]))); break;
                case "jct": Junctions.Add((new Vec2(D(p[1]), D(p[2])), D(p[3]))); break;
            }
        }

        void WriteNet(StringBuilder sb)
        {
            foreach (var n in WalkNodes) sb.Append("wnode\t").Append(F(n.X)).Append('\t').Append(F(n.Z)).Append('\n');
            foreach (var e in WalkEdges) sb.Append("wedge\t").Append(e.a.ToString(Ci)).Append('\t').Append(e.b.ToString(Ci)).Append('\t').Append(e.cross ? "1" : "0").Append('\n');
            foreach (var kv in PlaceNodes) sb.Append("pnode\t").Append(kv.Key.ToString(Ci)).Append('\t').Append(kv.Value.ToString(Ci)).Append('\n');
            foreach (var kv in SpotNodes) sb.Append("snode\t").Append(kv.Key.ToString(Ci)).Append('\t').Append(kv.Value.ToString(Ci)).Append('\n');
            foreach (var b in BusStops) sb.Append("bstop\t").Append(b.name).Append('\t').Append(F(b.pos.X)).Append('\t').Append(F(b.pos.Z)).Append('\t').Append(F(b.outward.X)).Append('\t').Append(F(b.outward.Z)).Append('\t').Append(b.node.ToString(Ci)).Append('\n');
            foreach (var r in Routes)
            {
                sb.Append("route\t").Append(r.name).Append('\t').Append(r.loop ? "1" : "0").Append('\t');
                foreach (var q in r.pts) sb.Append(F(q.X)).Append(',').Append(F(q.Z)).Append(';');
                sb.Append('\n');
            }
            foreach (var s in RouteStops) sb.Append("rstop\t").Append(s.route.ToString(Ci)).Append('\t').Append(F(s.s)).Append('\t').Append(s.signal.ToString(Ci)).Append('\t').Append(s.group.ToString(Ci)).Append('\t').Append(F(s.c.X)).Append('\t').Append(F(s.c.Z)).Append('\n');
            foreach (var c in Cars) sb.Append("car\t").Append(c.kind).Append('\t').Append(c.route.ToString(Ci)).Append('\t').Append(F(c.s)).Append('\t').Append(F(c.length)).Append('\t').Append(c.bus ? "1" : "0").Append('\n');
            foreach (var s in RoadSegs) sb.Append("rseg\t").Append(F(s.a.X)).Append('\t').Append(F(s.a.Z)).Append('\t').Append(F(s.b.X)).Append('\t').Append(F(s.b.Z)).Append('\t').Append(F(s.half)).Append('\n');
            foreach (var j in Junctions) sb.Append("jct\t").Append(F(j.c.X)).Append('\t').Append(F(j.c.Z)).Append('\t').Append(F(j.r)).Append('\n');
        }
        /// <summary>「7:30-10:30,11:30-14:00」を OpeningHours にする。空なら null（いつでも）。</summary>
        public static OpeningHours ParseHours(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            var h = new OpeningHours();
            foreach (var range in s.Split(','))
            {
                var ab = range.Split('-');
                var a = ab[0].Split(':'); var b = ab[1].Split(':');
                h.Add(int.Parse(a[0], Ci), int.Parse(a[1], Ci), int.Parse(b[0], Ci), int.Parse(b[1], Ci));
            }
            return h;
        }
    }
}
