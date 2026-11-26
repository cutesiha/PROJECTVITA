using System;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 전투 배너 (무드 시안의 클라이맥스 겹).
    /// - ENGAGE: 화면이 어두워지고, 경고 테이프 두 줄이 양쪽에서 엇갈려 들어오고, 흰 판(ENGAGE / 교전 개시)이 크게 찍힌 뒤 글리치,
    ///   잠깐 뒤 브라운관이 꺼지듯 가로 한 줄로 접히며 사라진다.
    /// - ROUND: 진한 보라 판이 왼쪽에서 들어왔다가 오른쪽으로 빠진다.
    /// 기울기, 위치, 색은 씬에서 고친다.
    /// </summary>
    public sealed class BattleBanners : MonoBehaviour
    {
        [Header("ENGAGE")]
        [SerializeField] GameObject engageRoot;
        [SerializeField] CanvasGroup engageDim;
        [SerializeField] RectTransform tapeA;
        [SerializeField] RectTransform tapeB;
        [SerializeField] RectTransform engageSlab;
        [SerializeField] CanvasGroup engageSlabGroup;
        [SerializeField] TMP_Text engageSmall;
        [SerializeField] UIGlitch engageGlitch;
        [SerializeField] float engageHold = 0.9f;

        [Header("ROUND")]
        [SerializeField] GameObject roundRoot;
        [SerializeField] RectTransform roundSlab;
        [SerializeField] CanvasGroup roundGroup;
        [SerializeField] TMP_Text roundNumber;
        [Tooltip("{0} = 라운드 번호. 글자 하나에 ROUND와 번호를 같이 쓴다")]
        [SerializeField] string roundFormat = "ROUND <color=#CBBFFF>{0:00}</color>";
        [SerializeField] float roundHold = 0.7f;

        /// <summary>판이 박힐 때 화면 흔들기 (세기)</summary>
        public Action<float> Shake;

        Vector2 tapeABase, tapeBBase, roundBase;

        void Awake()
        {
            if (tapeA != null) tapeABase = tapeA.anchoredPosition;
            if (tapeB != null) tapeBBase = tapeB.anchoredPosition;
            if (roundSlab != null) roundBase = roundSlab.anchoredPosition;
            if (engageRoot != null) engageRoot.SetActive(false);
            if (roundRoot != null) roundRoot.SetActive(false);
        }

        public async Awaitable Engage(string small, CancellationToken token)
        {
            if (engageRoot == null) return;
            var root = (RectTransform)engageRoot.transform;
            root.localScale = Vector3.one;
            engageRoot.SetActive(true);
            var group = engageRoot.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = 1f;
            if (engageSlabGroup != null) engageSlabGroup.alpha = 0f;
            try
            {
                if (engageDim != null) Tween.Forget(UIAnim.Run(0.15f, t => engageDim.alpha = t, token));
                if (tapeA != null) Tween.Forget(UIAnim.Run(0.26f, t => tapeA.anchoredPosition = tapeABase + new Vector2(-2500f * (1f - UIAnim.EaseOut(t)), 0f), token));
                if (tapeB != null) Tween.Forget(UIAnim.Run(0.26f, t => tapeB.anchoredPosition = tapeBBase + new Vector2(2500f * (1f - UIAnim.EaseOut(t)), 0f), token, 0.05f));
                if (engageSlab != null)
                    Tween.Forget(UIAnim.Run(0.28f, t =>
                    {
                        float s = t < 0.72f ? Mathf.Lerp(1.9f, 0.96f, UIAnim.EaseOut(t / 0.72f)) : Mathf.Lerp(0.96f, 1f, (t - 0.72f) / 0.28f);
                        engageSlab.localScale = Vector3.one * s;
                        if (engageSlabGroup != null) engageSlabGroup.alpha = Mathf.Clamp01(t * 2f);
                    }, token, 0.15f));
                if (engageSmall != null) Tween.Forget(UIFx.Scramble(engageSmall, small, 0.6f, token));

                await UIAnim.Run(0.43f, _ => { }, token);
                Shake?.Invoke(1.6f);
                if (engageGlitch != null) engageGlitch.Play(0.38f);
                await UIAnim.Run(engageHold, _ => { }, token);

                // 브라운관이 꺼지듯 가로 한 줄로 접힌다
                await UIAnim.Run(0.24f, t =>
                {
                    float y = t < 0.75f ? Mathf.Lerp(1f, 0.01f, UIAnim.EaseIn(t / 0.75f)) : 0.01f;
                    root.localScale = new Vector3(t < 0.75f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f), y, 1f);
                }, token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (this != null)
                {
                    engageRoot.SetActive(false);
                    root.localScale = Vector3.one;
                }
            }
        }

        public async Awaitable Round(int round, CancellationToken token)
        {
            if (roundRoot == null || roundSlab == null) return;
            if (roundNumber != null) roundNumber.text = string.Format(roundFormat, round);
            roundRoot.SetActive(true);
            try
            {
                await UIAnim.Run(0.28f, t =>
                {
                    float x = t < 0.7f ? Mathf.Lerp(-400f, 20f, UIAnim.EaseOut(t / 0.7f)) : Mathf.Lerp(20f, 0f, (t - 0.7f) / 0.3f);
                    roundSlab.anchoredPosition = roundBase + new Vector2(x, 0f);
                    if (roundGroup != null) roundGroup.alpha = Mathf.Clamp01(t * 2f);
                }, token);
                await UIAnim.Run(roundHold, _ => { }, token);
                await UIAnim.Run(0.2f, t =>
                {
                    roundSlab.anchoredPosition = roundBase + new Vector2(400f * UIAnim.EaseIn(t), 0f);
                    if (roundGroup != null) roundGroup.alpha = 1f - t;
                }, token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (this != null)
                {
                    roundRoot.SetActive(false);
                    roundSlab.anchoredPosition = roundBase;
                }
            }
        }
    }
}
