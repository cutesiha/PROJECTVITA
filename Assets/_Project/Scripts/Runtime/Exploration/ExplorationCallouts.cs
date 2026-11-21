using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 대사창 위에 뜨는 탐색 표시 두 가지 (임시 UI 시안의 조사 창 머리와 전투 시작 버튼을 대사창에 맞게 옮긴 것).
    /// - 조사 머리표: 조사하는 동안 [SCAN] 이름. 전투가 있는 대상이면 [WARNING]과 붉은 테두리.
    /// - 전투 시작: 전투가 있는 대상의 대사가 끝나면 ENEMY ENGAGED + [▸ 전투 시작]. 누르거나 Enter를 치면 전투로 간다.
    /// 오브젝트는 켜 둔 채로 알파만 바꾼다.
    /// </summary>
    public sealed class ExplorationCallouts : MonoBehaviour
    {
        [Header("조사 머리표")]
        [SerializeField] CanvasGroup scanTag;
        [SerializeField] TMP_Text scanEyebrow;
        [SerializeField] TMP_Text scanName;
        [SerializeField] Image scanLine;
        [SerializeField] string scanLabel = "SCAN";
        [SerializeField] string warningLabel = "WARNING";
        [SerializeField] Color scanColor = new Color(0.91f, 0.53f, 0.23f);
        [SerializeField] Color warningColor = new Color(0.88f, 0.32f, 0.32f);
        [SerializeField] Color scanLineColor = new Color(0.48f, 0.51f, 0.65f, 0.24f);
        [SerializeField] Color warningLineColor = new Color(0.88f, 0.32f, 0.32f, 0.45f);

        [Header("전투 시작")]
        [SerializeField] CanvasGroup battleCta;
        [SerializeField] Button battleButton;
        [SerializeField] RectTransform battleArrow;

        [Header("움직임")]
        [SerializeField] float showTime = 0.3f;
        [Tooltip("나타날 때 시작하는 위치 (원래 위치 기준, px)")]
        [SerializeField] Vector2 showOffset = new Vector2(0f, -11f);

        CancellationTokenSource scanCts, ctaCts;
        Vector2 scanBase, ctaBase, arrowBase;
        bool clicked;

        void Awake()
        {
            scanBase = ((RectTransform)scanTag.transform).anchoredPosition;
            ctaBase = ((RectTransform)battleCta.transform).anchoredPosition;
            if (battleArrow != null) arrowBase = battleArrow.anchoredPosition;
            SetGroup(scanTag, 0f, false);
            SetGroup(battleCta, 0f, false);
            battleButton.onClick.AddListener(() => clicked = true);
        }

        public void ShowScan(string displayName, bool danger)
        {
            scanEyebrow.text = danger ? warningLabel : scanLabel;
            scanEyebrow.color = danger ? warningColor : scanColor;
            scanName.text = displayName;
            if (scanLine != null) scanLine.color = danger ? warningLineColor : scanLineColor;
            Animate(scanTag, scanBase, true, ref scanCts);
        }

        public void HideScan() => Animate(scanTag, scanBase, false, ref scanCts);

        /// <summary>전투 시작 버튼을 띄우고 누를 때까지 기다린다.</summary>
        public async Awaitable WaitBattle(CancellationToken token)
        {
            clicked = false;
            Animate(battleCta, ctaBase, true, ref ctaCts);
            try
            {
                while (!clicked && !token.IsCancellationRequested)
                {
                    var kb = Keyboard.current;
                    if (kb != null && !GamePause.IsPaused && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) break;
                    await Awaitable.NextFrameAsync(token);
                }
            }
            catch (System.OperationCanceledException)
            {
            }
            if (this != null) Animate(battleCta, ctaBase, false, ref ctaCts);
        }

        void Update()
        {
            // ▸가 위아래로 살짝 튄다 (1.1초)
            if (battleArrow != null && battleCta.alpha > 0f)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(Mathf.Repeat(Time.unscaledTime, 1.1f) / 1.1f * Mathf.PI * 2f);
                battleArrow.anchoredPosition = arrowBase + new Vector2(0f, -4f * k);
            }
        }

        void Animate(CanvasGroup g, Vector2 basePos, bool show, ref CancellationTokenSource cts)
        {
            var token = UIAnim.Restart(ref cts, destroyCancellationToken);
            var rt = (RectTransform)g.transform;
            float from = g.alpha;
            g.blocksRaycasts = show;
            g.interactable = show;
            Tween.Forget(UIAnim.Run(show ? showTime : showTime * 0.6f, t =>
            {
                float e = show ? UIAnim.EaseOut(t) : UIAnim.EaseIn(t);
                g.alpha = Mathf.Lerp(from, show ? 1f : 0f, e);
                rt.anchoredPosition = basePos + showOffset * (1f - g.alpha);
            }, token));
        }

        static void SetGroup(CanvasGroup g, float alpha, bool on)
        {
            g.alpha = alpha;
            g.blocksRaycasts = on;
            g.interactable = on;
        }
    }
}
