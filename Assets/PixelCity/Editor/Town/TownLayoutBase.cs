using System.Collections.Generic;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 街1つ分の配置の一覧の、共通の形（2026-12-08 まとめ作業 塊B）。
    /// 前回の標準の街（13棟、StandardTown13Layout）と、32棟の標準の街（StandardTownLayout）を、同じ作る処理（StandardTownBuilder・StandardTownGround）で作るために分けた。
    /// 自動で街を作る仕組みではない。中身（道路の位置、建物・設備・自然物の一覧）は、それぞれの街のクラスに書く。
    /// 座標：南西の角が原点、北が +Z。1マス＝1unit＝4m。道路は、車道2.0（8m）、縁石0.0625、歩道0.5（2m）。道路の帯（歩道の外の端から外の端まで）は3.125。
    /// 建物の向き（yaw）：0＝表が南（−Z）、180＝表が北、90＝表が西、−90＝表が東。
    /// </summary>
    public abstract class TownLayoutBase
    {
        public const float Curb = 0.0625f, Walk = 0.5f, Side = Curb + Walk, HalfLane = 1f, Dot = 1f / 128f;
        /// <summary>道路の帯の幅（歩道の外の端から外の端まで）。</summary>
        public const float RoadBand = 2f * (HalfLane + Side);
        /// <summary>カフェの前のテラスの上面（4ドット）。テラスの上の物の高さ。</summary>
        public const float Terrace = 0.03125f;

        /// <summary>アセットの名前の頭（例 StandardTown → Prefabs/StandardTownGround.prefab、Art/Models/StandardTownBuildings_Spec.asset）。</summary>
        public abstract string Prefix { get; }
        public abstract string ScenePath { get; }
        public abstract string Title { get; }
        /// <summary>マップの大きさ（x、z。0 から）。</summary>
        public abstract float Width { get; }
        public abstract float Depth { get; }
        /// <summary>地面（芝生と道路）を作る範囲。L1 で画面に地面の外が入らない広さ。</summary>
        public virtual Vector2 GroundMin => new Vector2(-45f, -45f);
        public virtual Vector2 GroundMax => new Vector2(65f, 65f);
        /// <summary>南北の道路の中心の x、東西の道路の中心の z。</summary>
        public abstract float[] RoadX { get; }
        public abstract float[] RoadZ { get; }
        /// <summary>信号機のある交差点（道路の中心の交点）。ほかの交差点は、南北の道路の側に一時停止。</summary>
        public abstract Vector2[] Signals { get; }
        public bool IsSignal(float x, float z) { foreach (var s in Signals) if (Mathf.Abs(s.x - x) < 0.01f && Mathf.Abs(s.y - z) < 0.01f) return true; return false; }

        public abstract Vector3 CafePosition { get; }
        /// <summary>TownLab のカフェの位置から、この街のカフェの位置への移動（カフェのまわりの物を、TownLab と同じ並びで置くため）。</summary>
        public Vector3 CafeShift => CafePosition - new Vector3(0.34375f, 0f, 1.71875f);
        /// <summary>L2 の基準：TownLab と同じく、交差点の南西の上から北東のカフェを見る（注視点はカフェの角の右、TownLab と同じ相対位置）。</summary>
        public Vector3 HomeFocus => new Vector3(1.75f, 0.75f, 1.0f) + CafeShift;
        public virtual float HomeYaw => 30f;
        /// <summary>L1 の距離（L1 の注視点は L2 と同じ）。</summary>
        public abstract float OverviewDistance { get; }
        /// <summary>L1 のときの注視点のずれ（CameraRig.overviewFocusOffset）。0 なら L1 も L2 と同じ注視点。</summary>
        public virtual Vector3 OverviewFocusOffset => Vector3.zero;
        /// <summary>夜の窓の明かりと、煙突の煙を作るか（2026-12-08 塊D。32棟の街だけ）。</summary>
        public virtual bool HasEffects => false;
        /// <summary>太陽を時刻から計算する街の光（TownSun。2026-12-08 光の反映 塊A。32棟の街だけ）。シーンには夕方 16:30 の光を保存する。</summary>
        public virtual bool UsesTownSun => false;
        /// <summary>芝生の短い草の種。</summary>
        public virtual int DecorSeed => 3;

        /// <summary>配置の図に書く、区画の種類の文字と位置。</summary>
        public abstract (string name, float x, float z)[] BlockLabels { get; }

        // ---- 舗装（地面の1ドット上に重ねる板） ----
        public enum PaveKind { Paving, Concrete }
        public struct Pave { public string label; public PaveKind kind; public Rect rect; public Pave(string l, PaveKind k, float x0, float z0, float x1, float z1) { label = l; kind = k; rect = Rect.MinMaxRect(x0, z0, x1, z1); } }

        public abstract List<Pave> Paves();
        public abstract List<NaturePlacement> Buildings();
        public abstract List<NaturePlacement> Props();
        public abstract List<NaturePlacement> NaturePlacements();
        public abstract List<PlantPatch> NaturePatches();
        /// <summary>止まった車（2026-12-08 まとめ作業 塊C）。シーンの子「車」の下に置く。</summary>
        public virtual List<NaturePlacement> Vehicles() => new List<NaturePlacement>();
        /// <summary>立った人物・座った人物（2026-12-08 まとめ作業 塊C）。シーンの子「人物」の下に置く。</summary>
        public virtual List<NaturePlacement> People() => new List<NaturePlacement>();

        // ---- 共通の小さな道具 ----
        protected static NaturePlacement P(string label, string prefab, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) =>
            new NaturePlacement { label = label, prefab = prefab, position = new Vector3(x, y, z), yaw = yaw, scale = scale };

        /// <summary>柵（長さ2.0・1.0・0.75）を、端から順に並べる。余りが0.75より短いときは、最後の1枚を端に合わせて重ねる。</summary>
        protected static void Fence(List<NaturePlacement> list, string label, float x0, float z0, float x1, float z1)
        {
            bool alongX = Mathf.Abs(x1 - x0) >= Mathf.Abs(z1 - z0);
            float len = alongX ? x1 - x0 : z1 - z0, t = 0f; int n = 0;
            while (len - t > 0.05f)
            {
                float rest = len - t, piece = rest >= 2f ? 2f : rest >= 1f ? 1f : 0.75f;
                if (rest < 0.75f) t = len - 0.75f;
                string prefab = piece == 2f ? "Fence01_200" : piece == 1f ? "Fence01_100" : "Fence01_075";
                list.Add(alongX ? P($"{label}{++n}", prefab, x0 + t, z0, 0f) : P($"{label}{++n}", prefab, x0, z0 + t, -90f));
                t += piece;
            }
        }

        protected static PlantPatch Pt(string label, PlantCardKind kind, float x, float z, float radius, int count, int seed, float baseHeight, params float[] weights) =>
            new PlantPatch { label = label, kind = kind, center = new Vector2(x, z), radius = radius, count = count, seed = seed, baseHeight = baseHeight, variantWeights = new List<float>(weights) };
        protected static PlantPatch Bed(string label, float x, float z, float yaw, Vector2 box, int count, int seed, float baseHeight, params float[] weights) =>
            new PlantPatch { label = label, kind = PlantCardKind.FlowerLarge, center = new Vector2(x, z), box = box, yaw = yaw, count = count, seed = seed, even = true, baseHeight = baseHeight, variantWeights = new List<float>(weights) };
    }
}
