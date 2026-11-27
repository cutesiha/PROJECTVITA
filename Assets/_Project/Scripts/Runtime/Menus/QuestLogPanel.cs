using System.Collections.Generic;
using System.Text;
using ProjectVita.Core;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yarn.Unity;

namespace ProjectVita.Menus
{
    /// <summary>
    /// 퀘스트 목록 (탐색 화면의 "퀘스트" 버튼 또는 Q). Data/Quest.csv의 줄을 챕터별로 보여 준다.
    /// 시작한 퀘스트와 끝낸 퀘스트만 보인다. 개발 빌드에서는 시작 전인 것도 흐리게 보이고, 아래에 결속/영입/엔딩 판정이 나온다.
    /// 표시: * = 특별 퀘스트, [영입] = 서브 캐릭터 영입, [비전투] = 전투 없음. 연속 퀘스트는 → 로 이어진다.
    /// </summary>
    public sealed class QuestLogPanel : MonoBehaviour, IClosablePanel
    {
        [SerializeField] UIPanelAnim panel;
        [SerializeField] TextAsset questCsv;
        [SerializeField] TMP_Text listText;
        [Tooltip("개발 빌드에서만: 결속, 영입, 엔딩 판정")]
        [SerializeField] TMP_Text devText;
        [SerializeField] Button openButton;
        [SerializeField] Button closeButton;
        [SerializeField] string activeColor = "#15120E";
        [SerializeField] string doneColor = "#4E483B";
        [SerializeField] string hiddenColor = "#7C745F";
        [SerializeField] string markColor = "#7A3FF2";

        sealed class Quest
        {
            public string id, name, next, recruit;
            public int chapter;
            public bool special, noncombat, chained;
        }

        readonly List<Quest> quests = new List<Quest>();
        DialogueRunner runner;

        public bool IsOpen => panel != null && panel.IsShown;

        void Awake()
        {
            if (questCsv != null)
            {
                var table = CsvTable.Parse("Quest", questCsv.text);
                foreach (var row in table.Rows)
                {
                    if (string.IsNullOrEmpty(row["quest_id"])) continue;
                    int.TryParse(row["chapter"], out int chapter);
                    quests.Add(new Quest
                    {
                        id = row["quest_id"], name = row["display_name"], chapter = chapter, next = row["next"], recruit = row["recruit"],
                        special = row["special"] == "1", noncombat = row["noncombat"] == "1",
                    });
                }
                foreach (var q in quests)
                    if (!string.IsNullOrEmpty(q.next))
                    {
                        var n = quests.Find(x => x.id == q.next);
                        if (n != null) n.chained = true;
                    }
            }
            GameProgress.QuestName = id => quests.Find(q => q.id == id)?.name;
            if (openButton != null) openButton.onClick.AddListener(Toggle);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            panel.HideInstant();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.qKey.wasPressedThisFrame) return;
            if (IsOpen) Close();
            else if (CanOpen()) Open();
        }

        bool CanOpen()
        {
            if (GamePause.IsPaused || EpisodeFlow.IsLoading) return false;
            if (runner == null) runner = FindFirstObjectByType<DialogueRunner>();
            return runner == null || !runner.IsDialogueRunning;
        }

        void Toggle()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            if (IsOpen) Close();
            else if (CanOpen()) Open();
        }

        public void Open()
        {
            Refresh();
            GamePause.Set(true);
            panel.transform.SetAsLastSibling();
            panel.Show();
        }

        public void Close()
        {
            if (!IsOpen) return;
            panel.Hide();
            GamePause.Set(false);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        void Refresh()
        {
            bool dev = Debug.isDebugBuild;
            var sb = new StringBuilder();
            int chapter = -1, shown = 0;
            foreach (var q in quests)
            {
                if (q.chained) continue; // 연속 퀘스트의 뒤쪽 단계는 첫 단계 줄에 이어 붙인다
                var line = new StringBuilder();
                bool any = false;
                for (var step = q; step != null; step = string.IsNullOrEmpty(step.next) ? null : quests.Find(x => x.id == step.next))
                {
                    int state = GameProgress.Quest(step.id);
                    if (state == GameProgress.NotStarted && !dev) break;
                    if (any) line.Append("  →  ");
                    string color = state == GameProgress.Active ? activeColor : state == GameProgress.Done ? doneColor : hiddenColor;
                    line.Append("<color=").Append(color).Append('>');
                    if (state == GameProgress.Done) line.Append("<s>").Append(step.name).Append("</s>");
                    else if (state == GameProgress.Active) line.Append("<b>").Append(step.name).Append("</b>");
                    else line.Append(step.name);
                    line.Append("</color>");
                    any = true;
                }
                if (!any) continue;
                if (q.chapter != chapter)
                {
                    chapter = q.chapter;
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append("<size=120%><b>챕터 ").Append(chapter).Append("</b></size>\n");
                }
                sb.Append(q.special ? $"<color={markColor}><b>*</b></color> " : "   ").Append(line);
                var last = LastOf(q);
                if (!string.IsNullOrEmpty(last.recruit)) sb.Append("  <size=75%>[영입]</size>");
                if (q.noncombat) sb.Append("  <size=75%>[비전투]</size>");
                sb.Append('\n');
                shown++;
            }
            if (shown == 0) sb.Append("<color=").Append(doneColor).Append(">아직 받은 퀘스트가 없다.</color>");
            if (listText != null) listText.text = sb.ToString();
            if (devText != null)
            {
                devText.gameObject.SetActive(dev);
                if (dev) devText.text = "<b>개발용</b>\n" + GameProgress.Report();
            }
        }

        Quest LastOf(Quest q)
        {
            var step = q;
            for (int guard = 0; guard < 16 && !string.IsNullOrEmpty(step.next); guard++)
            {
                var n = quests.Find(x => x.id == step.next);
                if (n == null) break;
                step = n;
            }
            return step;
        }
    }
}
