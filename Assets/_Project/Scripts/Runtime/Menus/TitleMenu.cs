using System;
using System.Collections.Generic;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectVita.Menus
{
    /// <summary>
    /// 타이틀 (무드 시안): 처음부터, 이어하기(자동 저장), 불러오기(슬롯), 설정, 종료, 에피소드 선택(개발용).
    /// 등장: 오른쪽 판이 미끄러져 들어오고, 키 비주얼이 나타나고, 로고가 해독되고, 메뉴가 왼쪽에서 차례로 들어온다.
    /// 메뉴 커서: 기울어진 진한 보라 판(검열 바)이 고른 항목으로 튕기듯 옮겨 가고, 고른 항목에 도장이 찍힌다. 마우스나 ↑↓, Enter.
    /// 에피소드 버튼은 Episodes.csv의 행마다 실행 중에 만든다 (개발 빌드에서 왼쪽 아래 [DEV] 버튼으로 연다).
    /// </summary>
    public sealed class TitleMenu : MonoBehaviour
    {
        [SerializeField] TextAsset episodesCsv;
        [SerializeField] CanvasGroup intro;
        [SerializeField] Button startButton;
        [SerializeField] Button continueButton;
        [SerializeField] Button loadButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;
        [SerializeField] SettingsPanel settings;
        [SerializeField] SaveSlotPanel slots;
        [SerializeField] ConfirmDialog confirm;

        [Header("커서")]
        [SerializeField] RectTransform cursor;
        [Tooltip("커서가 옮겨 갈 때 한 번 차올랐다 걷히는 판 (pivot x = 0)")]
        [SerializeField] RectTransform cursorSweep;
        [SerializeField] Image cursorFlash;
        [SerializeField] float cursorTime = 0.24f;
        [SerializeField] Color labelNormal = new Color(0.55f, 0.52f, 0.67f);
        [SerializeField] Color labelSelected = new Color(0.96f, 0.95f, 1f);
        [SerializeField] Color subNormal = new Color(0.30f, 0.27f, 0.41f);
        [SerializeField] Color subSelected = new Color(0.80f, 0.75f, 1f);

        [Header("등장 연출 (비우면 건너뛴다)")]
        [SerializeField] RectTransform slab;
        [SerializeField] RectTransform keyVisual;
        [SerializeField] CanvasGroup keyVisualGroup;
        [SerializeField] CanvasGroup keyTag;
        [SerializeField] TMP_Text logoPre;
        [SerializeField] TMP_Text logoName;
        [SerializeField] RectTransform logoLine;
        [SerializeField] CanvasGroup logoSub;
        [SerializeField] CanvasGroup[] lateGroups;
        [Tooltip("오른쪽 아래 최근 기록 (자동 저장의 에피소드와 시각)")]
        [SerializeField] TMP_Text lastSaveText;

        [Header("에피소드 선택 (Development Build에서만)")]
        [SerializeField] GameObject episodePanel;
        [SerializeField] RectTransform episodeListRoot;
        [SerializeField] Button episodeButtonTemplate;
        [SerializeField] Button episodeToggle;

        sealed class Item
        {
            public Button button;
            public RectTransform rect;
            public CanvasGroup group;
            public TMP_Text index, en, ko;
            public RectTransform stamp;
            public CanvasGroup stampGroup;
            public float baseX;
        }

        readonly List<Item> items = new List<Item>();
        int selected = -1;
        bool ready;
        CancellationTokenSource cursorCts, stampCts;

        void Start()
        {
            var table = EpisodeFlow.EnsureTable(episodesCsv);

            // 타이틀에서는 이야기의 BGM을 끈다.
            AudioManager.Instance.StopBgm(1f);

            var first = table.First;
            startButton.interactable = first != null;
            continueButton.interactable = SaveSystem.HasAutoSave;
            loadButton.interactable = SaveSystem.HasAnySave;

            foreach (var b in new[] { startButton, continueButton, loadButton, settingsButton, quitButton }) AddItem(b);
            startButton.onClick.AddListener(() => EpisodeFlow.StartNewGame(first.Id));
            continueButton.onClick.AddListener(() => EpisodeFlow.Continue());
            loadButton.onClick.AddListener(() => slots.Open(SaveSlotPanel.Mode.Load, false, null));
            settingsButton.onClick.AddListener(() => settings.Open());
            quitButton.onClick.AddListener(QuitGame.Quit);

            SetupEpisodes(table);
            ShowLastSave();
            // 키 비주얼 안내표는 팀원용이라 개발 빌드에서만
            if (keyTag != null && !Debug.isDebugBuild) keyTag.gameObject.SetActive(false);
            if (cursor != null) cursor.gameObject.SetActive(false);
            Tween.Forget(Intro(destroyCancellationToken));
        }

        void AddItem(Button b)
        {
            var item = new Item
            {
                button = b,
                rect = (RectTransform)b.transform,
                group = b.GetComponent<CanvasGroup>(),
                index = Find<TMP_Text>(b.transform, "Index"),
                en = Find<TMP_Text>(b.transform, "En"),
                ko = Find<TMP_Text>(b.transform, "Ko"),
                stamp = Find<RectTransform>(b.transform, "Stamp"),
            };
            item.stampGroup = item.stamp != null ? item.stamp.GetComponent<CanvasGroup>() : null;
            if (item.stampGroup != null) item.stampGroup.alpha = 0f;
            item.baseX = item.rect.anchoredPosition.x;
            int i = items.Count;
            items.Add(item);
            var relay = b.gameObject.AddComponent<UIHoverRelay>();
            relay.Entered += () =>
            {
                if (ready && b.interactable && !PanelOpen) Select(i);
            };
            // 누르면 커서가 번쩍이고 로고가 튄다 (실제 동작은 위에서 붙인 리스너가)
            b.onClick.AddListener(() =>
            {
                Select(i);
                Confirm();
                EventSystem.current?.SetSelectedGameObject(null);
            });
            Paint(item, false);
        }

        /// <summary>자식 중에서 이름으로 찾는다 (손자까지).</summary>
        static T Find<T>(Transform root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name == name) return t.GetComponent<T>();
            return null;
        }

        void SetupEpisodes(EpisodeTable table)
        {
            if (episodeButtonTemplate != null) episodeButtonTemplate.gameObject.SetActive(false);
            if (episodePanel != null) episodePanel.SetActive(false);
            if (episodeToggle != null)
            {
                episodeToggle.gameObject.SetActive(Debug.isDebugBuild);
                episodeToggle.onClick.AddListener(() =>
                {
                    if (episodePanel != null) episodePanel.SetActive(!episodePanel.activeSelf);
                    EventSystem.current?.SetSelectedGameObject(null);
                });
            }
            if (!Debug.isDebugBuild || episodeListRoot == null) return;
            foreach (var ep in table.Episodes)
            {
                var button = Instantiate(episodeButtonTemplate, episodeListRoot);
                button.gameObject.SetActive(true);
                button.name = "Episode_" + ep.Id;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.text = $"{ep.DisplayName}\n<size=62%><color={UITheme.ToHex(UITheme.TextDim)}>{ep.Id} · {ep.StartNode}</color></size>";
                string id = ep.Id;
                button.onClick.AddListener(() => EpisodeFlow.StartNewGame(id));
            }
        }

        /// <summary>최근 기록: "최근 기록  프롤로그 · 폐허 입구 / 2026-11-22 03:05". 없으면 "기록 없음".</summary>
        void ShowLastSave()
        {
            if (lastSaveText == null) return;
            var data = SaveSystem.HasAutoSave ? SaveSystem.LoadAutoSave() : null;
            string head = $"<color={UITheme.ToHex(UITheme.TextDim)}>최근 기록</color>";
            if (data == null)
            {
                lastSaveText.text = $"{head}\n<color={UITheme.ToHex(UITheme.TextFaint)}>아직 없음</color>";
                return;
            }
            string where = string.IsNullOrEmpty(data.locationName) ? data.episodeName : $"{data.episodeName} · {data.locationName}";
            lastSaveText.text = $"{head}\n{where}\n<size=80%><color={UITheme.ToHex(UITheme.TextDim)}>{data.savedAt}</color></size>";
        }

        bool PanelOpen =>(confirm != null && confirm.IsOpen) || (slots != null && slots.IsOpen) || (settings != null && settings.IsOpen);

        // ------------------------------------------------------------ 등장

        async Awaitable Intro(CancellationToken token)
        {
            if (intro != null) intro.alpha = 1f;
            foreach (var it in items) if (it.group != null) it.group.alpha = 0f;
            SetAlpha(keyVisualGroup, 0f);
            SetAlpha(keyTag, 0f);
            SetAlpha(logoSub, 0f);
            if (logoLine != null) logoLine.localScale = new Vector3(0f, 1f, 1f);
            if (lateGroups != null) foreach (var g in lateGroups) SetAlpha(g, 0f);
            string logo = logoName != null ? logoName.text : "";
            if (logoName != null) logoName.text = "";
            Vector2 slabBase = slab != null ? slab.anchoredPosition : Vector2.zero;
            float slabRot = slab != null ? slab.localEulerAngles.z : 0f;
            if (slab != null) slab.anchoredPosition = slabBase + new Vector2(700f, 0f);
            Vector2 kvBase = keyVisual != null ? keyVisual.anchoredPosition : Vector2.zero;

            await UIAnim.Run(0.12f, _ => { }, token);

            if (slab != null)
                Tween.Forget(UIAnim.Run(0.56f, t =>
                {
                    float x = t < 0.75f ? Mathf.Lerp(700f, -24f, UIAnim.EaseOut(t / 0.75f)) : Mathf.Lerp(-24f, 0f, (t - 0.75f) / 0.25f);
                    float r = t < 0.75f ? Mathf.Lerp(slabRot + 10f, slabRot - 1f, UIAnim.EaseOut(t / 0.75f)) : Mathf.Lerp(slabRot - 1f, slabRot, (t - 0.75f) / 0.25f);
                    slab.anchoredPosition = slabBase + new Vector2(x, 0f);
                    slab.localRotation = Quaternion.Euler(0f, 0f, r);
                }, token));
            if (keyVisual != null)
                Tween.Forget(UIAnim.Run(0.7f, t =>
                {
                    keyVisual.anchoredPosition = kvBase + new Vector2(160f * (1f - UIAnim.EaseOut(t)), 0f);
                    SetAlpha(keyVisualGroup, UIAnim.EaseOut(t));
                }, token, 0.22f));
            if (keyTag != null) Tween.Forget(UIAnim.Run(0.3f, t => keyTag.alpha = t, token, 0.95f));
            if (logoPre != null)
            {
                float baseSpacing = logoPre.characterSpacing;
                Tween.Forget(UIAnim.Run(0.52f, t =>
                {
                    logoPre.characterSpacing = Mathf.Lerp(baseSpacing * 2f, baseSpacing, UIAnim.EaseOut(t));
                    logoPre.alpha = t;
                }, token, 0.2f));
            }
            if (logoName != null) Tween.Forget(DelayedScramble(logoName, logo, token));
            if (logoLine != null) Tween.Forget(UIAnim.Run(0.5f, t => logoLine.localScale = new Vector3(UIAnim.EaseInOut(t), 1f, 1f), token, 0.38f));
            if (logoSub != null) Tween.Forget(UIAnim.Run(0.3f, t => logoSub.alpha = t, token, 0.62f));
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                Tween.Forget(UIAnim.Run(0.32f, t =>
                {
                    float x = t < 0.7f ? Mathf.Lerp(-90f, 8f, UIAnim.EaseOut(t / 0.7f)) : Mathf.Lerp(8f, 0f, (t - 0.7f) / 0.3f);
                    it.rect.anchoredPosition = new Vector2(it.baseX + x, it.rect.anchoredPosition.y);
                    if (it.group != null) it.group.alpha = Mathf.Clamp01(t * 1.6f);
                }, token, 0.56f + i * 0.06f));
            }
            if (lateGroups != null)
                foreach (var g in lateGroups)
                    if (g != null) Tween.Forget(UIAnim.Run(0.4f, t => g.alpha = t, token, 0.76f));

            await UIAnim.Run(0.98f, _ => { }, token);
            if (this == null) return;
            ready = true;
            if (cursor != null)
            {
                cursor.gameObject.SetActive(true);
                cursor.localScale = new Vector3(0f, 1f, 1f);
                Tween.Forget(UIAnim.Run(0.28f, t => cursor.localScale = new Vector3(UIAnim.EaseOutBack(t), 1f, 1f), token));
            }
            Select(FirstUsable(0, 1), instant: true);
        }

        static async Awaitable DelayedScramble(TMP_Text text, string target, CancellationToken token)
        {
            await UIAnim.Run(0.26f, _ => { }, token);
            await UIFx.Scramble(text, target, 0.65f, token);
        }

        static void SetAlpha(CanvasGroup g, float a)
        {
            if (g != null) g.alpha = a;
        }

        // ------------------------------------------------------------ 커서

        int FirstUsable(int from, int dir)
        {
            for (int k = 0; k < items.Count; k++)
            {
                int i = ((from + dir * k) % items.Count + items.Count) % items.Count;
                if (items[i].button.interactable) return i;
            }
            return 0;
        }

        void Select(int i, bool instant = false)
        {
            if (i < 0 || i >= items.Count || (i == selected && !instant)) return;
            if (selected >= 0 && selected < items.Count) Paint(items[selected], false);
            selected = i;
            var it = items[i];
            Paint(it, true);

            if (it.stamp != null)
            {
                var token = UIAnim.Restart(ref stampCts, destroyCancellationToken);
                Tween.Forget(UIFx.StampIn(it.stamp, it.stampGroup, token, 2.2f, 0.2f));
            }
            if (cursor == null) return;
            var ct = UIAnim.Restart(ref cursorCts, destroyCancellationToken);
            float from = cursor.anchoredPosition.y, to = it.rect.anchoredPosition.y;
            if (instant)
            {
                cursor.anchoredPosition = new Vector2(cursor.anchoredPosition.x, to);
                return;
            }
            Tween.Forget(UIAnim.Run(cursorTime, t => cursor.anchoredPosition = new Vector2(cursor.anchoredPosition.x, Mathf.LerpUnclamped(from, to, UIAnim.EaseOutBack(t))), ct));
            if (cursorSweep != null)
                Tween.Forget(UIAnim.Run(0.3f, t =>
                {
                    bool first = t < 0.5f;
                    cursorSweep.pivot = new Vector2(first ? 0f : 1f, 0.5f);
                    float k = first ? UIAnim.EaseInOut(t * 2f) : 1f - UIAnim.EaseInOut((t - 0.5f) * 2f);
                    cursorSweep.localScale = new Vector3(k, 1f, 1f);
                }, ct));
        }

        void Paint(Item it, bool on)
        {
            bool usable = it.button.interactable;
            float a = usable ? 1f : 0.3f;
            if (it.en != null) it.en.color = (on ? labelSelected : labelNormal).WithAlpha(a);
            if (it.ko != null) it.ko.color = (on ? subSelected : subNormal).WithAlpha(a);
            if (it.index != null) it.index.color = (on ? labelSelected : subNormal).WithAlpha(a);
            if (it.en != null) it.en.characterSpacing = on ? 10f : 6f;
            if (!on && it.stampGroup != null) it.stampGroup.alpha = 0f;
        }

        void Confirm()
        {
            if (cursorFlash != null)
                Tween.Forget(UIAnim.Run(0.32f, t => cursorFlash.color = cursorFlash.color.WithAlpha(1f - t), destroyCancellationToken));
            var glitch = logoName != null ? logoName.GetComponent<UIGlitch>() : null;
            if (glitch != null) glitch.Play(0.26f);
            if (intro != null) Tween.Forget(UIFx.Shake((RectTransform)intro.transform, 8f, 0.22f, destroyCancellationToken));
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (confirm != null && confirm.IsOpen) confirm.Cancel();
                else if (slots.IsOpen) slots.Close();
                else if (settings.IsOpen) settings.Close();
                else if (episodePanel != null && episodePanel.activeSelf) episodePanel.SetActive(false);
                return;
            }
            if (!ready || PanelOpen) return;
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select(FirstUsable(selected - 1, -1));
            else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select(FirstUsable(selected + 1, 1));
            else if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                     && selected >= 0 && items[selected].button.interactable)
                items[selected].button.onClick.Invoke();
        }
    }
}
