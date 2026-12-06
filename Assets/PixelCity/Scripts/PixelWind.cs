using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 風の設定（2026-12-06 自然物の作り込み1 段階3）。シーンに1つ置く。
    /// 強さを0にすると止まる。再生していないとき（編集中・撮影時）は、常に止まった状態にする。
    ///
    /// 使う側
    /// - PixelBillboards（樹木の房）：位置を少し動かす（スクリプト）。
    /// - 揺れるシェーダー（草の房・花・短い草）：グローバルなシェーダーの値 _PixelWind・_PixelWindDir を読む。
    ///   _PixelWind = (強さ, 時間, 揺れの大きさの倍率, ドットにそろえるか)、_PixelWindDir = (風の向き x, z, 0, 0)。
    /// </summary>
    [ExecuteAlways]
    public class PixelWind : MonoBehaviour
    {
        [Tooltip("風の強さ。0で止まる。1で、各物の「揺れの大きさ」どおりに揺れる")]
        [Min(0f)] public float strength = 1f;
        [Tooltip("時間の進み方の倍率（揺れの速さ）")]
        [Min(0f)] public float speed = 1f;
        [Tooltip("風の向き（水平。度、0°＝+X、90°＝+Z）")]
        public float directionDegrees = 20f;
        [Tooltip("草の揺れを、ドットの格子にそろえる（1ドットずつ動く）。OFFなら滑らかに動く")]
        public bool snapToDots = true;

        static PixelWind _current;
        float _time;

        static readonly int WindId = Shader.PropertyToID("_PixelWind");
        static readonly int WindDirId = Shader.PropertyToID("_PixelWindDir");

        /// <summary>再生中の強さ。再生していないときは0。</summary>
        public float Strength => Application.isPlaying && isActiveAndEnabled ? strength : 0f;
        public float Time => _time;
        public Vector3 Direction
        {
            get
            {
                float a = directionDegrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            }
        }

        public static bool TryGet(out PixelWind wind)
        {
            wind = _current;
            return wind != null && wind.isActiveAndEnabled;
        }

        void OnEnable()
        {
            _current = this;
            Push();
        }

        void OnDisable()
        {
            if (_current == this) _current = null;
            Shader.SetGlobalVector(WindId, Vector4.zero);
        }

        void Update()
        {
            if (Application.isPlaying) _time += UnityEngine.Time.deltaTime * speed;
            else _time = 0f;
            Push();
        }

        void OnValidate() => Push();

        void Push()
        {
            var d = Direction;
            Shader.SetGlobalVector(WindId, new Vector4(Strength, _time, 1f, snapToDots ? 1f : 0f));
            Shader.SetGlobalVector(WindDirId, new Vector4(d.x, d.z, 0f, 0f));
        }
    }
}
