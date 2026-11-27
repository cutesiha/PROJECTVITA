using System.Collections.Generic;
using ProjectVita.Exploration;
using ProjectVita.Menus;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// GrimUIBuilder의 탐색 화면 창: 퀘스트 목록, 인물 기록. 탐색 씬(ExplorationController가 있는 씬)에만 만든다.
    /// 오른쪽 위에 "퀘스트", "인물" 버튼을 지도 버튼 옆에 두고, 창은 낡은 종이 문서다. 다시 실행하면 창을 새로 만든다.
    /// </summary>
    static partial class GrimUIBuilder
    {
        static void BuildExplorationPanels()
        {
            foreach (var controller in All<ExplorationController>())
            {
                var pause = All<PauseMenu>();
                var mapButton = GetRef<Button>(controller, "mapButton");
                if (pause.Length == 0 || mapButton == null) continue;
                var canvas = pause[0].transform;
                var bar = mapButton.transform.parent;

                var questButton = BarButton(bar, mapButton, "QuestButton", "퀘스트");
                var profileButton = BarButton(bar, mapButton, "ProfileButton", "인물");
                questButton.transform.SetSiblingIndex(mapButton.transform.GetSiblingIndex());
                profileButton.transform.SetSiblingIndex(mapButton.transform.GetSiblingIndex());
                if (bar is RectTransform barRect) barRect.sizeDelta = new Vector2(Mathf.Max(barRect.sizeDelta.x, 620f), barRect.sizeDelta.y);

                var quest = BuildQuestPanel(canvas, questButton);
                var profile = BuildProfilePanel(canvas, profileButton);

                // Esc가 일시정지 메뉴보다 이 창들을 먼저 닫게
                var extras = new List<Object>();
                var prop = new SerializedObject(pause[0]).FindProperty("extraPanels");
                for (int i = 0; i < prop.arraySize; i++)
                {
                    var o = prop.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (o != null && !(o is QuestLogPanel) && !(o is ProfilePanel)) extras.Add(o);
                }
                extras.Add(quest);
                extras.Add(profile);
                UIKit.SetArray(pause[0], "extraPanels", extras.ToArray());

                // 조작 안내에 새 키를 적는다
                foreach (var t in All<RectTransform>())
                {
                    if (t.name != "ControlsHint") continue;
                    var text = t.Find("Text")?.GetComponent<TMP_Text>();
                    if (text != null) text.text = "클릭 조사  ·  M 지도  ·  Q 퀘스트  ·  C 인물";
                }
            }
        }

        /// <summary>지도 버튼을 복제해서 같은 모양의 버튼을 만든다 (있으면 다시 만든다).</summary>
        static Button BarButton(Transform bar, Button source, string name, string label)
        {
            Kill(bar, name);
            var go = Object.Instantiate(source.gameObject, bar);
            go.name = name;
            var button = go.GetComponent<Button>();
            button.interactable = true;
            var text = go.transform.Find("Content/Label")?.GetComponent<TMP_Text>();
            if (text != null) text.text = label;
            var le = go.GetComponent<LayoutElement>();
            if (le != null) le.preferredWidth = label.Length >= 3 ? 110 : 92;
            return button;
        }

        static UIPanelAnim PanelRoot(Transform canvas, string name)
        {
            Kill(canvas, name);
            var overlay = UIKit.Img(name, canvas, UITheme.Overlay, raycast: true);
            UIKit.Stretch(overlay.rectTransform);
            overlay.gameObject.AddComponent<CanvasGroup>();
            return overlay.gameObject.AddComponent<UIPanelAnim>();
        }

        /// <summary>세로로 스크롤되는 글 칸. 돌려주는 글자(TMP)에 내용을 넣으면 길이에 맞춰 늘어난다.</summary>
        static TextMeshProUGUI ScrollText(string name, Transform parent, float fontSize, Color color)
        {
            var root = UIKit.Rect(name, parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            var view = UIKit.Img("Viewport", root, Clear, raycast: true);
            UIKit.Stretch(view.rectTransform);
            view.gameObject.AddComponent<RectMask2D>();
            var text = Txt("Text", view.transform, "", fontSize, color, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(text.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.Top, Vector2.zero, new Vector2(0, 100));
            text.lineSpacing = 10f;
            var fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = view.rectTransform;
            scroll.content = text.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 50f;
            return text;
        }

        static QuestLogPanel BuildQuestPanel(Transform canvas, Button open)
        {
            var anim = PanelRoot(canvas, "QuestPanel");
            var w = PaperWindow(anim, new Vector2(1180, 900), "퀘스트", true, 0.4f);
            var list = ScrollText("List", w.body, 27, PaperInk);
            UIKit.Stretch((RectTransform)list.transform.parent.parent, 0, 0, 380, 0);
            var dev = Txt("Dev", w.body, "", 20, UITheme.PaperInkDim, TextAlignmentOptions.TopLeft);
            UIKit.SetRect(dev.rectTransform, UIKit.BottomRight, UIKit.TopRight, UIKit.TopRight, Vector2.zero, new Vector2(350, 0));
            dev.lineSpacing = 6f;

            var panel = anim.gameObject.AddComponent<QuestLogPanel>();
            UIKit.SetField(panel, "panel", anim);
            UIKit.SetField(panel, "questCsv", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Quest.csv"));
            UIKit.SetField(panel, "listText", list);
            UIKit.SetField(panel, "devText", dev);
            UIKit.SetField(panel, "openButton", open);
            UIKit.SetField(panel, "closeButton", w.close);
            return panel;
        }

        static ProfilePanel BuildProfilePanel(Transform canvas, Button open)
        {
            var anim = PanelRoot(canvas, "ProfilePanel");
            var w = PaperWindow(anim, new Vector2(1480, 940), "인물 기록", true, -0.4f);

            // ---- 왼쪽: 이름 목록
            var names = UIKit.Rect("Names", w.body);
            UIKit.SetRect(names, UIKit.BottomLeft, UIKit.TopLeft, UIKit.TopLeft, Vector2.zero, new Vector2(250, 0));
            var vlg = names.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.spacing = 2;
            var template = TextButton("NameTemplate", names, "이름", 27, PaperInk, Purple, bold: true, align: TextAlignmentOptions.Left);
            template.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;

            // ---- 가운데: 그림 자리
            var frame = GImg("Portrait", w.body, "grim_panel", new Color(0.10f, 0.09f, 0.08f), Image.Type.Sliced, 2f);
            UIKit.SetRect(frame.rectTransform, UIKit.BottomLeft, UIKit.TopLeft, UIKit.TopLeft, new Vector2(280, 0), new Vector2(420, 0));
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
            var right = UIKit.Rect("Page", w.body);
            UIKit.Stretch(right, 740, 0, 0, 0);
            var nameText = Txt("Name", right, "이름", 44, PaperInk, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(nameText.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, Vector2.zero, new Vector2(0, 54));
            var tagline = Txt("Tagline", right, "", 23, UITheme.PaperInkDim, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(tagline.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(2, -58), new Vector2(0, 30));
            var rule = Brush("Rule", right, UITheme.PaperInkDim.WithAlpha(0.75f), 7f);
            UIKit.SetRect(rule.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(0, -96), new Vector2(0, 7));
            var info = Txt("Info", right, "", 22, PaperInk, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(info.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(2, -114), new Vector2(0, 190));
            info.lineSpacing = 8f;
            var quote = Txt("Quotes", right, "", 23, PaperInk, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(quote.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(2, -312), new Vector2(0, 130));
            quote.lineSpacing = 8f;
            var body = ScrollText("Body", right, 22, PaperInk);
            UIKit.Stretch((RectTransform)body.transform.parent.parent, 2, 0, 0, 452);

            var panel = anim.gameObject.AddComponent<ProfilePanel>();
            UIKit.SetField(panel, "panel", anim);
            UIKit.SetField(panel, "profileCsv", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Data/Profile.csv"));
            UIKit.SetField(panel, "listRoot", names);
            UIKit.SetField(panel, "nameTemplate", template);
            UIKit.SetField(panel, "portrait", art);
            UIKit.SetField(panel, "noPortrait", none.gameObject);
            UIKit.SetField(panel, "nameText", nameText);
            UIKit.SetField(panel, "taglineText", tagline);
            UIKit.SetField(panel, "infoText", info);
            UIKit.SetField(panel, "quoteText", quote);
            UIKit.SetField(panel, "bodyText", body);
            UIKit.SetField(panel, "openButton", open);
            UIKit.SetField(panel, "closeButton", w.close);
            return panel;
        }
    }
}
