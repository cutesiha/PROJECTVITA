using System;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 장소 화면의 조사 대상 하나 (임시 UI 시안 explore-b-click.html의 핫스팟).
    /// - 클릭 영역 = 이 오브젝트 (CSV area). 평소에는 보이지 않고, 개발 빌드에서만 옅게 보인다.
    /// - 마커 = 영역 가운데의 육각형 + 마름모 + 맥동하는 테두리. 마우스를 올리면 이름표가 아래에서 떠오르고 육각형이 시안으로 빛난다.
    /// - 상태: 보통(페리윙클, 시안 맥동), 위험(전투가 있는 대상, 앰버), 조사함(흐려지고 맥동 없음).
    /// 색과 크기는 씬의 HotspotTemplate에서 고친다.
    /// </summary>
    public sealed class ExplorationHotspot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public enum State { Normal, Danger, Done }

        [SerializeField] Image area;
        [SerializeField] RectTransform marker;
        [SerializeField] CanvasGroup markerGroup;
        [SerializeField] Image ring;
        [SerializeField] Image pulse;
        [SerializeField] Image glow;
        [SerializeField] Image icon;
        [SerializeField] CanvasGroup labelGroup;
        [SerializeField] RectTransform labelBox;
        [SerializeField] TMP_Text label;
        [SerializeField] Image labelLine;

        [Header("색 (선형 색공간이라 반투명 값은 작게 둔다)")]
        // 무드 시안 팔레트: 보통 = 푸른 보라와 라벤더, 위험 = 분홍빨강, 조사함 = 흐린 보라
        [SerializeField] Color ringColor = new Color(0.48f, 0.36f, 1f, 0.08f);
        [SerializeField] Color ringHoverColor = new Color(0.48f, 0.36f, 1f, 0.2f);
        [SerializeField] Color iconColor = new Color(0.80f, 0.75f, 1f);
        [SerializeField] Color pulseColor = new Color(0.48f, 0.36f, 1f, 0.45f);
        [SerializeField] Color glowColor = new Color(0.48f, 0.36f, 1f, 0.2f);
        [SerializeField] Color labelColor = new Color(0.80f, 0.75f, 1f);
        [SerializeField] Color labelLineColor = new Color(0.48f, 0.36f, 1f, 0.14f);
        [Tooltip("위험(전투가 있는 대상)의 강조 색")]
        [SerializeField] Color dangerColor = new Color(1f, 0.30f, 0.49f);
        [Tooltip("조사한 대상의 마름모와 이름 색")]
        [SerializeField] Color doneColor = new Color(0.30f, 0.27f, 0.41f);
        [SerializeField] Color devAreaColor = new Color(0.48f, 0.36f, 1f, 0.02f);

        [Header("움직임")]
        [Tooltip("맥동 한 번의 길이 (초)")]
        [SerializeField] float pulsePeriod = 2.4f;
        [SerializeField] float pulseScale = 1.1f;
        [SerializeField] float hoverTime = 0.22f;
        [Tooltip("이름표가 떠오르는 거리 (px)")]
        [SerializeField] float labelRise = 6f;

        public ExplorationData.ObjectDef Def { get; private set; }
        public State Current { get; private set; }

        Action<ExplorationHotspot> onClick;
        bool hover;
        float hoverT;
        Vector2 labelBase;
        float appearDelay = -1f, appearT = 1f;

        public void Setup(ExplorationData.ObjectDef def, Action<ExplorationHotspot> clicked)
        {
            Def = def;
            onClick = clicked;
            name = "Hotspot_" + def.id;
            var rt = (RectTransform)transform;
            // CSV 좌표는 왼쪽 위 기준이고, UI는 아래쪽이 +y라서 y를 뒤집는다.
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(def.area.x, -def.area.y);
            rt.sizeDelta = new Vector2(def.area.width, def.area.height);
            if (labelBox != null) labelBase = labelBox.anchoredPosition;
            ApplyDev();
            SetState(State.Normal);
        }

        /// <summary>개발용 표시 (클릭 영역, 이름 옆 id). 개발 빌드에서만, 캡처 모드(F10)에서는 숨긴다.</summary>
        void ApplyDev()
        {
            if (Def == null) return;
            bool dev = UI.CaptureMode.DevVisible;
            label.text = dev ? $"{Def.displayName}  <size=80%><alpha=#66>{Def.id}</size>" : Def.displayName;
            if (area != null) area.color = dev ? devAreaColor : Color.clear;
        }

        void OnEnable() => UI.CaptureMode.Changed += ApplyDev;

        /// <summary>장소에 들어올 때 차례로 나타나기 (delay초 뒤 커지며 페이드 인).</summary>
        public void Appear(float delay)
        {
            appearDelay = delay;
            appearT = 0f;
            Apply();
        }

        public void SetState(State state)
        {
            Current = state;
            var accent = state == State.Danger ? dangerColor.WithAlpha(pulseColor.a + 0.1f) : pulseColor;
            if (pulse != null)
            {
                pulse.enabled = state != State.Done;
                pulse.color = accent;
            }
            if (icon != null) icon.color = state == State.Danger ? dangerColor : state == State.Done ? doneColor : iconColor;
            if (label != null) label.color = state == State.Danger ? dangerColor : state == State.Done ? doneColor : labelColor;
            if (labelLine != null) labelLine.color = state == State.Danger ? dangerColor.WithAlpha(0.3f) : labelLineColor;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => hover = true;
        public void OnPointerExit(PointerEventData eventData) => hover = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) onClick?.Invoke(this);
        }

        void OnDisable()
        {
            UI.CaptureMode.Changed -= ApplyDev;
            hover = false;
            hoverT = 0f;
            Apply();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float target = hover ? 1f : 0f;
            hoverT = Mathf.MoveTowards(hoverT, target, hoverTime > 0f ? dt / hoverTime : 1f);
            if (appearT < 1f)
            {
                if (appearDelay > 0f) appearDelay -= dt;
                else appearT = Mathf.Min(1f, appearT + dt / 0.35f);
            }
            Apply();
        }

        void Apply()
        {
            float h = UIAnim.EaseOut(hoverT);
            bool done = Current == State.Done;
            var accentHover = Current == State.Danger ? dangerColor.WithAlpha(ringHoverColor.a) : ringHoverColor;
            if (ring != null)
            {
                var baseRing = done ? ringColor.WithAlpha(ringColor.a * 0.4f) : ringColor;
                ring.color = Color.Lerp(baseRing, done ? ringColor : accentHover, h);
            }
            if (glow != null)
            {
                var g = Current == State.Danger ? dangerColor.WithAlpha(glowColor.a) : glowColor;
                glow.color = g.WithAlpha(done ? 0f : g.a * h);
            }

            // 맥동: 2.4초마다 옅어졌다 진해지며 살짝 커진다 (0.15 → 0.65 → 0.15)
            if (pulse != null && pulse.enabled)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(Mathf.Repeat(Time.unscaledTime, pulsePeriod) / pulsePeriod * Mathf.PI * 2f);
                var c = pulse.color;
                float baseA = Current == State.Danger ? pulseColor.a + 0.1f : pulseColor.a;
                c.a = baseA * Mathf.Lerp(0.15f, 0.65f, k) / 0.65f;
                pulse.color = c;
                pulse.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, pulseScale, k);
            }

            if (labelGroup != null) labelGroup.alpha = h;
            if (labelBox != null) labelBox.anchoredPosition = labelBase + new Vector2(0f, -labelRise * (1f - h));

            if (marker != null)
            {
                float a = UIAnim.EaseOutBack(appearT);
                marker.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, a);
                if (markerGroup != null) markerGroup.alpha = UIAnim.EaseOut(appearT);
            }
        }
    }
}
