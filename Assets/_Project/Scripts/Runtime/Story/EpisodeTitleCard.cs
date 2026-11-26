using System;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Story
{
    /// <summary>
    /// 에피소드 시작 카드 (무드 시안): 기울어진 보라 판(FILE OPENED, EPISODE 00, 제목)이 날아들고, 경고 테이프가 지나가고,
    /// CLASSIFIED 도장이 찍힌 뒤, 검열 바가 덮으며 사라진다. 에피소드를 처음 시작할 때만 나온다 (이어하기, 전투 복귀, 핫리로드는 제외).
    /// 번호는 Episodes.csv의 행 순서(0부터)다. 문구와 시간은 인스펙터에서 바꾼다.
    /// </summary>
    public sealed class EpisodeTitleCard : MonoBehaviour
    {
        [SerializeField] bool showOnEpisodeStart = true;
        [SerializeField] GameObject root;
        [SerializeField] CanvasGroup dim;
        [SerializeField] RectTransform slab;
        [SerializeField] RectTransform tape;
        [SerializeField] RectTransform stamp;
        [SerializeField] CanvasGroup stampGroup;
        [SerializeField] TMP_Text numberText;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text metaText;
        [SerializeField] RectTransform[] bars;
        [Tooltip("도장이 찍힐 때 흔들 대상 (무대)")]
        [SerializeField] RectTransform shakeTarget;

        [SerializeField] string numberFormat = "EPISODE {0:00}";
        [SerializeField] string metaFormat = "NODE {0}  //  RESTRICTED";
        [SerializeField] float hold = 1.15f;

        Vector2 slabBase, tapeBase;

        void Awake()
        {
            if (slab != null) slabBase = slab.anchoredPosition;
            if (tape != null) tapeBase = tape.anchoredPosition;
            if (root != null) root.SetActive(false);
        }

        public async Awaitable Play(Episode episode, int index, CancellationToken token)
        {
            if (!showOnEpisodeStart || episode == null || root == null) return;
            root.SetActive(true);
            var group = root.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            if (stampGroup != null) stampGroup.alpha = 0f;
            foreach (var b in bars) if (b != null) b.localScale = new Vector3(0f, 1f, 1f);
            if (metaText != null) metaText.text = string.Format(metaFormat, episode.StartNode);
            try
            {
                if (dim != null) Tween.Forget(UIAnim.Run(0.15f, t => dim.alpha = t, token));
                Tween.Forget(UIAnim.Run(0.4f, t =>
                {
                    float x = t < 0.78f ? Mathf.Lerp(-1500f, 34f, UIAnim.EaseOut(t / 0.78f)) : Mathf.Lerp(34f, 0f, (t - 0.78f) / 0.22f);
                    slab.anchoredPosition = slabBase + new Vector2(x, 0f);
                }, token));
                if (tape != null) Tween.Forget(UIAnim.Run(0.44f, t => tape.anchoredPosition = tapeBase + new Vector2(2400f * (1f - UIAnim.EaseOut(t)), 0f), token, 0.09f));
                if (numberText != null) Tween.Forget(UIFx.Scramble(numberText, string.Format(numberFormat, index), 0.42f, token));
                if (titleText != null) Tween.Forget(UIFx.Scramble(titleText, episode.DisplayName, 0.52f, token));

                await UIAnim.Run(0.56f, _ => { }, token);
                if (stamp != null) await UIFx.StampIn(stamp, stampGroup, token);
                if (shakeTarget != null) Tween.Forget(UIFx.Shake(shakeTarget, 9f, 0.22f, token));
                await UIAnim.Run(hold, _ => { }, token);

                // 검열 바가 판을 덮는다
                for (int i = 0; i < bars.Length; i++)
                {
                    var b = bars[i];
                    if (b == null) continue;
                    Tween.Forget(UIAnim.Run(0.2f, t => b.localScale = new Vector3(UIAnim.EaseInOut(t), 1f, 1f), token, i * 0.055f));
                }
                await UIAnim.Run(0.2f + 0.055f * bars.Length, _ => { }, token);
                if (group != null) await UIAnim.Run(0.18f, t => group.alpha = 1f - t, token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (this != null)
                {
                    root.SetActive(false);
                    if (slab != null) slab.anchoredPosition = slabBase;
                    if (tape != null) tape.anchoredPosition = tapeBase;
                }
            }
        }
    }
}
