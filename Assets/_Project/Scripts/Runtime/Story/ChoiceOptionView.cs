using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Story
{
    /// <summary>
    /// 선택지 한 칸 (무드 시안): 기울어진 검은 판 + [번호] 글자 + CHOICE 0N.
    /// 마우스를 올리면 푸른 보라가 왼쪽부터 차오르고(UIHoverFx), 고르면 흰 판으로 바뀌며 SELECTED 도장이 찍히고,
    /// 고르지 않은 선택지는 검열 바(REDACTED)로 덮인다.
    /// </summary>
    public sealed class ChoiceOptionView : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] UIHoverFx hover;
        [SerializeField] TMP_Text keyText;
        [SerializeField] Image keyChip;
        [SerializeField] TMP_Text labelText;
        [SerializeField] TMP_Text subText;
        [Tooltip("고르면 왼쪽부터 차오르는 흰 판 (pivot x = 0)")]
        [SerializeField] RectTransform chosenFill;
        [SerializeField] RectTransform redactBar;
        [SerializeField] RectTransform stamp;
        [SerializeField] CanvasGroup stampGroup;

        [SerializeField] Color chosenText = new Color(0.02f, 0.01f, 0.04f);
        [Tooltip("고를 때 도장 소리 (Audio/SFX)")]
        [SerializeField] string chooseSound = "ui_stamp";

        public Button Button => button;
        public RectTransform Body => (RectTransform)transform;

        public void Set(int index, string text)
        {
            if (keyText != null) keyText.text = (index + 1).ToString();
            if (labelText != null) labelText.text = text;
            if (subText != null) subText.text = $"CHOICE {index + 1:00}";
            if (chosenFill != null) chosenFill.localScale = new Vector3(0f, 1f, 1f);
            if (redactBar != null) redactBar.localScale = new Vector3(0f, 1f, 1f);
            if (stampGroup != null) stampGroup.alpha = 0f;
        }

        /// <summary>고른 선택지: 흰 판이 차오르고 글자가 검게, SELECTED 도장.</summary>
        public async Awaitable Choose(CancellationToken token)
        {
            GrimScreen.Pulse(0.5f);
            AudioManager.Instance.PlaySfx(chooseSound, 0.9f);
            if (hover != null) hover.SetForced(true);
            if (button != null) button.interactable = false;
            if (labelText != null) labelText.color = chosenText;
            if (subText != null) subText.color = chosenText;
            if (keyChip != null) keyChip.color = chosenText;
            if (keyText != null) keyText.color = chosenText;
            if (chosenFill != null)
                Tween.Forget(UIAnim.Run(0.12f, t => chosenFill.localScale = new Vector3(UIAnim.EaseOut(t), 1f, 1f), token));
            if (stamp != null) await UIFx.StampIn(stamp, stampGroup, token, 2.4f, 0.2f);
        }

        /// <summary>고르지 않은 선택지: 검열 바가 글자를 덮는다.</summary>
        public void Redact(CancellationToken token)
        {
            if (button != null) button.interactable = false;
            if (labelText != null) labelText.alpha = 0.4f;
            if (subText != null) subText.alpha = 0.4f;
            if (redactBar != null)
                Tween.Forget(UIAnim.Run(0.22f, t => redactBar.localScale = new Vector3(UIAnim.EaseInOut(t), 1f, 1f), token));
        }
    }
}
