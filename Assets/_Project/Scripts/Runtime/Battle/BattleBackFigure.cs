using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 전투 화면 왼쪽 아래에 크게 서 있는, 지금 행동을 고르는 아군의 뒷모습.
    /// 그림은 Art/Battle/{portrait_id}_back.png. 없으면 임시 실루엣(placeholder)과 이름을 보여 준다.
    /// 차례가 바뀌면 아래로 꺼졌다가 새 인물이 올라오고, 서 있는 동안 숨쉬듯 조금 오르내린다.
    /// </summary>
    public sealed class BattleBackFigure : MonoBehaviour
    {
        [SerializeField] RectTransform body;
        [SerializeField] Image image;
        [SerializeField] CanvasGroup group;
        [Tooltip("뒷모습 그림이 없을 때 쓰는 임시 실루엣")]
        [SerializeField] Sprite placeholder;
        [SerializeField] Color placeholderColor = new Color(0.42f, 0.40f, 0.36f);
        [SerializeField] Color artColor = new Color(0.78f, 0.76f, 0.72f);
        [Tooltip("임시 실루엣일 때만 보이는 이름 (그림이 오면 숨는다)")]
        [SerializeField] TMP_Text placeholderLabel;

        [Header("움직임")]
        [Tooltip("숨쉬며 오르내리는 거리 (px)")]
        [SerializeField] float breathAmount = 7f;
        [SerializeField] float breathPeriod = 4.6f;
        [SerializeField] float breathScale = 0.006f;
        [Tooltip("차례가 바뀔 때 아래에서 올라오는 거리와 시간")]
        [SerializeField] float riseDistance = 160f;
        [SerializeField] float riseTime = 0.32f;

        Vector2 basePos;
        float offset;
        string shownId;
        CancellationTokenSource cts;

        void Awake()
        {
            if (body != null) basePos = body.anchoredPosition;
            if (group != null) group.alpha = 0f;
        }

        /// <summary>행동을 고를 아군이 정해졌을 때 부른다.</summary>
        public void Show(Unit ally)
        {
            if (ally == null || image == null) return;
            if (shownId == ally.Def.id && group != null && group.alpha > 0.99f) return;
            shownId = ally.Def.id;
            var token = UIAnim.Restart(ref cts, destroyCancellationToken);
            Tween.Forget(Swap(ally, token));
        }

        public void Hide()
        {
            shownId = null;
            var token = UIAnim.Restart(ref cts, destroyCancellationToken);
            float from = group != null ? group.alpha : 0f;
            Tween.Forget(UIAnim.Run(0.25f, t =>
            {
                if (group != null) group.alpha = Mathf.Lerp(from, 0f, t);
                offset = -riseDistance * UIAnim.EaseIn(t);
            }, token));
        }

        async Awaitable Swap(Unit ally, CancellationToken token)
        {
            // 먼저 있던 인물이 아래로 꺼진다
            float from = group != null ? group.alpha : 0f;
            if (from > 0.01f)
                await UIAnim.Run(0.14f, t =>
                {
                    if (group != null) group.alpha = Mathf.Lerp(from, 0f, t);
                    offset = -riseDistance * 0.5f * UIAnim.EaseIn(t);
                }, token);
            if (this == null || token.IsCancellationRequested) return;

            var sprite = AssetCatalog.Instance.FindBattleBack(ally.Def.portraitId);
            bool hasArt = sprite != null;
            image.sprite = hasArt ? sprite : placeholder;
            image.color = hasArt ? artColor : placeholderColor;
            image.preserveAspect = true;
            image.enabled = image.sprite != null;
            if (placeholderLabel != null)
            {
                placeholderLabel.gameObject.SetActive(!hasArt);
                placeholderLabel.text = ally.Name;
            }

            await UIAnim.Run(riseTime, t =>
            {
                if (group != null) group.alpha = Mathf.Clamp01(t * 2f);
                offset = -riseDistance * (1f - UIAnim.EaseOut(t));
            }, token);
        }

        void LateUpdate()
        {
            if (body == null) return;
            float k = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.1f, breathPeriod));
            body.anchoredPosition = basePos + new Vector2(0f, offset + k * breathAmount);
            float s = 1f + (k * 0.5f + 0.5f) * breathScale;
            body.localScale = new Vector3(s, s, 1f);
        }
    }
}
