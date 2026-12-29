using UnityEngine;

namespace PixelCity.Cape
{
    /// <summary>
    /// 2026-12-30（指示：Phase 4 段1 その3b 滝と滝つぼ）：滝の置き場所の印。これが有る（見えている）間、海のシェーダーに、滝の落ちる所を知らせる（海 A・海 B の、落ちる所の泡のため）。
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class CapeFallSwitch : MonoBehaviour
    {
        [Tooltip("滝の落ちる所（世界の x・z）")] public Vector2 land; [Tooltip("滝の崖の面に沿った向き（世界の x・z）")] public Vector2 along = Vector2.right;
        static readonly int OnId = Shader.PropertyToID("_CapeFall"), AtId = Shader.PropertyToID("_CapeFallAt");
        void OnEnable() => Push(); void OnValidate() { if (isActiveAndEnabled) Push(); } void OnDisable() => Shader.SetGlobalFloat(OnId, 0f);
        void Push() { Shader.SetGlobalFloat(OnId, 1f); Shader.SetGlobalVector(AtId, new Vector4(land.x, land.y, along.x, along.y)); }
    }
}
