using System;
using System.Collections.Generic;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 전투 유닛 카드 (무드 시안).
    /// - 적: 큰 그림 칸 + 기울어진 흰 이름판(뒤집힌 색) + 흰 HP 막대(붉은 잔상). 쓰러지면 이름판이 검열 바(NEUTRALIZED)로 덮인다.
    /// - 아군: 얼굴 칸 + 이름/id + 파란 HP 막대 + 게이지 마름모. 행동을 고르는 아군은 오른쪽으로 나오고 ACTIVE 탭과 판 그림자가 생긴다.
    /// 대상 고르기 중에는 꺾쇠가 깜빡이고, 마우스를 올리면 꺾쇠가 벌어지며 TARGET이 뜬다. 그 밖에는 누르면(또는 오른쪽 클릭) 능력치 창.
    /// 연출: 등장, 돌진, 피격(흰 번쩍임 + 흔들림), 회복, 쓰러짐, 피해 숫자(흰 글자 + 분홍 그림자), 판 태그(WEAK POINT 등).
    /// </summary>
    public sealed class BattleUnitView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform body;
        [SerializeField] Image portrait;
        [SerializeField] TMP_Text portraitLabel;
        [Tooltip("그림이 없을 때 보이는 자리 표시 (인조 생물 선 그림, 사람 실루엣)")]
        [SerializeField] Image placeholder;
        [SerializeField] Image hitFlash;
        [SerializeField] Image damageTint;
        [Tooltip("카드 테두리 (Outline 효과나 테두리 그림)")]
        [SerializeField] Graphic border;
        [Tooltip("행동 중일 때 나타나는 판 그림자")]
        [SerializeField] Shadow cardShadow;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text idText;
        [SerializeField] TMP_Text typeText;
        [SerializeField] RectTransform hpFill;
        [SerializeField] RectTransform hpGhost;
        [SerializeField] TMP_Text hpText;
        [Tooltip("게이지 마름모가 늘어설 곳 (아군)")]
        [SerializeField] RectTransform gaugeRoot;
        [SerializeField] Image gaugePipTemplate;
        [SerializeField] TMP_Text gaugeText;
        [SerializeField] RectTransform statusRoot;
        [SerializeField] TMP_Text statusTemplate;
        [Tooltip("쓰러지면 이름 위를 덮는 검열 바 (pivot x = 0)")]
        [SerializeField] RectTransform downBar;
        [SerializeField] CanvasGroup targetMarks;
        [SerializeField] CanvasGroup targetLabel;
        [SerializeField] CanvasGroup activeTab;
        [Tooltip("피해 숫자 틀: 자식 Shadow(분홍 그림자)와 Text(흰 글자)")]
        [SerializeField] RectTransform popupTemplate;
        [Tooltip("판 태그 틀 (WEAK POINT 등): 판 Image + 자식 Text")]
        [SerializeField] RectTransform tagTemplate;

        [Header("모양")]
        [Tooltip("행동을 고를 때 카드가 나오는 거리")]
        [SerializeField] Vector2 activeOffset = new Vector2(30f, 0f);
        [SerializeField] float numberSize = 92f;

        public Unit Unit { get; private set; }

        /// <summary>마우스가 올라왔을 때 (적 분석 창)</summary>
        public event Action<BattleUnitView> Hovered;

        Action<BattleUnitView> onSelect, onInspect;
        bool selectable, acting, hover, ally;
        float shownHp, ghostHp, activeK;
        Vector2 bodyBase;
        Color portraitBase = Color.white;
        CancellationTokenSource hpCts, moveCts, flashCts, introCts;
        readonly List<TMP_Text> chips = new List<TMP_Text>();
        readonly List<Image> pips = new List<Image>();

        public Color HpColor(float ratio) => ratio <= 0.25f ? UITheme.Rust : UITheme.Bone;

        public void Bind(Unit unit, Action<BattleUnitView> inspect)
        {
            Unit = unit;
            onInspect = inspect;
            ally = unit.Side == Side.Ally;
            name = $"Unit_{unit.Side}_{unit.Slot}";

            nameText.text = unit.Name;
            if (idText != null) idText.text = Debug.isDebugBuild ? unit.Def.id.ToUpperInvariant() : ""; // 안쪽 id는 개발 빌드에서만
            if (typeText != null) typeText.text = string.IsNullOrEmpty(unit.Def.type) ? "—" : unit.Def.type.ToUpperInvariant();

            var sprite = AssetCatalog.Instance.FindBattlePortrait(unit.Def.portraitId);
            portrait.sprite = sprite;
            portrait.preserveAspect = true;
            portrait.enabled = sprite != null;
            portraitBase = Color.white;
            portrait.color = portraitBase;
            if (placeholder != null) placeholder.gameObject.SetActive(sprite == null);
            if (portraitLabel != null) portraitLabel.gameObject.SetActive(sprite == null);
            if (popupTemplate != null) popupTemplate.gameObject.SetActive(false);
            if (tagTemplate != null) tagTemplate.gameObject.SetActive(false);
            if (statusTemplate != null) statusTemplate.gameObject.SetActive(false);
            if (gaugePipTemplate != null) gaugePipTemplate.gameObject.SetActive(false);
            if (hitFlash != null) hitFlash.color = new Color(1, 1, 1, 0);
            if (damageTint != null) damageTint.color = UITheme.Alert.WithAlpha(0f);
            if (downBar != null) downBar.localScale = new Vector3(0f, 1f, 1f);
            if (targetMarks != null) targetMarks.alpha = 0f;
            if (targetLabel != null) targetLabel.alpha = 0f;
            bodyBase = body.anchoredPosition;
            activeK = 0f;
            shownHp = ghostHp = unit.Hp;
            ApplyHp(shownHp, ghostHp);
            RefreshInfo();
            ApplyState();
        }

        // ================================================================ 정보

        public void RefreshInfo()
        {
            if (Unit == null) return;

            // 게이지: 첫 번째 게이지 (기력 등). 마름모 칸으로, 10칸이 넘으면 글자만.
            string gaugeLabel = "";
            int value = 0, max = 0;
            foreach (var g in Unit.Gauges)
            {
                max = Unit.GaugeMax.TryGetValue(g.Key, out int m) ? m : g.Value;
                value = g.Value;
                gaugeLabel = $"{g.Key.ToUpperInvariant()} {g.Value}/{max}";
                break;
            }
            if (gaugeText != null) gaugeText.text = gaugeLabel;
            if (gaugeRoot != null && gaugePipTemplate != null)
            {
                int count = max <= 10 ? max : 0;
                while (pips.Count < count) pips.Add(Instantiate(gaugePipTemplate, gaugeRoot));
                for (int i = 0; i < pips.Count; i++)
                {
                    bool used = i < count;
                    pips[i].gameObject.SetActive(used);
                    if (used) pips[i].color = i < value ? UITheme.Bone : UITheme.Bone.WithAlpha(0.2f);
                }
            }

            // 상태 칩: 상태이상(라벤더), 능력 단계(파랑 +, 분홍 -)
            if (statusTemplate == null) return;
            var items = new List<(string, Color)>();
            if (Unit.Shield > 0) items.Add(($"보호막 {Unit.Shield}", UITheme.Paper));
            if (Unit.EvadeCharges > 0) items.Add(($"회피 {Unit.EvadeCharges}", UITheme.Paper));
            if (Unit.TauntTurns > 0) items.Add(($"도발 {Unit.TauntTurns}", UITheme.Rust));
            foreach (var s in Unit.Statuses) items.Add(($"{s.Def.displayName} {s.TurnsLeft}", UITheme.Lav));
            foreach (var st in Unit.Stages)
                if (st.Value != 0) items.Add(($"{st.Key.ToUpperInvariant()} {(st.Value > 0 ? "+" : "")}{st.Value}", st.Value > 0 ? UITheme.Blue : UITheme.Alert));
            while (chips.Count < items.Count) chips.Add(Instantiate(statusTemplate, statusRoot));
            for (int i = 0; i < chips.Count; i++)
            {
                bool used = i < items.Count;
                chips[i].gameObject.SetActive(used);
                if (!used) continue;
                chips[i].text = items[i].Item1;
                chips[i].color = items[i].Item2;
                var b = chips[i].GetComponentInChildren<Image>(true);
                if (b != null) b.color = items[i].Item2.WithAlpha(0.5f);
            }
        }

        public async Awaitable AnimateHp(int hp, float time)
        {
            var token = UIAnim.Restart(ref hpCts, destroyCancellationToken);
            float from = shownHp, ghostFrom = ghostHp;
            if (hp >= shownHp)
            {
                ghostHp = hp;
                await UIAnim.Run(time, t => ApplyHp(Mathf.Lerp(from, hp, UIAnim.EaseOut(t)), hp), token);
                return;
            }
            // 피해: 막대가 먼저 줄고, 붉은 잔상이 잠시 뒤 따라온다.
            Tween.Forget(UIAnim.Run(0.5f, t => { ghostHp = Mathf.Lerp(ghostFrom, hp, UIAnim.EaseInOut(t)); ApplyHp(shownHp, ghostHp); }, token, 0.35f));
            await UIAnim.Run(time, t => ApplyHp(Mathf.Lerp(from, hp, UIAnim.EaseOut(t)), ghostHp), token);
        }

        void ApplyHp(float hp, float ghost)
        {
            shownHp = hp;
            float ratio = Unit.MaxHp <= 0 ? 0f : Mathf.Clamp01(hp / Unit.MaxHp);
            float ghostRatio = Unit.MaxHp <= 0 ? 0f : Mathf.Clamp01(Mathf.Max(ghost, hp) / Unit.MaxHp);
            hpFill.anchorMax = new Vector2(ratio, 1f);
            hpFill.offsetMax = Vector2.zero;
            if (hpGhost != null)
            {
                hpGhost.anchorMax = new Vector2(ghostRatio, 1f);
                hpGhost.offsetMax = Vector2.zero;
            }
            var img = hpFill.GetComponent<Image>();
            if (img != null) img.color = HpColor(ratio);
            if (hpText != null) hpText.text = $"체력 {Mathf.Max(0, Mathf.RoundToInt(hp))} / {Unit.MaxHp}";
        }

        // ================================================================ 상태, 입력

        public void SetActing(bool on)
        {
            if (acting == on) return;
            acting = on;
            ApplyState();
            if (!ally) return;
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            float from = activeK, to = on ? 1f : 0f;
            Tween.Forget(UIAnim.Run(0.26f, t =>
            {
                activeK = Mathf.LerpUnclamped(from, to, UIAnim.EaseOutBack(t));
                body.anchoredPosition = bodyBase + activeOffset * activeK;
            }, token));
        }

        public void SetSelectable(bool on, Action<BattleUnitView> clicked)
        {
            selectable = on;
            onSelect = on ? clicked : null;
            ApplyState();
        }

        void ApplyState()
        {
            if (border != null)
            {
                Color idle = new Color(0f, 0f, 0f, 0f);
                Color c = acting ? (ally ? UITheme.Purple : UITheme.Rust) : hover && !selectable ? UITheme.BoneDim : idle;
                if (border is Graphic g) g.color = c;
            }
            if (cardShadow != null) cardShadow.effectColor = cardShadow.effectColor.WithAlpha(acting && ally ? 1f : 0f);
            if (activeTab != null) activeTab.alpha = acting && ally ? 1f : 0f;
            if (targetLabel != null) targetLabel.alpha = selectable && hover ? 1f : 0f;
            if (!selectable && targetMarks != null) targetMarks.alpha = 0f;
        }

        void Update()
        {
            // 대상 꺾쇠: 고를 수 있으면 깜빡이고, 마우스를 올리면 진하게
            if (selectable && targetMarks != null)
                targetMarks.alpha = hover ? 1f : 0.55f + 0.4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.4f));
            if (selectable && targetMarks != null)
            {
                float s = hover ? 1.06f : 1f;
                var rt = (RectTransform)targetMarks.transform;
                rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * s, Time.unscaledDeltaTime * 18f);
            }
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (selectable && e.button == PointerEventData.InputButton.Left) onSelect?.Invoke(this);
            else if (!selectable && (e.button == PointerEventData.InputButton.Left || e.button == PointerEventData.InputButton.Right)) onInspect?.Invoke(this);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hover = true;
            ApplyState();
            Hovered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            ApplyState();
        }

        // ================================================================ 연출

        /// <summary>등장: from만큼 떨어진 곳에서 튕기듯 들어오며 나타난다.</summary>
        public void Intro(Vector2 from, float delay)
        {
            var token = UIAnim.Restart(ref introCts, destroyCancellationToken);
            group.alpha = 0f;
            body.anchoredPosition = bodyBase + from;
            Tween.Forget(UIAnim.Run(0.38f, t =>
            {
                float e = UIAnim.EaseOutBack(t);
                group.alpha = Mathf.Clamp01(t * 2f);
                body.anchoredPosition = bodyBase + activeOffset * activeK + from * (1f - e);
            }, token, delay));
        }

        /// <summary>대상 쪽으로 튀어나갔다 돌아온다 (아군은 오른쪽, 적은 아래).</summary>
        public void Lunge()
        {
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            var dir = ally ? new Vector2(80f, 8f) : new Vector2(0f, -46f);
            Tween.Forget(UIAnim.Run(0.3f, t =>
            {
                float k = t < 0.4f ? UIAnim.EaseOut(t / 0.4f) : 1f - UIAnim.EaseInOut((t - 0.4f) / 0.6f);
                body.anchoredPosition = bodyBase + activeOffset * activeK + dir * k;
            }, token));
        }

        /// <summary>피격: 그림이 하얗게 번쩍이고, 카드가 옆으로 흔들리며 밀렸다 돌아온다.</summary>
        public void Hit(bool critical)
        {
            var flashToken = UIAnim.Restart(ref flashCts, destroyCancellationToken);
            Tween.Forget(UIAnim.Run(critical ? 0.32f : 0.24f, t =>
            {
                if (hitFlash != null) hitFlash.color = new Color(1f, 1f, 1f, 1f - UIAnim.EaseOut(t));
                if (damageTint != null) damageTint.color = UITheme.Alert.WithAlpha((ally ? 0.55f : 0.25f) * (1f - t));
            }, flashToken));

            if (!GameSettings.ScreenShake) return;
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            float push = critical ? 34f : 26f;
            var basePos = bodyBase + activeOffset * activeK;
            Tween.Forget(UIAnim.Run(0.32f, t =>
            {
                // 30 → -16 → 7 → 0 (시안의 흔들림)
                float x = t < 0.25f ? Mathf.Lerp(0f, push, t / 0.25f) : t < 0.5f ? Mathf.Lerp(push, -push * 0.5f, (t - 0.25f) / 0.25f)
                    : t < 0.75f ? Mathf.Lerp(-push * 0.5f, push * 0.22f, (t - 0.5f) / 0.25f) : Mathf.Lerp(push * 0.22f, 0f, (t - 0.75f) / 0.25f);
                body.anchoredPosition = basePos + new Vector2(ally ? -x : x, ally ? 0f : -x * 0.2f);
            }, token));
        }

        public void HealFx()
        {
            var token = UIAnim.Restart(ref flashCts, destroyCancellationToken);
            Tween.Forget(UIAnim.Run(0.5f, t =>
            {
                if (hitFlash != null) hitFlash.color = new Color(0.25f, 0.65f, 1f, 0.55f * (1f - t));
            }, token));
        }

        /// <summary>쓰러짐: 그림이 바래며 가라앉고, 이름 위로 검열 바가 덮인다.</summary>
        public void Down()
        {
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            var basePos = bodyBase + activeOffset * activeK;
            Tween.Forget(UIAnim.Run(0.6f, t =>
            {
                float e = UIAnim.EaseInOut(t);
                group.alpha = Mathf.Lerp(1f, 0.6f, e);
                body.anchoredPosition = basePos + new Vector2(0f, -26f * e);
                portrait.color = Color.Lerp(portraitBase, new Color(0.3f, 0.3f, 0.33f), e);
                if (placeholder != null) placeholder.color = placeholder.color.WithAlpha(Mathf.Lerp(1f, 0.35f, e));
                if (downBar != null) downBar.localScale = new Vector3(UIAnim.EaseInOut(Mathf.Clamp01(t * 2f)), 1f, 1f);
            }, token));
        }

        /// <summary>부활: 쓰러진 모습이 되돌아오고 검열 바가 걷힌다.</summary>
        public void Revive()
        {
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            float fromAlpha = group.alpha;
            var fromColor = portrait.color;
            var fromPos = body.anchoredPosition;
            var basePos = bodyBase + activeOffset * activeK;
            float fromBar = downBar != null ? downBar.localScale.x : 0f;
            Tween.Forget(UIAnim.Run(0.6f, t =>
            {
                float e = UIAnim.EaseOut(t);
                group.alpha = Mathf.Lerp(fromAlpha, 1f, e);
                body.anchoredPosition = Vector2.Lerp(fromPos, basePos, e);
                portrait.color = Color.Lerp(fromColor, portraitBase, e);
                if (placeholder != null) placeholder.color = placeholder.color.WithAlpha(Mathf.Lerp(0.35f, 1f, e));
                if (downBar != null) downBar.localScale = new Vector3(Mathf.Lerp(fromBar, 0f, e), 1f, 1f);
            }, token));
        }

        /// <summary>회피: 옆으로 빠졌다가 돌아온다.</summary>
        public void Dodge()
        {
            var token = UIAnim.Restart(ref moveCts, destroyCancellationToken);
            var basePos = bodyBase + activeOffset * activeK;
            float dir = ally ? -1f : 1f;
            Tween.Forget(UIAnim.Run(0.35f, t =>
            {
                float k = Mathf.Sin(t * Mathf.PI);
                body.anchoredPosition = basePos + new Vector2(46f * dir * k, 0f);
                group.alpha = 1f - 0.35f * k;
            }, token));
        }

        /// <summary>다시 싸울 때 쓰러진 모습을 되돌린다.</summary>
        public void ResetPose()
        {
            group.alpha = 1f;
            body.anchoredPosition = bodyBase;
            body.localScale = Vector3.one;
            portrait.color = portraitBase;
            activeK = 0f;
            if (downBar != null) downBar.localScale = new Vector3(0f, 1f, 1f);
        }

        public enum PopupKind { Damage, Critical, Heal, Miss, Label }

        /// <summary>
        /// 숫자(피해, 회복, MISS)는 크게 찍혔다가 위로 떠오르며 사라지고, Label은 기울어진 판 태그(color = 판 색)로 찍혔다가 사라진다.
        /// </summary>
        public void Popup(string text, Color color, PopupKind kind, float yOffset = 0f)
        {
            if (kind == PopupKind.Label)
            {
                if (tagTemplate == null) return;
                var tag = Instantiate(tagTemplate, tagTemplate.parent);
                tag.gameObject.SetActive(true);
                var slab = tag.GetComponent<Image>();
                if (slab != null) slab.color = color;
                var label = tag.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = text;
                    float lum = color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
                    label.color = lum > 0.5f ? UITheme.Ink : UITheme.White;
                }
                tag.anchoredPosition += new Vector2(0f, yOffset);
                Tween.Forget(TagRoutine(tag, destroyCancellationToken));
                return;
            }

            if (popupTemplate == null) return;
            var root = Instantiate(popupTemplate, popupTemplate.parent);
            root.gameObject.SetActive(true);
            var main = root.Find("Text")?.GetComponent<TMP_Text>();
            var shadow = root.Find("Shadow")?.GetComponent<TMP_Text>();
            float size = kind switch
            {
                PopupKind.Critical => numberSize * 1.2f,
                PopupKind.Heal => numberSize * 0.8f,
                PopupKind.Miss => numberSize * 0.45f,
                _ => numberSize,
            };
            foreach (var t in new[] { main, shadow })
            {
                if (t == null) continue;
                t.text = text;
                t.fontSize = size;
            }
            if (main != null) main.color = color;
            if (shadow != null) shadow.color = kind == PopupKind.Heal || kind == PopupKind.Miss ? UITheme.Ink : UITheme.Alert;
            root.anchoredPosition += new Vector2(UnityEngine.Random.Range(-20f, 20f), yOffset);
            Tween.Forget(NumberRoutine(root, destroyCancellationToken));
        }

        static async Awaitable NumberRoutine(RectTransform rt, CancellationToken token)
        {
            var start = rt.anchoredPosition;
            var group = rt.GetComponent<CanvasGroup>();
            float rise = rt.rect.height * 0.8f;
            await UIAnim.Run(1.1f, t =>
            {
                if (rt == null) return;
                float s = t < 0.14f ? Mathf.Lerp(2.2f, 0.92f, t / 0.14f) : t < 0.24f ? Mathf.Lerp(0.92f, 1f, (t - 0.14f) / 0.1f) : 1f;
                rt.localScale = Vector3.one * s;
                rt.anchoredPosition = start + new Vector2(0f, t < 0.24f ? 0f : rise * UIAnim.EaseOut((t - 0.24f) / 0.76f));
                if (group != null) group.alpha = t < 0.14f ? t / 0.14f : t < 0.8f ? 1f : 1f - (t - 0.8f) / 0.2f;
            }, token);
            if (rt != null) Destroy(rt.gameObject);
        }

        static async Awaitable TagRoutine(RectTransform rt, CancellationToken token)
        {
            var group = rt.GetComponent<CanvasGroup>();
            var baseScale = rt.localScale;
            await UIAnim.Run(1.2f, t =>
            {
                if (rt == null) return;
                float s = t < 0.16f ? Mathf.Lerp(2.4f, 1f, UIAnim.EaseOut(t / 0.16f)) : 1f;
                rt.localScale = baseScale * s;
                if (group != null) group.alpha = t < 0.16f ? t / 0.16f : t < 0.82f ? 1f : 1f - (t - 0.82f) / 0.18f;
            }, token);
            if (rt != null) Destroy(rt.gameObject);
        }
    }
}
