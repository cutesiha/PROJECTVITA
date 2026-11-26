using System;
using System.Threading;
using ProjectVita.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 컷인 (무드 시안의 클라이맥스 겹): 화면이 번쩍이고, 기울어진 보라 띠가 오른쪽에서 날아들고, 큰 글자와 얼굴 그림이 지나간다.
    /// 대사(줄 태그 #cutin)와 전투(스킬)가 같이 쓴다. 정체불명 화자는 눈을 검열 바로 가린다.
    /// 얼굴 그림이 없으면 실루엣과 "컷인 그림 자리" 표시를 보인다.
    /// 띠의 기울기와 위치, 크기, 시간은 씬에서 고친다.
    /// </summary>
    public sealed class CutInPresenter : MonoBehaviour
    {
        public struct Request
        {
            public string tag;
            public string line;
            public string sub;
            public Sprite face;
            public bool eyes;
            public Color rim;
            /// <summary>0이면 기본 시간</summary>
            public float hold;
            /// <summary>띠가 자리에 박힐 때 (화면 흔들림 등)</summary>
            public Action onImpact;
            /// <summary>true를 돌려주면 기다리지 않고 바로 빠진다 (넘기기 입력)</summary>
            public Func<bool> skip;
        }

        [SerializeField] GameObject root;
        [SerializeField] Image flash;
        [Tooltip("띠가 박힐 때 번쩍임 세기 (0~1)")]
        [SerializeField, Range(0f, 1f)] float flashStrength = 0.45f;
        [Tooltip("기울어진 상자 안에서 가로로 움직이는 띠")]
        [SerializeField] RectTransform band;
        [SerializeField] RectTransform stripe;
        [SerializeField] RectTransform face;
        [SerializeField] Image faceImage;
        [SerializeField] Image faceRim;
        [SerializeField] GameObject eyes;
        [SerializeField] GameObject artLabel;
        [SerializeField] TMP_Text tagText;
        [SerializeField] TMP_Text lineText;
        [SerializeField] TMP_Text subText;
        [SerializeField] Sprite placeholderFace;
        [SerializeField] Color placeholderTint = new Color(0.09f, 0.05f, 0.18f);

        [Header("시간")]
        [SerializeField] float enterTime = 0.28f;
        [SerializeField] float exitTime = 0.22f;
        [SerializeField] float defaultHold = 1.0f;
        [Tooltip("띠가 날아오는 거리(px)")]
        [SerializeField] float travel = 2600f;

        public bool IsPlaying { get; private set; }

        Vector2 bandBase, stripeBase, faceBase, lineBase;
        RectTransform lineRect; // 그림자 글자(UITextShadow)가 있으면 그 묶음을 움직인다
        bool captured;

        void Awake()
        {
            Capture();
            if (root != null) root.SetActive(false);
        }

        void Capture()
        {
            if (captured) return;
            captured = true;
            bandBase = band.anchoredPosition;
            stripeBase = stripe != null ? stripe.anchoredPosition : Vector2.zero;
            faceBase = face != null ? face.anchoredPosition : Vector2.zero;
            if (lineText != null)
            {
                var parent = lineText.transform.parent;
                lineRect = parent != null && parent.GetComponent<UITextShadow>() != null ? (RectTransform)parent : lineText.rectTransform;
                lineBase = lineRect.anchoredPosition;
            }
        }

        public async Awaitable Play(Request r, CancellationToken token)
        {
            Capture();
            if (tagText != null) tagText.text = r.tag ?? "";
            if (lineText != null) lineText.text = r.line ?? "";
            if (subText != null) subText.text = r.sub ?? "";
            bool placeholder = r.face == null;
            if (faceImage != null)
            {
                faceImage.sprite = placeholder ? placeholderFace : r.face;
                faceImage.color = placeholder ? placeholderTint : Color.white;
                faceImage.preserveAspect = true;
            }
            if (faceRim != null)
            {
                faceRim.sprite = faceImage != null ? faceImage.sprite : null;
                faceRim.preserveAspect = true;
                faceRim.color = r.rim.a > 0f ? r.rim : UITheme.Violet;
            }
            if (eyes != null) eyes.SetActive(r.eyes);
            if (artLabel != null) artLabel.SetActive(placeholder && Debug.isDebugBuild); // 팀원용 안내

            float hold = r.hold > 0f ? r.hold : defaultHold;
            IsPlaying = true;
            root.SetActive(true);
            band.anchoredPosition = bandBase + new Vector2(travel, 0f);
            if (stripe != null) stripe.anchoredPosition = stripeBase + new Vector2(-travel, 0f);
            if (lineText != null) lineText.alpha = 0f;
            try
            {
                if (flash != null) Tween.Forget(UIAnim.Run(0.2f, t => { if (flash != null) flash.color = flash.color.WithAlpha(flashStrength * (1f - t)); }, token));
                if (stripe != null) Tween.Forget(UIAnim.Run(0.24f, t => stripe.anchoredPosition = stripeBase + new Vector2(-travel * (1f - UIAnim.EaseOut(t)), 0f), token));
                if (face != null) Tween.Forget(UIAnim.Run(hold + enterTime + 0.4f, t => face.anchoredPosition = faceBase + new Vector2(Mathf.Lerp(120f, -30f, UIAnim.EaseOut(t)), 0f), token));
                if (lineText != null)
                    Tween.Forget(UIAnim.Run(0.3f, t =>
                    {
                        lineText.alpha = Mathf.Clamp01(t * 1.6f);
                        lineRect.anchoredPosition = lineBase + new Vector2(180f * (1f - UIAnim.EaseOutBack(t)), 0f);
                    }, token, 0.15f));

                // 띠: 날아와서 살짝 지나쳤다가(-40px) 제자리
                await UIAnim.Run(enterTime, t =>
                {
                    float x = t < 0.78f ? Mathf.Lerp(travel, -40f, UIAnim.EaseOut(t / 0.78f)) : Mathf.Lerp(-40f, 0f, (t - 0.78f) / 0.22f);
                    band.anchoredPosition = bandBase + new Vector2(x, 0f);
                }, token);
                r.onImpact?.Invoke();

                float waited = 0f;
                while (waited < hold && !token.IsCancellationRequested && this != null)
                {
                    await Awaitable.NextFrameAsync(token);
                    waited += Time.unscaledDeltaTime;
                    if (waited > 0.25f && r.skip != null && r.skip()) break;
                }

                if (stripe != null) Tween.Forget(UIAnim.Run(exitTime, t => stripe.anchoredPosition = stripeBase + new Vector2(travel * UIAnim.EaseIn(t), 0f), token));
                await UIAnim.Run(exitTime, t => band.anchoredPosition = bandBase + new Vector2(-travel * UIAnim.EaseIn(t), 0f), token);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                if (this != null)
                {
                    root.SetActive(false);
                    band.anchoredPosition = bandBase;
                    if (stripe != null) stripe.anchoredPosition = stripeBase;
                    if (face != null) face.anchoredPosition = faceBase;
                    if (lineRect != null) lineRect.anchoredPosition = lineBase;
                }
                IsPlaying = false;
            }
        }
    }
}
