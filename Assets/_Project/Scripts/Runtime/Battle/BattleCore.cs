using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectVita.Battle
{
    /// <summary>한국어 조사: 이름 끝 글자에 받침이 있으면 앞의 것, 없으면 뒤의 것 ("티아나" + 이/가 → "티아나가").</summary>
    public static class Josa
    {
        public static string Of(string word, string withBatchim, string without)
        {
            if (string.IsNullOrEmpty(word)) return without;
            char c = word[word.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return without; // 한글이 아니면 받침 없음으로 본다
            return (c - 0xAC00) % 28 != 0 ? withBatchim : without;
        }

        public static string IGa(string w) => w + Of(w, "이", "가");
        public static string EunNeun(string w) => w + Of(w, "은", "는");
        public static string Ui(string w) => w + "의";
    }

    // ================================================================ 상태

    public sealed class StatusInstance
    {
        public StatusDef Def;
        public int TurnsLeft;
        public int Stacks = 1;
    }

    public sealed class Unit
    {
        public readonly UnitDef Def;
        public readonly Side Side;
        public readonly int Slot;
        public readonly int Uid;
        public readonly BattleRules Rules;

        public readonly Dictionary<string, int> Stages = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> Gauges = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> GaugeMax = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly List<StatusInstance> Statuses = new List<StatusInstance>();
        public readonly List<SkillDef> Skills = new List<SkillDef>();

        public int MaxHp;
        public int Hp;
        public bool SkipThisTurn;
        /// <summary>보호막: 피해를 체력보다 먼저 받는다 (Shield 효과)</summary>
        public int Shield;
        /// <summary>남은 회피 횟수: 상대의 공격 스킬을 이 횟수만큼 통째로 피한다 (Evade 효과)</summary>
        public int EvadeCharges;
        /// <summary>도발이 남은 턴: 0보다 크면 상대의 단일 공격이 이 유닛만 노린다 (Taunt 효과)</summary>
        public int TauntTurns;
        /// <summary>행동 순서 줄 방식(Timeline)에서 다음에 행동하는 시각. 작을수록 먼저</summary>
        public double NextAct;
        /// <summary>행동 순서 줄 방식에서 이번 라운드에 행동했는지</summary>
        public bool ActedThisRound;
        /// <summary>자기 차례에 받은 순서 이동 (차례가 끝나고 다음 시각을 정한 뒤 적용한다)</summary>
        public int PendingShift;
        public bool IsDown => Hp <= 0;
        public string Name => Def.displayName;
        public float HpRatio => MaxHp <= 0 ? 0f : (float)Hp / MaxHp;

        public Unit(UnitDef def, Side side, int slot, int uid, BattleRules rules, BattleDatabase data)
        {
            Def = def;
            Side = side;
            Slot = slot;
            Uid = uid;
            Rules = rules;
            MaxHp = Math.Max(1, def.Stat(rules.HpStat, 1));
            Hp = MaxHp;
            foreach (var id in def.skills)
            {
                var s = data.Skill(id);
                if (s != null) Skills.Add(s);
            }
            // 게이지 = 스킬 비용 종류. 처음 값과 최대값은 같은 이름의 스탯 (예: sp 스탯 → sp 게이지)
            foreach (var s in Skills)
            {
                if (string.IsNullOrEmpty(s.costKind) || Gauges.ContainsKey(s.costKind) || s.costKind == rules.HpStat) continue;
                int v = def.Stat(s.costKind, 0);
                Gauges[s.costKind] = v;
                GaugeMax[s.costKind] = v;
            }
        }

        /// <summary>현재 스탯. 단계(ModifyStat)를 포켓몬식 배율로 반영한다: +1 = x1.5, -1 = x0.67</summary>
        public int Stat(string id)
        {
            int baseValue = Def.Stat(id, 0);
            Stages.TryGetValue(id, out int stage);
            float mul = stage >= 0 ? (2f + stage) / 2f : 2f / (2f - stage);
            return Math.Max(1, (int)(baseValue * mul));
        }

        public bool HasStatus(string id) => Statuses.Any(s => string.Equals(s.Def.id, id, StringComparison.OrdinalIgnoreCase));

        public override string ToString() => $"{Name}({Side} {Slot})";
    }

    public sealed class BattleState
    {
        public readonly List<Unit> Allies = new List<Unit>();
        public readonly List<Unit> Enemies = new List<Unit>();
        public int Round;

        public IEnumerable<Unit> All => Allies.Concat(Enemies);
        public List<Unit> Team(Side side) => side == Side.Ally ? Allies : Enemies;
        public List<Unit> Living(Side side) => Team(side).Where(u => !u.IsDown).ToList();
        public List<Unit> Opponents(Unit u) => Living(u.Side == Side.Ally ? Side.Enemy : Side.Ally);
        public List<Unit> Friends(Unit u) => Living(u.Side);
    }

    public sealed class BattleAction
    {
        public Unit Actor;
        public SkillDef Skill;
        public List<Unit> Targets = new List<Unit>();
    }

    // ================================================================ 이벤트 (화면이 재생한다)

    public enum BattleEventKind
    {
        BattleStarted, RoundStarted, TurnStarted, SkillUsed, Missed, Damaged, Healed,
        StatusApplied, StatusExpired, StatChanged, GaugeChanged, ActionSkipped, NotEnoughCost, UnitDown, BattleEnded,
        ShieldGained, EvadeReady, Evaded, Taunted, Revived, TurnShifted,
    }

    public sealed class BattleEvent
    {
        public BattleEventKind Kind;
        public Unit Actor;
        public Unit Target;
        public SkillDef Skill;
        public StatusDef Status;
        public int Amount;
        public int HpAfter;
        /// <summary>Damaged: 보호막이 막은 양</summary>
        public int Absorbed;
        public float TypeMultiplier = 1f;
        public bool Critical;
        public Side Winner;
        public string Text;

        public override string ToString() => Text ?? Kind.ToString();
    }

    // ================================================================ 교체 가능한 규칙

    /// <summary>행동 순서. 기본값: 속도순 (포켓몬식)</summary>
    public interface ITurnOrderRule
    {
        List<BattleAction> Order(BattleState state, List<BattleAction> actions, Random rng);
    }

    /// <summary>데미지 공식. 기본값: 포켓몬식</summary>
    public interface IDamageFormula
    {
        int Compute(Unit attacker, Unit defender, SkillDef skill, int power, BattleDatabase data, Random rng, out bool critical, out float typeMultiplier);
    }

    /// <summary>승패 판정. 기본값: 한쪽 전멸. null이면 계속</summary>
    public interface IWinCondition
    {
        Side? Winner(BattleState state);
    }

    /// <summary>행동 해결. 기본값: 순서대로 하나씩. (림버스식 합 같은 규칙이 오면 이 자리를 교체)</summary>
    public interface IActionResolver
    {
        void Resolve(BattleCore core, List<BattleAction> orderedActions);
    }

    /// <summary>행동 고르기 (적 AI, 자동 전투, 시뮬레이터의 아군)</summary>
    public interface IUnitAI
    {
        BattleAction Choose(BattleCore core, Unit unit, Random rng);
    }

    /// <summary>
    /// 차례 방식. Round = 라운드마다 모두 한 번씩, 속도순 (지금 기본값). Timeline = 행동 순서 줄이 계속 돌아가고
    /// 빠른 유닛이 더 자주 행동한다. TurnShift(턴 당기기/미루기)는 Timeline에서 제대로 의미가 있다.
    /// </summary>
    public enum TurnMode { Round, Timeline }

    public sealed class BattleRules
    {
        public TurnMode Mode = TurnMode.Round;
        /// <summary>Timeline: 한 번 행동한 뒤 다음 행동까지의 거리 = TimelineBase / 속도</summary>
        public double TimelineBase = 10000;
        // TODO(규칙 대기): 스탯 이름, 출전 인원, 턴 제한은 비디님의 양식이 오면 맞춘다.
        public string HpStat = "hp";
        public string AttackStat = "atk";
        public string DefenseStat = "def";
        public string SpeedStat = "spd";
        public int PartySize = 3;
        public int MaxRounds = 99;

        public ITurnOrderRule TurnOrder = new SpeedOrder();
        public IDamageFormula Damage = new PokemonLikeDamage();
        public IWinCondition Win = new WipeOut();
        public IActionResolver Resolver = new SequentialResolver();
        public IUnitAI EnemyAI = new WeightedRandomAI();
        public IUnitAI AllyAI = new WeightedRandomAI();

        public static BattleRules Default() => new BattleRules();
    }

    // ================================================================ 전투 본체

    /// <summary>
    /// 규칙에 묶이지 않는 턴제 전투 (문서 02). MonoBehaviour가 아닌 순수 C#이고, 결과를 BattleEvent 목록으로만 내보낸다.
    /// 쓰는 법: Start() → (아군 행동을 모아서) RunRound(actions) → TakeEvents()를 화면이 재생 → IsOver까지 반복.
    /// 난수는 System.Random(seed) 하나만 쓴다 (시뮬레이터, 버그 재현용).
    /// </summary>
    public sealed class BattleCore
    {
        public readonly BattleState State = new BattleState();
        public readonly BattleRules Rules;
        public readonly BattleDatabase Data;
        public readonly Random Rng;

        public bool IsOver { get; private set; }
        public Side Winner { get; private set; }

        readonly List<BattleEvent> events = new List<BattleEvent>();
        int nextUid;

        public BattleCore(BattleDatabase data, IEnumerable<UnitDef> allies, IEnumerable<UnitDef> enemies, BattleRules rules, int seed)
        {
            Data = data;
            Rules = rules ?? BattleRules.Default();
            Rng = new Random(seed);
            int i = 0;
            foreach (var d in allies) State.Allies.Add(new Unit(d, Side.Ally, i++, nextUid++, Rules, data));
            i = 0;
            foreach (var d in enemies) State.Enemies.Add(new Unit(d, Side.Enemy, i++, nextUid++, Rules, data));
        }

        /// <summary>조우 데이터로 만든다. 아군이 비어 있으면 Side=Ally 유닛 앞에서부터 PartySize명.</summary>
        public static BattleCore FromEncounter(BattleDatabase data, EncounterDef enc, BattleRules rules, int seed, out string error)
        {
            error = null;
            rules ??= BattleRules.Default();
            var allyIds = enc.allies.Count > 0 ? enc.allies : data.units.Where(u => u.side == Side.Ally).Take(rules.PartySize).Select(u => u.id).ToList();
            var allies = new List<UnitDef>();
            var enemies = new List<UnitDef>();
            foreach (var id in allyIds)
            {
                var u = data.Unit(id);
                if (u == null) error = $"유닛 '{id}'가 Battle_Unit.csv에 없다";
                else allies.Add(u);
            }
            foreach (var id in enc.enemies)
            {
                var u = data.Unit(id);
                if (u == null) error = $"유닛 '{id}'가 Battle_Unit.csv에 없다";
                else enemies.Add(u);
            }
            if (allies.Count == 0 || enemies.Count == 0) error ??= "아군이나 적이 한 명도 없다";
            return new BattleCore(data, allies, enemies, rules, seed);
        }

        public void Start()
        {
            if (Rules.Mode == TurnMode.Timeline)
                foreach (var u in State.All) u.NextAct = Distance(u) * (0.95 + Rng.NextDouble() * 0.1); // 같은 속도끼리 순서가 고정되지 않게 조금 흔든다
            Emit(new BattleEvent { Kind = BattleEventKind.BattleStarted, Text = "전투 시작" });
            BeginRound();
        }

        public List<BattleEvent> TakeEvents()
        {
            var copy = new List<BattleEvent>(events);
            events.Clear();
            return copy;
        }

        /// <summary>이번 라운드에 플레이어가 명령을 내려야 하는 아군</summary>
        public List<Unit> AlliesNeedingCommand => State.Living(Side.Ally);

        public bool CanUse(Unit u, SkillDef s)
        {
            if (string.IsNullOrEmpty(s.costKind) || s.costValue <= 0) return true;
            if (string.Equals(s.costKind, Rules.HpStat, StringComparison.OrdinalIgnoreCase)) return u.Hp > s.costValue;
            return u.Gauges.TryGetValue(s.costKind, out int v) && v >= s.costValue;
        }

        public bool NeedsTargetChoice(SkillDef s) => s.target == TargetRule.SingleEnemy || s.target == TargetRule.SingleAlly || s.target == TargetRule.SingleDownAlly;

        public List<Unit> ValidTargets(Unit actor, SkillDef s)
        {
            switch (s.target)
            {
                case TargetRule.SingleEnemy:
                {
                    // 도발한 상대가 있으면 단일 공격은 그쪽만 노린다
                    var opponents = State.Opponents(actor);
                    var taunting = opponents.Where(u => u.TauntTurns > 0).ToList();
                    return taunting.Count > 0 ? taunting : opponents;
                }
                case TargetRule.AllEnemies: return State.Opponents(actor);
                case TargetRule.SingleAlly:
                case TargetRule.AllAllies: return State.Friends(actor);
                case TargetRule.SingleDownAlly: return State.Team(actor.Side).Where(u => u.IsDown).ToList();
                default: return new List<Unit> { actor };
            }
        }

        /// <summary>지금 고를 수 있는 스킬인지: 비용이 되고, 대상을 골라야 하면 고를 대상이 있다 (예: 쓰러진 아군이 없으면 부활 스킬은 못 고른다).</summary>
        public bool CanChoose(Unit u, SkillDef s) => CanUse(u, s) && (!NeedsTargetChoice(s) || ValidTargets(u, s).Count > 0);

        /// <summary>대상이 정해지지 않은 행동의 대상을 채운다 (전체 공격, 자신 등).</summary>
        public void FillTargets(BattleAction a)
        {
            if (a.Targets.Count > 0) return;
            var valid = ValidTargets(a.Actor, a.Skill);
            if (NeedsTargetChoice(a.Skill)) { if (valid.Count > 0) a.Targets.Add(valid[Rng.Next(valid.Count)]); }
            else a.Targets.AddRange(valid);
        }

        /// <summary>한 라운드를 진행한다. allyActions는 살아 있는 아군의 행동 (비면 아군 AI가 고른다).</summary>
        public void RunRound(List<BattleAction> allyActions)
        {
            if (IsOver) return;
            if (Rules.Mode == TurnMode.Timeline)
            {
                // 시뮬레이터, 자동 전투용: 라운드가 바뀔 때까지 차례를 돌린다 (아군 행동은 목록에서 찾고, 없으면 AI)
                int round = State.Round, guard = 0;
                var pending = allyActions != null ? new List<BattleAction>(allyActions) : new List<BattleAction>();
                while (!IsOver && State.Round == round && guard++ < 200)
                {
                    var next = NextActor;
                    var given = pending.Find(x => x.Actor == next);
                    if (given != null) pending.Remove(given); // 넘겨받은 행동은 한 번만 쓴다. 같은 유닛이 또 차례를 받으면 AI가 고른다
                    RunTurn(given);
                }
                return;
            }
            var actions = new List<BattleAction>();
            foreach (var ally in State.Living(Side.Ally))
            {
                var a = allyActions?.Find(x => x.Actor == ally) ?? Rules.AllyAI.Choose(this, ally, Rng);
                if (a != null) actions.Add(a);
            }
            foreach (var enemy in State.Living(Side.Enemy))
            {
                var a = Rules.EnemyAI.Choose(this, enemy, Rng);
                if (a != null) actions.Add(a);
            }
            foreach (var a in actions) FillTargets(a);

            Rules.Resolver.Resolve(this, Rules.TurnOrder.Order(State, actions, Rng));

            if (!IsOver && State.Round >= Rules.MaxRounds) End(Side.Enemy, $"{Rules.MaxRounds}라운드가 지나 패배");
            if (!IsOver) BeginRound();
        }

        // ------------------------------------------------------------ 행동 순서 줄 (TurnMode.Timeline)

        /// <summary>Round 방식에서 이번 라운드에 아직 행동하지 않은 행동들 (앞이 먼저)</summary>
        public readonly List<BattleAction> RoundQueue = new List<BattleAction>();

        /// <summary>Timeline: 지금 시각 (마지막으로 행동한 유닛의 시각)</summary>
        public double Now { get; private set; }

        double Distance(Unit u) => Rules.TimelineBase / Math.Max(1, u.Stat(Rules.SpeedStat));

        /// <summary>Timeline: 다음에 행동할 유닛. Round 방식이면 null</summary>
        public Unit NextActor => Rules.Mode != TurnMode.Timeline ? null
            : State.All.Where(u => !u.IsDown).OrderBy(u => u.NextAct).ThenBy(u => u.Uid).FirstOrDefault();

        /// <summary>Timeline: 차례 하나를 진행한다. 다음 유닛이 아군이면 allyAction을 쓰고(없으면 아군 AI), 적이면 적 AI가 고른다.</summary>
        public void RunTurn(BattleAction allyAction)
        {
            if (IsOver) return;
            var actor = NextActor;
            if (actor == null) { CheckEnd(); return; }
            Now = actor.NextAct;
            var action = actor.Side == Side.Ally
                ? (allyAction != null && allyAction.Actor == actor ? allyAction : Rules.AllyAI.Choose(this, actor, Rng))
                : Rules.EnemyAI.Choose(this, actor, Rng);
            if (action != null)
            {
                FillTargets(action);
                ExecuteAction(action);
            }
            else
            {
                Emit(new BattleEvent { Kind = BattleEventKind.TurnStarted, Actor = actor, Text = $"{actor.Name}의 차례" });
                Emit(new BattleEvent { Kind = BattleEventKind.ActionSkipped, Actor = actor, Text = $"{Josa.EunNeun(actor.Name)} 할 수 있는 게 없다" });
                TickStatuses(actor);
            }
            // 다음 시각을 정하고, 자기 차례에 받은 순서 이동을 적용한다
            actor.NextAct = Now + Distance(actor);
            actor.ActedThisRound = true;
            if (actor.PendingShift != 0)
            {
                int shift = actor.PendingShift;
                actor.PendingShift = 0;
                MoveInTimeline(actor, shift);
            }
            if (IsOver) return;
            if (State.All.Where(u => !u.IsDown).All(u => u.ActedThisRound))
            {
                foreach (var u in State.All) u.ActedThisRound = false;
                if (State.Round >= Rules.MaxRounds) { End(Side.Enemy, $"{Rules.MaxRounds}라운드가 지나 패배"); return; }
                BeginRound();
            }
        }

        /// <summary>앞으로 행동할 순서. Timeline이면 같은 유닛이 여러 번 나올 수 있다. Round면 속도순.</summary>
        public List<Unit> UpcomingOrder(int count)
        {
            var living = State.All.Where(u => !u.IsDown).ToList();
            if (Rules.Mode != TurnMode.Timeline)
                return living.OrderByDescending(u => u.Stat(Rules.SpeedStat)).Take(count).ToList();
            var next = living.ToDictionary(u => u, u => u.NextAct);
            var result = new List<Unit>();
            for (int i = 0; i < count && next.Count > 0; i++)
            {
                var u = next.OrderBy(p => p.Value).ThenBy(p => p.Key.Uid).First().Key;
                result.Add(u);
                next[u] += Distance(u);
            }
            return result;
        }

        /// <summary>TurnShift(n): n칸 앞당긴다 (음수면 뒤로 미룬다). 자기 차례 중이면 차례가 끝난 뒤에 적용한다.</summary>
        void ShiftTurn(Unit target, int places)
        {
            if (places == 0) return;
            if (Rules.Mode == TurnMode.Timeline)
            {
                if (target.NextAct <= Now + 1e-6) target.PendingShift += places; // 지금 행동 중인 유닛
                else MoveInTimeline(target, places);
            }
            else
            {
                // Round: 이번 라운드에 아직 행동하지 않았으면 남은 순서 안에서 옮긴다
                int index = RoundQueue.FindIndex(x => x.Actor == target);
                if (index < 0)
                {
                    Emit(new BattleEvent { Kind = BattleEventKind.TurnShifted, Target = target, Amount = 0, Text = $"{target.Name}: 이번 라운드에는 이미 행동했다" });
                    return;
                }
                var item = RoundQueue[index];
                RoundQueue.RemoveAt(index);
                RoundQueue.Insert(Math.Clamp(index - places, 0, RoundQueue.Count), item);
            }
            string dir = places > 0 ? $"{places}칸 앞으로" : $"{-places}칸 뒤로";
            Emit(new BattleEvent { Kind = BattleEventKind.TurnShifted, Target = target, Amount = places, Text = $"{target.Name}의 차례 {dir}" });
        }

        /// <summary>Timeline: 다른 유닛들 사이에서 places칸 옮긴다 (앞뒤 유닛의 시각 사이로).</summary>
        void MoveInTimeline(Unit target, int places)
        {
            var others = State.All.Where(u => !u.IsDown && u != target).OrderBy(u => u.NextAct).ToList();
            if (others.Count == 0) return;
            int index = others.Count(u => u.NextAct < target.NextAct); // 지금 자리 (앞에 있는 유닛 수)
            int to = Math.Clamp(index - places, 0, others.Count);
            double before = to == 0 ? Now : others[to - 1].NextAct;
            double after = to >= others.Count ? others[others.Count - 1].NextAct + Distance(target) : others[to].NextAct;
            target.NextAct = Math.Max(Now + 1e-3, (before + after) / 2);
        }

        static bool IsAttack(SkillDef s) => s != null && s.effects.Any(e => e.name.IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0);

        void BeginRound()
        {
            State.Round++;
            Emit(new BattleEvent { Kind = BattleEventKind.RoundStarted, Amount = State.Round, Text = $"라운드 {State.Round}" });
        }

        /// <summary>행동 하나를 처리한다. IActionResolver가 부른다.</summary>
        public void ExecuteAction(BattleAction a)
        {
            var actor = a.Actor;
            if (IsOver || actor.IsDown) return;

            Emit(new BattleEvent { Kind = BattleEventKind.TurnStarted, Actor = actor, Text = $"{actor.Name}의 차례" });
            TriggerStatuses(actor, StatusTrigger.OnTurnStart, null);
            if (CheckEnd() || actor.IsDown) return;

            actor.SkipThisTurn = false;
            TriggerStatuses(actor, StatusTrigger.OnAct, null);
            if (CheckEnd() || actor.IsDown) return;

            if (actor.SkipThisTurn)
            {
                Emit(new BattleEvent { Kind = BattleEventKind.ActionSkipped, Actor = actor, Text = $"{Josa.EunNeun(actor.Name)} 움직일 수 없다" });
            }
            else if (!CanUse(actor, a.Skill))
            {
                Emit(new BattleEvent { Kind = BattleEventKind.NotEnoughCost, Actor = actor, Skill = a.Skill, Text = $"{actor.Name}: {Josa.IGa(a.Skill.costKind)} 부족하다" });
            }
            else
            {
                PayCost(actor, a.Skill);
                Emit(new BattleEvent { Kind = BattleEventKind.SkillUsed, Actor = actor, Skill = a.Skill, Text = $"{actor.Name}의 {a.Skill.displayName}" });
                foreach (var target in Retarget(a))
                {
                    if (IsOver) break;
                    if (a.Skill.accuracy < 100 && Rng.Next(100) >= a.Skill.accuracy)
                    {
                        Emit(new BattleEvent { Kind = BattleEventKind.Missed, Actor = actor, Target = target, Skill = a.Skill, Text = $"{target.Name}에게 빗나갔다" });
                        continue;
                    }
                    if (target.Side != actor.Side && target.EvadeCharges > 0 && IsAttack(a.Skill))
                    {
                        target.EvadeCharges--;
                        Emit(new BattleEvent { Kind = BattleEventKind.Evaded, Actor = actor, Target = target, Skill = a.Skill, Amount = target.EvadeCharges, Text = $"{Josa.IGa(target.Name)} 피했다" });
                        continue;
                    }
                    foreach (var e in a.Skill.effects) ApplyEffect(e, actor, target, a.Skill, null, 1);
                    if (CheckEnd()) return;
                }
            }

            if (!actor.IsDown) TriggerStatuses(actor, StatusTrigger.OnTurnEnd, null);
            TickStatuses(actor);
            CheckEnd();
        }

        /// <summary>단일 대상이 이미 쓰러졌으면 같은 편의 다른 대상으로 바꾼다.</summary>
        List<Unit> Retarget(BattleAction a)
        {
            // 고른 뒤에 상황이 바뀌었을 수 있다 (대상이 쓰러짐, 상대가 도발함, 부활할 아군이 이미 일어남)
            var valid = ValidTargets(a.Actor, a.Skill);
            var result = a.Targets.Where(t => valid.Contains(t)).ToList();
            if (result.Count == 0 && NeedsTargetChoice(a.Skill) && valid.Count > 0) result.Add(valid[Rng.Next(valid.Count)]);
            return result;
        }

        void PayCost(Unit u, SkillDef s)
        {
            if (string.IsNullOrEmpty(s.costKind) || s.costValue <= 0) return;
            if (string.Equals(s.costKind, Rules.HpStat, StringComparison.OrdinalIgnoreCase))
            {
                u.Hp = Math.Max(1, u.Hp - s.costValue);
                return;
            }
            ChangeGauge(u, s.costKind, -s.costValue);
        }

        // ------------------------------------------------------------ 효과

        /// <summary>
        /// 효과 하나를 적용한다. 이름 앞에 self: 를 붙이면 사용자(상태이상이면 그 주인)에게, other: 를 붙이면
        /// 상대(OnHit 상태이상의 공격자)에게 적용한다.
        /// </summary>
        public void ApplyEffect(EffectSpec e, Unit source, Unit target, SkillDef skill, StatusDef fromStatus, int stacks)
        {
            string name = e.name;
            if (name.StartsWith("self:", StringComparison.OrdinalIgnoreCase)) { target = source; name = name.Substring(5); }
            else if (name.StartsWith("other:", StringComparison.OrdinalIgnoreCase)) { name = name.Substring(6); }
            if (target == null || (target.IsDown && !name.Equals("revive", StringComparison.OrdinalIgnoreCase))) return;

            switch (name.ToLowerInvariant())
            {
                case "damage":
                {
                    int power = e.Arg(0, "power") == "power" ? skill?.power ?? 0 : e.IntArg(0, 0);
                    int dmg = Rules.Damage.Compute(source, target, skill, power, Data, Rng, out bool crit, out float typeMul);
                    DealDamage(source, target, dmg * stacks, skill, crit, typeMul);
                    break;
                }
                case "fixeddamage":
                    DealDamage(source, target, e.IntArg(0, 0) * stacks, skill, false, 1f);
                    break;
                case "percentdamage":
                    DealDamage(source, target, Math.Max(1, target.MaxHp * e.IntArg(0, 0) / 100) * stacks, skill, false, 1f);
                    break;
                case "heal":
                {
                    int pct = e.Arg(0, "power") == "power" ? skill?.power ?? 0 : e.IntArg(0, 0);
                    Heal(target, Math.Max(1, target.MaxHp * pct / 100) * stacks);
                    break;
                }
                case "applystatus":
                {
                    var def = Data.Status(e.Arg(0));
                    if (def == null) break;
                    int chance = e.IntArg(2, 100);
                    if (chance < 100 && Rng.Next(100) >= chance) break;
                    AddStatus(target, def, e.IntArg(1, def.duration));
                    break;
                }
                case "removestatus":
                {
                    int removed = target.Statuses.RemoveAll(s => string.Equals(s.Def.id, e.Arg(0), StringComparison.OrdinalIgnoreCase));
                    if (removed > 0) Emit(new BattleEvent { Kind = BattleEventKind.StatusExpired, Target = target, Status = Data.Status(e.Arg(0)), Text = $"{target.Name}의 {Josa.IGa(e.Arg(0))} 풀렸다" });
                    break;
                }
                case "modifystat":
                {
                    string stat = e.Arg(0);
                    target.Stages.TryGetValue(stat, out int stage);
                    int next = Math.Clamp(stage + e.IntArg(1, 0), -6, 6);
                    target.Stages[stat] = next;
                    Emit(new BattleEvent { Kind = BattleEventKind.StatChanged, Target = target, Amount = next - stage, Text = $"{target.Name}의 {stat} {(next >= stage ? "상승" : "하락")}" });
                    break;
                }
                case "changegauge":
                    ChangeGauge(target, e.Arg(0), e.IntArg(1, 0));
                    break;
                case "skipturn":
                    target.SkipThisTurn = true;
                    break;
                case "shield":
                {
                    // Shield(n%) = 대상 최대 체력의 n%. Shield(n) 처럼 %가 없으면 고정값
                    int amount = e.Arg(0).EndsWith("%") ? Math.Max(1, target.MaxHp * e.IntArg(0, 0) / 100) : e.IntArg(0, 0);
                    amount *= stacks;
                    if (amount <= 0) break;
                    target.Shield += amount;
                    Emit(new BattleEvent { Kind = BattleEventKind.ShieldGained, Actor = source, Target = target, Amount = amount, HpAfter = target.Shield, Text = $"{target.Name} 보호막 +{amount}" });
                    break;
                }
                case "taunt":
                {
                    int turns = Math.Max(1, e.IntArg(0, 2));
                    target.TauntTurns = Math.Max(target.TauntTurns, turns);
                    Emit(new BattleEvent { Kind = BattleEventKind.Taunted, Actor = source, Target = target, Amount = turns, Text = $"{Josa.IGa(target.Name)} 적의 시선을 끈다 ({turns}턴)" });
                    break;
                }
                case "evade":
                {
                    int count = Math.Max(1, e.IntArg(0, 1));
                    target.EvadeCharges += count;
                    Emit(new BattleEvent { Kind = BattleEventKind.EvadeReady, Actor = source, Target = target, Amount = target.EvadeCharges, Text = $"{target.Name} 회피 준비 ({target.EvadeCharges}회)" });
                    break;
                }
                case "revive":
                {
                    if (!target.IsDown) break;
                    int pct = Math.Clamp(e.IntArg(0, 50), 1, 100);
                    target.Hp = Math.Max(1, target.MaxHp * pct / 100);
                    target.Shield = 0;
                    target.EvadeCharges = 0;
                    target.TauntTurns = 0;
                    target.ActedThisRound = true;
                    if (Rules.Mode == TurnMode.Timeline) target.NextAct = Now + Distance(target);
                    Emit(new BattleEvent { Kind = BattleEventKind.Revived, Actor = source, Target = target, Amount = target.Hp, HpAfter = target.Hp, Text = $"{Josa.IGa(target.Name)} 다시 일어났다" });
                    break;
                }
                case "turnshift":
                    ShiftTurn(target, e.IntArg(0, 1));
                    break;
                default:
                    // TODO(규칙 대기): 비디님의 특수 시스템은 여기에 효과를 추가한다.
                    Emit(new BattleEvent { Kind = BattleEventKind.ActionSkipped, Actor = source, Text = $"(모르는 효과 {e})" });
                    break;
            }
        }

        void DealDamage(Unit source, Unit target, int amount, SkillDef skill, bool crit, float typeMul)
        {
            amount = Math.Max(0, amount);
            int absorbed = Math.Min(target.Shield, amount);
            target.Shield -= absorbed;
            target.Hp = Math.Max(0, target.Hp - (amount - absorbed));
            string note = (absorbed > 0 ? $" (보호막 {absorbed})" : "") + (crit ? " (급소)" : typeMul > 1.01f ? " (효과가 굉장하다)" : typeMul < 0.99f ? " (효과가 별로다)" : "");
            Emit(new BattleEvent { Kind = BattleEventKind.Damaged, Actor = source, Target = target, Skill = skill, Amount = amount, Absorbed = absorbed, HpAfter = target.Hp, Critical = crit, TypeMultiplier = typeMul, Text = $"{target.Name}에게 {amount}{note}" });

            if (target.IsDown)
            {
                target.Statuses.Clear();
                target.Shield = 0;
                target.EvadeCharges = 0;
                target.TauntTurns = 0;
                Emit(new BattleEvent { Kind = BattleEventKind.UnitDown, Target = target, Text = $"{target.Name} 쓰러짐" });
                return;
            }
            if (source != null && source != target) TriggerStatuses(target, StatusTrigger.OnHit, source);
        }

        void Heal(Unit target, int amount)
        {
            int before = target.Hp;
            target.Hp = Math.Min(target.MaxHp, target.Hp + amount);
            Emit(new BattleEvent { Kind = BattleEventKind.Healed, Target = target, Amount = target.Hp - before, HpAfter = target.Hp, Text = $"{target.Name} {target.Hp - before} 회복" });
        }

        void ChangeGauge(Unit u, string gauge, int delta)
        {
            if (string.IsNullOrEmpty(gauge)) return;
            u.Gauges.TryGetValue(gauge, out int v);
            int max = u.GaugeMax.TryGetValue(gauge, out int m) && m > 0 ? m : int.MaxValue;
            int next = Math.Clamp(v + delta, 0, max);
            u.Gauges[gauge] = next;
            Emit(new BattleEvent { Kind = BattleEventKind.GaugeChanged, Target = u, Amount = next - v, HpAfter = next, Text = $"{u.Name} {gauge} {next}" });
        }

        void AddStatus(Unit target, StatusDef def, int turns)
        {
            var existing = target.Statuses.Find(s => s.Def == def);
            if (existing != null)
            {
                if (def.stack == StackRule.Ignore) return;
                existing.TurnsLeft = Math.Max(existing.TurnsLeft, turns);
                if (def.stack == StackRule.Stack) existing.Stacks++;
            }
            else
            {
                target.Statuses.Add(new StatusInstance { Def = def, TurnsLeft = turns });
            }
            Emit(new BattleEvent { Kind = BattleEventKind.StatusApplied, Target = target, Status = def, Amount = turns, Text = $"{target.Name}: {def.displayName}" });
        }

        void TriggerStatuses(Unit owner, StatusTrigger trigger, Unit other)
        {
            foreach (var s in owner.Statuses.Where(s => s.Def.trigger == trigger).ToList())
            {
                foreach (var e in s.Def.effects)
                {
                    if (owner.IsDown) return;
                    var target = e.name.StartsWith("other:", StringComparison.OrdinalIgnoreCase) && other != null ? other : owner;
                    ApplyEffect(e, owner, target, null, s.Def, s.Stacks);
                }
            }
        }

        void TickStatuses(Unit owner)
        {
            if (owner.TauntTurns > 0 && --owner.TauntTurns == 0)
                Emit(new BattleEvent { Kind = BattleEventKind.StatusExpired, Target = owner, Text = $"{owner.Name}의 도발이 풀렸다" });
            foreach (var s in owner.Statuses.ToList())
            {
                if (--s.TurnsLeft > 0) continue;
                owner.Statuses.Remove(s);
                Emit(new BattleEvent { Kind = BattleEventKind.StatusExpired, Target = owner, Status = s.Def, Text = $"{owner.Name}의 {Josa.IGa(s.Def.displayName)} 풀렸다" });
            }
        }

        bool CheckEnd()
        {
            if (IsOver) return true;
            var winner = Rules.Win.Winner(State);
            if (winner == null) return false;
            End(winner.Value, winner == Side.Ally ? "승리" : "패배");
            return true;
        }

        void End(Side winner, string text)
        {
            IsOver = true;
            Winner = winner;
            Emit(new BattleEvent { Kind = BattleEventKind.BattleEnded, Winner = winner, Text = text });
        }

        void Emit(BattleEvent e) => events.Add(e);
    }

    // ================================================================ 기본 규칙 (포켓몬과 비슷하게)

    public sealed class SpeedOrder : ITurnOrderRule
    {
        public List<BattleAction> Order(BattleState state, List<BattleAction> actions, Random rng)
        {
            // 같은 속도는 무작위. 정렬 전에 섞어서 동점 순서를 정한다.
            var shuffled = actions.OrderBy(_ => rng.Next()).ToList();
            return shuffled.OrderByDescending(a => a.Actor.Stat(a.Actor.Rules.SpeedStat)).ToList();
        }
    }

    public sealed class PokemonLikeDamage : IDamageFormula
    {
        public int Level = 50;
        public float CritChance = 1f / 16f;
        public float CritMultiplier = 1.5f;
        public float SameTypeBonus = 1.5f;

        public int Compute(Unit attacker, Unit defender, SkillDef skill, int power, BattleDatabase data, Random rng, out bool critical, out float typeMultiplier)
        {
            critical = false;
            typeMultiplier = data.TypeMultiplier(skill?.type, defender.Def.type);
            if (power <= 0 || typeMultiplier <= 0f) return 0;

            float a = attacker.Stat(attacker.Rules.AttackStat);
            float d = Math.Max(1, defender.Stat(defender.Rules.DefenseStat));
            float baseDamage = ((2f * Level / 5f + 2f) * power * a / d) / 50f + 2f;

            float mul = typeMultiplier;
            if (skill != null && !string.IsNullOrEmpty(skill.type) && string.Equals(skill.type, attacker.Def.type, StringComparison.OrdinalIgnoreCase)) mul *= SameTypeBonus;
            if (rng.NextDouble() < CritChance)
            {
                critical = true;
                mul *= CritMultiplier;
            }
            mul *= 0.85f + (float)rng.NextDouble() * 0.15f;
            return Math.Max(1, (int)(baseDamage * mul));
        }
    }

    public sealed class WipeOut : IWinCondition
    {
        public Side? Winner(BattleState state)
        {
            if (state.Living(Side.Enemy).Count == 0) return Side.Ally;
            if (state.Living(Side.Ally).Count == 0) return Side.Enemy;
            return null;
        }
    }

    public sealed class SequentialResolver : IActionResolver
    {
        public void Resolve(BattleCore core, List<BattleAction> orderedActions)
        {
            // 남은 순서는 core.RoundQueue에 있다. TurnShift가 이 목록 안에서 순서를 바꾼다.
            core.RoundQueue.Clear();
            core.RoundQueue.AddRange(orderedActions);
            while (core.RoundQueue.Count > 0 && !core.IsOver)
            {
                var a = core.RoundQueue[0];
                core.RoundQueue.RemoveAt(0);
                core.ExecuteAction(a);
            }
        }
    }

    /// <summary>기본 AI: 쓸 수 있는 스킬 중 가중치 랜덤, 공격은 체력 비율이 낮은 대상을 우선 (70%).</summary>
    public sealed class WeightedRandomAI : IUnitAI
    {
        public BattleAction Choose(BattleCore core, Unit unit, Random rng)
        {
            var usable = unit.Skills.Where(s => core.CanChoose(unit, s)).ToList();
            if (usable.Count == 0) return null;

            var weights = usable.Select(s => Weight(core, unit, s)).ToList();
            float total = weights.Sum();
            float pick = (float)rng.NextDouble() * total;
            var skill = usable[usable.Count - 1];
            for (int i = 0; i < usable.Count; i++)
            {
                pick -= weights[i];
                if (pick <= 0f) { skill = usable[i]; break; }
            }

            var action = new BattleAction { Actor = unit, Skill = skill };
            var valid = core.ValidTargets(unit, skill);
            if (core.NeedsTargetChoice(skill) && valid.Count > 0)
            {
                var weakest = valid.OrderBy(t => t.HpRatio).First();
                action.Targets.Add(rng.NextDouble() < 0.7 ? weakest : valid[rng.Next(valid.Count)]);
            }
            return action;
        }

        static float Weight(BattleCore core, Unit unit, SkillDef s)
        {
            if (s.target == TargetRule.SingleDownAlly) return 4f; // 쓰러진 아군이 있으면 부활을 먼저
            bool heals = s.effects.Any(e => e.name.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0);
            if (heals) return core.State.Friends(unit).Any(f => f.HpRatio < 0.5f) ? 3f : 0.2f;
            return s.effects.Any(e => e.name.IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0) ? 2f : 1f;
        }
    }

    /// <summary>탐욕 AI (시뮬레이터용): 아군이 위험하면 회복, 아니면 기대 피해가 가장 큰 스킬과 대상.</summary>
    public sealed class GreedyAI : IUnitAI
    {
        public BattleAction Choose(BattleCore core, Unit unit, Random rng)
        {
            var usable = unit.Skills.Where(s => core.CanChoose(unit, s)).ToList();
            if (usable.Count == 0) return null;

            var hurt = core.State.Friends(unit).OrderBy(f => f.HpRatio).First();
            var heal = usable.FirstOrDefault(s => s.effects.Any(e => e.name.IndexOf("heal", StringComparison.OrdinalIgnoreCase) >= 0));
            if (heal != null && hurt.HpRatio < 0.4f)
            {
                var a = new BattleAction { Actor = unit, Skill = heal };
                if (core.NeedsTargetChoice(heal)) a.Targets.Add(heal.target == TargetRule.SingleAlly ? hurt : unit);
                return a;
            }

            BattleAction best = null;
            float bestScore = float.MinValue;
            foreach (var s in usable)
            {
                foreach (var t in core.ValidTargets(unit, s))
                {
                    float typeMul = core.Data.TypeMultiplier(s.type, t.Def.type);
                    int targets = core.NeedsTargetChoice(s) ? 1 : core.ValidTargets(unit, s).Count;
                    float score = s.power * typeMul * Math.Min(100, s.accuracy) / 100f * targets + (t.HpRatio < 0.3f ? 20f : 0f);
                    if (s.power <= 0) score = 10f + (float)rng.NextDouble();
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = new BattleAction { Actor = unit, Skill = s };
                        if (core.NeedsTargetChoice(s)) best.Targets.Add(t);
                    }
                    if (!core.NeedsTargetChoice(s)) break;
                }
            }
            return best;
        }
    }
}
