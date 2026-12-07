using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 建物の設定値を作る・直す（2026-12-07 Phase 2 建物と設備）。設定値の中身は、このクラスのコードに書く（作り直せるように）。
    /// - 設定値のアセットが既にあれば、作り直さない（Inspector で変えた値を消さないため）。force＝true のときだけ、コードの値で上書きする。
    /// - 角のカフェ（Cafe01）は、塊Aの直し（屋根の縁の上の看板「CAFE」、表の前の敷石のテラス）を ApplyCafe01 で入れる。
    /// メニュー「PixelCity > 建物の設定値を作る（コードの値で上書き）」。形の作り直しは「PixelCity > 建物を再生成」。
    /// </summary>
    public static partial class BuildingSetup
    {
        const string Models = PixelAssetUtil.ModelFolder;
        const float Dot = 1f / PixelAssetUtil.DotsPerUnit;

        [MenuItem("PixelCity/建物の設定値を作る（コードの値で上書き）")]
        public static void Menu() => Debug.Log("[PixelCity] " + EnsureAll(true));

        public static string EnsureAll(bool force)
        {
            var log = new List<string> { ApplyCafe01() };
            EnsureHouses(force, log);
            EnsureModern(force, log);
            EnsureShops(force, log);
            EnsureFactories(force, log);
            AssetDatabase.SaveAssets();
            return string.Join("\n", log);
        }

        /// <summary>設定値のアセットを用意する。無ければ作る。force なら、あっても fill で上書きする。</summary>
        static T Make<T>(string name, bool force, Action<T> fill, List<string> log) where T : ScriptableObject
        {
            string path = $"{Models}/{name}.asset";
            var spec = AssetDatabase.LoadAssetAtPath<T>(path);
            if (spec != null && !force) { log.Add("あるので変えない：" + path); return spec; }
            bool isNew = spec == null;
            var fresh = ScriptableObject.CreateInstance<T>();
            fill(fresh);
            if (isNew)
            {
                fresh.name = name;
                AssetDatabase.CreateAsset(fresh, path);
                log.Add("作った：" + path);
                return fresh;
            }
            EditorUtility.CopySerialized(fresh, spec);
            spec.name = name;
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(spec);
            log.Add("コードの値で上書き：" + path);
            return spec;
        }

        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{PixelAssetUtil.MaterialFolder}/{name}.mat");

        /// <summary>
        /// 角のカフェの直し（2026-12-07 建物と設備 塊A）。
        /// - 看板：壁の板（192×16ドット、文字なし）をやめ、屋根の縁の上に立てる看板（160×40ドット＝5m×1.25m、文字「CAFE」）にする。
        ///   交差点の側（表の左寄り、中心 s＝0.75）。文字は5×7のドットの文字を4倍（1文字20×28ドット）。L2 では1文字が約20×29画素に映る。
        /// - 表の前の床：敷石のテラス（paving_stone_01、高さ4ドット）。壁の面から0.53125（68ドット。カフェの外壁の面 z＝0.59375 から歩道の端 z＝0.0625 まで）、
        ///   左は基礎の出の分（歩道の端まで）、右は 0.40625（生け垣の手前、x＝2.0 まで）広げる。
        /// </summary>
        public static string ApplyCafe01()
        {
            var spec = AssetDatabase.LoadAssetAtPath<CafeSpec>($"{Models}/Cafe01_Spec.asset");
            if (spec == null) return "Cafe01_Spec がありません";
            spec.signs = new List<CafeSign> { new CafeSign { wall = WallSide.Front, center = 0.75f, size = new Vector2(1.25f, 0.3125f), onParapet = true } };
            spec.signMaterial = PixelAssetUtil.EnsureLitMaterial("M_SignCafe", "sign_cafe_01.png");
            spec.forecourts = new List<CafeForecourt>
            {
                new CafeForecourt { wall = WallSide.Front, depth = 0.53125f, extendStart = spec.foundationOutset, extendEnd = 0.40625f, height = 4 * Dot },
            };
            spec.forecourtMaterial = PixelAssetUtil.EnsureLitMaterial("M_Paving", "paving_stone_01.png");
            // 2026-12-07 建物と設備の直し：屋上の、煙突に見えるレンガの箱と点検口をなくし、階段の出口の小屋（ドア付き）、手すり、客席（テーブルと椅子3組、パラソル1本）
            float roof = spec.WallTop;
            spec.roofBoxes = new List<CafeRoofBox> { new CafeRoofBox { center = new Vector2(0.875f, 0.75f), size = new Vector3(0.5f, 0.6875f, 0.4375f), brick = true, door = true } };
            spec.roofRailing = true; spec.roofRailingHeight = 0.3125f;
            spec.attachments = new List<CafeAttachment>
            {
                new CafeAttachment { prefab = "CafeTableSet01", position = new Vector3(-0.6f, roof, -0.45f), yaw = 0f },
                new CafeAttachment { prefab = "CafeTableSet01", position = new Vector3(0.2f, roof, -0.4f), yaw = 90f },
                new CafeAttachment { prefab = "Parasol01", position = new Vector3(0.2f, roof, -0.4f), yaw = 15f },
                new CafeAttachment { prefab = "CafeTableSet01", position = new Vector3(-0.55f, roof, 0.45f), yaw = 0f },
            };
            EditorUtility.SetDirty(spec);
            return "Cafe01_Spec：看板（屋根の縁の上、CAFE）、テラス、屋上の客席・手すり・階段の出口の小屋を入れた";
        }

        static partial void EnsureHouses(bool force, List<string> log);
        static partial void EnsureModern(bool force, List<string> log);
        static partial void EnsureShops(bool force, List<string> log);
        static partial void EnsureFactories(bool force, List<string> log);
    }
}
