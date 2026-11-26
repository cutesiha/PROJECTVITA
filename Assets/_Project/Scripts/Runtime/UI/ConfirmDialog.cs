using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 확인창 ("타이틀로 돌아갑니다. 진행 중인 대화는 저장되지 않습니다." 예 / 아니오).
    /// 씬마다 하나 있고, ConfirmDialog.Current로 부른다. Esc는 '아니오'다 (메뉴 쪽에서 Cancel을 부른다).
    /// </summary>
    public sealed class ConfirmDialog : MonoBehaviour
    {
        [SerializeField] UIPanelAnim panel;
        [SerializeField] TMP_Text eyebrowText;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text messageText;
        [SerializeField] Button yesButton;
        [SerializeField] TMP_Text yesLabel;
        [SerializeField] Image yesFill;
        [SerializeField] Button noButton;

        public static ConfirmDialog Current { get; private set; }

        Action onYes, onNo;

        public bool IsOpen => panel != null && panel.IsShown;

        void Awake()
        {
            Current = this;
            panel.HideInstant();
            yesButton.onClick.AddListener(() => Answer(true));
            noButton.onClick.AddListener(() => Answer(false));
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <param name="titleEn">영문 제목 (Michroma 글꼴)</param>
        /// <param name="titleKr">한글 제목</param>
        /// <param name="danger">예 버튼을 빨갛게</param>
        public void Show(string eyebrow, string titleEn, string titleKr, string message, string yes, bool danger, Action onYes, Action onNo = null)
        {
            this.onYes = onYes;
            this.onNo = onNo;
            eyebrowText.text = eyebrow;
            titleText.text = WindowTitle(titleEn, titleKr);
            messageText.text = message;
            yesLabel.text = yes;
            if (yesFill != null) yesFill.color = danger ? UITheme.Alert : UITheme.White;
            panel.transform.SetAsLastSibling();
            panel.Show();
        }

        public void Cancel() => Answer(false);

        /// <summary>
        /// 창 제목: 굵은 한글이 먼저, 뒤에 작은 영문 꼬리표(라벤더). 제목 글자는 Michroma라 한글은 대체 폰트(에이투지체)로 그려진다.
        /// 제목 글자의 자간(영문용)이 한글에는 너무 넓어서 한글 부분만 cspace로 줄인다.
        /// </summary>
        public static string WindowTitle(string en, string kr) =>
            $"<cspace=-0.14em><b>{kr}</b></cspace><space=0.6em><size=50%><color={UITheme.ToHex(UITheme.Lav)}>{en}</color></size>";

        void Answer(bool yes)
        {
            if (!IsOpen) return;
            panel.Hide();
            EventSystem.current?.SetSelectedGameObject(null);
            var callback = yes ? onYes : onNo;
            onYes = onNo = null;
            callback?.Invoke();
        }
    }
}
