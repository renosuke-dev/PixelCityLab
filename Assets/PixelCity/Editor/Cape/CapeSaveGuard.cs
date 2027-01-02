using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PixelCity.LookTest;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 2026-12-26（指示：Phase 4 段1 その1 土台。PC が落ちた後に足した）：岬の物を作る間だけ、「全部保存」（AssetDatabase.SaveAssets）が書くファイルを、岬の物に限る。
    /// 理由：標準の材質を取り出す関数（CornerC3.Materials など）は、値が同じでも、全部の材質に「変更あり」の印を付ける。次の「全部保存」が、関係のない材質 37個を、同じ中身で書き直す。書いた直後に PC が落ちると、その全部が空になる。
    /// 使い方：using (new CapeSaveGuard()) { 作る }。終わるときに、書かなかった物を、ファイルの中身へ読み直す（印も消える）。ほかの作業の保存には、何もしない。
    /// </summary>
    public sealed class CapeSaveGuard : IDisposable
    {
        static CapeSaveGuard _now; readonly DateTime _start = DateTime.UtcNow.AddSeconds(-2); readonly SortedSet<string> _skipped = new SortedSet<string>();
        /// <summary>前の回の結果（書かなかった物の数と、中身が違った物）。</summary>
        public static string Last = "";
        public CapeSaveGuard() { if (_now != null) throw new InvalidOperationException("CapeSaveGuard が、二重に使われた"); _now = this; }

        /// <summary>岬の物か、この作業の間に新しくできたファイルか。</summary>
        bool Mine(string p) => p.Contains("/Cape1/") || p.Contains("/CapeT10/") || p.Contains("/Cape_") || p.Contains("M_Line_9DA0A8") || !File.Exists(p) || File.GetCreationTimeUtc(p) > _start;

        public void Dispose()
        {
            _now = null; int same = 0; var diff = new List<string>();
            foreach (var p in _skipped)
            {
                var a = AssetDatabase.LoadMainAssetAtPath(p); if (a == null || a is SceneAsset || a is GameObject) { diff.Add(p + "（読み直していない）"); continue; }
                string before = Sum(a); EditorUtility.ClearDirty(a); Resources.UnloadAsset(a); a = AssetDatabase.LoadMainAssetAtPath(p); if (Sum(a) == before) same++; else diff.Add(p);
            }
            Last = $"書かなかった、関係のない物 {_skipped.Count}（中身が同じ {same}、違う {diff.Count}{(diff.Count > 0 ? "：" + string.Join("、", diff.Take(8)) : "")}）";
        }
        static string Sum(UnityEngine.Object a) => a is Material m ? m.ComputeCRC().ToString() : EditorJsonUtility.ToJson(a);

        sealed class Hook : AssetModificationProcessor
        {
            static string[] OnWillSaveAssets(string[] paths) { if (_now == null) return paths; var keep = paths.Where(_now.Mine).ToArray(); foreach (var p in paths.Except(keep)) _now._skipped.Add(p); return keep; }
        }
    }
}
