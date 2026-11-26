using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 마우스를 올렸을 때의 연출: 숨어 있던 것(막대, 강조 띠, 화살표)이 나타나고, 글자가 옆으로 밀리고, 색이 바뀌고, 자간이 넓어진다.
    /// 무드 시안의 굵은 판: 왼쪽부터 차오르는 판(sweep, 검열 바처럼)과 판 그림자(shadows)가 나타난다.
    /// 일시정지 중에도 돌도록 실제 시간으로 움직인다. 비활성화되면 원래대로 돌아간다.
    /// 같은 오브젝트의 Button이 interactable이 아니면 반응하지 않는다. SetForced(true)면 마우스와 관계없이 켜진 상태로 둔다 (선택됨).
    /// </summary>
    public sealed class UIHoverFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("호버하면 나타나는 것. 알파 0에서 지금 알파로")]
        [SerializeField] Graphic[] reveal;
        [Tooltip("호버하면 움직이는 것")]
        [SerializeField] RectTransform[] shift;
        [SerializeField] Vector2 shiftBy = new Vector2(10f, 0f);
        [Tooltip("호버하면 hoverColor로 바뀌는 것")]
        [SerializeField] Graphic[] tint;
        [SerializeField] Color hoverColor = new Color(0.96f, 0.95f, 1f);
        [Tooltip("호버하면 lineHoverColor(알파 포함)로 바뀌는 것. 테두리처럼 진해져야 하는 것")]
        [SerializeField] Graphic[] lineTint;
        [SerializeField] Color lineHoverColor = new Color(0.48f, 0.36f, 1f, 0.6f);
        [Tooltip("호버하면 자간이 넓어지는 글자")]
        [SerializeField] TMP_Text spacing;
        [SerializeField] float spacingAdd = 8f;
        [Tooltip("호버하면 왼쪽부터 가로로 차오르는 판 (pivot x = 0). 검열 바처럼 덮는다")]
        [SerializeField] RectTransform[] sweep;
        [Tooltip("호버하면 나타나는 판 그림자 (Shadow 효과의 알파 0 → 지금 알파)")]
        [SerializeField] Shadow[] shadows;
        [SerializeField] float time = 0.16f;

        Selectable selectable;
        float[] revealAlpha, shadowAlpha;
        Vector2[] shiftBase;
        Color[] tintBase;
        Color[] lineBase;
        float spacingBase;
        float t, target;
        bool ready, hovered, forced;

        void Awake() => Capture();

        void Capture()
        {
            if (ready) return;
            ready = true;
            selectable = GetComponent<Selectable>();
            revealAlpha = new float[reveal?.Length ?? 0];
            for (int i = 0; i < revealAlpha.Length; i++) revealAlpha[i] = reveal[i] != null ? reveal[i].color.a : 0f;
            shiftBase = new Vector2[shift?.Length ?? 0];
            for (int i = 0; i < shiftBase.Length; i++) shiftBase[i] = shift[i] != null ? shift[i].anchoredPosition : Vector2.zero;
            tintBase = new Color[tint?.Length ?? 0];
            for (int i = 0; i < tintBase.Length; i++) tintBase[i] = tint[i] != null ? tint[i].color : Color.white;
            lineBase = new Color[lineTint?.Length ?? 0];
            for (int i = 0; i < lineBase.Length; i++) lineBase[i] = lineTint[i] != null ? lineTint[i].color : Color.white;
            shadowAlpha = new float[shadows?.Length ?? 0];
            for (int i = 0; i < shadowAlpha.Length; i++) shadowAlpha[i] = shadows[i] != null ? shadows[i].effectColor.a : 0f;
            if (spacing != null) spacingBase = spacing.characterSpacing;
            Apply(0f);
        }

        /// <summary>코드가 바꾼 색(켜짐 상태 등)을 새 기본 색으로 삼는다.</summary>
        public void SetTintBase(Graphic g, Color c)
        {
            Capture();
            for (int i = 0; i < tintBase.Length; i++)
                if (tint[i] == g) tintBase[i] = c;
            for (int i = 0; i < lineBase.Length; i++)
                if (lineTint[i] == g) lineBase[i] = c;
            Apply(t);
        }

        /// <summary>선택된 상태처럼 계속 켜 둔다 (스킬 카드 선택 등).</summary>
        public void SetForced(bool on)
        {
            Capture();
            forced = on;
            Retarget();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            Retarget();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovered = false;
            Retarget();
        }

        void Retarget()
        {
            bool usable = selectable == null || selectable.IsInteractable();
            target = forced || (hovered && usable) ? 1f : 0f;
        }

        void OnDisable()
        {
            hovered = false;
            target = forced ? 1f : 0f;
            t = target;
            if (ready) Apply(UIAnim.EaseOut(t));
        }

        void Update()
        {
            if (selectable != null && !selectable.IsInteractable() && !forced) target = 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, time));
            Apply(UIAnim.EaseOut(t));
        }

        void Apply(float k)
        {
            for (int i = 0; i < revealAlpha.Length; i++)
                if (reveal[i] != null) reveal[i].color = reveal[i].color.WithAlpha(revealAlpha[i] * k);
            for (int i = 0; i < shiftBase.Length; i++)
                if (shift[i] != null) shift[i].anchoredPosition = shiftBase[i] + shiftBy * k;
            for (int i = 0; i < tintBase.Length; i++)
                if (tint[i] != null) tint[i].color = Color.Lerp(tintBase[i], hoverColor.WithAlpha(tintBase[i].a), k);
            for (int i = 0; i < lineBase.Length; i++)
                if (lineTint[i] != null) lineTint[i].color = Color.Lerp(lineBase[i], lineHoverColor, k);
            if (sweep != null)
                foreach (var s in sweep)
                    if (s != null) s.localScale = new Vector3(Mathf.Max(0.0001f, k), 1f, 1f);
            for (int i = 0; i < shadowAlpha.Length; i++)
                if (shadows[i] != null) shadows[i].effectColor = shadows[i].effectColor.WithAlpha(shadowAlpha[i] * k);
            if (spacing != null) spacing.characterSpacing = spacingBase + spacingAdd * k;
        }
    }
}
