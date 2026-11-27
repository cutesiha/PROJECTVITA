using System.Text;
using ProjectVita.Core;
using ProjectVita.UI;
using UnityEngine;
using Yarn.Unity;

namespace ProjectVita.Story
{
    /// <summary>
    /// 진행 상태: 퀘스트, 결속, 서브 캐릭터 영입, 엔딩 판정. 값은 전부 Yarn 변수라서 세이브에 같이 저장된다.
    /// 변수 선언은 Dialogue/_Generated/Progress.yarn (Data/Quest.csv, Data/Profile.csv에서 자동 생성).
    /// - 퀘스트: $quest_{id} = 0(시작 전) / 1(진행 중) / 2(완료). 대사에서 &lt;&lt;quest start id&gt;&gt;, &lt;&lt;quest done id&gt;&gt;
    /// - 결속: $bond_{캐릭터 id} (0~100). 대사에서 &lt;&lt;bond 캐릭터 5&gt;&gt; (음수면 내려감)
    /// - 영입: $recruit_{캐릭터 id}. 대사에서 &lt;&lt;recruit 캐릭터id&gt;&gt;
    /// - 엔딩: 대사에서 &lt;&lt;if ending() == "true"&gt;&gt; 처럼 쓴다. 조건은 2026-11-23 문무님의 임시 엔딩 설계다 (아래 Ending 참고).
    /// </summary>
    public static class GameProgress
    {
        public const int NotStarted = 0, Active = 1, Done = 2;

        /// <summary>진 엔딩에서 결속을 보는 주연 (티아나는 주인공이라 빠져 있다)</summary>
        public static readonly string[] BondCharacters = { "Gabriel", "Ivan", "Vivian", "Hosea", "Ronnie" };
        public static readonly string[] SubCharacters = { "Suzie", "Benjamin", "Marika", "Darren" };
        public const int TrueEndingBond = 80;

        static VariableStorageBehaviour Storage => GameVariables.Storage;

        public static float Num(string name) => Storage.TryGetValue<float>(name, out var v) ? v : 0f;
        public static bool Flag(string name) => Storage.TryGetValue<bool>(name, out var v) && v;

        public static int Quest(string id) => Mathf.RoundToInt(Num("$quest_" + id));
        public static int Bond(string id) => Mathf.RoundToInt(Num("$bond_" + id));
        public static bool Recruited(string id) => Flag("$recruit_" + id);

        // ------------------------------------------------------------ Yarn 명령

        /// <summary>&lt;&lt;quest start id&gt;&gt; / &lt;&lt;quest done id&gt;&gt;</summary>
        [YarnCommand("quest")]
        public static void QuestCommand(string action, string id)
        {
            int state = action == "start" ? Active : action == "done" ? Done : -1;
            if (state < 0)
            {
                Debug.LogWarning($"[대사] <<quest {action} {id}>>: start 또는 done을 쓴다.");
                return;
            }
            if (Quest(id) >= state) return;
            Storage.SetValue("$quest_" + id, (float)state);
            string name = QuestName?.Invoke(id) ?? id;
            UIToast.Show(state == Active ? $"퀘스트 시작  {name}" : $"퀘스트 완료  {name}");
        }

        /// <summary>퀘스트 id → 화면 이름. 퀘스트 창이 채워 준다 (없으면 id가 나온다).</summary>
        public static System.Func<string, string> QuestName;

        /// <summary>&lt;&lt;bond 캐릭터 양&gt;&gt;</summary>
        [YarnCommand("bond")]
        public static void BondCommand(string character, int amount)
        {
            var who = AssetCatalog.Instance.FindCharacter(character);
            string id = who != null ? who.id : character;
            Storage.SetValue("$bond_" + id, (float)Mathf.Clamp(Bond(id) + amount, 0, 100));
        }

        /// <summary>&lt;&lt;recruit 캐릭터id&gt;&gt;: 서브 캐릭터 영입</summary>
        [YarnCommand("recruit")]
        public static void RecruitCommand(string id) => Storage.SetValue("$recruit_" + id, true);

        // ------------------------------------------------------------ 엔딩

        /// <summary>
        /// 지금 상태로 가는 엔딩: "bad", "true", "sad", "normal", 어느 조건에도 안 맞으면 "none".
        /// 임시 설계 그대로다. 겹칠 때의 순서(bad → true → sad → normal)와 "none"일 때 어떻게 할지는 기획에서 정해야 한다.
        /// - bad: 진 최종보스전에서 전원 사망 ($final_boss_wipe)
        /// - true: 서브 캐릭터 전원 영입 + 가브리엘, 이반, 비비안, 호제아, 로니 결속 80 이상
        /// - sad: 진 최종보스전을 체력 합산 50% 이하로 클리어 ($final_boss_hp_percent) + '우리에게 있어서', '마지막 한 탕' 완료
        ///        + '친목 다지기', '가능성을 낚다' 미완료
        /// - normal: 서브 캐릭터를 하나도 영입하지 않음
        /// </summary>
        [YarnFunction("ending")]
        public static string Ending()
        {
            if (Flag("$final_boss_wipe")) return "bad";
            if (AllSubsRecruited() && AllBondsReached()) return "true";
            if (SadCondition()) return "sad";
            if (NoSubRecruited()) return "normal";
            return "none";
        }

        static bool AllSubsRecruited()
        {
            foreach (string id in SubCharacters) if (!Recruited(id)) return false;
            return true;
        }

        static bool NoSubRecruited()
        {
            foreach (string id in SubCharacters) if (Recruited(id)) return false;
            return true;
        }

        static bool AllBondsReached()
        {
            foreach (string id in BondCharacters) if (Bond(id) < TrueEndingBond) return false;
            return true;
        }

        // '우리에게 있어서'는 챕터 3 연속 퀘스트의 끝과 챕터 5 목록 양쪽에 있다. 어느 쪽인지 정해질 때까지 둘 중 하나만 끝내도 된 것으로 본다.
        static bool ForUsDone() => Quest("Ch3_ForUs") == Done || Quest("Ch5_ForUs") == Done;

        static bool SadCondition()
        {
            float hp = Num("$final_boss_hp_percent");
            return hp > 0f && hp <= 50f && ForUsDone() && Quest("Ch5_LastJob") == Done
                   && Quest("Ch5_Bonding") != Done && Quest("Ch4_FishPossibility") != Done;
        }

        /// <summary>개발용: 결속, 영입, 엔딩 조건이 지금 어떻게 되어 있는지.</summary>
        public static string Report()
        {
            var sb = new StringBuilder();
            sb.Append("지금 가는 엔딩: <b>").Append(Ending()).Append("</b>\n\n결속 (진 엔딩 ").Append(TrueEndingBond).Append(" 이상)\n");
            foreach (string id in BondCharacters) sb.Append("   ").Append(Name(id)).Append("  ").Append(Bond(id)).Append('\n');
            sb.Append("\n서브 캐릭터 영입\n");
            foreach (string id in SubCharacters) sb.Append("   ").Append(Name(id)).Append("  ").Append(Recruited(id) ? "영입함" : "—").Append('\n');
            sb.Append("\n진 최종보스전\n   전원 사망  ").Append(Flag("$final_boss_wipe") ? "예" : "—")
                .Append("\n   남은 체력  ").Append(Mathf.RoundToInt(Num("$final_boss_hp_percent"))).Append("%")
                .Append("\n   (마지막 전투의 남은 체력  ").Append(Mathf.RoundToInt(Num("$last_battle_hp_percent"))).Append("%)");
            return sb.ToString();
        }

        static string Name(string id)
        {
            var c = AssetCatalog.Instance.FindCharacter(id);
            return c != null ? c.yarnName : id;
        }
    }
}
