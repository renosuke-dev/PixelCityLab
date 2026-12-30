using UnityEngine;

namespace PixelCity
{
    /// <summary>
    /// 風の設定（2026-12-06 自然物の作り込み1で追加、2回目で「庭の上を通り過ぎる風」に作り直し）。シーンに1つ置く。
    ///
    /// 風は向きを持ち、強い所と弱い所（風の波）が、風の向きに沿って一定の速さで移動していく。
    /// 近くの物は同じタイミングで揺れ、風上から風下へ揺れが順に伝わる。ときどき少し強い風（突風）が通る。
    /// 草（シェーダー）と樹木（PixelBillboards）は、どちらもこの設定と同じ式（Bend）を使う。
    ///
    /// 強さを0にすると止まる。再生していないとき（編集中・撮影時）は、常に止まった状態にする。
    ///
    /// シェーダーへ渡す値（グローバル）
    /// - _PixelWind    = (強さ, 時間, 突風の強さ, 丸めの単位（ドット。0なら丸めない）)
    /// - _PixelWindDir = (風の向き x, 風の向き z, 波の速さ, 波の間隔)
    /// </summary>
    [ExecuteAlways]
    public class PixelWind : MonoBehaviour
    {
        [Tooltip("風の強さ。0で止まる。1で、各物の「揺れの大きさ」どおりに揺れる（そよ風）")]
        [Min(0f)] public float strength = 1f;
        [Tooltip("風の波が進む速さ（unit/秒）。1unit＝4m。ある場所の揺れの周期は 波の間隔÷速さ 秒")]
        [Min(0f)] public float speed = 1.0f;
        [Tooltip("風の波の間隔（unit）。強い所から次の強い所までの距離")]
        [Min(0.1f)] public float wavelength = 4.0f;
        [Tooltip("風の向き（風下の向き。水平、度。0°＝+X、90°＝+Z）")]
        public float directionDegrees = 20f;
        [Tooltip("ときどき通る、少し強い風の強さ（0でなし。0.6なら最大1.6倍）")]
        [Min(0f)] public float gust = 0.6f;
        [Tooltip("揺れを、ドットの格子にそろえる（snapStepDots ずつ動く）。OFF（標準）なら毎コマ少しずつ滑らかに動く（2026-12-06 自然物の作り込み3で標準をOFFにした）")]
        public bool snapToDots = false;
        [Tooltip("snapToDots のときの丸めの単位（ドット）。1で1ドットずつ、0.25で1/4ドットずつ")]
        [Range(0.05f, 1f)] public float snapStepDots = 0.25f;

        /// <summary>突風の波の間隔（風の波の何倍か）と、進む速さ（風の波の何倍か）。HLSL と同じ値にする。</summary>
        public const float GustWavelengthScale = 4.3f;
        public const float GustSpeedScale = 0.8f;

        static PixelWind _current;
        float _time;

        static readonly int WindId = Shader.PropertyToID("_PixelWind");
        static readonly int WindDirId = Shader.PropertyToID("_PixelWindDir");

        /// <summary>再生中の強さ。再生していないときは0。</summary>
        public float Strength => Application.isPlaying && isActiveAndEnabled ? strength : 0f;
        public float Time => _time;
        /// <summary>0以上なら、風の時計を、その時刻で止める（岬の動画を撮るとき用。2026-12-30）。シーンには保存しない。ふだんは −1（今までと同じ）。</summary>
        public float Hold { get; set; } = -1f;
        /// <summary>風の時計を、決まった時刻にする（岬の調整の画面で、速さや間隔を変えたときに、波の場所が飛ばないように）。</summary>
        public void SetTime(float t) { _time = t; Push(); }

        /// <summary>風下の向き（水平、長さ1）。</summary>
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

        /// <summary>
        /// 位置 worldPos で、delay 秒前の「しなり」（−0.3〜1 に突風の倍率を掛けた値）。1で風下へいっぱいに傾き、負は少し戻りすぎた状態。
        /// 強さは掛けていない。シェーダー（SG_PixelWindLit）と同じ式。
        /// </summary>
        public float Bend(Vector3 worldPos, float delay = 0f)
        {
            return BendAt(new Vector2(worldPos.x, worldPos.z), _time - delay, new Vector2(Direction.x, Direction.z), speed, wavelength, gust);
        }

        public static float BendAt(Vector2 xz, float t, Vector2 dir, float speed, float wavelength, float gust)
        {
            const float TwoPi = 6.2831853f;
            float x = Vector2.Dot(xz, dir);
            float wl = Mathf.Max(wavelength, 0.01f);
            float w = Mathf.Sin(TwoPi * (x - speed * t) / wl);
            float g = Mathf.Sin(TwoPi * (x - speed * t * GustSpeedScale) / (wl * GustWavelengthScale));
            float env = 1f + gust * Mathf.Pow(Mathf.Max(g, 0f), 4f);
            return env * (0.35f + 0.65f * w);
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
            if (Application.isPlaying) _time = Hold >= 0f ? Hold : _time + UnityEngine.Time.deltaTime;
            else _time = 0f;
            Push();
        }

        void OnValidate() => Push();

        void Push()
        {
            var d = Direction;
            Shader.SetGlobalVector(WindId, new Vector4(Strength, _time, gust, snapToDots ? snapStepDots : 0f));
            Shader.SetGlobalVector(WindDirId, new Vector4(d.x, d.z, speed, wavelength));
        }
    }
}
