using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace PixelCity.EditorTools
{
    /// <summary>
    /// 塊B の Shader Graph を、スクリプトで作る（Shader Graph の内部の API を、リフレクションで呼ぶ。2026-12-06 の SG_PixelWindLit と同じやり方）。
    /// - SG_LookTest_StepLit：URP の Unlit。絵・色・法線マップを受け取り、Custom Function（LookTest_StepLit.hlsl）で光を段に丸めて塗る。切り抜きあり、両面、影を落とす。
    /// - SG_LookTest_ScreenPost：URP の Fullscreen。画面の色（Blit Source）と奥行き（Scene Depth）を受け取り、Custom Function（LookTest_ScreenPost.hlsl）で色を絞る・点の並び・輪郭の線。
    /// 試験用のシーンだけで使う（標準には入れない）。メニュー「PixelCity > 見た目の上限テスト2 > 塊B の Shader Graph を作る」。
    /// 2026-12-20（その5 の追記）：組み立ての部品（G・NewGraph・CustomFunction・Prop・Write）を、競技場の芝のシェーダー（Dan2TurfShader）からも使えるように internal にした。
    /// </summary>
    public static class LookTestShaderGraphs
    {
        public const string Folder = "Assets/PixelCity/Shaders/LookTest";
        public const string StepLitPath = Folder + "/SG_LookTest_StepLit.shadergraph";
        public const string ScreenPostPath = Folder + "/SG_LookTest_ScreenPost.shadergraph";

        static Assembly SG => typeof(UnityEditor.ShaderGraph.Internal.ShaderInput).Assembly;
        internal static Assembly URP => typeof(UnityEditor.Rendering.Universal.ShaderGUI.LitGUI).Assembly;
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static Type T(Assembly a, string name) => a.GetType(name, false) ?? a.GetTypes().FirstOrDefault(t => t.Name == name.Substring(name.LastIndexOf('.') + 1)) ?? throw new TypeLoadException(name);
        static object New(Type t, params object[] args)
        {
            if (args.Length == 0) return Activator.CreateInstance(t, true);
            // 先頭の引数が合うコンストラクターを探し、残りは既定値で埋める
            foreach (var c in t.GetConstructors(All))
            {
                var ps = c.GetParameters();
                if (ps.Length < args.Length) continue;
                bool ok = true;
                for (int i = 0; i < args.Length && ok; i++) ok = args[i] == null ? !ps[i].ParameterType.IsValueType : ps[i].ParameterType.IsInstanceOfType(args[i]);
                for (int i = args.Length; i < ps.Length && ok; i++) ok = ps[i].HasDefaultValue;
                if (!ok) continue;
                var full = new object[ps.Length];
                for (int i = 0; i < ps.Length; i++) full[i] = i < args.Length ? args[i] : ps[i].DefaultValue;
                return c.Invoke(full);
            }
            throw new MissingMethodException(t.Name, "ctor");
        }
        static object Get(object o, string name)
        {
            var t = o.GetType();
            for (var tt = t; tt != null; tt = tt.BaseType)
            {
                var p = tt.GetProperty(name, All | BindingFlags.DeclaredOnly); if (p != null) return p.GetValue(o);
                var f = tt.GetField(name, All | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o);
            }
            throw new MissingMemberException(t.Name, name);
        }
        internal static void Set(object o, string name, object value)
        {
            for (var tt = o.GetType(); tt != null; tt = tt.BaseType)
            {
                var p = tt.GetProperty(name, All | BindingFlags.DeclaredOnly);
                if (p != null && p.CanWrite) { p.SetValue(o, Convert(value, p.PropertyType)); return; }
                var f = tt.GetField(name, All | BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(o, Convert(value, f.FieldType)); return; }
            }
            throw new MissingMemberException(o.GetType().Name, name);
        }
        static object Convert(object v, Type t) => v is string s && t.IsEnum ? Enum.Parse(t, s) : v is int i && t.IsEnum ? Enum.ToObject(t, i) : v;
        static object Call(object o, string name, params object[] args)
        {
            for (var tt = o.GetType(); tt != null; tt = tt.BaseType)
                foreach (var m in tt.GetMethods(All | BindingFlags.DeclaredOnly))
                    if (m.Name == name && m.GetParameters().Length == args.Length) return m.Invoke(o, args);
            throw new MissingMethodException(o.GetType().Name, name);
        }

        /// <summary>Shader Graph の値（内部のコンストラクター）を作る。</summary>
        internal static UnityEditor.ShaderGraph.Internal.AbstractShaderProperty Prop(string type, string display, object value, int defaultType = -1, bool hdr = false)
        {
            var p = (UnityEditor.ShaderGraph.Internal.AbstractShaderProperty)New(T(SG, "UnityEditor.ShaderGraph.Internal." + type));
            Set(p, "displayName", display);
            if (value != null) Set(p, "value", value);
            if (defaultType >= 0) Set(p, "defaultType", defaultType);
            if (hdr) Set(p, "colorMode", 1);
            return p;
        }

        [MenuItem("PixelCity/見た目の上限テスト2/塊B の Shader Graph を作る")]
        static void Menu() => Debug.Log("[PixelCity] " + BuildAll());

        public static string BuildAll() => StepLit() + "\n" + ScreenPost();

        // ---- 共通 ----
        internal sealed class G
        {
            public object graph; public List<object> nodes = new List<object>(); int x;
            public object Node(string typeName, Assembly asm = null, Action<object> setup = null)
            {
                var n = New(T(asm ?? SG, typeName));
                setup?.Invoke(n);
                var ds = Get(n, "drawState"); Set(ds, "position", new Rect(x, 0, 200, 100)); Set(n, "drawState", ds); x += 250;
                Call(graph, "AddNode", n, true);
                nodes.Add(n);
                return n;
            }
            public object Slot(object node, int id) => Call(node, "GetSlotReference", id);
            public void Connect(object from, int fromId, object to, int toId) => Call(graph, "Connect", Slot(from, fromId), Slot(to, toId));
            public object Block(string name)
            {
                foreach (var ctx in new[] { Get(graph, "vertexContext"), Get(graph, "fragmentContext") })
                    foreach (var b in (System.Collections.IEnumerable)Get(ctx, "blocks"))
                    {
                        var node = Get(b, "value");
                        var desc = Get(node, "descriptor");
                        if ((string)Get(desc, "name") == name) return node;
                    }
                throw new Exception("ブロックがありません: " + name);
            }
            public object Prop(UnityEditor.ShaderGraph.Internal.AbstractShaderProperty p, string reference)
            {
                Call(graph, "AddGraphInput", p, -1);
                Call(p, "SetReferenceNameAndSanitizeForGraph", graph, reference);
                return Node("UnityEditor.ShaderGraph.PropertyNode", null, n => Set(n, "property", p));
            }
        }

        internal static G NewGraph(Type subTarget, Action<object> configureTarget, out object target)
        {
            var targetType = T(URP, "UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget");
            target = New(targetType);
            Call(target, "TrySetActiveSubTarget", subTarget);
            configureTarget?.Invoke(target);
            var graph = New(T(SG, "UnityEditor.ShaderGraph.GraphData"));
            Call(graph, "AddContexts");
            var blockFields = T(SG, "UnityEditor.ShaderGraph.BlockFields");
            var descType = T(SG, "UnityEditor.ShaderGraph.BlockFieldDescriptor");
            var blocks = new List<object>();
            foreach (var nested in new[] { "VertexDescription", "SurfaceDescription" })
            {
                var nt = blockFields.GetNestedType(nested, BindingFlags.Public | BindingFlags.NonPublic);
                foreach (var f in nt.GetFields(BindingFlags.Public | BindingFlags.Static))
                    if (descType.IsAssignableFrom(f.FieldType)) blocks.Add(f.GetValue(null));
            }
            var targets = Array.CreateInstance(T(SG, "UnityEditor.ShaderGraph.Target"), 1); targets.SetValue(target, 0);
            var descs = Array.CreateInstance(descType, blocks.Count); for (int i = 0; i < blocks.Count; i++) descs.SetValue(blocks[i], i);
            Call(graph, "InitializeOutputs", targets, descs);
            var cat = T(SG, "UnityEditor.ShaderGraph.CategoryData").GetMethod("DefaultCategory", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { null });
            Call(graph, "AddCategory", cat);
            return new G { graph = graph };
        }

        internal static object CustomFunction(G g, string name, string hlslPath, (string n, string kind)[] inputs, (string n, string kind)[] outputs, string stage = "Fragment") // 2026-12-20（その5b）：stage（"Vertex" も）を選べるように
        {
            var node = g.Node("UnityEditor.ShaderGraph.CustomFunctionNode");
            var guid = AssetDatabase.AssetPathToGUID(hlslPath);
            if (string.IsNullOrEmpty(guid)) throw new Exception("HLSL がありません: " + hlslPath);
            Set(node, "sourceType", "File");
            Set(node, "functionName", name);
            Set(node, "functionSource", guid);
            int id = 0;
            var slotType = T(SG, "UnityEditor.ShaderGraph.SlotType");
            var stageType = T(SG, "UnityEditor.ShaderGraph.ShaderStageCapability");
            object Mk(string n, string kind, bool output)
            {
                var st = Enum.Parse(slotType, output ? "Output" : "Input"); var sc = Enum.Parse(stageType, stage);
                switch (kind)
                {
                    case "tex": return New(T(SG, "UnityEditor.ShaderGraph.Texture2DInputMaterialSlot"), id, n, n, sc);
                    case "f": return New(T(SG, "UnityEditor.ShaderGraph.Vector1MaterialSlot"), id, n, n, st, 0f, sc);
                    case "v2": return New(T(SG, "UnityEditor.ShaderGraph.Vector2MaterialSlot"), id, n, n, st, Vector2.zero, sc);
                    case "v3": return New(T(SG, "UnityEditor.ShaderGraph.Vector3MaterialSlot"), id, n, n, st, Vector3.zero, sc);
                    default: return New(T(SG, "UnityEditor.ShaderGraph.Vector4MaterialSlot"), id, n, n, st, Vector4.zero, sc);
                }
            }
            foreach (var (n, k) in inputs) { Call(node, "AddSlot", Mk(n, k, false), true); id++; }
            foreach (var (n, k) in outputs) { Call(node, "AddSlot", Mk(n, k, true), true); id++; }
            return node;
        }

        internal static string Write(G g, string path)
        {
            var fu = T(SG, "UnityEditor.ShaderGraph.FileUtilities");
            fu.GetMethod("WriteShaderGraphToDisk", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { path, g.graph });
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (shader == null) return path + "：読み込めない";
            var msgs = ShaderUtil.GetShaderMessages(shader);
            return $"{path}：{shader.name}、メッセージ {msgs.Length}" + string.Concat(msgs.Take(5).Select(m => $"\n  {m.severity} {m.message} (line {m.line})"));
        }

        // ---- S1 ----
        static string StepLit()
        {
            var g = NewGraph(T(URP, "UnityEditor.Rendering.Universal.ShaderGraph.UniversalUnlitSubTarget"), t =>
            {
                Set(t, "alphaClip", true);
                Set(t, "renderFace", 0); // Both
                Set(t, "castShadows", true);
            }, out _);
            UnityEditor.ShaderGraph.Internal.AbstractShaderProperty Tex(string display, int defaultType) => Prop("Texture2DShaderProperty", display, null, defaultType);
            var baseMap = g.Prop(Tex("Base Map", 0), "_BaseMap");
            var bumpMap = g.Prop(Tex("Normal Map", 3), "_BumpMap");
            var baseColor = g.Prop(Prop("ColorShaderProperty", "Base Color", Color.white), "_BaseColor");
            var bumpScale = g.Prop(Prop("Vector1ShaderProperty", "Normal Scale", 1f), "_BumpScale");
            var steps = g.Prop(Prop("Vector1ShaderProperty", "Steps", 3f), "_Steps");
            var cutoff = g.Prop(Prop("Vector1ShaderProperty", "Alpha Cutoff", 0f), "_Cutoff");
            var uv = g.Node("UnityEditor.ShaderGraph.UVNode");
            var nrm = g.Node("UnityEditor.ShaderGraph.NormalVectorNode"); // 空間は既定の World
            var tan = g.Node("UnityEditor.ShaderGraph.TangentVectorNode"); // 空間は既定の World
            var bit = g.Node("UnityEditor.ShaderGraph.BitangentVectorNode"); // 空間は既定の World
            var pos = g.Node("UnityEditor.ShaderGraph.PositionNode"); // 空間は既定の World
            var scr = g.Node("UnityEditor.ShaderGraph.ScreenPositionNode");
            var cf = CustomFunction(g, "LookTestStepLit", Folder + "/LookTest_StepLit.hlsl",
                new[] { ("BaseMap", "tex"), ("BumpMap", "tex"), ("BaseColor", "v4"), ("BumpScale", "f"), ("Steps", "f"),
                        ("UV", "v2"), ("NormalWS", "v3"), ("TangentWS", "v3"), ("BitangentWS", "v3"), ("PositionWS", "v3"), ("ScreenUV", "v2") },
                new[] { ("Color", "v3"), ("Alpha", "f") });
            g.Connect(baseMap, 0, cf, 0); g.Connect(bumpMap, 0, cf, 1); g.Connect(baseColor, 0, cf, 2); g.Connect(bumpScale, 0, cf, 3); g.Connect(steps, 0, cf, 4);
            g.Connect(uv, 0, cf, 5); g.Connect(nrm, 0, cf, 6); g.Connect(tan, 0, cf, 7); g.Connect(bit, 0, cf, 8); g.Connect(pos, 0, cf, 9); g.Connect(scr, 0, cf, 10);
            g.Connect(cf, 11, g.Block("BaseColor"), 0);
            g.Connect(cf, 12, g.Block("Alpha"), 0);
            g.Connect(cutoff, 0, g.Block("AlphaClipThreshold"), 0);
            return Write(g, StepLitPath);
        }

        // ---- S2 ----
        static string ScreenPost()
        {
            var g = NewGraph(T(URP, "UnityEditor.Rendering.Universal.ShaderGraph.UniversalFullscreenSubTarget"), null, out _);
            var src = g.Node("UnityEditor.Rendering.Universal.UniversalSampleBufferNode", URP, n => Set(n, "bufferType", "BlitSource"));
            var scr = g.Node("UnityEditor.ShaderGraph.ScreenPositionNode");
            var depth = g.Node("UnityEditor.ShaderGraph.SceneDepthNode", null, n => Set(n, "depthSamplingMode", "Eye"));
            var pal = Prop("Texture2DShaderProperty", "Palette", null, 0);
            var palN = g.Prop(pal, "_PaletteTex");
            var size = g.Prop(Prop("Vector1ShaderProperty", "Palette Size", 48f), "_PaletteSize");
            var pOn = g.Prop(Prop("Vector1ShaderProperty", "Palette On", 0f), "_Palette");
            var dOn = g.Prop(Prop("Vector1ShaderProperty", "Dither On", 0f), "_Dither");
            var oOn = g.Prop(Prop("Vector1ShaderProperty", "Outline On", 0f), "_Outline");
            var dark = g.Prop(Prop("Vector1ShaderProperty", "Outline Dark", 0.35f), "_OutlineDark");
            var cf = CustomFunction(g, "LookTestScreenPost", Folder + "/LookTest_ScreenPost.hlsl",
                new[] { ("Source", "v4"), ("ScreenUV", "v2"), ("CenterDepth", "f"), ("PaletteTex", "tex"), ("PaletteSize", "f"), ("Palette", "f"), ("Dither", "f"), ("Outline", "f"), ("OutlineDark", "f") },
                new[] { ("Color", "v3") });
            g.Connect(src, 2, cf, 0); g.Connect(scr, 0, cf, 1); g.Connect(depth, 1, cf, 2); g.Connect(palN, 0, cf, 3); g.Connect(size, 0, cf, 4);
            g.Connect(pOn, 0, cf, 5); g.Connect(dOn, 0, cf, 6); g.Connect(oOn, 0, cf, 7); g.Connect(dark, 0, cf, 8);
            g.Connect(cf, 9, g.Block("BaseColor"), 0);
            return Write(g, ScreenPostPath);
        }
    }
}
