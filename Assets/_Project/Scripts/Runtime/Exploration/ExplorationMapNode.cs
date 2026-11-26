using System;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 지도의 장소 하나: 육각형 + 이름 + 영문 id + 위 표시(HERE = 지금 장소, NEW = 안 가 본 곳).
    /// 지도(Nodes) 안에 미리 놓아 둔 노드는 locationId로 장소와 이어진다. 씬에서 끌어서 위치를 바꾼다.
    /// 놓아 둔 노드가 없는 장소는 NodeTemplate을 복제해서 빈 자리에 자동으로 놓는다.
    /// </summary>
    public sealed class ExplorationMapNode : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Tooltip("이 노드의 장소 (Exploration_Location.csv의 location_id)")]
        [SerializeField] string locationId;
        [SerializeField] Image fill;
        [SerializeField] Image line;
        [Tooltip("육각형 가운데 마름모")]
        [SerializeField] Image core;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text subText;
        [SerializeField] TMP_Text badge;
        [SerializeField] Image badgeIcon;

        [Header("색 (선형 색공간이라 반투명 값은 작게 둔다)")]
        // 무드 시안 팔레트: 지금 장소 = 진한 보라 판 + 흰 이름, NEW = 파랑
        [SerializeField] Color fillColor = new Color(0.48f, 0.36f, 1f, 0.10f);
        [SerializeField] Color lineColor = new Color(0.48f, 0.36f, 1f, 0.38f);
        [SerializeField] Color hoverFillColor = new Color(0.48f, 0.36f, 1f, 0.22f);
        [SerializeField] Color hoverLineColor = new Color(0.80f, 0.75f, 1f, 1f);
        [SerializeField] Color currentFillColor = new Color(0.23f, 0.09f, 0.50f, 0.85f);
        [SerializeField] Color currentLineColor = new Color(0.48f, 0.36f, 1f, 1f);
        [SerializeField] Color nameColor = new Color(0.86f, 0.84f, 0.95f);
        [SerializeField] Color nameHoverColor = new Color(0.96f, 0.95f, 1f);
        [SerializeField] Color currentNameColor = new Color(0.96f, 0.95f, 1f);
        [SerializeField] Color subColor = new Color(0.55f, 0.52f, 0.67f);
        [SerializeField] Color hereColor = new Color(0.80f, 0.75f, 1f);
        [SerializeField] Color newColor = new Color(0.25f, 0.65f, 1f);
        [SerializeField] string hereLabel = "현재 위치";
        [SerializeField] string newLabel = "NEW";
        [SerializeField] float hoverTime = 0.2f;

        public string LocationId
        {
            get => locationId;
            set => locationId = value;
        }

        public bool IsCurrent { get; private set; }
        public bool IsHovered => hover;

        Action<string> onPick;
        bool hover;
        float hoverT;

        public void Bind(ExplorationData.LocationDef loc, bool current, bool visited, Action<string> pick)
        {
            locationId = loc.id;
            IsCurrent = current;
            onPick = pick;
            name = "Node_" + loc.id;
            if (nameText != null) nameText.text = loc.displayName;
            // 영문 id는 개발 빌드에서만 (출시 화면에는 이름만)
            if (subText != null) subText.text = Debug.isDebugBuild ? loc.id.Replace('_', ' ').ToUpperInvariant() : "";
            if (badge != null)
            {
                badge.text = current ? hereLabel : visited ? "" : newLabel;
                badge.color = current ? hereColor : newColor;
            }
            if (badgeIcon != null)
            {
                badgeIcon.enabled = current;
                badgeIcon.color = hereColor;
                if (current && badge != null)
                {
                    // 마름모를 글자 바로 왼쪽에 붙인다.
                    float w = badge.GetPreferredValues(badge.text).x;
                    var p = badgeIcon.rectTransform.anchoredPosition;
                    badgeIcon.rectTransform.anchoredPosition = new Vector2(badge.rectTransform.anchoredPosition.x - w * 0.5f - 12f, p.y);
                }
            }
            hover = false;
            hoverT = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData eventData) => hover = true;
        public void OnPointerExit(PointerEventData eventData) => hover = false;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left) onPick?.Invoke(locationId);
        }

        void OnDisable()
        {
            hover = false;
            hoverT = 0f;
        }

        void Update()
        {
            hoverT = Mathf.MoveTowards(hoverT, hover ? 1f : 0f, hoverTime > 0f ? Time.unscaledDeltaTime / hoverTime : 1f);
            Apply();
        }

        void Apply()
        {
            float h = UIAnim.EaseOut(hoverT);
            if (IsCurrent)
            {
                if (fill != null) fill.color = currentFillColor;
                if (line != null) line.color = currentLineColor;
                if (nameText != null) nameText.color = currentNameColor;
            }
            else
            {
                if (fill != null) fill.color = Color.Lerp(fillColor, hoverFillColor, h);
                if (line != null) line.color = Color.Lerp(lineColor, hoverLineColor, h);
                if (nameText != null) nameText.color = Color.Lerp(nameColor, nameHoverColor, h);
            }
            if (subText != null) subText.color = Color.Lerp(subColor, hoverLineColor, IsCurrent ? 0f : h);
            if (core != null) core.color = IsCurrent ? currentLineColor : Color.Lerp(subColor, hoverLineColor, h);
            transform.localScale = Vector3.one * (1f + 0.04f * (IsCurrent ? 0f : h));
        }
    }
}
