using System;
using System.Collections.Generic;
using System.Linq;

namespace PixelCity.Behavior
{
    public enum SignalLight { Green, Yellow, Red }

    /// <summary>
    /// 信号機（2026-12-08 まとめ作業 塊F）。時刻（ゲーム内の秒）だけで決まる。交差点ごとに、東西と南北の灯りを持つ。
    /// 1回り：東西 青150秒 → 黄20秒 → 両方赤10秒 → 南北 青100秒 → 黄20秒 → 両方赤10秒（合計310秒。等速でゲーム内の約5分＝実時間約5秒）。
    /// 交差点ごとに始まりをずらす（offset）。交わる向きが同時に青や黄になることはない（テストで確かめる）。
    /// </summary>
    public sealed class Signals
    {
        public const long EwGreen = 150, Yellow = 20, AllRed = 10, NsGreen = 100;
        public const long Cycle = EwGreen + Yellow + AllRed + NsGreen + Yellow + AllRed;
        public readonly List<Vec2> Crossings = new List<Vec2>();
        public readonly List<long> Offsets = new List<long>();

        public void Add(Vec2 crossing, long offset) { Crossings.Add(crossing); Offsets.Add(offset); }

        public int IndexOf(double x, double z)
        {
            for (int i = 0; i < Crossings.Count; i++) if (Math.Abs(Crossings[i].X - x) < 0.01 && Math.Abs(Crossings[i].Z - z) < 0.01) return i;
            return -1;
        }

        /// <summary>東西（ew＝true）か南北の灯り。</summary>
        public SignalLight Light(int index, bool ew, long time)
        {
            long t = ((time + Offsets[index]) % Cycle + Cycle) % Cycle;
            if (t < EwGreen) return ew ? SignalLight.Green : SignalLight.Red;
            t -= EwGreen;
            if (t < Yellow) return ew ? SignalLight.Yellow : SignalLight.Red;
            t -= Yellow;
            if (t < AllRed) return SignalLight.Red;
            t -= AllRed;
            if (t < NsGreen) return ew ? SignalLight.Red : SignalLight.Green;
            t -= NsGreen;
            if (t < Yellow) return ew ? SignalLight.Red : SignalLight.Yellow;
            return SignalLight.Red;
        }
    }

    /// <summary>車が止まる所（経路の上の距離）：信号機の停止線、一時停止の停止線。</summary>
    public sealed class StopPoint
    {
        public double S;            // 経路の始めからの距離（車の前の端が止まる位置）
        public int Signal = -1;     // 信号機の番号（-1 は一時停止）
        public bool Ew;             // 東西に走っているか（信号機の灯りを選ぶ）
        public Vec2 Crossing;       // 交差点の中心
    }

    /// <summary>車の経路：車線の上の折れ線（角は丸める）。loop なら終わりから始めへつながる。そうでなければ、終わりで始めへ戻る（マップの外で）。</summary>
    public sealed class CarRoute
    {
        public string Name;
        public readonly List<Vec2> Points = new List<Vec2>();
        readonly List<double> _acc = new List<double>();
        public readonly List<StopPoint> Stops = new List<StopPoint>();
        public bool Loop;
        public double Length => _acc.Count == 0 ? 0 : _acc[_acc.Count - 1];

        public void Finish()
        {
            if (Loop && Vec2.Distance(Points[0], Points[Points.Count - 1]) > 1e-6) Points.Add(Points[0]);
            _acc.Clear(); _acc.Add(0);
            for (int i = 1; i < Points.Count; i++) _acc.Add(_acc[i - 1] + Vec2.Distance(Points[i - 1], Points[i]));
        }

        public double Wrap(double s) { double l = Length; if (l <= 0) return 0; s %= l; return s < 0 ? s + l : s; }

        public Vec2 PositionAt(double s)
        {
            s = Wrap(s);
            int i = _acc.BinarySearch(s); if (i < 0) i = ~i - 1;
            i = Math.Max(0, Math.Min(i, Points.Count - 2));
            double seg = _acc[i + 1] - _acc[i];
            return seg <= 0 ? Points[i] : Vec2.Lerp(Points[i], Points[i + 1], (s - _acc[i]) / seg);
        }

        public Vec2 DirectionAt(double s)
        {
            var a = PositionAt(s - 0.05); var b = PositionAt(s + 0.05);
            var d = b - a; double l = d.Length;
            return l < 1e-9 ? new Vec2(1, 0) : d * (1 / l);
        }
    }

    public sealed class Car
    {
        public int Id;
        public string Kind;          // Prefab の名前（Car01_Red など）
        public CarRoute Route;
        public double S, Speed;      // 経路の上の距離（前の端ではなく中心）、速さ（マス／ゲーム内の秒）
        public double Length;
        public long StopWaitUntil = -1;
        public int ClearedStop = -1;  // 一時停止で止まり終えた停止線の番号（同じ停止線で2回止まらない）
        public string State = "走行";
        public Vec2 Position, Direction;
        // 2026-12-08 重さの対策と作り込みの見本 塊E：バス（バス停の位置で決まった時間止まる）
        public List<double> BusStopS;
        public int AtStop = -1, ServedStop = -1;
        public long DwellUntil = -1;
    }

    /// <summary>
    /// 車の動き（2026-12-08 まとめ作業 塊F）。Unity に依存しない。道路に沿った決まった経路を走り、次の物の手前で止まる・進むだけ：
    /// 前の車（同じ車線、前0〜4マスの中）、信号機の赤と黄（停止線の手前。黄は止まれる距離のときだけ止まる）、一時停止（停止線で一度止まり、交差点に車がいなければ進む）、
    /// 横断歩道の人（前0.6〜2.6マスの車線の上に人がいれば止まる）。渋滞の再現、追い越し、車線の変更はしない。左側通行。
    /// 速さ：最高 0.05マス／ゲーム内の秒（等速で実時間1秒に3マス＝12m）。加速 0.012、減速 0.03（マス／秒²）。2秒刻みで進める（決まった刻みなので、同じ種で同じ結果）。
    /// </summary>
    public sealed class Traffic
    {
        public const double MaxSpeed = 0.05, Accel = 0.012, Decel = 0.03, SubStep = 2;
        /// <summary>バスがバス停に止まる時間（ゲーム内の秒）。2026-12-08 塊E。</summary>
        public const long BusDwell = 40;
        public readonly List<Car> Cars = new List<Car>();
        public readonly List<CarRoute> Routes = new List<CarRoute>();
        public readonly Signals Signals = new Signals();
        readonly TownSpec _spec;

        public Traffic(TownSpec spec)
        {
            _spec = spec;
            int k = 0;
            foreach (var s in spec.Signals) Signals.Add(s, (k++) * 40);
        }

        // ---- 経路を作る ----
        const double Lane = 0.5;      // 車線の中心は道路の中心から ±0.5
        const double StopFromCenter = TownWorld.RoadBandHalf + 0.125 + 0.04; // 停止線の外の端（交差点の中心から）

        /// <summary>四角い周回（道路 x1・x2、z1・z2 で囲む。左回り：東→北→西→南。どの角も左折）。</summary>
        public CarRoute Loop(string name, double x1, double x2, double z1, double z2)
        {
            var r = new CarRoute { Name = name, Loop = true };
            var pts = new List<Vec2> { new Vec2(x1 + Lane, z1 + Lane), new Vec2(x2 - Lane, z1 + Lane), new Vec2(x2 - Lane, z2 - Lane), new Vec2(x1 + Lane, z2 - Lane) };
            AddRounded(r, pts, true);
            r.Finish();
            AddStops(r);
            Routes.Add(r);
            return r;
        }

        /// <summary>まっすぐ通り抜ける経路（マップの外から外へ）。east：東西の道路を東へ（false なら西へ）。</summary>
        public CarRoute ThroughEW(string name, double z, bool east)
        {
            var r = new CarRoute { Name = name };
            double zl = east ? z + Lane : z - Lane, a = -8, b = _spec.Width + 8;
            r.Points.Add(new Vec2(east ? a : b, zl)); r.Points.Add(new Vec2(east ? b : a, zl));
            r.Finish(); AddStops(r); Routes.Add(r);
            return r;
        }

        public CarRoute ThroughNS(string name, double x, bool north)
        {
            var r = new CarRoute { Name = name };
            double xl = north ? x - Lane : x + Lane, a = -8, b = _spec.Depth + 8;
            r.Points.Add(new Vec2(xl, north ? a : b)); r.Points.Add(new Vec2(xl, north ? b : a));
            r.Finish(); AddStops(r); Routes.Add(r);
            return r;
        }

        static void AddRounded(CarRoute r, List<Vec2> corners, bool loop)
        {
            const double rad = 0.6; const int n = 4;
            for (int i = 0; i < corners.Count; i++)
            {
                var c = corners[i]; var prev = corners[(i - 1 + corners.Count) % corners.Count]; var next = corners[(i + 1) % corners.Count];
                var d0 = c - prev; d0 = d0 * (1 / d0.Length); var d1 = next - c; d1 = d1 * (1 / d1.Length);
                var a = c - d0 * rad; var b = c + d1 * rad;
                for (int k = 0; k <= n; k++)
                {
                    double t = k / (double)n;
                    // 2次ベジエ（a, c, b）
                    var p = a * ((1 - t) * (1 - t)) + c * (2 * (1 - t) * t) + b * (t * t);
                    r.Points.Add(p);
                }
            }
        }

        /// <summary>経路が交差点に入る所ごとに、停止線を置く（信号機の交差点は灯りで、そのほかは南北に走るときだけ一時停止）。</summary>
        void AddStops(CarRoute r)
        {
            double len = r.Length;
            foreach (var cx in _spec.RoadX)
                foreach (var cz in _spec.RoadZ)
                {
                    var c = new Vec2(cx, cz);
                    // 経路を細かくたどり、交差点の停止線の四角（中心から StopFromCenter）に入る所を探す
                    bool inside = false;
                    for (double s = 0; s < len; s += 0.05)
                    {
                        var p = r.PositionAt(s);
                        bool now = Math.Abs(p.X - cx) < StopFromCenter && Math.Abs(p.Z - cz) < StopFromCenter;
                        if (now && !inside && s > 0.01)
                        {
                            var dir = r.DirectionAt(s);
                            bool ew = Math.Abs(dir.X) > Math.Abs(dir.Z);
                            int sig = Signals.IndexOf(cx, cz);
                            if (sig >= 0 || !ew) r.Stops.Add(new StopPoint { S = s, Signal = sig, Ew = ew, Crossing = c });
                        }
                        inside = now;
                    }
                }
            r.Stops.Sort((a, b) => a.S.CompareTo(b.S));
        }

        public Car AddCar(string kind, CarRoute route, double s, double length)
        {
            var car = new Car { Id = Cars.Count, Kind = kind, Route = route, S = route.Wrap(s), Length = length };
            car.Position = route.PositionAt(car.S); car.Direction = route.DirectionAt(car.S);
            Cars.Add(car);
            return car;
        }

        // ---- 進める ----
        /// <summary>seconds（ゲーム内の秒）だけ進める。pedestrians は人の位置（横断歩道の判定に使う）。</summary>
        public void Step(long now, long seconds, IReadOnlyList<Vec2> pedestrians)
        {
            for (long t = 0; t < seconds; t += (long)SubStep)
            {
                long time = now - seconds + t + (long)SubStep;
                foreach (var car in Cars) Move(car, time, pedestrians);
            }
        }

        void Move(Car car, long time, IReadOnlyList<Vec2> pedestrians)
        {
            var route = car.Route; double len = route.Length;
            double front = car.S + car.Length * 0.5;
            double limit = double.MaxValue; string why = "走行";

            // 一時停止で待っている
            if (car.StopWaitUntil >= 0)
            {
                var stop = route.Stops[car.ClearedStop];
                if (time < car.StopWaitUntil || CrossingBusy(car, stop.Crossing)) { car.Speed = 0; car.State = "一時停止"; return; }
                car.StopWaitUntil = -1;
            }

            // バス停（2026-12-08 塊E）：止まっている間は動かない。着いたら BusDwell 秒止まる
            if (car.BusStopS != null)
            {
                if (car.DwellUntil >= 0)
                {
                    if (time < car.DwellUntil) { car.Speed = 0; car.State = "バス停"; return; }
                    car.DwellUntil = -1; car.ServedStop = car.AtStop; car.AtStop = -1;
                }
                for (int k = 0; k < car.BusStopS.Count; k++)
                {
                    if (k == car.ServedStop) continue;
                    double ahead = Ahead(route, car.S, car.BusStopS[k]);
                    if (ahead < -0.05 || ahead > 4) continue;
                    if (ahead < 0.04 && car.Speed < 0.004) { car.AtStop = k; car.DwellUntil = time + BusDwell; car.Speed = 0; car.State = "バス停"; return; }
                    if (ahead >= 0 && ahead < limit) { limit = ahead; why = "バス停の手前"; }
                }
            }

            // 停止線
            for (int i = 0; i < route.Stops.Count; i++)
            {
                var st = route.Stops[i];
                double ahead = Ahead(route, front, st.S);
                if (ahead < -0.05 || ahead > 4) continue;
                if (st.Signal >= 0)
                {
                    var light = Signals.Light(st.Signal, st.Ew, time);
                    bool mustStop = light == SignalLight.Red || (light == SignalLight.Yellow && ahead > car.Speed * car.Speed / (2 * Decel) + 0.05);
                    if (mustStop && ahead >= 0 && ahead < limit) { limit = ahead; why = light == SignalLight.Red ? "信号待ち（赤）" : "信号待ち（黄）"; }
                }
                else if (car.ClearedStop != i)
                {
                    if (ahead >= 0 && ahead < 0.06 && car.Speed < 0.004)
                    {
                        car.ClearedStop = i; car.StopWaitUntil = time + 6; car.Speed = 0; car.State = "一時停止"; return;
                    }
                    if (ahead >= 0 && ahead < limit) { limit = ahead; why = "一時停止の手前"; }
                }
            }
            // 前の車（同じ車線：前の経路の上 0〜4マスの点から 0.3 以内）
            foreach (var other in Cars)
            {
                if (other == car) continue;
                if (Vec2.Distance(other.Position, car.Position) > 4.6) continue; // 遠い車は見ない（計算を減らす）
                for (double d = 0.2; d <= 4; d += 0.2)
                {
                    var p = route.PositionAt(car.S + d);
                    if (Vec2.Distance(p, other.Position) < 0.3)
                    {
                        double gap = d - car.Length * 0.5 - other.Length * 0.5 - 0.35;
                        if (gap < limit) { limit = Math.Max(0, gap); why = "前の車"; }
                        break;
                    }
                }
            }
            // 横断歩道の人（車線の上、前 0.6〜2.6）
            if (pedestrians != null)
                foreach (var ped in pedestrians)
                    if (Vec2.Distance(ped, car.Position) < 3.4 && OnRoad(ped))
                    for (double d = 0.6; d <= 2.6; d += 0.2)
                    {
                        var p = route.PositionAt(front + d);
                        if (Vec2.Distance(p, ped) < 0.45 && OnRoad(ped))
                        {
                            double gap = d - 0.6;
                            if (gap < limit) { limit = gap; why = "人が渡るのを待つ"; }
                            break;
                        }
                    }

            double target = limit == double.MaxValue ? MaxSpeed : Math.Min(MaxSpeed, Math.Sqrt(2 * Decel * Math.Max(0, limit - 0.02)));
            if (target < car.Speed) car.Speed = target; else car.Speed = Math.Min(target, car.Speed + Accel * SubStep);
            double move = car.Speed * SubStep;
            if (limit != double.MaxValue) move = Math.Min(move, Math.Max(0, limit));
            car.S += move;
            if (car.S >= len)
            {
                car.S = route.Loop ? car.S - len : 0; // 通り抜けの経路は、マップの外で始めへ戻る
                car.ClearedStop = -1;
            }
            // 一時停止の番号は、その停止線を過ぎたら戻す
            if (car.ClearedStop >= 0 && Ahead(route, car.S + car.Length * 0.5, route.Stops[car.ClearedStop].S) < -1.5) car.ClearedStop = -1;
            car.Position = route.PositionAt(car.S); car.Direction = route.DirectionAt(car.S);
            car.State = car.Speed < 0.002 && limit != double.MaxValue ? why : "走行";
        }

        /// <summary>経路の上で、from から to までの距離（前向き。周回の経路では回り込みも考える）。</summary>
        static double Ahead(CarRoute r, double from, double to)
        {
            double d = to - r.Wrap(from);
            if (r.Loop && d < -r.Length * 0.5) d += r.Length;
            return d;
        }

        bool OnRoad(Vec2 p)
        {
            if (_spec.RoadSegs.Count > 0) return _spec.OnRoadNetwork(p); // 2026-12-08 塊E：格子でない街
            foreach (var cx in _spec.RoadX) if (Math.Abs(p.X - cx) < TownWorld.RoadHalf + 0.05) return true;
            foreach (var cz in _spec.RoadZ) if (Math.Abs(p.Z - cz) < TownWorld.RoadHalf + 0.05) return true;
            return false;
        }

        /// <summary>交差点の中（中心から ±1.2）か、優先道路から近づく車（中心から 3.5 以内で、交差点へ向かう）がいるか。</summary>
        bool CrossingBusy(Car self, Vec2 c)
        {
            foreach (var o in Cars)
            {
                if (o == self) continue;
                var d = o.Position - c;
                if (Math.Abs(d.X) < 1.2 && Math.Abs(d.Z) < 1.2) return true;
                double dist = d.Length;
                if (dist < 3.5 && dist > 0.01 && o.Speed > 0.004 && (o.Direction.X * -d.X + o.Direction.Z * -d.Z) / dist > 0.7) return true;
            }
            return false;
        }

        /// <summary>
        /// B-2 の標準の車10台。経路：周回4つ（中心の区画のまわり、店の区画のまわり、北の住宅のまわり、街の大回り）と、
        /// 道路 S・M を通り抜ける4本、道路 B を南北に通り抜ける1本。車の種類は、乗用車4色、バン、トラック、バス。
        /// </summary>
        public static Traffic CreateStandard(TownSpec spec) => CreateStandard(spec, null);

        /// <summary>
        /// 2026-12-08 塊E：格子でない街。経路・停止線・車は、定義のとおり（エディタが道路の形から作った。左側通行の車線、交差点での曲がり方、信号機の組、一時停止）。
        /// 信号機の灯りは、組 0 を「東西」、組 1 を「南北」の時間で切り替える（交わる組が同時に青にならないことは、格子の街と同じ）。
        /// busStops があれば、バスの車（bus＝1）を、バス停（歩道の上の位置）にいちばん近い経路の位置で止める。
        /// </summary>
        public static Traffic CreateFromSpec(TownSpec spec, IList<Vec2> busStops)
        {
            var t = new Traffic(spec);
            foreach (var (name, loop, pts) in spec.Routes)
            {
                var r = new CarRoute { Name = name, Loop = loop };
                r.Points.AddRange(pts);
                r.Finish();
                t.Routes.Add(r);
            }
            foreach (var (route, s, signal, group, c) in spec.RouteStops)
                t.Routes[route].Stops.Add(new StopPoint { S = s, Signal = signal, Ew = group == 0, Crossing = c });
            foreach (var r in t.Routes) r.Stops.Sort((a, b) => a.S.CompareTo(b.S));
            foreach (var (kind, route, s, length, bus) in spec.Cars)
            {
                var car = t.AddCar(kind, t.Routes[route], s, length);
                if (bus && busStops != null)
                {
                    car.BusStopS = new List<double>();
                    var rr = t.Routes[route];
                    foreach (var p in busStops)
                    {
                        double bestS = 0, bestD = double.MaxValue;
                        for (double q = 0; q < rr.Length; q += 0.02) { double d = Vec2.Distance(rr.PositionAt(q), p); if (d < bestD) { bestD = d; bestS = q; } }
                        car.BusStopS.Add(bestS);
                    }
                }
            }
            return t;
        }

        /// <summary>
        /// busStops があれば（2026-12-08 塊E）、バスを「道路 S を東へ」から「街の大回り」（左回り）へ移し、バス停（歩道の上の位置）に止める。
        /// </summary>
        public static Traffic CreateStandard(TownSpec spec, IList<Vec2> busStops)
        {
            var t = new Traffic(spec);
            double A = spec.RoadX[0], B = spec.RoadX[1], C = spec.RoadX[2], S = spec.RoadZ[0], M = spec.RoadZ[1], N = spec.RoadZ[2];
            var core = t.Loop("中心の区画のまわり（S・B・M・A）", A, B, S, M);
            var shops = t.Loop("店の区画のまわり（S・C・M・B）", B, C, S, M);
            var north = t.Loop("北の住宅のまわり（M・C・N・A）", A, C, M, N);
            var big = t.Loop("街の大回り（S・C・N・A）", A, C, S, N);
            var sEast = t.ThroughEW("道路 S を東へ", S, true);
            var sWest = t.ThroughEW("道路 S を西へ", S, false);
            var mWest = t.ThroughEW("道路 M を西へ", M, false);
            var bNorth = t.ThroughNS("道路 B を北へ", B, true);
            t.AddCar("Car01_Red", core, 0.5, 1.125);
            t.AddCar("Car01_White", core, core.Length * 0.5, 1.125);
            t.AddCar("Van01", shops, 2.0, 1.1875);
            t.AddCar("Car01_Blue", north, 3.0, 1.125);
            t.AddCar("Car01_Silver", big, 10.0, 1.125);
            t.AddCar("Truck01", big, big.Length * 0.55, 1.5);
            if (busStops == null) t.AddCar("Bus01", sEast, 4.0, 2.75);
            else
            {
                var bus = t.AddCar("Bus01", big, big.Length * 0.25, 2.75);
                bus.BusStopS = new List<double>();
                foreach (var p in busStops)
                {
                    double bestS = 0, bestD = double.MaxValue;
                    for (double s = 0; s < big.Length; s += 0.02) { double d = Vec2.Distance(big.PositionAt(s), p); if (d < bestD) { bestD = d; bestS = s; } }
                    bus.BusStopS.Add(bestS);
                }
            }
            t.AddCar("Car01_White", sWest, 12.0, 1.125);
            t.AddCar("Car01_Red", mWest, 20.0, 1.125);
            t.AddCar("Car01_Silver", bNorth, 6.0, 1.125);
            return t;
        }
    }
}
