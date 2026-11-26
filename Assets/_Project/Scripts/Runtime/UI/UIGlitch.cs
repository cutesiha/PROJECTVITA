using TMPro;
using UnityEngine;

namespace ProjectVita.UI
{
    /// <summary>
    /// 큰 글자 글리치: 파랑과 보라 복사본이 옆으로 어긋나고, 가로 띠 한 줄씩만 보인다 (무드 시안의 VITA, ENGAGE, VICTORY).
    /// Play()로 잠깐 켜거나, interval &gt; 0이면 그 간격마다 저절로 켠다. 복사본은 실행 중에 만든다.
    /// </summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class UIGlitch : MonoBehaviour
    {
        [SerializeField] Color colorA = new Color(0.25f, 0.65f, 1f, 0.9f);
        [SerializeField] Color colorB = new Color(0.48f, 0.36f, 1f, 0.9f);
        [Tooltip("0보다 크면 이 간격(초)마다 저절로 켠다")]
        [SerializeField] float interval;
        [SerializeField] float duration = 0.24f;
        [Tooltip("옆으로 어긋나는 최대 거리(px)")]
        [SerializeField] float maxOffset = 12f;

        TMP_Text source, a, b;
        float playUntil, nextAuto, stepTimer;
        readonly System.Random rnd = new System.Random();

        void Awake()
        {
            source = GetComponent<TMP_Text>();
            a = MakeCopy("GlitchA", colorA);
            b = MakeCopy("GlitchB", colorB);
            a.enabled = b.enabled = false;
            nextAuto = Time.unscaledTime + (interval > 0f ? interval : 0f);
        }

        TMP_Text MakeCopy(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = source.rectTransform.pivot;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.raycastTarget = false;
            t.color = color;
            return t;
        }

        void Sync(TMP_Text c)
        {
            c.font = source.font;
            c.fontSize = source.fontSize;
            c.fontStyle = source.fontStyle;
            c.alignment = source.alignment;
            c.characterSpacing = source.characterSpacing;
            c.lineSpacing = source.lineSpacing;
            c.textWrappingMode = source.textWrappingMode;
            c.overflowMode = source.overflowMode;
            c.richText = source.richText;
            c.text = source.text;
        }

        public void Play(float seconds = -1f)
        {
            if (source == null) return;
            playUntil = Time.unscaledTime + (seconds > 0f ? seconds : duration);
            Sync(a);
            Sync(b);
            a.enabled = b.enabled = true;
            stepTimer = 0f;
        }

        void OnDisable()
        {
            if (a != null) a.enabled = false;
            if (b != null) b.enabled = false;
        }

        void LateUpdate()
        {
            float now = Time.unscaledTime;
            if (interval > 0f && now >= nextAuto)
            {
                nextAuto = now + interval;
                Play();
            }
            if (now < playUntil)
            {
                stepTimer -= Time.unscaledDeltaTime;
                if (stepTimer > 0f) return;
                stepTimer = 1f / 30f;
                Step(a);
                Step(b);
            }
            else if (a != null && a.enabled)
            {
                a.enabled = b.enabled = false;
            }
        }

        float Range(float min, float max) => min + (float)rnd.NextDouble() * (max - min);

        void Step(TMP_Text c)
        {
            if (c.text != source.text) c.text = source.text;
            c.rectTransform.anchoredPosition = new Vector2(Range(-maxOffset, maxOffset), Range(-2f, 2f));
            c.ForceMeshUpdate();
            var rect = source.rectTransform.rect;
            float y0 = rect.yMin + rect.height * Range(0.05f, 0.75f);
            float y1 = y0 + rect.height * Range(0.08f, 0.32f);
            ClipBand(c, y0, y1);
        }

        /// <summary>글자 사각형을 가로 띠 [y0, y1] 안으로 자르고 UV도 같은 비율로 자른다.</summary>
        static void ClipBand(TMP_Text c, float y0, float y1)
        {
            var info = c.textInfo;
            for (int i = 0; i < info.characterCount; i++)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible) continue;
                var mesh = info.meshInfo[ch.materialReferenceIndex];
                int vi = ch.vertexIndex;
                var v = mesh.vertices;
                var uv = mesh.uvs0;
                float yb = v[vi].y, yt = v[vi + 1].y;
                float ub = uv[vi].y, ut = uv[vi + 1].y;
                float nb = Mathf.Clamp(yb, y0, y1), nt = Mathf.Clamp(yt, y0, y1);
                if (nt <= nb + 0.01f || Mathf.Approximately(yt, yb))
                {
                    for (int k = 1; k < 4; k++) v[vi + k] = v[vi];
                    continue;
                }
                float fb = (nb - yb) / (yt - yb), ft = (nt - yb) / (yt - yb);
                // 0 = 왼쪽 아래, 1 = 왼쪽 위, 2 = 오른쪽 위, 3 = 오른쪽 아래
                v[vi].y = v[vi + 3].y = nb;
                v[vi + 1].y = v[vi + 2].y = nt;
                float uvb = Mathf.Lerp(ub, ut, fb), uvt = Mathf.Lerp(ub, ut, ft);
                uv[vi].y = uv[vi + 3].y = uvb;
                uv[vi + 1].y = uv[vi + 2].y = uvt;
            }
            c.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Uv0);
        }
    }
}
