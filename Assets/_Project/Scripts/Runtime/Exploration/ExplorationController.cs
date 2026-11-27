using System;
using System.Collections.Generic;
using ProjectVita.Core;
using ProjectVita.Menus;
using ProjectVita.Story;
using ProjectVita.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 포인트앤클릭 탐색 (문서 4-5, 화면은 임시 UI 시안 explore-b-click.html).
    /// 장소 화면 → 마커 클릭 → Yarn 노드(대사창) → 탐색으로 돌아온다. 지도는 장소 화면 위에 창으로 뜨고, 고르면 이동 연출과 함께 장소가 바뀐다.
    /// 대사 UI와 무대(StoryStage)는 Story 씬과 같은 것을 쓴다.
    /// - 장소: 처음 들어갈 때 enter_node를 한 번 실행하고 $장소id_visited를 켠다.
    /// - 오브젝트: 대사가 끝나면 $오브젝트id_seen을 켠다. once면 그 뒤로 사라진다. encounter_id가 있으면 [전투 시작]을 눌러 전투로 간다.
    /// - 지도: MAP 버튼, M 키, 일시정지 메뉴의 "지도". Esc나 X로 닫는다 (장소가 없을 때는 닫을 수 없다).
    /// - 이 씬에서 나가려면 대사에서 &lt;&lt;episode&gt;&gt;, &lt;&lt;explore 다른장소&gt;&gt;, &lt;&lt;battle&gt;&gt;를 쓴다.
    /// </summary>
    public sealed class ExplorationController : MonoBehaviour, IClosablePanel
    {
        public static ExplorationController Current { get; private set; }

        [SerializeField] DialogueRunner runner;
        [SerializeField] StoryStage stage;
        [SerializeField] TextAsset episodesCsv;

        [Header("장소 화면")]
        [SerializeField] RectTransform hotspotRoot;
        [SerializeField] CanvasGroup hotspotGroup;
        [SerializeField] ExplorationHotspot hotspotTemplate;
        [Tooltip("오른쪽 위 MAP 버튼")]
        [SerializeField] Button mapButton;
        [Tooltip("왼쪽 아래 조작 안내")]
        [SerializeField] CanvasGroup controlsHint;
        [SerializeField] ExplorationCallouts callouts;
        [Tooltip("마커가 차례로 나타나는 간격 (초)")]
        [SerializeField] float hotspotStagger = 0.07f;

        [Header("지도")]
        [SerializeField] ExplorationMapPanel map;
        [Tooltip("일시정지 메뉴의 '지도' 항목")]
        [SerializeField] Button pauseMapButton;
        [SerializeField] PauseMenu pauseMenu;
        [SerializeField] ExplorationTravelFx travelFx;
        [Header("소리 (Audio/SFX 파일 이름. 비우면 소리 없음)")]
        [SerializeField] string searchSound = "explore_search";
        [SerializeField] string travelSound = "footsteps";
        [SerializeField] string arriveSound = "explore_door";
        [SerializeField] string battleSound = "battle_engage";
        [SerializeField] string travelFormat = "이동 중 — {0}";
        [SerializeField] string arriveFormat = "{0} 도착";
        [SerializeField] string alreadyHereMessage = "이미 이 장소에 있다";
        [Tooltip("지도만 열려 있을 때(장소 없음) HUD에 보이는 이름")]
        [SerializeField] string mapHudName = "지도";

        [Tooltip("이 씬을 바로 플레이했을 때 들어갈 장소. 비우면 지도부터.")]
        [SerializeField] string fallbackLocationId = "";
        [Tooltip("이 씬을 바로 플레이했을 때의 에피소드. 비우면 Episodes.csv의 첫 에피소드.")]
        [SerializeField] string fallbackEpisodeId = "";

        public string LocationId => location?.id;

        ExplorationData data;
        ExplorationData.LocationDef location;
        Episode episode;
        bool busy, traveling;
        readonly List<ExplorationHotspot> hotspots = new List<ExplorationHotspot>();
        System.Threading.CancellationTokenSource fadeCts, hintCts;

        /// <summary>지도를 열 수 있는 상태 (장소 화면에서 대사, 이동 중이 아닐 때).</summary>
        bool CanOpenMap => !busy && !traveling && location != null && !EpisodeFlow.IsLoading;

        // IClosablePanel: Esc가 일시정지 메뉴보다 지도를 먼저 닫는다 (장소가 있을 때만).
        public bool IsOpen => map != null && map.IsShown && location != null && !traveling;
        public void Close() => HideMap();

        void Awake()
        {
            Current = this;
            hotspotTemplate.gameObject.SetActive(false);
            if (mapButton != null) mapButton.onClick.AddListener(ToggleMap);
            if (map != null) map.CloseRequested += HideMap;
            if (pauseMapButton != null)
                pauseMapButton.onClick.AddListener(() =>
                {
                    if (!CanOpenMap) return;
                    if (pauseMenu != null) pauseMenu.Close();
                    ShowMap();
                });
            SetGroup(controlsHint, 0f);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            HudPanel.SetLocation(null);
        }

        async void Start()
        {
            data = ExplorationData.Instance;
            var table = EpisodeFlow.EnsureTable(episodesCsv);
            episode = EpisodeFlow.Current;
            if (episode == null)
            {
                episode = table.Find(fallbackEpisodeId) ?? table.First;
                EpisodeFlow.SetCurrentWithoutLoading(episode);
            }
            DevOverlay.SetEpisode(episode);

            if (runner.YarnProject == null || runner.YarnProject.Program == null)
            {
                Fail("Yarn 스크립트에 오류가 있거나 Yarn Project가 연결되지 않았다.");
                return;
            }
            var storage = GameVariables.Storage;
            storage.Program = runner.YarnProject.Program;
            runner.VariableStorage = storage;

            var resume = EpisodeFlow.TakePendingResume(episode?.Id);
            string locationId = EpisodeFlow.TakePendingLocation();
            string pendingNode = EpisodeFlow.TakePendingNode();
            if (resume != null) AudioManager.Instance.PlayBgm(resume.bgm, 0.5f);

            // 이 씬이 에피소드의 씬(unity_scene = Exploration)으로 시작했으면 에피소드 시작 노드를 먼저 실행한다.
            bool startedAsEpisode = resume == null && string.IsNullOrEmpty(locationId) && string.IsNullOrEmpty(pendingNode)
                                    && episode != null && episode.SceneName == EpisodeFlow.ExplorationSceneName;
            if (startedAsEpisode && HasNode(episode.StartNode)) pendingNode = episode.StartNode;
            if (string.IsNullOrEmpty(locationId) && resume == null && !startedAsEpisode) locationId = fallbackLocationId;

            if (!string.IsNullOrEmpty(pendingNode))
            {
                if (!await RunNode(pendingNode)) return;
            }

            if (!string.IsNullOrEmpty(locationId)) await EnterLocation(locationId, travel: false);
            else ShowMap();
        }

        void Update()
        {
            if (pauseMapButton != null) pauseMapButton.interactable = CanOpenMap;
            if (mapButton != null) mapButton.interactable = CanOpenMap || IsOpen;

            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame && !GamePause.IsPaused) ToggleMap();
        }

        // ================================================================ 지도

        void ToggleMap()
        {
            if (IsOpen) HideMap();
            else if (CanOpenMap) ShowMap();
        }

        void ShowMap()
        {
            if (busy || traveling || map == null) return;
            var visible = new List<ExplorationData.LocationDef>();
            foreach (var loc in data.locations)
                if (Check(loc.unlockIf, $"장소 {loc.id} unlock_if")) visible.Add(loc);

            map.Show(visible, location?.id, id => IsTrue(ExplorationData.VisitedVariable(id)), PickLocation, closable: location != null);
            SetHint(false);
            if (location == null)
            {
                // 장소 없이 지도만: 지도에서도 저장할 수 있게 (불러오면 지도부터)
                HudPanel.SetLocation(mapHudName);
                DevOverlay.SetNode("(지도)");
                Save();
            }
        }

        void HideMap()
        {
            if (map == null || location == null) return;
            map.Hide();
            SetHint(!busy);
        }

        void PickLocation(string id)
        {
            if (busy || traveling) return;
            if (location != null && string.Equals(location.id, id, StringComparison.OrdinalIgnoreCase))
            {
                UIToast.Show(alreadyHereMessage);
                return;
            }
            Tween.Forget(EnterLocation(id, travel: location != null || travelFx != null));
        }

        // ================================================================ 장소

        /// <summary>장소에 들어간다. travel이면 이동 연출(어두워짐 + 막대) 동안 배경을 바꾼다.</summary>
        async Awaitable EnterLocation(string id, bool travel)
        {
            if (busy || traveling) return;
            var loc = data.FindLocation(id);
            if (loc == null)
            {
                Fail($"장소 '{id}'가 Exploration_Location.csv에 없다.");
                if (location == null) ShowMap();
                return;
            }

            traveling = true;
            if (map != null && map.IsShown) map.Hide();
            SetHint(false);
            FadeHotspots(false);

            async Awaitable Swap()
            {
                location = loc;
                ClearHotspots();
                HudPanel.SetLocation(loc.displayName);
                DevOverlay.SetNode($"(장소 {loc.id})");
                if (!string.IsNullOrEmpty(loc.background)) await stage.SetBackground(loc.background, "fade", travel ? 0.3f : 0.4f);
            }

            if (travel) AudioManager.Instance.PlaySfx(travelSound, 0.7f);
            if (travel && travelFx != null) await travelFx.Play(string.Format(travelFormat, loc.displayName), Swap, destroyCancellationToken);
            else await Swap();
            if (this == null) return;
            traveling = false;
            if (travel) AudioManager.Instance.PlaySfx(arriveSound, 0.6f);
            if (travel) UIToast.Show(string.Format(arriveFormat, loc.displayName));

            BuildHotspots();
            FadeHotspots(true);
            SetHint(true);
            Save();

            string visitedVar = ExplorationData.VisitedVariable(loc.id);
            if (!IsTrue(visitedVar))
            {
                GameVariables.Storage.SetValue(visitedVar, true);
                if (!string.IsNullOrEmpty(loc.enterNode)) await RunNode(loc.enterNode);
            }
        }

        void BuildHotspots()
        {
            ClearHotspots();
            foreach (var obj in data.ObjectsIn(location.id))
            {
                var h = Instantiate(hotspotTemplate, hotspotRoot);
                h.Setup(obj, OnHotspotClicked);
                hotspots.Add(h);
            }
            RefreshHotspots();
            int i = 0;
            foreach (var h in hotspots)
                if (h.gameObject.activeSelf) h.Appear(0.15f + hotspotStagger * i++);
        }

        void RefreshHotspots()
        {
            foreach (var h in hotspots)
            {
                var def = h.Def;
                bool seen = IsTrue(ExplorationData.SeenVariable(def.id));
                bool visible = Check(def.showIf, $"오브젝트 {def.id} show_if") && !(def.once && seen);
                h.gameObject.SetActive(visible);
                h.SetState(!string.IsNullOrEmpty(def.encounterId) ? ExplorationHotspot.State.Danger
                    : seen ? ExplorationHotspot.State.Done : ExplorationHotspot.State.Normal);
            }
        }

        void ClearHotspots()
        {
            foreach (var h in hotspots)
                if (h != null) Destroy(h.gameObject);
            hotspots.Clear();
        }

        async void OnHotspotClicked(ExplorationHotspot hotspot)
        {
            if (busy || traveling || GamePause.IsPaused || EpisodeFlow.IsLoading || (map != null && map.IsShown)) return;
            var def = hotspot.Def;
            bool battle = !string.IsNullOrEmpty(def.encounterId);

            AudioManager.Instance.PlaySfx(searchSound, 0.7f);
            if (callouts != null) callouts.ShowScan(def.displayName, battle);
            bool stayed = string.IsNullOrEmpty(def.node) || await RunNode(def.node);
            if (callouts != null && this != null) callouts.HideScan();
            if (!stayed) return;
            GameVariables.Storage.SetValue(ExplorationData.SeenVariable(def.id), true);

            if (battle)
            {
                // [전투 시작]을 누를 때까지 탐색은 멈춘다.
                SetBusy(true);
                if (callouts != null) await callouts.WaitBattle(destroyCancellationToken);
                if (this == null || EpisodeFlow.IsLoading) return;
                AudioManager.Instance.PlaySfx(battleSound, 0.8f);
                EpisodeFlow.StartBattle(def.encounterId, location?.id);
                return;
            }
            RefreshHotspots();
            Save();
        }

        // ================================================================ 대사

        /// <summary>노드를 실행하고 탐색으로 돌아온다. 대사 중에 씬이 바뀌면 false.</summary>
        async Awaitable<bool> RunNode(string node)
        {
            if (!HasNode(node))
            {
                Fail($"Yarn 노드 '{node}'가 없다.");
                return true;
            }

            SetBusy(true);
            try
            {
                await runner.RunDialogue(node);
            }
            catch (OperationCanceledException)
            {
            }
            if (this == null || EpisodeFlow.IsLoading) return false;
            SetBusy(false);

            // 대사에서 바꾼 무대를 장소 화면으로 되돌린다.
            stage.Hide("all", 0.25f);
            Tween.Forget(stage.SetCG("off", "fade", 0.25f));
            Tween.Forget(stage.Fade("in", 0.25f, ""));
            if (location != null && !string.IsNullOrEmpty(location.background) && stage.GetState().background != location.background)
                Tween.Forget(stage.SetBackground(location.background, "fade", 0.3f));
            if (location != null) RefreshHotspots();
            return true;
        }

        /// <summary>대사나 전투 대기 중에는 마커와 조작 안내를 숨긴다.</summary>
        void SetBusy(bool value)
        {
            busy = value;
            FadeHotspots(!value && location != null);
            SetHint(!value && location != null && (map == null || !map.IsShown));
        }

        void FadeHotspots(bool show)
        {
            if (hotspotGroup == null)
            {
                hotspotRoot.gameObject.SetActive(show);
                return;
            }
            Fade(hotspotGroup, show, 0.25f, ref fadeCts);
        }

        void SetHint(bool show)
        {
            if (controlsHint != null) Fade(controlsHint, show && location != null, 0.3f, ref hintCts);
        }

        void Fade(CanvasGroup g, bool show, float time, ref System.Threading.CancellationTokenSource cts)
        {
            var token = UIAnim.Restart(ref cts, destroyCancellationToken);
            float from = g.alpha;
            g.blocksRaycasts = show;
            Tween.Forget(UIAnim.Run(time, t => g.alpha = Mathf.Lerp(from, show ? 1f : 0f, UIAnim.EaseOut(t)), token));
        }

        static void SetGroup(CanvasGroup g, float alpha)
        {
            if (g == null) return;
            g.alpha = alpha;
            g.blocksRaycasts = alpha > 0f;
        }

        // ================================================================ 공통

        /// <summary>자동 저장. 장소에 있으면 그 장소, 지도면 장소 없이 (불러오면 지도부터).</summary>
        void Save()
        {
            if (episode == null) return;
            SaveSystem.AutoSave(episode.Id, "", null, AudioManager.Instance.CurrentBgm, EpisodeFlow.ExplorationSceneName,
                location?.id ?? "", location?.displayName ?? mapHudName);
        }

        bool HasNode(string node) =>
            !string.IsNullOrEmpty(node) && runner.YarnProject != null && Array.IndexOf(runner.YarnProject.NodeNames, node) >= 0;

        static bool IsTrue(string variable) =>
            GameVariables.Storage.TryGetValue<bool>(variable, out var v) && v;

        static bool Check(string condition, string where)
        {
            bool ok = YarnCondition.Evaluate(condition, out var error);
            if (error != null) Debug.LogWarning($"[탐색] {where}: {error}");
            return ok;
        }

        void Fail(string message)
        {
            Debug.LogError("[탐색] " + message, this);
            DevOverlay.SetStatus(message);
        }
    }
}
