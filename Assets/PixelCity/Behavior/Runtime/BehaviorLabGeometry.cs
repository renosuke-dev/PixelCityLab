using UnityEngine;

namespace PixelCity.Behavior
{
    /// <summary>
    /// B-1 の灰色の箱（地面、歩道、建物）を、LabLayout の定義から作る。
    /// 歩道は、歩道の網の線1本につき箱1つ（住民が歩く線と、見える歩道が必ず一致する）。
    /// </summary>
    public static class BehaviorLabGeometry
    {
        public const float SidewalkHeight = 0.04f;

        public static Vector3 ToWorld(Vec2 p, float y = 0f) => new Vector3((float)p.X, y, (float)p.Z);

        public static GameObject Build(World world, Transform parent, Material ground, Material sidewalk, Material building)
        {
            var root = new GameObject("BehaviorLab_Geometry");
            root.transform.SetParent(parent, false);

            float size = (float)(LabLayout.Grid * 2 + 4);
            Box("地面", root.transform, new Vector3(0, -0.05f, 0), new Vector3(size, 0.1f, size), ground);

            var walks = new GameObject("歩道").transform;
            walks.SetParent(root.transform, false);
            var g = world.Graph;
            foreach (var (a, b) in g.Edges())
            {
                var pa = ToWorld(g[a]);
                var pb = ToWorld(g[b]);
                bool toDoor = IsDoor(world, a) || IsDoor(world, b);
                float width = toDoor ? 0.35f : (float)LabLayout.SidewalkWidth;
                var dir = pb - pa;
                float length = dir.magnitude + (toDoor ? 0f : width);
                var box = Box("歩道 " + a + "-" + b, walks, (pa + pb) * 0.5f + Vector3.up * (SidewalkHeight * 0.5f),
                              new Vector3(width, SidewalkHeight, length), sidewalk);
                box.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }

            var buildings = new GameObject("建物").transform;
            buildings.SetParent(root.transform, false);
            foreach (var p in world.Places)
            {
                Box(p.Name, buildings, ToWorld(p.Center, (float)p.Height * 0.5f),
                    new Vector3((float)p.Size.X, (float)p.Height, (float)p.Size.Z), building);
            }
            return root;
        }

        static bool IsDoor(World w, int node)
        {
            foreach (var p in w.Places)
                if (p.DoorNode == node) return true;
            return false;
        }

        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
