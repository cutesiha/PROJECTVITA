using System.Threading;
using ProjectVita.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Core
{
    /// <summary>
    /// 씬 전환: 신호가 끊기듯 화면이 가로 띠 단위로 불규칙하게 꺼졌다가, 다시 띠 단위로 켜진다 (낡은 모니터, 테이프 끊김).
    /// 덮기 시작할 때와 걷힐 때 화면 전체가 한 번 일그러진다(GrimScreen.Pulse).
    /// 씬이 바뀌어도 살아 있다(DontDestroyOnLoad). 덮인 동안은 클릭을 막는다. 일시정지와 관계없이 실제 시간으로 움직인다.
    /// 대사 안의 &lt;&lt;fade&gt;&gt;는 이것이 아니라 Story 씬의 StoryStage가 처리한다.
    /// 코드로 만드는 오브젝트라 모양(띠 수, 순서, 일그러짐 세기)은 아래 상수에서 고친다.
    /// </summary>
    public sealed class ScreenFader : MonoBehaviour
    {
        public const float DefaultTime = 0.42f;

        const int BandCount = 14;
        /// <summary>띠 하나가 닫히는 시간이 전체에서 차지하는 비율. 작을수록 띠가 뚝뚝 끊기듯 닫힌다.</summary>
        const float BandShare = 0.34f;
        const float CoverPulse = 0.9f;
        const float RevealPulse = 0.6f;

        /// <summary>띠가 꺼지는 순서 (위에서부터의 번호). 일부러 뒤섞어서 고장 난 화면처럼 보이게 한다.</summary>
        static readonly int[] Order = { 5, 11, 2, 8, 13, 0, 6, 10, 3, 12, 7, 1, 9, 4 };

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
        RectTransform[] bands;
        Image[] edges;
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

            fader.bands = new RectTransform[BandCount];
            fader.edges = new Image[BandCount];
            for (int i = 0; i < BandCount; i++)
            {
                // 위에서 i번째 띠. 화면 높이를 똑같이 나누고 틈이 안 보이게 1%씩 겹친다.
                var band = NewImage("Band" + i, go.transform, UITheme.Ink);
                var rt = band.rectTransform;
                float top = 1f - (float)i / BandCount, bottom = 1f - (float)(i + 1) / BandCount;
                rt.anchorMin = new Vector2(-0.05f, bottom - 0.004f);
                rt.anchorMax = new Vector2(1.05f, top + 0.004f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                rt.localScale = new Vector3(1f, 0f, 1f);
                fader.bands[i] = rt;

                // 띠가 닫히는 순간 가장자리에 스치는 밝은 줄
                var edge = NewImage("Edge", rt, UITheme.Bone.WithAlpha(0f));
                edge.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                edge.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                edge.rectTransform.sizeDelta = new Vector2(0f, 3f);
                fader.edges[i] = edge;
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
            GrimScreen.Pulse(on ? CoverPulse : RevealPulse);
            if (on) AudioManager.Instance.PlaySfx("screen_wipe", 0.45f);
            float start = cover;
            float total = Mathf.Max(0.12f, time);
            await UIAnim.Run(total, t =>
            {
                for (int k = 0; k < BandCount; k++)
                {
                    // k번째로 움직이는 띠. 시작 시각이 순서대로 밀린다.
                    int i = Order[k % Order.Length] % BandCount;
                    float begin = (1f - BandShare) * k / (BandCount - 1);
                    float p = Mathf.Clamp01((t - begin) / BandShare);
                    float s = on ? Mathf.Max(start, p * p) : Mathf.Min(start, 1f - p * p);
                    bands[i].localScale = new Vector3(1f, s, 1f);
                    // 움직이는 동안에만 밝은 줄이 보인다
                    float moving = p > 0f && p < 1f ? Mathf.Sin(p * Mathf.PI) : 0f;
                    edges[i].color = UITheme.Bone.WithAlpha(moving * 0.5f);
                }
                cover = on ? Mathf.Max(start, t) : Mathf.Min(start, 1f - t);
            }, token);
            if (token.IsCancellationRequested) return;
            cover = on ? 1f : 0f;
            foreach (var b in bands) b.localScale = new Vector3(1f, cover, 1f);
            foreach (var e in edges) e.color = UITheme.Bone.WithAlpha(0f);
            blocker.raycastTarget = on;
        }
    }
}
