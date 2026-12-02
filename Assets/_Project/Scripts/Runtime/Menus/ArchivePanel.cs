using System.Collections.Generic;
using System.Text;
using ProjectVita.Core;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectVita.Menus
{
    /// <summary>
    /// 자료집 (일시정지 메뉴의 "자료집"). 탭 세 개짜리 종이 문서다.
    /// - 인물: Data/Profile.csv (서브 캐릭터는 영입한 뒤에 보인다. 개발 빌드에서는 전부)
    /// - 전투 스킬: Data/Archive_Skill.csv (캐릭터별 칸과 A/B 두 갈래. 지금은 기획 초안을 옮긴 글이고 실제 전투와 이어져 있지 않다)
    /// - 안내서: Data/Archive_Guide.csv (조작, 전투 용어, 세계. show_if가 있으면 그 조건이 참일 때만 보인다)
    /// 왼쪽 목록에서 고르면 오른쪽에 제목, 한 줄 소개, 본문이 나온다. 인물과 스킬 탭은 가운데에 그림 자리가 있다.
    /// </summary>
    public sealed class ArchivePanel : MonoBehaviour, IClosablePanel
    {
        [SerializeField] UIPanelAnim panel;
        [SerializeField] TextAsset profileCsv;
        [SerializeField] TextAsset skillCsv;
        [SerializeField] TextAsset guideCsv;

        [Header("탭 (인물, 전투 스킬, 안내서 순서)")]
        [SerializeField] Button[] tabButtons;
        [Tooltip("고른 탭 아래에 켜지는 표시")]
        [SerializeField] GameObject[] tabMarks;

        [Header("목록")]
        [SerializeField] RectTransform listRoot;
        [SerializeField] Button entryTemplate;
        [SerializeField] ScrollRect listScroll;
        [SerializeField] Color headerColor = new Color(0.31f, 0.28f, 0.23f);

        [Header("내용")]
        [SerializeField] GameObject portraitFrame;
        [SerializeField] Image portrait;
        [SerializeField] GameObject noPortrait;
        [SerializeField] RectTransform page;
        [Tooltip("그림 자리가 있을 때 / 없을 때 글 칸의 왼쪽 여백")]
        [SerializeField] float pageLeftWithPortrait = 740f;
        [SerializeField] float pageLeftWide = 290f;
        [SerializeField] TMP_Text titleText;
        [SerializeField] TMP_Text subText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] ScrollRect bodyScroll;
        [SerializeField] Button closeButton;

        [Header("글 색 (TMP 태그)")]
        [SerializeField] string markColor = "#7A3FF2";
        [SerializeField] string dimColor = "#4E483B";
        [TextArea] [SerializeField] string skillNotice = "기획 초안이다. 수치(???)와 규칙은 아직 정해지지 않았다.";

        sealed class Entry
        {
            public string label, title, sub, body, portraitId;
            public bool header;      // 목록의 묶음 제목 (누를 수 없음)
            public bool isSub;        // 서브 캐릭터
            public string showIf;
        }

        readonly List<Entry>[] tabs = { new List<Entry>(), new List<Entry>(), new List<Entry>() };
        readonly List<GameObject> spawned = new List<GameObject>();
        readonly List<(Entry entry, TMP_Text label)> labels = new List<(Entry, TMP_Text)>();
        readonly string[] shown = new string[3];
        int tab;
        bool pausedByMe;

        public bool IsOpen => panel != null && panel.IsShown;

        void Awake()
        {
            LoadProfiles();
            LoadSkills();
            LoadGuide();
            if (entryTemplate != null) entryTemplate.gameObject.SetActive(false);
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    int index = i;
                    if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => SelectTab(index));
                }
            }
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            panel.HideInstant();
        }

        void OnDestroy()
        {
            if (pausedByMe) GamePause.Set(false);
        }

        /// <summary>자료집을 연다. tabIndex: 0 인물, 1 전투 스킬, 2 안내서 (-1이면 마지막에 보던 탭).</summary>
        public void Open(int tabIndex)
        {
            if (!IsOpen)
            {
                // 일시정지 메뉴에서 열면 이미 멈춰 있다. 그때는 닫을 때도 그대로 둔다.
                pausedByMe = !GamePause.IsPaused;
                if (pausedByMe) GamePause.Set(true);
                panel.transform.SetAsLastSibling();
                panel.Show();
            }
            SelectTab(tabIndex < 0 ? tab : tabIndex);
        }

        public void Open() => Open(-1);

        public void Close()
        {
            if (!IsOpen) return;
            panel.Hide();
            if (pausedByMe) GamePause.Set(false);
            pausedByMe = false;
            EventSystem.current?.SetSelectedGameObject(null);
        }

        // ================================================================ 화면

        void SelectTab(int index)
        {
            tab = Mathf.Clamp(index, 0, tabs.Length - 1);
            EventSystem.current?.SetSelectedGameObject(null);
            if (tabMarks != null)
                for (int i = 0; i < tabMarks.Length; i++)
                    if (tabMarks[i] != null) tabMarks[i].SetActive(i == tab);

            foreach (var go in spawned) Destroy(go);
            spawned.Clear();
            labels.Clear();

            Entry first = null, keep = null;
            Entry pendingHeader = null;
            foreach (var e in tabs[tab])
            {
                if (e.header) { pendingHeader = e; continue; }
                if (!Visible(e) || entryTemplate == null) continue;
                if (pendingHeader != null)
                {
                    Spawn(pendingHeader); // 보이는 항목이 하나라도 있는 묶음만 제목을 단다
                    pendingHeader = null;
                }
                Spawn(e);
                first ??= e;
                if (e.label == shown[tab]) keep = e;
            }
            if (listScroll != null) listScroll.verticalNormalizedPosition = 1f;
            Show(keep ?? first);
        }

        void Spawn(Entry e)
        {
            var button = Instantiate(entryTemplate, listRoot);
            button.gameObject.SetActive(true);
            button.name = (e.header ? "Header_" : "Entry_") + e.label;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (e.header)
            {
                // 묶음 제목은 버튼이 아니다. 버튼의 색 입히기가 글자를 흐리게 하지 않게 떼어 낸다.
                button.enabled = false;
                if (label != null)
                {
                    label.raycastTarget = false;
                    label.canvasRenderer.SetColor(Color.white);
                    label.text = $"<size=82%>{e.label}</size>";
                    label.color = headerColor;
                    label.alignment = TextAlignmentOptions.BottomLeft;
                }
            }
            else
            {
                if (label != null) label.text = e.isSub ? $"{e.label}  <size=70%>서브</size>" : e.label;
                labels.Add((e, label));
                var target = e;
                button.onClick.AddListener(() =>
                {
                    Show(target);
                    EventSystem.current?.SetSelectedGameObject(null);
                });
            }
            spawned.Add(button.gameObject);
        }

        void Show(Entry e)
        {
            bool withPortrait = tab != 2;
            if (portraitFrame != null) portraitFrame.SetActive(withPortrait);
            if (page != null)
            {
                var min = page.offsetMin;
                min.x = withPortrait ? pageLeftWithPortrait : pageLeftWide;
                page.offsetMin = min;
            }

            // 고른 항목은 굵은 밑줄로 표시한다 (글자 색은 버튼의 마우스 올림 색이 덮는다)
            foreach (var (entry, label) in labels)
            {
                if (label == null) continue;
                string text = entry.isSub ? $"{entry.label}  <size=70%>서브</size>" : entry.label;
                label.text = entry == e ? $"<u><b>{text}</b></u>" : text;
            }

            if (e == null)
            {
                if (titleText != null) titleText.text = "";
                if (subText != null) subText.text = "";
                if (bodyText != null) bodyText.text = $"<color={dimColor}>아직 기록이 없다.</color>";
                if (portrait != null) portrait.enabled = false;
                if (noPortrait != null) noPortrait.SetActive(withPortrait);
                return;
            }

            shown[tab] = e.label;
            if (titleText != null) titleText.text = e.title;
            if (subText != null) subText.text = e.sub;
            if (bodyText != null) bodyText.text = string.IsNullOrEmpty(e.body) ? $"<color={dimColor}>아직 기록이 없다.</color>" : e.body;
            if (bodyScroll != null) bodyScroll.verticalNormalizedPosition = 1f;

            Sprite sprite = null;
            if (withPortrait && !string.IsNullOrEmpty(e.portraitId))
                sprite = AssetCatalog.Instance.FindCharacter(e.portraitId)?.GetExpression(AssetCatalog.CharacterEntry.DefaultExpression, out _);
            if (portrait != null)
            {
                portrait.sprite = sprite;
                portrait.enabled = sprite != null;
                portrait.preserveAspect = true;
            }
            if (noPortrait != null) noPortrait.SetActive(withPortrait && sprite == null);
        }

        bool Visible(Entry e)
        {
            if (Debug.isDebugBuild) return true;
            if (e.isSub && !GameProgress.Recruited(e.portraitId)) return false;
            if (string.IsNullOrEmpty(e.showIf)) return true;
            return YarnCondition.Evaluate(e.showIf, out string error) && error == null;
        }

        // ================================================================ 데이터

        readonly Dictionary<string, string> names = new Dictionary<string, string>();
        readonly Dictionary<string, bool> subs = new Dictionary<string, bool>();

        void LoadProfiles()
        {
            if (profileCsv == null) return;
            foreach (var row in CsvTable.Parse("Profile", profileCsv.text).Rows)
            {
                string id = row["character_id"];
                if (string.IsNullOrEmpty(id)) continue;
                bool sub = row["kind"] == "sub";
                names[id] = row["name"];
                subs[id] = sub;

                var sb = new StringBuilder();
                Line(sb, "성별", row["gender"]);
                Line(sb, "나이", row["age"]);
                Line(sb, "신체", row["body"]);
                Line(sb, "인종", row["race"]);
                Line(sb, "가족", row["family"]);
                Line(sb, "외형", row["appearance"]);
                if (sub) Line(sb, "영입", row["unlock"]);
                if (sb.Length > 0) sb.Append('\n');
                bool anyQuote = false;
                foreach (string q in row["quotes"].Split('|'))
                {
                    if (q.Trim().Length == 0) continue;
                    sb.Append("“").Append(q.Trim()).Append("”\n");
                    anyQuote = true;
                }
                if (anyQuote) sb.Append('\n');
                sb.Append(row["description"]);

                tabs[0].Add(new Entry
                {
                    label = row["name"], title = row["name"], sub = row["tagline"], body = sb.ToString().Trim(), portraitId = id, isSub = sub,
                });
            }
        }

        void Line(StringBuilder sb, string label, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            sb.Append("<color=").Append(dimColor).Append('>').Append(label).Append("</color>   ").Append(value).Append('\n');
        }

        void LoadSkills()
        {
            if (skillCsv == null) return;
            var order = new List<string>();
            var bodies = new Dictionary<string, StringBuilder>();
            foreach (var row in CsvTable.Parse("Archive_Skill", skillCsv.text).Rows)
            {
                string id = row["character_id"];
                if (string.IsNullOrEmpty(id)) continue;
                if (!bodies.TryGetValue(id, out var sb))
                {
                    bodies[id] = sb = new StringBuilder();
                    order.Add(id);
                }
                sb.Append("<size=118%><b>").Append(row["slot"]).Append("</b></size>");
                if (row["unlock"].Length > 0) sb.Append("   <size=85%><color=").Append(dimColor).Append('>').Append(row["unlock"]).Append("</color></size>");
                sb.Append('\n');
                bool two = row["name_b"].Length > 0 || row["text_b"].Length > 0;
                Branch(sb, two ? "A" : "", row["name_a"], row["text_a"]);
                if (two) Branch(sb, "B", row["name_b"], row["text_b"]);
                sb.Append('\n');
            }
            foreach (string id in order)
            {
                string name = names.TryGetValue(id, out string n) ? n : id;
                tabs[1].Add(new Entry
                {
                    label = name, title = name, sub = skillNotice, body = bodies[id].ToString().Trim(), portraitId = id,
                    isSub = subs.TryGetValue(id, out bool s) && s,
                });
            }
        }

        void Branch(StringBuilder sb, string mark, string name, string text)
        {
            if (name.Length == 0 && text.Length == 0) return;
            if (mark.Length > 0) sb.Append("<color=").Append(markColor).Append("><b>").Append(mark).Append("</b></color>  ");
            if (name.Length > 0) sb.Append("<b>").Append(name).Append("</b>\n");
            if (text.Length > 0) sb.Append(text.Replace("|", "\n")).Append('\n');
        }

        void LoadGuide()
        {
            if (guideCsv == null) return;
            string category = null;
            foreach (var row in CsvTable.Parse("Archive_Guide", guideCsv.text).Rows)
            {
                if (string.IsNullOrEmpty(row["title"])) continue;
                if (row["category"] != category)
                {
                    category = row["category"];
                    tabs[2].Add(new Entry { label = category, header = true });
                }
                tabs[2].Add(new Entry
                {
                    label = row["title"], title = row["title"], sub = category, body = row["body"].Replace("|", "\n"), showIf = row["show_if"],
                });
            }
        }
    }
}
