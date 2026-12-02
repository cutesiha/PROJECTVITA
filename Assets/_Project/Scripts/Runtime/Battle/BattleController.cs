using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 전투 씬의 흐름과 화면 (문서 02의 BattlePresenter). 화면은 임시 UI 시안 battle.html의 디자인을 따른다.
    /// BattleCore가 낸 이벤트를 순서대로 재생하고, 아군마다 스킬(숫자 키 1~4 또는 클릭)과 대상(클릭)을 고르게 한다.
    /// 연출: 시작 배너(ENGAGE)와 카드 등장, 라운드 배너, 행동 순서 줄, 명령 잠금, 돌진, 피격(번쩍임, 붉은 기, 밀려남, 화면 흔들림, 경직),
    /// 아군 피격 시 화면 가장자리 붉게, 치명타 플래시와 글리치, 약점/내성 표시, 쓰러짐, 결과 창.
    /// 끝나면 Battle_Encounter.csv의 승리/패배 노드로 돌아간다. 패배 처리: gameover(타이틀로), retry(다시), continue(패배 노드).
    /// 전투 규칙(비디님 기획)이 오면 BattleCore와 이 화면의 정보 줄을 바꾼다. 지금 화면은 UI 틀이다.
    /// </summary>
    public enum SkillCutInRule { Never, CostOrStrong, Always }

    public sealed class BattleController : MonoBehaviour
    {
        [SerializeField] TextAsset episodesCsv;
        [SerializeField] Image background;
        [SerializeField] RectTransform shakeRoot;
        [SerializeField] RectTransform enemyRow;
        [SerializeField] RectTransform allyRow;
        [SerializeField] BattleUnitView enemyTemplate;
        [SerializeField] BattleUnitView allyTemplate;
        [SerializeField] Image flash;
        [SerializeField] Image hitVignette;

        [Header("피격 연출 세기 (0~1)")]
        [Tooltip("아군이 맞을 때 가장자리 분홍빛 (보통 / 세게)")]
        [SerializeField] Vector2 allyHitVignette = new Vector2(0.28f, 0.42f);
        [Tooltip("적에게 세게 들어갈 때 가장자리 보랏빛")]
        [SerializeField] float bigHitVignette = 0.32f;
        [Tooltip("치명타 흰 번쩍임")]
        [SerializeField] float criticalFlash = 0.28f;

        [Header("위쪽")]
        [SerializeField] TMP_Text roundTag;
        [SerializeField] TMP_Text encounterTag;
        [SerializeField] RectTransform orderRoot;
        [SerializeField] BattleOrderChip orderChipTemplate;

        [Header("배너, 컷인, 분석 창")]
        [SerializeField] BattleBanners banners;
        [SerializeField] CutInPresenter cutIn;
        [Tooltip("아군 스킬 컷인: 안 함 / 비용이 있거나 위력 60 이상 / 모든 스킬")]
        [SerializeField] SkillCutInRule cutInRule = SkillCutInRule.CostOrStrong;
        [Tooltip("차례 방식. Round = 라운드마다 모두 한 번씩 속도순, Timeline = 행동 순서 줄이 계속 돌아간다 (빠른 유닛이 더 자주, 턴 당기기/미루기 가능). 전투 규칙이 정해지면 하나로 고정한다")]
        [SerializeField] TurnMode turnMode = TurnMode.Round;
        [Tooltip("Timeline 방식에서 행동 순서 줄에 미리 보여 줄 차례 수")]
        [SerializeField] int orderPreview = 8;

        [Header("소리 (Audio/SFX 파일 이름. 비우면 소리 없음)")]
        [SerializeField] string sfxEngage = "battle_engage";
        [SerializeField] string sfxRound = "battle_round";
        [SerializeField] string sfxSwing = "battle_swing";
        [SerializeField] string sfxHit = "hit_light";
        [Tooltip("세게 맞았을 때 (약점, 최대 체력 25% 이상)")]
        [SerializeField] string sfxHitHeavy = "hit_heavy";
        [SerializeField] string sfxCritical = "hit_crit";
        [Tooltip("보호막이 피해를 전부 막았을 때")]
        [SerializeField] string sfxShieldHit = "hit_shield";
        [SerializeField] string sfxMiss = "battle_miss";
        [SerializeField] string sfxEvade = "battle_evade";
        [SerializeField] string sfxHeal = "battle_heal";
        [SerializeField] string sfxShield = "battle_shield";
        [SerializeField] string sfxBuff = "battle_buff";
        [SerializeField] string sfxDebuff = "battle_debuff";
        [Tooltip("상태이상이 걸릴 때")]
        [SerializeField] string sfxStatus = "glitch_soft";
        [SerializeField] string sfxTaunt = "battle_taunt";
        [SerializeField] string sfxRevive = "battle_revive";
        [SerializeField] string sfxTurnShift = "battle_turn";
        [SerializeField] string sfxDown = "battle_down";
        [SerializeField] string sfxWin = "sting_win";
        [SerializeField] string sfxLose = "sting_lose";
        [SerializeField] BattleScanPanel scanPanel;
        [Tooltip("왼쪽 아래의 큰 뒷모습 (행동을 고르는 아군)")]
        [SerializeField] BattleBackFigure backFigure;
        [Tooltip("전투 대사 말풍선")]
        [SerializeField] BattleBarks barks;
        [SerializeField] CanvasGroup targetHint;

        [Header("명령")]
        [SerializeField] RectTransform commandZone;
        [SerializeField] CanvasGroup commandLock;
        [SerializeField] TMP_Text commandHead;
        [SerializeField] BattleSkillButton[] skillButtons = new BattleSkillButton[4];
        [SerializeField] Button statusButton;
        [SerializeField] Button logButton;
        [SerializeField] Button backButton;
        [SerializeField] Button autoButton;
        [SerializeField] TMP_Text logTag;
        [SerializeField] TMP_Text logLine;

        [Header("창")]
        [SerializeField] BattleStatusPanel statusPanel;
        [SerializeField] BacklogPanel battleLogPanel;

        [Header("결과")]
        [SerializeField] UIPanelAnim resultPanel;
        [SerializeField] TMP_Text resultEyebrow;
        [SerializeField] TMP_Text resultTitle;
        [SerializeField] TMP_Text resultSub;
        [SerializeField] TMP_Text[] resultStats = new TMP_Text[3];
        [SerializeField] Button resultButton;

        [Tooltip("이 씬을 바로 플레이했을 때의 조우. 비우면 Battle_Encounter.csv의 첫 조우.")]
        [SerializeField] string fallbackEncounterId = "";

        BattleDatabase db;
        EncounterDef encounter;
        BattleCore core;
        readonly Dictionary<Unit, BattleUnitView> views = new Dictionary<Unit, BattleUnitView>();
        readonly List<BattleOrderChip> chips = new List<BattleOrderChip>();
        bool auto;
        int damageDealt;
        Vector2 commandBase;
        CancellationTokenSource shakeCts, lockCts, vignetteCts;

        // UI 입력 결과 (폴링)
        SkillDef pickedSkill;
        Unit pickedTarget;
        Unit currentActor;
        bool backPressed, resultPressed;

        void Awake()
        {
            enemyTemplate.gameObject.SetActive(false);
            allyTemplate.gameObject.SetActive(false);
            orderChipTemplate.gameObject.SetActive(false);
            resultPanel.HideInstant();
            flash.color = new Color(1, 1, 1, 0);
            hitVignette.color = UITheme.Alert.WithAlpha(0f);
            if (banners != null) banners.Shake = s => Shake(s, 0.32f);
            if (targetHint != null) targetHint.alpha = 0f;
            commandBase = commandZone.anchoredPosition;
            backButton.onClick.AddListener(() => backPressed = true);
            resultButton.onClick.AddListener(() => resultPressed = true);
            statusButton.onClick.AddListener(() => Inspect(currentActor ?? core?.State.Allies.FirstOrDefault()));
            logButton.onClick.AddListener(() => battleLogPanel.Open());
            autoButton.gameObject.SetActive(CaptureMode.DevVisible);
            CaptureMode.Changed += ApplyDev;
            autoButton.onClick.AddListener(() =>
            {
                auto = !auto;
                autoButton.GetComponentInChildren<TMP_Text>().text = auto ? "자동 ON" : "자동 OFF";
                if (auto) backPressed = true; // 고르는 중이면 빠져나와 AI에게 맡긴다
            });
        }

        async void Start()
        {
            EpisodeFlow.EnsureTable(episodesCsv);
            db = BattleDatabase.Instance;
            string id = EpisodeFlow.TakePendingEncounter();
            if (string.IsNullOrEmpty(id)) id = string.IsNullOrEmpty(fallbackEncounterId) ? db.encounters.FirstOrDefault()?.id : fallbackEncounterId;
            encounter = db.Encounter(id);
            if (encounter == null)
            {
                SetLog("ERROR", $"조우 '{id}'가 Battle_Encounter.csv에 없다");
                Debug.LogError($"[전투] 조우 '{id}'가 Battle_Encounter.csv에 없다.");
                return;
            }

            if (!string.IsNullOrEmpty(encounter.background))
            {
                var sprite = AssetCatalog.Instance.FindBackground(encounter.background);
                if (sprite != null) background.sprite = sprite;
                background.color = sprite != null ? new Color(0.5f, 0.5f, 0.5f) : background.color; // 카드가 잘 보이게 배경을 조금 어둡게
            }
            if (!string.IsNullOrEmpty(encounter.bgm)) AudioManager.Instance.PlayBgm(encounter.bgm, 1f);
            // 조우 id는 개발용 정보라 개발 빌드에서만 보인다
            encounterTag.text = encounter.id;
            ApplyDev();

            try
            {
                await RunBattle();
            }
            catch (OperationCanceledException)
            {
                // 씬이 바뀌었다.
            }
        }

        void OnDestroy() => CaptureMode.Changed -= ApplyDev;

        /// <summary>개발용 표시 (자동 버튼, 조우 id). 개발 빌드에서만, 캡처 모드(F10)에서는 숨긴다.</summary>
        void ApplyDev()
        {
            if (this == null) return;
            autoButton.gameObject.SetActive(CaptureMode.DevVisible);
            encounterTag.transform.parent.gameObject.SetActive(CaptureMode.DevVisible);
        }

        void Update()
        {
            // I: 지금 행동하는 아군(없으면 첫 아군)의 능력치
            var kb = Keyboard.current;
            if (kb != null && kb.iKey.wasPressedThisFrame && !GamePause.IsPaused && core != null)
                Inspect(currentActor ?? core.State.Allies.FirstOrDefault());
        }

        async Awaitable RunBattle()
        {
            foreach (var v in views.Values) Destroy(v.gameObject);
            views.Clear();
            BattleLog.Clear();
            damageDealt = 0;
            currentActor = null;

            var rules = BattleRules.Default();
            rules.Mode = turnMode;
            core = BattleCore.FromEncounter(db, encounter, rules, Environment.TickCount, out var error);
            if (error != null) Debug.LogWarning($"[전투] {encounter.id}: {error}");
            int i = 0;
            foreach (var u in core.State.Enemies) CreateView(u, enemyTemplate, enemyRow).Intro(new Vector2(0f, 90f), 0.35f + 0.1f * i++);
            i = 0;
            foreach (var u in core.State.Allies) CreateView(u, allyTemplate, allyRow).Intro(new Vector2(0f, -90f), 0.55f + 0.1f * i++);
            SetLock(true, "교전 준비");
            SlideCommand();
            RefreshOrder(null);

            if (scanPanel != null) scanPanel.Show(core.State.Enemies.FirstOrDefault(), db);
            SetLog("ENGAGE", "적이 나타났다. 행동을 고른다.");
            // ENGAGE 판의 작은 줄: 나타난 적 이름
            Sfx(sfxEngage, 0.9f);
            if (banners != null) await banners.Engage(string.Join("  ·  ", core.State.Enemies.Select(u => u.Name)), destroyCancellationToken);

            Bark(RandomAlly(), BattleBarks.Encounter);
            core.Start();
            await Play(core.TakeEvents());

            if (core.Rules.Mode == TurnMode.Timeline)
            {
                // 행동 순서 줄: 차례가 온 유닛 하나씩. 아군이면 명령을 고르고, 적이면 바로 진행한다.
                while (!core.IsOver)
                {
                    var next = core.NextActor;
                    BattleAction action = null;
                    if (next != null && next.Side == Side.Ally) action = await ChooseAction(next);
                    currentActor = null;
                    SetLock(true, "행동 진행 중");
                    core.RunTurn(action);
                    await Play(core.TakeEvents());
                }
                await ShowResult();
                return;
            }

            while (!core.IsOver)
            {
                var actions = new List<BattleAction>();
                foreach (var ally in core.AlliesNeedingCommand)
                {
                    var a = await ChooseAction(ally);
                    if (a != null) actions.Add(a);
                }
                currentActor = null;
                SetLock(true, "행동 진행 중");
                core.RunRound(actions);
                await Play(core.TakeEvents());
            }
            await ShowResult();
        }

        BattleUnitView CreateView(Unit u, BattleUnitView template, RectTransform parent)
        {
            var v = Instantiate(template, parent);
            v.gameObject.SetActive(true);
            v.Bind(u, view => Inspect(view.Unit));
            v.Hovered += view => { if (scanPanel != null) scanPanel.Show(view.Unit, db); };
            views[u] = v;
            return v;
        }

        void Inspect(Unit u)
        {
            if (u == null || GamePause.IsPaused) return;
            statusPanel.Open(u, db);
        }

        // ================================================================ 명령 고르기

        async Awaitable<BattleAction> ChooseAction(Unit ally)
        {
            if (auto) return null; // null이면 BattleCore가 아군 AI로 고른다
            var view = views[ally];
            currentActor = ally;
            view.SetActing(true);
            RefreshOrder(ally);
            try
            {
                while (true)
                {
                    var skill = await PickSkill(ally);
                    if (skill == null) return null; // 자동 전투로 바뀜
                    if (!core.NeedsTargetChoice(skill)) return new BattleAction { Actor = ally, Skill = skill };

                    var target = await PickTarget(ally, skill);
                    if (target != null) return new BattleAction { Actor = ally, Skill = skill, Targets = { target } };
                    if (auto) return null;
                }
            }
            finally
            {
                if (view != null) view.SetActing(false);
            }
        }

        async Awaitable<SkillDef> PickSkill(Unit ally)
        {
            SetLock(false, "");
            backButton.interactable = false;
            commandHead.text = CommandHead(ally);
            if (backFigure != null) backFigure.Show(ally);
            SetLog("COMMAND", $"<b>{ally.Name}</b>의 행동을 고른다. (숫자 키 1~4, I: 능력치)");
            pickedSkill = null;
            backPressed = false;

            for (int i = 0; i < skillButtons.Length; i++)
            {
                var sb = skillButtons[i];
                sb.Button.onClick.RemoveAllListeners();
                if (i >= ally.Skills.Count)
                {
                    sb.gameObject.SetActive(false);
                    continue;
                }
                var s = ally.Skills[i];
                sb.gameObject.SetActive(true);
                sb.Set(s, i, core.CanChoose(ally, s), ally.CooldownLeft(s));
                sb.SetSelected(false);
                sb.Button.onClick.AddListener(() => pickedSkill = s);
            }
            UIPanelAnim.Stagger((RectTransform)skillButtons[0].transform.parent, destroyCancellationToken, 0f, 0.05f, 0.25f);

            float idleAt = Time.unscaledTime + (barks != null ? barks.IdleAfter : 9999f);
            while (pickedSkill == null)
            {
                if (auto) return null;
                if (barks != null && !GamePause.IsPaused && Time.unscaledTime > idleAt)
                {
                    Bark(ally, BattleBarks.Idle);
                    idleAt = Time.unscaledTime + barks.IdleRepeat;
                }
                var kb = Keyboard.current;
                if (kb != null && !GamePause.IsPaused)
                {
                    for (int i = 0; i < ally.Skills.Count && i < 4; i++)
                        if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && core.CanChoose(ally, ally.Skills[i])) pickedSkill = ally.Skills[i];
                }
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
            return pickedSkill;
        }

        async Awaitable<Unit> PickTarget(Unit ally, SkillDef skill)
        {
            backButton.interactable = true;
            SetLog("TARGET", $"<b>{skill.displayName}</b>  {skill.description}  —  대상을 누른다 (오른쪽 클릭: 취소)");
            int picked = ally.Skills.IndexOf(skill);
            for (int i = 0; i < skillButtons.Length; i++)
            {
                skillButtons[i].Button.interactable = false;
                skillButtons[i].SetSelected(i == picked);
            }
            pickedTarget = null;
            backPressed = false;
            ShowHint(true);

            var valid = core.ValidTargets(ally, skill);
            foreach (var t in valid) views[t].SetSelectable(true, v => pickedTarget = v.Unit);

            while (pickedTarget == null && !backPressed && !auto)
            {
                var mouse = Mouse.current;
                var kb = Keyboard.current;
                if (!GamePause.IsPaused && mouse != null && mouse.rightButton.wasPressedThisFrame) backPressed = true;
                // 같은 숫자 키를 한 번 더 누르면 첫 대상
                if (kb != null && !GamePause.IsPaused && picked >= 0 && picked < 4 && kb[(Key)((int)Key.Digit1 + picked)].wasPressedThisFrame && valid.Count > 0)
                    pickedTarget = valid[0];
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            }
            foreach (var v in views.Values) v.SetSelectable(false, null);
            ShowHint(false);
            if (pickedTarget == null) foreach (var b in skillButtons) b.SetSelected(false);
            return pickedTarget;
        }

        string CommandHead(Unit ally)
        {
            // "아군 A 차례   SP 4 / 6"
            string lav = UITheme.ToHex(UITheme.Lav), white = UITheme.ToHex(UITheme.White);
            string gauges = string.Join("   ", ally.Gauges.Select(g =>
                $"{g.Key.ToUpperInvariant()} <color={lav}>{g.Value} / {(ally.GaugeMax.TryGetValue(g.Key, out int m) ? m : g.Value)}</color>"));
            return $"<color={white}>{ally.Name}</color> 차례" + (gauges.Length > 0 ? $"     {gauges}" : "");
        }

        void ShowHint(bool on)
        {
            if (targetHint == null) return;
            float from = targetHint.alpha;
            Tween.Forget(UIAnim.Run(0.15f, t => { if (targetHint != null) targetHint.alpha = Mathf.Lerp(from, on ? 1f : 0f, t); }, destroyCancellationToken));
        }

        bool WantsCutIn(BattleEvent e) =>
            cutIn != null && e.Actor != null && e.Actor.Side == Side.Ally && e.Skill != null && cutInRule switch
            {
                SkillCutInRule.Always => true,
                SkillCutInRule.CostOrStrong => e.Skill.costValue > 0 || e.Skill.power >= 60,
                _ => false,
            };

        async Awaitable SkillCutIn(BattleEvent e)
        {
            var s = e.Skill;
            // 위 꼬리표 = 쓰는 사람, 아래 = 위력과 속성 (스킬 id 같은 안쪽 이름은 보이지 않는다)
            string sub = s.power > 0
                ? $"위력 {s.power}" + (string.IsNullOrEmpty(s.type) ? "" : $"  ·  {s.type.ToUpperInvariant()}")
                : (s.description ?? "");
            await cutIn.Play(new CutInPresenter.Request
            {
                tag = e.Actor.Name,
                line = s.displayName,
                sub = sub,
                face = AssetCatalog.Instance.FindBattlePortrait(e.Actor.Def.portraitId),
                rim = UITheme.Violet,
                hold = 0.7f,
                onImpact = () => Shake(0.8f, 0.26f),
            }, destroyCancellationToken);
        }

        // ================================================================ 이벤트 재생

        async Awaitable Play(List<BattleEvent> events)
        {
            foreach (var e in events)
            {
                BattleUnitView target = e.Target != null && views.TryGetValue(e.Target, out var tv) ? tv : null;
                BattleUnitView actor = e.Actor != null && views.TryGetValue(e.Actor, out var av) ? av : null;

                switch (e.Kind)
                {
                    case BattleEventKind.BattleStarted:
                        continue;
                    case BattleEventKind.RoundStarted:
                        roundTag.text = $"{e.Amount} 라운드";
                        if (e.Amount > 1)
                        {
                            RefreshOrder(null);
                            Sfx(sfxRound, 0.6f);
                            if (banners != null) await banners.Round(e.Amount, destroyCancellationToken);
                        }
                        continue;
                    case BattleEventKind.TurnStarted:
                        foreach (var v in views.Values) v.SetActing(false);
                        actor?.SetActing(true);
                        RefreshOrder(e.Actor);
                        continue;
                    case BattleEventKind.SkillUsed:
                        SetLog("SKILL", e.Text, e.Actor);
                        lastActor = e.Actor;
                        if (e.Actor != null && e.Actor.Side == Side.Ally && e.Skill != null && e.Skill.power > 0) Bark(e.Actor, BattleBarks.Attack);
                        if (WantsCutIn(e)) await SkillCutIn(e);
                        actor?.Lunge();
                        if (e.Skill != null && e.Skill.power > 0) Sfx(sfxSwing, 0.6f);
                        await Wait(0.3f);
                        break;
                    case BattleEventKind.Missed:
                        SetLog("MISS", e.Text, e.Actor);
                        target?.Popup("빗나감", UITheme.TextDim, BattleUnitView.PopupKind.Miss);
                        Sfx(sfxMiss, 0.7f);
                        await Wait(0.4f);
                        break;
                    case BattleEventKind.Damaged:
                        await OnDamaged(e, target);
                        break;
                    case BattleEventKind.Healed:
                        SetLog("HEAL", e.Text, e.Target);
                        Sfx(sfxHeal, 0.6f);
                        if (target != null)
                        {
                            target.HealFx();
                            target.Popup("+" + e.Amount, UITheme.Blue, BattleUnitView.PopupKind.Heal);
                            Tween.Forget(target.AnimateHp(e.HpAfter, 0.4f));
                        }
                        if (scanPanel != null) scanPanel.Refresh();
                        await Wait(0.4f);
                        break;
                    case BattleEventKind.StatusApplied:
                    case BattleEventKind.StatusExpired:
                    case BattleEventKind.StatChanged:
                    {
                        bool up = e.Kind == BattleEventKind.StatChanged && e.Amount >= 0;
                        bool down = e.Kind == BattleEventKind.StatChanged && e.Amount < 0;
                        string label = e.Kind == BattleEventKind.StatusExpired ? "해제"
                            : e.Kind == BattleEventKind.StatChanged ? $"능력 {(up ? "▲" : "▼")}{Mathf.Abs(e.Amount)}" : (e.Status?.displayName ?? "");
                        var color = up ? UITheme.Paper : down ? UITheme.Rust : e.Kind == BattleEventKind.StatusExpired ? UITheme.BoneDim : UITheme.Paper;
                        SetLog(e.Kind == BattleEventKind.StatChanged ? (up ? "BUFF" : "DEBUFF") : "STATUS", e.Text, e.Target);
                        if (e.Kind == BattleEventKind.StatChanged) Sfx(up ? sfxBuff : sfxDebuff, 0.55f);
                        else if (e.Kind == BattleEventKind.StatusApplied) Sfx(sfxStatus, 0.6f);
                        target?.Popup(label, color, BattleUnitView.PopupKind.Label, 40f);
                        target?.RefreshInfo();
                        await Wait(0.3f);
                        break;
                    }
                    case BattleEventKind.GaugeChanged:
                        target?.RefreshInfo();
                        continue;
                    case BattleEventKind.ActionSkipped:
                    case BattleEventKind.NotEnoughCost:
                        SetLog("SKIP", e.Text, e.Actor ?? e.Target);
                        await Wait(0.35f);
                        break;
                    case BattleEventKind.UnitDown:
                        SetLog("DOWN", e.Text, e.Target);
                        if (e.Target != null && e.Target.Side == Side.Enemy)
                        {
                            if (lastActor != null && lastActor.Side == Side.Ally && !lastActor.IsDown) Bark(lastActor, BattleBarks.Kill);
                        }
                        else if (e.Target != null)
                        {
                            Bark(e.Target, BattleBarks.Death);
                            Tween.Forget(BarkLater(1.5f, e.Target));
                        }
                        target?.RefreshInfo();
                        target?.Down();
                        Sfx(sfxDown, 0.85f);
                        Shake(1.2f, 0.45f);
                        await Wait(0.75f);
                        break;
                    case BattleEventKind.ShieldGained:
                        SetLog("SHIELD", e.Text, e.Target);
                        Sfx(sfxShield, 0.6f);
                        target?.Popup($"보호막 +{e.Amount}", UITheme.Paper, BattleUnitView.PopupKind.Label, 40f);
                        target?.RefreshInfo();
                        await Wait(0.35f);
                        break;
                    case BattleEventKind.EvadeReady:
                        SetLog("EVADE", e.Text, e.Target);
                        target?.Popup("회피 준비", UITheme.Paper, BattleUnitView.PopupKind.Label, 40f);
                        target?.RefreshInfo();
                        await Wait(0.3f);
                        break;
                    case BattleEventKind.Evaded:
                        SetLog("EVADE", e.Text, e.Target);
                        target?.Dodge();
                        Sfx(sfxEvade, 0.8f);
                        target?.Popup("회피", UITheme.Bone, BattleUnitView.PopupKind.Miss);
                        target?.RefreshInfo();
                        await Wait(0.4f);
                        break;
                    case BattleEventKind.Taunted:
                        SetLog("TAUNT", e.Text, e.Target);
                        Sfx(sfxTaunt, 0.6f);
                        target?.Popup("도발", UITheme.Rust, BattleUnitView.PopupKind.Label, 40f);
                        target?.RefreshInfo();
                        await Wait(0.35f);
                        break;
                    case BattleEventKind.Revived:
                        SetLog("REVIVE", e.Text, e.Target);
                        Sfx(sfxRevive, 0.7f);
                        if (target != null)
                        {
                            target.Revive();
                            target.HealFx();
                            target.Popup("부활", UITheme.Blue, BattleUnitView.PopupKind.Label, 40f);
                            Tween.Forget(target.AnimateHp(e.HpAfter, 0.5f));
                        }
                        if (e.Target != null && e.Target.Side == Side.Ally) Bark(e.Target, BattleBarks.Revive);
                        RefreshOrder(null);
                        await Wait(0.6f);
                        break;
                    case BattleEventKind.TurnShifted:
                        SetLog("TURN", e.Text, e.Target);
                        if (e.Amount != 0) Sfx(sfxTurnShift, 0.6f);
                        if (e.Amount != 0) target?.Popup(e.Amount > 0 ? "차례 ▲" : "차례 ▼", e.Amount > 0 ? UITheme.Paper : UITheme.Rust, BattleUnitView.PopupKind.Label, 40f);
                        RefreshOrder(currentActor);
                        await Wait(0.3f);
                        break;
                    case BattleEventKind.ExtraTurn:
                        SetLog("EXTRA", e.Text, e.Target);
                        Sfx(sfxTurnShift, 0.7f);
                        target?.Popup("추가 행동", UITheme.Paper, BattleUnitView.PopupKind.Label, 40f);
                        RefreshOrder(currentActor);
                        await Wait(0.35f);
                        break;
                    case BattleEventKind.StatusBlocked:
                        SetLog("STATUS", e.Text, e.Target);
                        Sfx(sfxShield, 0.5f);
                        target?.Popup("면역", UITheme.Paper, BattleUnitView.PopupKind.Label, 40f);
                        target?.RefreshInfo();
                        await Wait(0.35f);
                        break;
                    case BattleEventKind.BattleEnded:
                        SetLog("END", e.Text);
                        break;
                    default:
                        SetLog("INFO", e.Text);
                        break;
                }
            }
            foreach (var v in views.Values)
            {
                v.SetActing(false);
                v.RefreshInfo();
            }
        }

        /// <summary>
        /// 피격 연출. 세게 맞으면(치명타, 약점, 최대 HP의 25% 이상) 화면이 흔들리고 잠깐 멈춘다(경직).
        /// 아군이 맞으면 화면 가장자리가 붉게 번쩍인다. 치명타는 흰 플래시와 글리치.
        /// </summary>
        async Awaitable OnDamaged(BattleEvent e, BattleUnitView target)
        {
            if (e.Actor != null && e.Actor.Side == Side.Ally) damageDealt += e.Amount;
            bool weak = e.TypeMultiplier > 1.01f, resisted = e.TypeMultiplier < 0.99f;
            bool big = e.Critical || weak || (e.Target != null && e.Amount >= e.Target.MaxHp * 0.25f);
            SetLog(e.Critical ? "CRITICAL" : weak ? "WEAK" : "HIT", e.Text, e.Actor);
            if (e.Target != null && e.Target.Side == Side.Ally && e.HpAfter > 0) Bark(e.Target, BattleBarks.Hit);

            bool blocked = e.Absorbed > 0 && e.Absorbed >= e.Amount;
            Sfx(blocked ? sfxShieldHit : e.Critical ? sfxCritical : big ? sfxHitHeavy : sfxHit, big ? 1f : 0.8f);
            if (target != null)
            {
                bool allyHit = e.Target.Side == Side.Ally;
                target.Hit(e.Critical || weak);
                target.Popup(e.Amount.ToString(), UITheme.White, e.Critical ? BattleUnitView.PopupKind.Critical : BattleUnitView.PopupKind.Damage);
                if (e.Critical) target.Popup("치명타", UITheme.Rust, BattleUnitView.PopupKind.Label);
                else if (weak) target.Popup("약점", UITheme.Paper, BattleUnitView.PopupKind.Label);
                else if (resisted) target.Popup("버팀", UITheme.BoneDim, BattleUnitView.PopupKind.Label);
                Tween.Forget(target.AnimateHp(e.HpAfter, 0.35f));
                if (allyHit) PulseVignette(big ? allyHitVignette.y : allyHitVignette.x, UITheme.Alert);
                else if (big) PulseVignette(bigHitVignette, UITheme.Bone);
            }
            if (scanPanel != null) scanPanel.Refresh();

            if (big)
            {
                Shake(e.Critical ? 1.6f : 1f, e.Critical ? 0.4f : 0.3f);
                if (e.Critical) Flash(new Color(1f, 1f, 1f, criticalFlash));
                // 경직: 맞는 순간 잠깐 멈춘 듯이
                await Awaitable.WaitForSecondsAsync(0.08f, destroyCancellationToken);
            }
            await Wait(0.45f);
        }

        // ================================================================ 결과

        Unit lastActor;

        void Bark(Unit unit, string situation, Unit about = null)
        {
            if (barks != null && unit != null) barks.Say(unit, situation, about);
        }

        /// <summary>살아 있는 아군 중 하나 (전투 대사용)</summary>
        Unit RandomAlly()
        {
            var alive = core.State.Allies.Where(a => !a.IsDown).ToList();
            return alive.Count > 0 ? alive[UnityEngine.Random.Range(0, alive.Count)] : null;
        }

        /// <summary>아군이 쓰러진 뒤 조금 있다가 남은 아군이 한마디 한다.</summary>
        async Awaitable BarkLater(float delay, Unit fallen)
        {
            await UIAnim.Run(delay, _ => { }, destroyCancellationToken);
            if (this != null) Bark(RandomAlly(), BattleBarks.AllyDeath, fallen);
        }

        async Awaitable ShowResult()
        {
            if (backFigure != null) backFigure.Hide();
            if (core.State.Allies.Any(a => !a.IsDown) && core.State.Enemies.All(u => u.IsDown)) Bark(RandomAlly(), BattleBarks.Win);
            SetLock(true, "전투 종료");
            currentActor = null;
            bool win = core.Winner == Side.Ally;
            var rule = encounter.loseRule;
            await Wait(0.6f);

            // 머리글은 상대 이름 (ENGAGE 배너와 같은 줄)
            resultEyebrow.text = string.Join("  ·  ", core.State.Enemies.Select(u => u.Name));
            resultTitle.text = win ? "제압 완료" : "전멸";
            resultTitle.color = win ? UITheme.PaperInk : UITheme.Rust;
            int downAllies = core.State.Allies.Count(a => a.IsDown);
            resultSub.text = win
                ? (downAllies == 0 ? "아군 전원 생존" : $"아군 {downAllies}명 쓰러짐")
                : rule == LoseRule.GameOver ? "패배  —  게임 오버" : "패배";
            resultStats[0].text = $"{core.State.Round:00}";
            resultStats[1].text = $"{damageDealt}";
            // 엔딩 조건(최종보스전 남은 체력)에 쓰도록 남은 체력 비율을 Yarn 변수에 남긴다
            float hpLeft = core.State.Allies.Sum(a => Mathf.Max(0, a.Hp)), hpMax = Mathf.Max(1, core.State.Allies.Sum(a => a.MaxHp));
            GameVariables.Storage.SetValue("$last_battle_hp_percent", Mathf.Round(hpLeft / hpMax * 100f));
            resultStats[2].text = $"{core.State.Allies.Sum(a => Mathf.Max(0, a.Hp))} / {core.State.Allies.Sum(a => a.MaxHp)}";
            resultButton.GetComponentInChildren<TMP_Text>().text = win ? "계속" : rule switch
            {
                LoseRule.GameOver => "타이틀로",
                LoseRule.Retry => "다시 도전",
                _ => "계속",
            };
            Sfx(win ? sfxWin : sfxLose, 0.9f);
            if (win) Flash(new Color(0.48f, 0.36f, 1f, 0.3f));
            resultPanel.Show();
            Tween.Forget(UIFx.Scramble(resultTitle, resultTitle.text, 0.5f, destroyCancellationToken));
            var glitch = resultTitle.GetComponent<UIGlitch>();
            if (glitch != null) glitch.Play(0.35f);
            Shake(1f, 0.26f);
            resultPressed = false;
            while (!resultPressed) await Awaitable.NextFrameAsync(destroyCancellationToken);
            resultPanel.Hide();

            if (win) EpisodeFlow.EndBattle(encounter.winNode);
            else if (rule == LoseRule.GameOver) EpisodeFlow.GoTitle();
            else if (rule == LoseRule.Retry) await RunBattle();
            else EpisodeFlow.EndBattle(encounter.loseNode);
        }

        // ================================================================ 화면 부품

        /// <summary>행동 순서 줄. Round 방식은 살아 있는 유닛을 속도순으로, Timeline은 앞으로 올 차례 orderPreview칸 (같은 유닛이 여러 번 나올 수 있다).</summary>
        void RefreshOrder(Unit now)
        {
            if (core == null) return;
            int count = core.Rules.Mode == TurnMode.Timeline ? orderPreview : core.State.All.Count(u => !u.IsDown);
            var order = core.UpcomingOrder(count);
            while (chips.Count < order.Count)
            {
                var c = Instantiate(orderChipTemplate, orderRoot);
                chips.Add(c);
            }
            for (int i = 0; i < chips.Count; i++)
            {
                bool used = i < order.Count;
                chips[i].gameObject.SetActive(used);
                if (used) chips[i].Set(order[i].Name, order[i].Side == Side.Ally, order[i] == now, i == 0);
            }
        }

        /// <summary>명령 창이 아래에서 올라온다 (전투 시작).</summary>
        void SlideCommand()
        {
            Tween.Forget(UIAnim.Run(0.55f, t =>
            {
                commandZone.anchoredPosition = commandBase + new Vector2(0f, -320f * (1f - UIAnim.EaseOut(t)));
            }, destroyCancellationToken, 0.2f));
        }

        /// <summary>명령 잠금: 적과 아군이 행동하는 동안 명령 창을 덮고 깜빡이는 문구를 보인다.</summary>
        void SetLock(bool locked, string text)
        {
            var label = commandLock.GetComponentInChildren<TMP_Text>(true);
            if (locked && label != null) label.text = text;
            commandLock.blocksRaycasts = locked;
            var token = UIAnim.Restart(ref lockCts, destroyCancellationToken);
            float from = commandLock.alpha;
            Tween.Forget(UIAnim.Run(0.2f, t => commandLock.alpha = Mathf.Lerp(from, locked ? 1f : 0f, t), token));
        }

        /// <summary>기록 줄의 태그 (안쪽 이름 → 화면에 보이는 짧은 한국어)</summary>
        static string TagLabel(string tag) => tag switch
        {
            "ENGAGE" => "교전",
            "COMMAND" => "명령",
            "TARGET" => "대상",
            "SKILL" => "스킬",
            "MISS" => "빗나감",
            "HIT" => "명중",
            "WEAK" => "약점",
            "CRITICAL" => "치명타",
            "HEAL" => "회복",
            "BUFF" => "강화",
            "DEBUFF" => "약화",
            "STATUS" => "상태",
            "SKIP" => "넘어감",
            "DOWN" => "쓰러짐",
            "SHIELD" => "보호막",
            "EVADE" => "회피",
            "TAUNT" => "도발",
            "REVIVE" => "부활",
            "TURN" => "순서",
            "EXTRA" => "추가 행동",
            "END" => "종료",
            "ERROR" => "오류",
            _ => "정보",
        };

        void SetLog(string tag, string text, Unit who = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            logTag.text = TagLabel(tag);
            logTag.color = tag == "CRITICAL" || tag == "DOWN" || tag == "DEBUFF" ? UITheme.Rust : UITheme.BoneDim;
            logLine.text = text;
            if (tag == "COMMAND" || tag == "TARGET") return; // 안내 문구는 기록에 남기지 않는다
            var color = who == null ? UITheme.BoneDim : who.Side == Side.Ally ? UITheme.Bone : UITheme.EnemyName;
            BattleLog.Add(who?.Name, $"<color={UITheme.ToHex(UITheme.TextDim)}>[{TagLabel(tag)}]</color>  {text}", color, who == null ? "" : who.Side == Side.Ally ? "아군" : "적");
        }

        /// <summary>화면 흔들림: 계단식으로 튀는 글리치 느낌. 세기 1 = 약 12px. 설정에서 끌 수 있다.</summary>
        void Shake(float strength, float time)
        {
            if (!GameSettings.ScreenShake) return;
            var token = UIAnim.Restart(ref shakeCts, destroyCancellationToken);
            float amp = 12f * strength;
            Tween.Forget(UIAnim.Run(time, t =>
            {
                if (t >= 1f)
                {
                    shakeRoot.anchoredPosition = Vector2.zero;
                    shakeRoot.localScale = Vector3.one;
                    return;
                }
                // 1/30초마다만 위치를 바꿔서 덜컥거리게
                float step = Mathf.Floor(t * time * 30f);
                var rnd = new System.Random((int)step * 7919 + 17);
                float decay = 1f - t;
                shakeRoot.anchoredPosition = new Vector2((float)(rnd.NextDouble() * 2 - 1), (float)(rnd.NextDouble() * 2 - 1) * 0.6f) * amp * decay;
                shakeRoot.localScale = Vector3.one * (1f + 0.018f * strength * decay); // 살짝 다가오는 느낌
            }, token));
        }

        /// <summary>화면 가장자리 번쩍임: 아군이 맞으면 분홍, 적에게 세게 들어가면 보라.</summary>
        void PulseVignette(float strength, Color color)
        {
            var token = UIAnim.Restart(ref vignetteCts, destroyCancellationToken);
            Tween.Forget(UIAnim.Run(0.52f, t => hitVignette.color = color.WithAlpha(strength * (1f - UIAnim.EaseOut(t))), token));
        }

        void Flash(Color c)
        {
            Tween.Forget(UIAnim.Run(0.3f, t => flash.color = new Color(c.r, c.g, c.b, c.a * (1f - t)), destroyCancellationToken));
        }

        static void Sfx(string name, float volume = 1f) => AudioManager.Instance.PlaySfx(name, volume);

        Awaitable Wait(float seconds) => Awaitable.WaitForSecondsAsync(seconds, destroyCancellationToken);
    }
}
