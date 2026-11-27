using System.Collections.Generic;
using System.Threading;
using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEngine;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 전투 대사 (말풍선). 전투 중 상황마다 캐릭터가 한마디 한다. 대사는 Data/Battle_Bark.csv에 쓴다.
    /// 상황(situation): encounter(적 조우), attack(공격), hit(피격), death(쓰러짐), ally_death(아군이 쓰러짐), kill(적 처치),
    ///                  win(승리), idle(오래 고르지 않음). join(채용), revive(부활), ult_ready/ult_done(필살기)은 규칙이 정해지면 쓴다.
    /// 같은 상황에 대사가 여러 줄이면 그중 하나를 고른다 (바로 앞에 한 말은 피한다).
    /// ally_death는 about 칸에 쓰러진 유닛 id를 적으면 그 사람이 쓰러졌을 때만 나온다.
    /// </summary>
    public sealed class BattleBarks : MonoBehaviour
    {
        public const string Encounter = "encounter", Attack = "attack", Hit = "hit", Death = "death", AllyDeath = "ally_death",
            Kill = "kill", Win = "win", Idle = "idle", Join = "join", Revive = "revive", UltReady = "ult_ready", UltDone = "ult_done";

        public static readonly string[] Situations = { Encounter, Attack, Hit, Death, AllyDeath, Kill, Win, Idle, Join, Revive, UltReady, UltDone };

        [SerializeField] CanvasGroup group;
        [SerializeField] RectTransform box;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text bodyText;

        [Header("나오는 정도")]
        [Tooltip("공격할 때 말할 확률 (매번 말하면 시끄럽다)")]
        [Range(0f, 1f)] [SerializeField] float attackChance = 0.4f;
        [Tooltip("맞았을 때 말할 확률")]
        [Range(0f, 1f)] [SerializeField] float hitChance = 0.55f;
        [Tooltip("쓰러진 사람을 콕 집은 대사(about)가 있을 때 그것을 고를 확률")]
        [Range(0f, 1f)] [SerializeField] float specificChance = 0.7f;
        [Tooltip("말풍선이 떠 있는 시간 (초) = 기본 + 글자 수 x 글자당")]
        [SerializeField] float holdBase = 1.5f;
        [SerializeField] float holdPerChar = 0.06f;
        [Tooltip("행동을 고르지 않고 이만큼 지나면 재촉한다 (초). 그 뒤로는 repeat마다")]
        [SerializeField] float idleAfter = 25f;
        [SerializeField] float idleRepeat = 40f;

        public float IdleAfter => idleAfter;
        public float IdleRepeat => idleRepeat;

        readonly System.Random rnd = new System.Random();
        readonly List<BarkDef> pool = new List<BarkDef>();
        string lastText;
        int showingPriority;
        float showingUntil;
        Vector2 basePos;
        CancellationTokenSource cts;

        void Awake()
        {
            if (box != null) basePos = box.anchoredPosition;
            if (group != null) group.alpha = 0f;
        }

        /// <summary>상황에 맞는 대사가 있으면 말한다. 없으면 아무 일도 없다.</summary>
        /// <param name="about">ally_death에서 쓰러진 유닛</param>
        public bool Say(Unit unit, string situation, Unit about = null)
        {
            if (unit == null || group == null || bodyText == null) return false;
            if (situation == Attack && rnd.NextDouble() > attackChance) return false;
            if (situation == Hit && rnd.NextDouble() > hitChance) return false;

            // 중요한 말(쓰러짐, 처치, 승리)이 떠 있는 동안에는 가벼운 말(공격, 피격)이 덮지 않는다
            int priority = situation == Attack || situation == Hit || situation == Idle ? 0 : 1;
            if (Time.unscaledTime < showingUntil && priority < showingPriority) return false;

            var line = Pick(unit.Def.id, situation, about != null ? about.Def.id : null);
            if (line != null) Core.AudioManager.Instance.PlaySfx("bark_pop", 0.4f);
            if (line == null) return false;

            lastText = line.text;
            showingPriority = priority;
            float hold = holdBase + line.text.Length * holdPerChar;
            showingUntil = Time.unscaledTime + hold;
            if (nameText != null) nameText.text = unit.Name;
            bodyText.text = line.text;
            var token = UIAnim.Restart(ref cts, destroyCancellationToken);
            Tween.Forget(Play(hold, token));
            return true;
        }

        BarkDef Pick(string unitId, string situation, string aboutId)
        {
            var db = BattleDatabase.Instance;
            pool.Clear();
            var specific = new List<BarkDef>();
            foreach (var b in db.barks)
            {
                if (!string.Equals(b.unitId, unitId, System.StringComparison.OrdinalIgnoreCase) || b.situation != situation) continue;
                if (string.IsNullOrEmpty(b.about)) pool.Add(b);
                else if (aboutId != null && string.Equals(b.about, aboutId, System.StringComparison.OrdinalIgnoreCase)) specific.Add(b);
            }
            var from = specific.Count > 0 && (pool.Count == 0 || rnd.NextDouble() < specificChance) ? specific : pool;
            if (from.Count == 0) return null;
            // 바로 앞에 한 말은 피한다
            for (int tries = 0; tries < 4; tries++)
            {
                var pick = from[rnd.Next(from.Count)];
                if (pick.text != lastText || from.Count == 1) return pick;
            }
            return from[0];
        }

        async Awaitable Play(float hold, CancellationToken token)
        {
            // 쪽지가 툭 붙듯 나타난다
            await UIAnim.Run(0.16f, t =>
            {
                group.alpha = Mathf.Clamp01(t * 2f);
                if (box != null)
                {
                    float s = Mathf.Lerp(1.12f, 1f, UIAnim.EaseOut(t));
                    box.localScale = new Vector3(s, s, 1f);
                    box.anchoredPosition = basePos + new Vector2(0f, -14f * (1f - UIAnim.EaseOut(t)));
                }
            }, token);
            await UIAnim.Run(hold, _ => { }, token);
            await UIAnim.Run(0.25f, t =>
            {
                if (group != null) group.alpha = 1f - t;
            }, token);
        }
    }
}
