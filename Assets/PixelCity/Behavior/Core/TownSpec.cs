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
                    case "roadx": spec.RoadX.Add(D(p[1])); break;
                    case "roadz": spec.RoadZ.Add(D(p[1])); break;
                    case "signal": spec.Signals.Add(new Vec2(D(p[1]), D(p[2]))); break;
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
            return sb.ToString();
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
