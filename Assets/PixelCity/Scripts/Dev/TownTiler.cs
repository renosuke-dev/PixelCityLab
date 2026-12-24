using UnityEngine;

namespace PixelCity.Dev
{
    /// <summary>
    /// 試験用：街を縦横に並べる（2026-12-08 重さの対策と作り込みの見本 塊B。合格基準 C3 の参考の計測用）。
    /// 再生を始めたとき（ビルドでも）に、roots の物を、pitch の間隔で countX×countZ に並べた写しを作る（真ん中が元の物）。
    /// シーンのファイルには元の1つ分だけを保存する（写しまで保存すると、シーンが大きくなりすぎるため）。
    /// 地面と、街の外にはみ出す物は、エディタの TownTiler9x が、1つ分の升の範囲に切り取ってある。
    /// </summary>
    [DefaultExecutionOrder(-10000)] // 2026-12-24：板の計算（GPU）などが動きだす前に写す（動きだした後だと、描くための子まで写して、2重に描く）
    public class TownTiler : MonoBehaviour
    {
        [Tooltip("並べる物（シーンの一番上の物）")] public GameObject[] roots = new GameObject[0];
        [Tooltip("並べる間隔（unit）。x と z")] public Vector2 pitch = new Vector2(30f, 30f);
        [Min(1)] public int countX = 3, countZ = 3;

        /// <summary>作った写しの数（確認用）。</summary>
        public int Copies { get; private set; }

        void Awake()
        {
            if (!Application.isPlaying) return;
            int hx = countX / 2, hz = countZ / 2;
            for (int i = -hx; i < countX - hx; i++)
                for (int j = -hz; j < countZ - hz; j++)
                {
                    if (i == 0 && j == 0) continue;
                    var offset = new Vector3(i * pitch.x, 0f, j * pitch.y);
                    foreach (var root in roots)
                    {
                        if (root == null) continue;
                        var copy = Instantiate(root, root.transform.position + offset, root.transform.rotation);
                        copy.name = $"{root.name} ({i},{j})";
                        Copies++;
                    }
                }
        }
    }
}
