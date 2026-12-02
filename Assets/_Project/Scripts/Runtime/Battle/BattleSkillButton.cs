using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 스킬 카드 (무드 시안): 기울어진 판 + [숫자 키] [타입 칩] 비용 마름모 / 이름 / 설명과 위력.
    /// 마우스를 올리면 진한 보라가 왼쪽부터 차오르며 떠오르고(UIHoverFx), 대상을 고르는 동안은 흰 테두리와 흰 그림자로 고정된다.
    /// 능력치 창의 스킬 목록도 같은 모양을 쓴다 (누를 수 없게).
    /// 타입 글자 색은 임시다: 위력 0(보조) = 라벤더, 무속성 = 글자색, 속성 = 푸른 보라. 전투 기획이 오면 데이터로 뺀다.
    /// </summary>
    public sealed class BattleSkillButton : MonoBehaviour
    {
        [SerializeField] Button button;
        [SerializeField] CanvasGroup content;
        [SerializeField] UIHoverFx hover;
        [Tooltip("판 테두리 (Outline 효과)")]
        [SerializeField] Outline border;
        [SerializeField] Shadow shadow;
        [SerializeField] Image typeChip;
        [SerializeField] TMP_Text typeText;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text descText;
        [SerializeField] TMP_Text costText;
        [SerializeField] RectTransform costPips;
        [SerializeField] Image costPipTemplate;
        [SerializeField] TMP_Text keyText;

        bool selected;
        Color shadowHover;

        public Button Button => button;

        void Awake()
        {
            if (costPipTemplate != null) costPipTemplate.gameObject.SetActive(false);
            if (shadow != null) shadowHover = shadow.effectColor;
        }

        /// <param name="cooldownLeft">재사용까지 남은 자기 차례 수. 0보다 크면 설명 앞에 표시한다</param>
        public void Set(SkillDef s, int index, bool usable, int cooldownLeft = 0)
        {
            var color = TypeColor(s);
            typeText.text = TypeLabel(s);
            typeText.color = color;
            if (typeChip != null) typeChip.color = color.WithAlpha(0.16f);
            nameText.text = s.displayName;
            string desc = s.description;
            if (s.power > 0) desc += $" · 위력 {s.power}";
            if (s.accuracy < 100) desc += $" · 명중 {s.accuracy}%";
            if (s.cooldown > 0) desc += $" · 재사용 {s.cooldown}턴";
            if (cooldownLeft > 0) desc = $"<b>{cooldownLeft}턴 뒤 사용 가능</b> · " + desc;
            descText.text = desc;

            int cost = string.IsNullOrEmpty(s.costKind) ? 0 : s.costValue;
            if (costText != null) costText.text = cost <= 0 ? "" : cost > 6 ? $"{s.costKind.ToUpperInvariant()} {cost}" : s.costKind.ToUpperInvariant();
            if (costPips != null && costPipTemplate != null)
            {
                int pips = cost > 0 && cost <= 6 ? cost : 0;
                for (int i = costPips.childCount - 1; i >= 0; i--)
                {
                    var child = costPips.GetChild(i);
                    if (child != costPipTemplate.transform) Destroy(child.gameObject);
                }
                for (int i = 0; i < pips; i++)
                {
                    var p = Instantiate(costPipTemplate, costPips);
                    p.gameObject.SetActive(true);
                }
            }
            if (keyText != null) keyText.text = index >= 0 ? (index + 1).ToString() : "";
            if (button != null) button.interactable = usable;
            content.alpha = usable ? 1f : 0.32f;
            SetSelected(false);
        }

        /// <summary>대상을 고르는 동안: 흰 테두리 + 흰 그림자로 켜 둔다.</summary>
        public void SetSelected(bool on)
        {
            selected = on;
            if (hover != null) hover.SetForced(on);
            if (border != null) border.effectColor = on ? UITheme.White : UITheme.VioletLine;
            if (shadow != null) shadow.effectColor = on ? UITheme.White : shadowHover.WithAlpha(shadow.effectColor.a);
        }

        public static string TypeLabel(SkillDef s) =>
            s.basic ? "일반" : !string.IsNullOrEmpty(s.type) ? s.type.ToUpperInvariant() : s.power <= 0 ? "보조" : "무속성";

        public static Color TypeColor(SkillDef s) =>
            s.power <= 0 ? UITheme.PaperInkDim : string.IsNullOrEmpty(s.type) ? UITheme.PaperInk : UITheme.Rust;
    }
}
