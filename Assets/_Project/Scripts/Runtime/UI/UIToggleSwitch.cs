using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 켜고 끄는 칸 (문서의 체크 칸). 켜면 손으로 그은 X 표시가 찍히듯 나타난다.
    /// 누르는 영역은 이 오브젝트의 Graphic(raycastTarget)이다.
    /// </summary>
    public sealed class UIToggleSwitch : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("켜졌을 때 보이는 표시 (X)")]
        [SerializeField] RectTransform mark;
        [SerializeField] Graphic markGraphic;
        [Tooltip("찍힐 때 처음 크기 (1보다 크면 위에서 내려찍는 느낌)")]
        [SerializeField] float stampScale = 1.7f;
        [SerializeField] float time = 0.12f;

        public bool IsOn { get; private set; }
        public event Action<bool> Changed;

        float t;
        bool ready;

        void Awake()
        {
            ready = true;
            Apply(IsOn ? 1f : 0f);
        }

        public void SetWithoutNotify(bool on)
        {
            IsOn = on;
            t = on ? 1f : 0f;
            if (ready) Apply(t);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            IsOn = !IsOn;
            Changed?.Invoke(IsOn);
        }

        void Update()
        {
            float target = IsOn ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, time));
            Apply(t);
        }

        void Apply(float k)
        {
            if (mark != null)
            {
                float s = Mathf.Lerp(stampScale, 1f, UIAnim.EaseOut(k));
                mark.localScale = new Vector3(s, s, 1f);
            }
            if (markGraphic != null) markGraphic.color = markGraphic.color.WithAlpha(Mathf.Clamp01(k * 1.5f));
        }
    }
}
