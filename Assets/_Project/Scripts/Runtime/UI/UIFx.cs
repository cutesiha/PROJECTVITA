using System.Text;
using System.Threading;
using ProjectVita.Core;
using TMPro;
using UnityEngine;

namespace ProjectVita.UI
{
    /// <summary>
    /// 무드 시안의 짧은 연출 도우미. 모두 실제 시간(일시정지와 무관)으로 돈다.
    /// - Scramble: 글자가 기호로 뒤섞였다가 앞에서부터 맞춰진다 (해독)
    /// - StampIn: 도장이 크게 찍히듯 커졌다 작아지며 나타난다
    /// - Shake: 계단식으로 덜컥거리며 흔들린다 (설정의 화면 흔들림을 따른다)
    /// - Redacted: 글자 위를 덮는 검열 바 (TMP mark 태그)
    /// </summary>
    public static class UIFx
    {
        // 기본 폰트에 다 있는 글자만 쓴다 (없는 글자는 TMP가 경고를 낸다).
        const string Glyphs = "#%&@<>/|=+*01XAEF";

        public static async Awaitable Scramble(TMP_Text text, string target, float duration, CancellationToken token)
        {
            if (text == null || string.IsNullOrEmpty(target)) return;
            var rnd = new System.Random();
            var sb = new StringBuilder(target.Length);
            float step = 0f;
            await UIAnim.Run(duration, t =>
            {
                if (text == null) return;
                step -= Time.unscaledDeltaTime;
                if (step > 0f && t < 1f) return;
                step = 1f / 30f; // 30fps로만 바꿔야 지글거림이 보인다
                int n = Mathf.FloorToInt(target.Length * t);
                sb.Clear();
                sb.Append(target, 0, n);
                for (int i = n; i < target.Length; i++)
                    sb.Append(char.IsWhiteSpace(target[i]) ? target[i] : Glyphs[rnd.Next(Glyphs.Length)]);
                text.text = sb.ToString();
            }, token);
            if (text != null) text.text = target;
        }

        public static async Awaitable StampIn(RectTransform rt, CanvasGroup group, CancellationToken token, float fromScale = 2.4f, float time = 0.18f)
        {
            if (rt == null) return;
            await UIAnim.Run(time, t =>
            {
                if (rt == null) return;
                float s = t < 0.75f ? Mathf.Lerp(fromScale, 0.95f, UIAnim.EaseOut(t / 0.75f)) : Mathf.Lerp(0.95f, 1f, (t - 0.75f) / 0.25f);
                rt.localScale = Vector3.one * s;
                if (group != null) group.alpha = Mathf.Clamp01(t * 2.5f);
            }, token);
        }

        /// <summary>대상을 계단식으로 흔든다. 끝나면 원래 자리로. 1/30초마다만 위치를 바꿔서 덜컥거리게.</summary>
        public static async Awaitable Shake(RectTransform rt, float amplitude, float time, CancellationToken token)
        {
            if (rt == null || !GameSettings.ScreenShake) return;
            var basePos = rt.anchoredPosition;
            var rnd = new System.Random();
            float step = 0f;
            await UIAnim.Run(time, t =>
            {
                if (rt == null) return;
                if (t >= 1f)
                {
                    rt.anchoredPosition = basePos;
                    return;
                }
                step -= Time.unscaledDeltaTime;
                if (step > 0f) return;
                step = 1f / 30f;
                float decay = 1f - t;
                rt.anchoredPosition = basePos + new Vector2((float)(rnd.NextDouble() * 2 - 1), (float)(rnd.NextDouble() * 2 - 1)) * amplitude * decay;
            }, token);
            if (rt != null) rt.anchoredPosition = basePos;
        }

        /// <summary>검열 바: 글자색과 같은 색의 mark로 덮는다 ("LOC ████ — ...").</summary>
        public static string Redacted(int length, Color color)
        {
            string hex = ColorUtility.ToHtmlStringRGB(color);
            return $"<mark=#{hex}FF><color=#{hex}>{new string('X', Mathf.Max(1, length))}</color></mark>";
        }
    }
}
