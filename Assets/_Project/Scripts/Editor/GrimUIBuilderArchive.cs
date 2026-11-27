using System.Collections.Generic;
using ProjectVita.Menus;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// GrimUIBuilder의 자료집: 일시정지 메뉴가 있는 씬(Story, Exploration, Battle)마다
    /// 메뉴에 "자료집" 항목을 넣고 종이 문서 창(ArchivePanel)을 만든다. 다시 실행하면 창을 새로 만든다.
    /// 자료집만 다시 만들려면 Tools > Project Vita > 새 UI > 자료집 만들기.
    /// </summary>
    static partial class GrimUIBuilder
    {
        const string ArchiveItemName = "Item_ARCHIVE";

        [MenuItem("Tools/Project Vita/새 UI/자료집 만들기 (일시정지 메뉴)", priority = 62)]
        public static void ApplyArchiveMenu()
        {
            GrimArt.Generate();
            GrimArt.EnsureFonts();
            string back = EditorSceneManager.GetActiveScene().path;
            foreach (string path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                if (All<PauseMenu>().Length == 0) continue;
                AddArchivePauseItems();
                foreach (var anim in All<UIPanelAnim>())
                    if (anim.name == "PausePanel") RestyleDarkWindow(anim);
                BuildArchivePanels();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Debug.Log("[GrimUI] 자료집을 만들었다.");
        }

        /// <summary>일시정지 메뉴에 "자료집" 항목을 넣는다 (설정 위). 창 모양을 입히기 전에 불러야 다른 항목과 같은 모양이 된다.</summary>
        static void AddArchivePauseItems()
        {
            foreach (var pause in All<PauseMenu>())
            {
                var settings = GetRef<Button>(pause, "settingsButton");
                if (settings == null) continue;
                var list = settings.transform.parent;
                var old = list.Find(ArchiveItemName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                else
                {
                    // 항목 하나만큼 창을 늘린다 (Items → Body → Window)
                    var window = (RectTransform)list.parent.parent;
                    window.sizeDelta += new Vector2(0, 66);
                }
                var item = DialogueSetup.PauseItem(list, "자료집", "ARCHIVE");
                item.transform.SetSiblingIndex(settings.transform.GetSiblingIndex());
                UIKit.SetField(pause, "archiveButton", item);
            }
        }

        static void BuildArchivePanels()
        {
            foreach (var pause in All<PauseMenu>())
            {
                var item = GetRef<Button>(pause, "archiveButton");
                if (item == null) continue;
                var archive = BuildArchivePanel(pause.transform);
                UIKit.SetField(pause, "archive", archive);
                EditorUtility.SetDirty(pause);
            }
        }

        /// <summary>세로로 스크롤되는 버튼 목록. 돌려주는 Content에 버튼을 넣는다.</summary>
        static RectTransform ScrollList(string name, Transform parent, out ScrollRect scroll)
        {
            var root = UIKit.Rect(name, parent);
            scroll = root.gameObject.AddComponent<ScrollRect>();
            var view = UIKit.Img("Viewport", root, Clear, raycast: true);
            UIKit.Stretch(view.rectTransform);
            view.gameObject.AddComponent<RectMask2D>();
            var content = UIKit.Rect("Content", view.transform);
            UIKit.SetRect(content, UIKit.TopLeft, UIKit.TopRight, UIKit.Top, Vector2.zero, new Vector2(0, 100));
            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.spacing = 0;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = view.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 50f;
            return content;
        }

        static ArchivePanel BuildArchivePanel(Transform canvas)
        {
            var anim = PanelRoot(canvas, "ArchivePanel");
            var w = PaperWindow(anim, new Vector2(1540, 960), "자료집", true, 0.3f);

            // ---- 왼쪽 위: 탭
            string[] tabNames = { "인물", "전투 스킬", "안내서" };
            var tabs = UIKit.Rect("Tabs", w.body);
            UIKit.SetRect(tabs, UIKit.TopLeft, UIKit.TopLeft, UIKit.TopLeft, Vector2.zero, new Vector2(270, 50));
            var hlg = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlHeight = hlg.childControlWidth = true;
            hlg.childForceExpandHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.spacing = 4;
            var tabButtons = new List<Object>();
            var tabMarks = new List<Object>();
            foreach (string tabName in tabNames)
            {
                var b = TextButton("Tab_" + tabName, tabs, tabName, 23, PaperInk, Purple, bold: true);
                b.gameObject.AddComponent<LayoutElement>().preferredWidth = tabName.Length >= 4 ? 108 : tabName.Length == 3 ? 84 : 66;
                var mark = Brush("Mark", b.transform, Purple, 7f);
                UIKit.SetRect(mark.rectTransform, UIKit.BottomLeft, UIKit.BottomRight, UIKit.Bottom, new Vector2(0, 2), new Vector2(-6, 7));
                tabButtons.Add(b);
                tabMarks.Add(mark.gameObject);
            }
            var tabRule = Brush("TabRule", w.body, UITheme.PaperInkDim.WithAlpha(0.6f), 5f);
            UIKit.SetRect(tabRule.rectTransform, UIKit.TopLeft, UIKit.TopLeft, UIKit.TopLeft, new Vector2(0, -54), new Vector2(270, 5));

            // ---- 왼쪽: 목록
            var list = ScrollList("List", w.body, out var listScroll);
            UIKit.SetRect((RectTransform)list.parent.parent, UIKit.BottomLeft, UIKit.TopLeft, UIKit.TopLeft, new Vector2(0, -68), new Vector2(270, -68));
            var template = TextButton("EntryTemplate", list, "항목", 25, PaperInk, Purple, bold: false, align: TextAlignmentOptions.Left);
            template.gameObject.AddComponent<LayoutElement>().preferredHeight = 46;

            // ---- 가운데: 그림 자리 (인물, 전투 스킬 탭)
            var frame = GImg("Portrait", w.body, "grim_panel", new Color(0.10f, 0.09f, 0.08f), Image.Type.Sliced, 2f);
            UIKit.SetRect(frame.rectTransform, UIKit.BottomLeft, UIKit.TopLeft, UIKit.TopLeft, new Vector2(300, 0), new Vector2(410, 0));
            frame.rectTransform.localRotation = Quaternion.Euler(0, 0, 0.8f);
            var mask = UIKit.Rect("Mask", frame.transform);
            UIKit.Stretch(mask, 16, 16, 16, 16);
            mask.gameObject.AddComponent<RectMask2D>();
            var art = UIKit.Img("Art", mask, new Color(0.82f, 0.80f, 0.76f));
            UIKit.SetRect(art.rectTransform, UIKit.Top, UIKit.Top, UIKit.Top, new Vector2(0, 30), new Vector2(880, 1245));
            art.preserveAspect = true;
            var none = Txt("NoArt", frame.transform, "그림 없음", 24, BoneDim, TextAlignmentOptions.Center, true);
            UIKit.Stretch(none.rectTransform);
            var tape = GImg("Tape", frame.transform, "grim_tape", new Color(0.70f, 0.64f, 0.46f, 0.92f));
            UIKit.Place(tape.rectTransform, UIKit.Top, new Vector2(0, 16), new Vector2(150, 42));

            // ---- 오른쪽: 글
            var page = UIKit.Rect("Page", w.body);
            UIKit.Stretch(page, 740, 0, 0, 0);
            var titleText = Txt("Title", page, "제목", 42, PaperInk, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(titleText.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, Vector2.zero, new Vector2(0, 52));
            var sub = Txt("Sub", page, "", 22, UITheme.PaperInkDim, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(sub.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(2, -58), new Vector2(0, 30));
            var rule = Brush("Rule", page, UITheme.PaperInkDim.WithAlpha(0.75f), 7f);
            UIKit.SetRect(rule.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(0, -96), new Vector2(0, 7));
            var body = ScrollText("Body", page, 23, PaperInk);
            var bodyRoot = (RectTransform)body.transform.parent.parent;
            UIKit.Stretch(bodyRoot, 2, 0, 0, 116);

            var panel = anim.gameObject.AddComponent<ArchivePanel>();
            UIKit.SetField(panel, "panel", anim);
            UIKit.SetField(panel, "profileCsv", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Profile.csv"));
            UIKit.SetField(panel, "skillCsv", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Archive_Skill.csv"));
            UIKit.SetField(panel, "guideCsv", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Archive_Guide.csv"));
            UIKit.SetArray(panel, "tabButtons", tabButtons.ToArray());
            UIKit.SetArray(panel, "tabMarks", tabMarks.ToArray());
            UIKit.SetField(panel, "listRoot", list);
            UIKit.SetField(panel, "entryTemplate", template);
            UIKit.SetField(panel, "listScroll", listScroll);
            UIKit.SetField(panel, "portraitFrame", frame.gameObject);
            UIKit.SetField(panel, "portrait", art);
            UIKit.SetField(panel, "noPortrait", none.gameObject);
            UIKit.SetField(panel, "page", page);
            UIKit.SetValue(panel, "pageLeftWithPortrait", p => p.floatValue = 740f);
            UIKit.SetValue(panel, "pageLeftWide", p => p.floatValue = 300f);
            UIKit.SetField(panel, "titleText", titleText);
            UIKit.SetField(panel, "subText", sub);
            UIKit.SetField(panel, "bodyText", body);
            UIKit.SetField(panel, "bodyScroll", bodyRoot.GetComponent<ScrollRect>());
            UIKit.SetField(panel, "closeButton", w.close);
            return panel;
        }
    }
}
