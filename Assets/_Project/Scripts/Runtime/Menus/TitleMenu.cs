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
    /// 타이틀: 처음부터, 이어하기(자동 저장), 불러오기(슬롯), 설정, 종료, 에피소드 선택(개발용).
    /// 화면: 어두운 배경 사진 + 오른쪽에 서 있는 인물(가끔 얼굴이 바뀐다) + 왼쪽에 로고와 메뉴.
    /// 고른 항목에만 보라 붓 자국(Mark)이 그어지고 글자가 밝아진다. 마우스나 ↑↓, Enter.
    /// 메뉴 항목은 버튼 아래의 자식 이름으로 찾는다: Mark(붓 자국, pivot x = 0), Label(글자).
    /// 에피소드 버튼은 Episodes.csv의 행마다 실행 중에 만든다 (개발 빌드에서 오른쪽 위 버튼으로 연다).
    /// </summary>
    public sealed class TitleMenu : MonoBehaviour
    {
        [SerializeField] TextAsset episodesCsv;
        [SerializeField] Button startButton;
        [SerializeField] Button continueButton;
        [SerializeField] Button loadButton;
        [SerializeField] Button settingsButton;
        [SerializeField] Button quitButton;
        [SerializeField] SettingsPanel settings;
        [SerializeField] SaveSlotPanel slots;
        [SerializeField] ConfirmDialog confirm;

        [Header("메뉴 항목")]
        [SerializeField] Color labelNormal = new Color(0.56f, 0.53f, 0.47f);
        [SerializeField] Color labelSelected = new Color(0.93f, 0.90f, 0.83f);
        [Tooltip("고른 항목의 글자가 오른쪽으로 밀리는 거리")]
        [SerializeField] float selectShift = 22f;
        [Tooltip("붓 자국이 그어지는 시간")]
        [SerializeField] float markTime = 0.16f;

        [Header("등장 연출 (비우면 건너뛴다)")]
        [Tooltip("처음에 화면을 덮고 있다가 걷히는 검은 판")]
        [SerializeField] CanvasGroup blackout;
        [SerializeField] float blackoutTime = 1.6f;
        [Tooltip("배경 사진. 등장할 때 조금 확대된 상태에서 천천히 제자리로 온다")]
        [SerializeField] RectTransform backdrop;
        [SerializeField] float introZoom = 1.12f;
        [SerializeField] float introZoomTime = 7f;
        [Tooltip("등장이 끝난 뒤 형광등이 가끔 깜빡이는 간격 (초, 최소~최대). 0이면 끔")]
        [SerializeField] Vector2 flickerInterval = new Vector2(4f, 11f);
        [Tooltip("깜빡일 때 어두워지는 정도")]
        [SerializeField] float flickerDark = 0.45f;
        [Tooltip("타이틀 BGM (Audio/BGM 파일 이름). 비우면 BGM을 끈다")]
        [SerializeField] string titleBgm = "title_menu";
        [Tooltip("불이 깜빡일 때 소리 (Audio/SFX)")]
        [SerializeField] string flickerSound = "light_flicker";
        [Range(0f, 1f)] [SerializeField] float flickerVolume = 0.35f;
        [SerializeField] CanvasGroup logo;
        [SerializeField] CanvasGroup[] lateGroups;
        [Tooltip("오른쪽 아래 최근 기록 (자동 저장의 에피소드와 시각)")]
        [SerializeField] TMP_Text lastSaveText;

        [Header("인물 (가끔 얼굴이 바뀐다)")]
        [SerializeField] Image figure;
        [SerializeField] Sprite figureNormal;
        [SerializeField] Sprite[] figureAlt;
        [Tooltip("얼굴이 바뀌기까지 기다리는 시간 (초, 최소~최대)")]
        [SerializeField] Vector2 altInterval = new Vector2(5f, 11f);
        [Tooltip("바뀐 얼굴이 보이는 시간 (초)")]
        [SerializeField] float altHold = 0.14f;
        [Tooltip("숨쉬듯 커졌다 작아지는 정도")]
        [SerializeField] float breathScale = 0.006f;

        [Header("에피소드 선택 (Development Build에서만)")]
        [SerializeField] GameObject episodePanel;
        [SerializeField] RectTransform episodeListRoot;
        [SerializeField] Button episodeButtonTemplate;
        [SerializeField] Button episodeToggle;

        sealed class Item
        {
            public Button button;
            public CanvasGroup group;
            public RectTransform mark;
            public TMP_Text label;
            public RectTransform labelRect;
            public Vector2 labelBase;
            public float t, target;
        }

        readonly List<Item> items = new List<Item>();
        int selected = -1;
        bool ready;
        float altTimer;
        float flickerTimer, flickerLeft;
        Vector3 figureScale = Vector3.one;

        void Start()
        {
            var table = EpisodeFlow.EnsureTable(episodesCsv);

            // 타이틀 BGM (비우면 이야기의 BGM을 끈다)
            if (string.IsNullOrEmpty(titleBgm)) AudioManager.Instance.StopBgm(1f);
            else AudioManager.Instance.PlayBgm(titleBgm, 1.5f);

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
            if (figure != null) figureScale = figure.rectTransform.localScale;
            altTimer = UnityEngine.Random.Range(altInterval.x, altInterval.y);
            Tween.Forget(Intro(destroyCancellationToken));
        }

        void AddItem(Button b)
        {
            var item = new Item
            {
                button = b,
                group = b.GetComponent<CanvasGroup>(),
                mark = Find<RectTransform>(b.transform, "Mark"),
                label = Find<TMP_Text>(b.transform, "Label"),
            };
            if (item.label != null)
            {
                item.labelRect = item.label.rectTransform;
                item.labelBase = item.labelRect.anchoredPosition;
            }
            int i = items.Count;
            items.Add(item);
            var relay = b.gameObject.AddComponent<UIHoverRelay>();
            relay.Entered += () =>
            {
                if (ready && b.interactable && !PanelOpen) Select(i);
            };
            // 누르면 화면이 한 번 일그러진다 (실제 동작은 위에서 붙인 리스너가)
            b.onClick.AddListener(() =>
            {
                Select(i);
                GrimScreen.Pulse(0.7f);
                EventSystem.current?.SetSelectedGameObject(null);
            });
            Paint(item);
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
                label.text = $"{ep.DisplayName}\n<size=62%><alpha=#99>{ep.Id} · {ep.StartNode}</size>";
                string id = ep.Id;
                button.onClick.AddListener(() => EpisodeFlow.StartNewGame(id));
            }
        }

        /// <summary>최근 기록: "최근 기록 / 프롤로그 · 폐허 입구 / 2026-11-22 03:05". 없으면 "아직 없음".</summary>
        void ShowLastSave()
        {
            if (lastSaveText == null) return;
            var data = SaveSystem.HasAutoSave ? SaveSystem.LoadAutoSave() : null;
            const string head = "<size=78%><alpha=#99>최근 기록<alpha=#FF></size>";
            if (data == null)
            {
                lastSaveText.text = $"{head}\n<alpha=#66>아직 없음";
                return;
            }
            string where = string.IsNullOrEmpty(data.locationName) ? data.episodeName : $"{data.episodeName} · {data.locationName}";
            lastSaveText.text = $"{head}\n{where}\n<size=78%><alpha=#99>{data.savedAt}</size>";
        }

        bool PanelOpen => (confirm != null && confirm.IsOpen) || (slots != null && slots.IsOpen) || (settings != null && settings.IsOpen);

        // ------------------------------------------------------------ 등장

        /// <summary>
        /// 등장: 어둠 → 형광등이 깜빡이며 복도가 드러남(배경이 천천히 다가옴) → 로고가 켜지다 말다 붙음
        /// → 인물이 한순간 다른 얼굴로 번쩍 나타났다가 자리를 잡음 → 메뉴가 붓 자국이 스치며 한 줄씩 → 조작 안내.
        /// </summary>
        async Awaitable Intro(CancellationToken token)
        {
            if (blackout != null)
            {
                blackout.gameObject.SetActive(true);
                blackout.alpha = 1f;
            }
            SetAlpha(logo, 0f);
            foreach (var it in items) SetAlpha(it.group, 0f);
            if (lateGroups != null) foreach (var g in lateGroups) SetAlpha(g, 0f);
            Color figureColor = figure != null ? figure.color : Color.white;
            if (figure != null) figure.color = figureColor.WithAlpha(0f);
            if (backdrop != null) backdrop.localScale = Vector3.one * introZoom;

            await UIAnim.Run(0.45f, _ => { }, token);

            // 어둠이 걷힌다. 낡은 형광등처럼 몇 번 깜빡이며 밝아진다.
            GrimScreen.Pulse(0.8f);
            if (blackout != null)
                Tween.Forget(UIAnim.Run(blackoutTime, t =>
                {
                    float flick = t < 0.6f && Mathf.Repeat(t * 9f, 1f) < 0.25f ? 0.55f : 0f;
                    blackout.alpha = Mathf.Clamp01(1f - UIAnim.EaseInOut(t) + flick * (1f - t));
                }, token));
            // 배경이 천천히 다가온다
            if (backdrop != null)
                Tween.Forget(UIAnim.Run(introZoomTime, t => backdrop.localScale = Vector3.one * Mathf.Lerp(introZoom, 1f, UIAnim.EaseOut(t)), token));

            if (logo != null)
                Tween.Forget(UIAnim.Run(1.0f, t =>
                {
                    // 로고도 켜지다 말다 한다
                    float flick = t < 0.75f && Mathf.Repeat(t * 13f, 1f) < 0.32f ? 0.15f : 1f;
                    logo.alpha = Mathf.Clamp01(t * 1.4f) * flick;
                }, token, 0.7f));

            // 인물: 다른 얼굴로 한순간 번쩍 → 사라짐 → 원래 얼굴로 서서히
            if (figure != null) Tween.Forget(FigureIn(figureColor, token));

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                float delay = 1.9f + i * 0.11f;
                if (it.group != null)
                    Tween.Forget(UIAnim.Run(0.3f, t => it.group.alpha = t * (it.button.interactable ? 1f : 0.3f), token, delay));
                // 붓 자국이 한 번 스치고 걷힌다 (Update가 0으로 되돌린다)
                Tween.Forget(After(delay, () => it.t = 0.85f, token));
            }
            if (lateGroups != null)
                foreach (var g in lateGroups)
                    if (g != null) Tween.Forget(UIAnim.Run(0.5f, t => g.alpha = t, token, 2.6f));

            await UIAnim.Run(2.6f, _ => { }, token);
            if (this == null) return;
            if (blackout != null) blackout.alpha = 0f; // 켜 둔 채로 둔다. 가끔 깜빡이는 데 쓴다
            flickerTimer = UnityEngine.Random.Range(flickerInterval.x, flickerInterval.y);
            ready = true;
            Select(FirstUsable(0, 1));
        }

        async Awaitable After(float delay, Action action, CancellationToken token)
        {
            await UIAnim.Run(delay, _ => { }, token);
            if (this != null && !token.IsCancellationRequested) action();
        }

        async Awaitable FigureIn(Color color, CancellationToken token)
        {
            await UIAnim.Run(1.35f, _ => { }, token);
            if (this == null || figure == null) return;
            if (figureAlt != null && figureAlt.Length > 0) figure.sprite = figureAlt[0];
            figure.color = color;
            GrimScreen.Pulse(1f);
            await UIAnim.Run(0.11f, _ => { }, token);
            if (this == null) return;
            figure.color = color.WithAlpha(0f);
            if (figureNormal != null) figure.sprite = figureNormal;
            await UIAnim.Run(0.16f, _ => { }, token);
            await UIAnim.Run(0.9f, t =>
            {
                if (figure != null) figure.color = color.WithAlpha(UIAnim.EaseOut(t));
            }, token);
        }

        static void SetAlpha(CanvasGroup g, float a)
        {
            if (g != null) g.alpha = a;
        }

        // ------------------------------------------------------------ 고르기

        int FirstUsable(int from, int dir)
        {
            for (int k = 0; k < items.Count; k++)
            {
                int i = ((from + dir * k) % items.Count + items.Count) % items.Count;
                if (items[i].button.interactable) return i;
            }
            return 0;
        }

        void Select(int i)
        {
            if (i < 0 || i >= items.Count || i == selected) return;
            selected = i;
            for (int k = 0; k < items.Count; k++) items[k].target = k == i ? 1f : 0f;
        }

        void Paint(Item it)
        {
            float k = UIAnim.EaseOut(it.t);
            if (it.mark != null) it.mark.localScale = new Vector3(Mathf.Max(0.0001f, k), 1f, 1f);
            if (it.label != null) it.label.color = Color.Lerp(labelNormal, labelSelected, k);
            if (it.labelRect != null) it.labelRect.anchoredPosition = it.labelBase + new Vector2(selectShift * k, 0f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            foreach (var it in items)
            {
                if (Mathf.Approximately(it.t, it.target)) continue;
                it.t = Mathf.MoveTowards(it.t, it.target, dt / Mathf.Max(0.01f, markTime));
                Paint(it);
            }
            UpdateFigure(dt);
            UpdateFlicker(dt);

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

        /// <summary>형광등이 가끔 두세 번 깜빡인다 (등장이 끝난 뒤).</summary>
        void UpdateFlicker(float dt)
        {
            if (!ready || blackout == null || flickerInterval.y <= 0f) return;
            if (flickerLeft > 0f)
            {
                flickerLeft -= dt;
                blackout.alpha = flickerLeft > 0f && Mathf.Repeat(flickerLeft * 14f, 1f) < 0.45f ? flickerDark : 0f;
                return;
            }
            flickerTimer -= dt;
            if (flickerTimer > 0f) return;
            flickerTimer = UnityEngine.Random.Range(flickerInterval.x, flickerInterval.y);
            flickerLeft = UnityEngine.Random.Range(0.12f, 0.34f);
            AudioManager.Instance.PlaySfx(flickerSound, flickerVolume);
        }

        /// <summary>인물이 숨쉬듯 아주 조금 움직이고, 가끔 한순간 다른 얼굴이 된다.</summary>
        void UpdateFigure(float dt)
        {
            if (figure == null) return;
            float s = 1f + Mathf.Sin(Time.unscaledTime * 0.7f) * breathScale;
            figure.rectTransform.localScale = new Vector3(figureScale.x * s, figureScale.y * s, 1f);

            if (figureAlt == null || figureAlt.Length == 0 || figureNormal == null) return;
            altTimer -= dt;
            if (altTimer > 0f) return;
            if (altTimer > -altHold)
            {
                if (figure.sprite == figureNormal)
                {
                    figure.sprite = figureAlt[UnityEngine.Random.Range(0, figureAlt.Length)];
                    GrimScreen.Pulse(0.35f);
                }
                return;
            }
            figure.sprite = figureNormal;
            altTimer = UnityEngine.Random.Range(altInterval.x, altInterval.y);
        }
    }
}
