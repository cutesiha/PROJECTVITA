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
    /// 인물 기록 (탐색 화면의 "인물" 버튼 또는 C). Data/Profile.csv의 내용을 종이 문서로 보여 준다.
    /// 왼쪽에 이름 목록, 오른쪽에 그림 자리 + 신상 + 대사 + 소개. 그림은 대화 캐릭터의 기본 표정(Art/Characters/{id}/{id}_default.png)이다.
    /// 주연은 항상 보이고, 서브 캐릭터는 영입($recruit_{id})한 뒤에 보인다 (개발 빌드에서는 전부 보인다).
    /// </summary>
    public sealed class ProfilePanel : MonoBehaviour, IClosablePanel
    {
        [SerializeField] UIPanelAnim panel;
        [SerializeField] TextAsset profileCsv;
        [SerializeField] RectTransform listRoot;
        [SerializeField] Button nameTemplate;
        [SerializeField] Image portrait;
        [SerializeField] GameObject noPortrait;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text taglineText;
        [SerializeField] TMP_Text infoText;
        [SerializeField] TMP_Text quoteText;
        [SerializeField] TMP_Text bodyText;
        [SerializeField] Button openButton;
        [SerializeField] Button closeButton;

        sealed class Profile
        {
            public string id, kind, name, gender, body, age, race, family, tagline, quotes, description, unlock;
        }

        readonly List<Profile> profiles = new List<Profile>();
        readonly List<GameObject> spawned = new List<GameObject>();
        DialogueRunner runner;
        string shownId;

        public bool IsOpen => panel != null && panel.IsShown;

        void Awake()
        {
            if (profileCsv != null)
            {
                foreach (var row in CsvTable.Parse("Profile", profileCsv.text).Rows)
                {
                    if (string.IsNullOrEmpty(row["character_id"])) continue;
                    profiles.Add(new Profile
                    {
                        id = row["character_id"], kind = row["kind"], name = row["name"], gender = row["gender"], body = row["body"], age = row["age"],
                        race = row["race"], family = row["family"], tagline = row["tagline"], quotes = row["quotes"],
                        description = row["description"], unlock = row["unlock"],
                    });
                }
            }
            if (nameTemplate != null) nameTemplate.gameObject.SetActive(false);
            if (openButton != null) openButton.onClick.AddListener(Toggle);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            panel.HideInstant();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.cKey.wasPressedThisFrame) return;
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
            BuildList();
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

        bool Visible(Profile p) => p.kind != "sub" || Debug.isDebugBuild || GameProgress.Recruited(p.id);

        void BuildList()
        {
            foreach (var go in spawned) Destroy(go);
            spawned.Clear();
            Profile first = null, keep = null;
            foreach (var p in profiles)
            {
                if (!Visible(p) || nameTemplate == null) continue;
                first ??= p;
                if (p.id == shownId) keep = p;
                var button = Instantiate(nameTemplate, listRoot);
                button.gameObject.SetActive(true);
                button.name = "Name_" + p.id;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = p.kind == "sub" ? $"{p.name}  <size=70%>서브</size>" : p.name;
                var target = p;
                button.onClick.AddListener(() =>
                {
                    Show(target);
                    EventSystem.current?.SetSelectedGameObject(null);
                });
                spawned.Add(button.gameObject);
            }
            Show(keep ?? first);
        }

        void Show(Profile p)
        {
            if (p == null) return;
            shownId = p.id;
            var sprite = AssetCatalog.Instance.FindCharacter(p.id)?.GetExpression(AssetCatalog.CharacterEntry.DefaultExpression, out _);
            if (portrait != null)
            {
                portrait.sprite = sprite;
                portrait.enabled = sprite != null;
                portrait.preserveAspect = true;
            }
            if (noPortrait != null) noPortrait.SetActive(sprite == null);
            if (nameText != null) nameText.text = p.name;
            if (taglineText != null) taglineText.text = p.tagline;

            var info = new StringBuilder();
            Line(info, "성별", p.gender);
            Line(info, "나이", p.age);
            Line(info, "신체", p.body);
            Line(info, "인종", p.race);
            Line(info, "가족", p.family);
            if (p.kind == "sub") Line(info, "영입", p.unlock);
            if (infoText != null) infoText.text = info.ToString();

            var quotes = new StringBuilder();
            foreach (string q in p.quotes.Split('|'))
                if (q.Trim().Length > 0) quotes.Append("“").Append(q.Trim()).Append("”\n");
            if (quoteText != null) quoteText.text = quotes.ToString().TrimEnd();
            if (bodyText != null) bodyText.text = string.IsNullOrEmpty(p.description) ? "<alpha=#88>아직 기록이 없다." : p.description;
        }

        static void Line(StringBuilder sb, string label, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            sb.Append("<alpha=#CC>").Append(label).Append("<alpha=#FF>   ").Append(value).Append('\n');
        }
    }
}
