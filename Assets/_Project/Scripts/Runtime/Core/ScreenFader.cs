using System.Threading;
using ProjectVita.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Core
{
    /// <summary>
    /// 씬 전환: 기울어진 검열 바 일곱 줄이 왼쪽부터 화면을 덮었다가 오른쪽으로 걷힌다 (무드 시안의 화면 전환).
    /// 씬이 바뀌어도 살아 있다(DontDestroyOnLoad). 덮인 동안은 클릭을 막는다. 일시정지와 관계없이 실제 시간으로 움직인다.
    /// 대사 안의 &lt;&lt;fade&gt;&gt;는 이것이 아니라 Story 씬의 StoryStage가 처리한다.
    /// 코드로 만드는 오브젝트라 모양(줄 수, 기울기, 색)은 아래 상수에서 고친다.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        public const float DefaultTime = 0.42f;

        const int BarCount = 7;
        const float BarHeight = 236f;
        const float BarStep = 228f;
        const float Tilt = 6f; // 시안의 rotate(-6deg) = 오른쪽이 올라감
        const float Stagger = 0.032f;

        static ScreenFader instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public static ScreenFader Instance
        {
            get
            {
                if (instance == null) instance = Create();
                return instance;
            }
        }

        Image blocker;
        RectTransform[] bars;
        float cover; // 0 = 걷힘, 1 = 덮음
        CancellationTokenSource cts;

        static ScreenFader Create()
        {
            var go = new GameObject("[ScreenFader]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900; // 모든 씬 UI 위
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var fader = go.AddComponent<ScreenFader>();
            fader.blocker = NewImage("Blocker", go.transform, new Color(0, 0, 0, 0));
            Stretch(fader.blocker.rectTransform);
            fader.blocker.raycastTarget = false;

            var tilt = new GameObject("Tilt", typeof(RectTransform)).GetComponent<RectTransform>();
            tilt.SetParent(go.transform, false);
            tilt.anchorMin = tilt.anchorMax = tilt.pivot = new Vector2(0.5f, 0.5f);
            tilt.sizeDelta = new Vector2(2600f, BarStep * BarCount);
            tilt.localRotation = Quaternion.Euler(0f, 0f, Tilt);

            fader.bars = new RectTransform[BarCount];
            for (int i = 0; i < BarCount; i++)
            {
                var row = new GameObject("Bar" + i, typeof(RectTransform)).GetComponent<RectTransform>();
                row.SetParent(tilt, false);
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.anchoredPosition = new Vector2(0f, -i * BarStep + (BarHeight - BarStep) * 0.5f);
                row.sizeDelta = new Vector2(0f, BarHeight);

                // 채우기는 가로로 늘어난 사각형이라 pivot만 바꿔서 왼쪽부터 덮고 오른쪽으로 걷는다.
                bool deep = i % 2 == 1;
                var fill = NewImage("Fill", row, deep ? UITheme.Deep : UITheme.Ink);
                Stretch(fill.rectTransform);
                fill.rectTransform.localScale = new Vector3(0f, 1f, 1f);
                if (deep)
                {
                    var edge = NewImage("Edge", fill.transform, UITheme.Violet);
                    edge.rectTransform.anchorMin = new Vector2(0f, 1f);
                    edge.rectTransform.anchorMax = new Vector2(1f, 1f);
                    edge.rectTransform.pivot = new Vector2(0.5f, 0f);
                    edge.rectTransform.sizeDelta = new Vector2(0f, 5f);
                }
                // 가운데 띠에 "ACCESSING FILE" 같은 문구를 두지 않는다 (장식 영문은 AI가 만든 UI처럼 보인다). 띠만으로 전환한다.
                fader.bars[i] = fill.rectTransform;
            }
            return fader;
        }

        static Image NewImage(string name, Transform parent, Color color)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public Awaitable FadeOut(float time = DefaultTime) => CoverTo(true, time);
        public Awaitable FadeIn(float time = DefaultTime) => CoverTo(false, time);

        async Awaitable CoverTo(bool on, float time)
        {
            var token = Tween.Restart(ref cts, destroyCancellationToken);
            if (!on && cover <= 0.001f) return;
            blocker.raycastTarget = true;
            float each = Mathf.Max(0.12f, time - Stagger * (BarCount - 1));
            float total = each + Stagger * (BarCount - 1);
            float start = cover;
            foreach (var b in bars) b.pivot = new Vector2(on ? 0f : 1f, 0.5f);
            await UIAnim.Run(total, t =>
            {
                float elapsed = t * total;
                for (int i = 0; i < bars.Length; i++)
                {
                    float p = Mathf.Clamp01((elapsed - Stagger * i) / each);
                    float e = UIAnim.EaseInOut(p);
                    float s = on ? Mathf.Max(start, e) : Mathf.Min(start, 1f - e);
                    bars[i].localScale = new Vector3(s, 1f, 1f);
                }
                cover = on ? Mathf.Max(start, t) : Mathf.Min(start, 1f - t);
            }, token);
            if (token.IsCancellationRequested) return;
            cover = on ? 1f : 0f;
            blocker.raycastTarget = on;
        }
    }
}
