using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Jobs;

namespace PixelCity.BoardGpu
{
    /// <summary>
    /// 2026-12-11（海辺の町を軽くする 塊B）：木の「影を落とす見えない芯」を、風に合わせて動かす処理を、1か所にまとめる（再生中だけ）。
    /// 調べたこと：海辺の町の再生中、PixelBillboardsGpu.LateUpdate（芯の位置を Transform に1つずつ書く。木 約800本 × 芯 4つ）が、
    /// メインスレッドで約 4.6ms を使っていた。
    /// - 位置の計算は、前の LateUpdate と同じ式（PixelBillboardsGpu.ComputeFollowers）。書き込みだけを、Unity の標準の
    ///   TransformAccessArray のジョブで、まとめて行う（描く前に終える。同じフレームの同じ値）。
    /// - 板の計算が CPU のとき（9キー）は、何もしない（今までどおり PixelBillboards が動かす）。風が止まったら、芯を元の位置（0）に戻す。
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class BoardFollowerRunner : MonoBehaviour
    {
        static BoardFollowerRunner s_runner;
        static readonly List<PixelBillboardsGpu> s_boards = new List<PixelBillboardsGpu>();
        static bool s_dirty;

        TransformAccessArray _taa;
        NativeArray<Vector3> _native;
        Vector3[] _pos = new Vector3[0];
        readonly List<(PixelBillboardsGpu b, int offset, List<int> idx)> _slices = new List<(PixelBillboardsGpu, int, List<int>)>();
        bool _moved;

        struct SetLocalPosition : IJobParallelForTransform
        {
            [ReadOnly] public NativeArray<Vector3> pos;
            public void Execute(int index, TransformAccess t) => t.localPosition = pos[index];
        }

        public static void Add(PixelBillboardsGpu b)
        {
            if (!Application.isPlaying || s_boards.Contains(b)) return;
            s_boards.Add(b); s_dirty = true;
            if (s_runner == null)
            {
                var go = new GameObject("芯を動かす（BoardFollowerRunner）") { hideFlags = HideFlags.HideInHierarchy | HideFlags.NotEditable }; // シーンの中に置く（再生を止めると、シーンと一緒に消える）
                s_runner = go.AddComponent<BoardFollowerRunner>();
            }
        }

        public static void Remove(PixelBillboardsGpu b) { if (s_boards.Remove(b)) s_dirty = true; }

        void OnDestroy() { Dispose(); if (s_runner == this) s_runner = null; }

        void Dispose()
        {
            if (_taa.isCreated) _taa.Dispose();
            if (_native.IsCreated) _native.Dispose();
        }

        void Rebuild()
        {
            s_dirty = false; Dispose(); _slices.Clear();
            var list = new List<Transform>();
            for (int k = s_boards.Count - 1; k >= 0; k--) if (s_boards[k] == null) s_boards.RemoveAt(k);
            foreach (var b in s_boards)
            {
                var fs = b.Followers; if (fs == null) continue;
                var idx = new List<int>();
                for (int i = 0; i < fs.Count; i++) if (fs[i] != null) { idx.Add(i); list.Add(fs[i]); }
                if (idx.Count > 0) _slices.Add((b, list.Count - idx.Count, idx));
            }
            _pos = new Vector3[list.Count];
            for (int i = 0; i < list.Count; i++) _pos[i] = list[i].localPosition; // 今の位置から（遠くて計算しない木は、この値のまま）
            _taa = new TransformAccessArray(list.ToArray());
            _native = new NativeArray<Vector3>(list.Count, Allocator.Persistent);
        }

        void LateUpdate()
        {
            if (!PixelBillboardsGpu.On) return;
            if (s_dirty) Rebuild();
            if (_pos.Length == 0) return;
            if (!PixelWind.TryGet(out var wind) || wind.Strength <= 0f)
            {
                // 前の ResetFollowers と同じ：動かしたことがあれば、元の位置（0）に戻す
                if (!_moved) return;
                for (int i = 0; i < _pos.Length; i++) _pos[i] = Vector3.zero;
                Write(); _moved = false; return;
            }
            var dir = wind.Direction; float strength = wind.Strength;
            foreach (var (b, offset, idx) in _slices) if (b != null && b.isActiveAndEnabled) b.ComputeFollowers(wind, dir, strength, idx, _pos, offset);
            Write(); _moved = true;
        }

        void Write()
        {
            _native.CopyFrom(_pos);
            new SetLocalPosition { pos = _native }.Schedule(_taa).Complete();
        }
    }
}
