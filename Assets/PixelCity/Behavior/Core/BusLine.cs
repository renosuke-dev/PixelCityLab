using System;
using System.Collections.Generic;

namespace PixelCity.Behavior
{
    /// <summary>
    /// バス（2026-12-08 重さの対策と作り込みの見本 塊E）：Traffic のバス（街の大回りを左回り）と、バス停（TownWorld.BusStopSpots）。
    /// 思考のコードが、乗るかどうかを見積もるときに使う（IBusService）。乗り降りは TownSimulation が、バスがバス停に止まっている間に行う。
    /// 見積もりの速さ：バスの最高の速さの 0.7倍（信号と前の車の分）。バス停ごとに BusDwell 秒止まる。
    /// </summary>
    public sealed class BusLine : IBusService
    {
        public readonly Traffic Traffic;
        public readonly Car Car;
        readonly List<Place> _stops;
        /// <summary>乗った人の数（記録用）。</summary>
        public int Boardings;
        const double SpeedFactor = 0.7;

        public BusLine(Traffic traffic, List<Place> stops)
        {
            Traffic = traffic;
            Car = traffic.Cars.Find(c => c.BusStopS != null);
            _stops = stops;
        }

        public int StopCount => _stops.Count;
        public Place Stop(int k) => _stops[k];

        double Along(double from, double to) { double l = Car.Route.Length, d = to - from; d %= l; return d < 0 ? d + l : d; }
        int StopsBetween(double from, double to) { int n = 0; foreach (var s in Car.BusStopS) { double a = Along(from, s); if (a > 0.05 && a < Along(from, to) - 0.05) n++; } return n; }
        double Minutes(double distance, int stops) => (distance / (Traffic.MaxSpeed * SpeedFactor) + stops * Traffic.BusDwell) / 60.0;

        /// <summary>1周の分（見積もり）。</summary>
        public double LoopMinutes => Minutes(Car.Route.Length, Car.BusStopS.Count);

        public double WaitMinutes(int k, double arriveAfterMinutes)
        {
            double s = Car.BusStopS[k];
            double untilBus = Car.AtStop == k ? 0 : Minutes(Along(Car.S, s), StopsBetween(Car.S, s)) + (Car.DwellUntil >= 0 ? Traffic.BusDwell / 60.0 : 0);
            while (untilBus < arriveAfterMinutes) untilBus += LoopMinutes;
            return untilBus - arriveAfterMinutes;
        }

        public double RideMinutes(int from, int to)
        {
            double a = Car.BusStopS[from], b = Car.BusStopS[to];
            return Minutes(Along(a, b), StopsBetween(a, b)) + Traffic.BusDwell / 60.0;
        }
    }
}
