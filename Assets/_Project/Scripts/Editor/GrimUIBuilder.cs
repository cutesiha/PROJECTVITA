using System.Collections.Generic;
using ProjectVita.Core;
using ProjectVita.Menus;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// "격리 기록물" UI (2026-11-26, 레퍼런스: SCP 문서, Angel Engine, Fear &amp; Hunger, 로보토미, 림버스)를 기존 씬에 입힌다.
    /// - 타이틀: 캔버스 안을 새로 만든다 (배경 사진 + 인물 + 로고 + 글자 메뉴).
    /// - 대사창, 선택지, 왼쪽 위 표시, 오른쪽 위 버튼: 있는 오브젝트의 모양만 바꾼다 (연결은 그대로).
    /// - 설정, 확인창: 낡은 종이 문서로 새로 만든다. 일시정지, 저장, 대사 기록: 검은 판으로 모양만 바꾼다.
    /// - 나머지: 보라색으로 칠해져 있던 것을 무채색으로 바꾼다 (강조로 쓰이는 것만 보라로 남김).
    /// 이 도구는 해당 부분을 다시 만든다. 손으로 고친 타이틀, 설정창, 확인창은 사라지니 필요할 때만 실행한다.
    /// </summary>
    static partial class GrimUIBuilder
    {
        static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/Title.unity", "Assets/_Project/Scenes/Story.unity",
            "Assets/_Project/Scenes/Exploration.unity", "Assets/_Project/Scenes/Battle.unity",
        };

        const string TitleBackground = "Assets/_Project/Art/Backgrounds/ward_hall.png";
        const string FigureDir = "Assets/_Project/Art/Characters/Victoria/";

        static Color Soot => UITheme.Soot;
        static Color Bone => UITheme.Bone;
        static Color BoneDim => UITheme.BoneDim;
        static Color Paper => UITheme.Paper;
        static Color PaperInk => UITheme.PaperInk;
        static Color Purple => UITheme.Purple;
        static readonly Color Clear = new Color(0, 0, 0, 0);
        /// <summary>대사창 판. 화면 보정이 어둠을 뭉개니 완전한 검정보다 조금 밝게 둔다</summary>
        static readonly Color BoxColor = new Color(0.115f, 0.105f, 0.095f, 1f);

        [MenuItem("Tools/Project Vita/새 UI/씬에 입히기 (타이틀, 대사창, 설정창)", priority = 61)]
        public static void ApplyMenu()
        {
            if (!EditorUtility.DisplayDialog("새 UI 입히기",
                    "씬 4개의 타이틀, 대사창, 설정창, 확인창을 새 모양으로 다시 만든다.\n손으로 고친 타이틀/설정창/확인창은 사라진다.", "실행", "취소")) return;
            ApplyAll();
        }

        public static void ApplyAll()
        {
            GrimArt.Generate();
            GrimArt.EnsureFonts();
            string back = EditorSceneManager.GetActiveScene().path;
            foreach (string path in Scenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyToOpenScene();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            Debug.Log("[GrimUI] 씬 4개에 새 UI를 입혔다.");
        }

        public static void ApplyToOpenScene()
        {
            AddArchivePauseItems();
            Repaint();
            RepaintFields();
            StripThinLines();
            UnifyFonts();
            foreach (var title in All<TitleMenu>()) BuildTitle(title);
            foreach (var presenter in All<StoryPresenter>()) RestyleDialogue(presenter);
            foreach (var sp in All<SettingsPanel>()) RebuildSettings(sp);
            foreach (var cd in All<ConfirmDialog>()) RebuildConfirm(cd);
            foreach (var anim in All<UIPanelAnim>())
            {
                string n = anim.name;
                if (n == "PausePanel" || n == "SaveSlotPanel" || n == "BacklogPanel" || n == "BattleLogPanel" || n == "StatusPanel") RestyleDarkWindow(anim);
            }
            foreach (var toast in All<UIToast>()) RestyleToast(toast);
            foreach (var stage in All<StoryStage>())
            {
                UIKit.SetValue(stage, "standingHeight", p => p.floatValue = 1480f);
                UIKit.SetValue(stage, "standingDrop", p => p.floatValue = 430f);
            }
            foreach (var card in All<EpisodeTitleCard>()) RestyleEpisodeCard(card);
            foreach (var hud in All<HudPanel>()) RestyleHud(hud);
            foreach (var t in All<RectTransform>())
                if (t.name == "QuickBar") RestyleQuickBar(t);
            foreach (var battle in All<ProjectVita.Battle.BattleController>()) RestyleBattle(battle);
            RestyleExploration();
            RestyleBackdrops();
            BuildExplorationPanels();
            BuildArchivePanels();
        }

        // ================================================================ 도구

        static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        static T GetRef<T>(Object target, string field) where T : Object
        {
            var prop = new SerializedObject(target).FindProperty(field);
            return prop != null ? prop.objectReferenceValue as T : null;
        }

        static void SetColor(Object target, string field, Color c) => UIKit.SetValue(target, field, p => p.colorValue = c);

        static void Kill(Transform parent, params string[] names)
        {
            foreach (string n in names)
            {
                var t = parent.Find(n);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
        }

        static void Remove<T>(GameObject go) where T : Component
        {
            foreach (var c in go.GetComponents<T>()) Object.DestroyImmediate(c);
        }

        static Image GImg(string name, Transform parent, string sprite, Color color, Image.Type type = Image.Type.Simple, float ppu = 1f, bool raycast = false)
        {
            var img = UIKit.Img(name, parent, color, raycast);
            SetSprite(img, sprite, type, ppu);
            return img;
        }

        static void SetSprite(Image img, string sprite, Image.Type type = Image.Type.Simple, float ppu = 1f)
        {
            img.sprite = GrimArt.Load(sprite);
            img.type = type;
            img.pixelsPerUnitMultiplier = ppu;
        }

        /// <summary>붓 자국. 그림 높이(96)를 height에 맞춰 줄여서 양 끝 모양이 찌그러지지 않게 한다.</summary>
        static Image Brush(string name, Transform parent, Color color, float height, bool raycast = false) =>
            GImg(name, parent, "grim_brush", color, Image.Type.Sliced, 96f / Mathf.Max(1f, height), raycast);

        static void MakeBrush(Image img, Color color, float height)
        {
            img.enabled = true;
            SetSprite(img, "grim_brush", Image.Type.Sliced, 96f / Mathf.Max(1f, height));
            img.color = color;
        }

        /// <summary>반복되는 질감 (종이, 긁힘). size는 그려질 크기(px)로, 512px마다 반복되게 uv를 맞춘다.</summary>
        static RawImage Tile(string name, Transform parent, string texture, Color color, Vector2 size)
        {
            var raw = UIKit.Rect(name, parent).gameObject.AddComponent<RawImage>();
            raw.texture = GrimArt.LoadTexture(texture);
            raw.color = color;
            raw.raycastTarget = false;
            raw.uvRect = new Rect(0.13f, 0.27f, size.x / 512f, size.y / 512f);
            return raw;
        }

        static TextMeshProUGUI Txt(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, bool bold = false, float spacing = 0f)
        {
            var tmp = UIKit.Text(name, parent, text, size, color, align, bold ? GrimArt.SerifBold : GrimArt.Serif, spacing);
            return tmp;
        }

        static void Serif(TMP_Text t, float size, Color color, bool bold = false)
        {
            t.font = bold ? GrimArt.SerifBold : GrimArt.Serif;
            t.fontSize = size;
            t.color = color;
            t.characterSpacing = 0f;
            t.fontStyle &= ~FontStyles.Bold;
            EditorUtility.SetDirty(t);
        }

        /// <summary>글자만 있는 버튼. 마우스를 올리면 글자 색이 hover로 바뀐다 (보통 보라).</summary>
        static Button TextButton(string name, Transform parent, string text, float size, Color normal, Color hover, bool bold = false,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var plate = UIKit.Img(name, parent, Clear, raycast: true);
            var label = Txt("Label", plate.transform, text, size, Color.white, align, bold);
            UIKit.Stretch(label.rectTransform);
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = label;
            TintColors(button, normal, hover);
            return button;
        }

        static void TintColors(Selectable s, Color normal, Color hover)
        {
            var c = s.colors;
            c.normalColor = normal;
            c.highlightedColor = hover;
            c.pressedColor = Color.Lerp(hover, Color.black, 0.3f);
            c.selectedColor = normal;
            c.disabledColor = normal.WithAlpha(0.35f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.1f;
            s.colors = c;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        // ================================================================ 색 바꾸기

        static readonly string[] HighlightNames = { "Sweep", "Cursor", "Chosen", "Mark", "Glow", "Edge", "Arrow", "Active", "Select", "Flash" };

        /// <summary>
        /// 씬에 저장된 보라 계열 색을 무채색으로 바꾼다. 어두운 보라 바탕은 그을린 검정, 옅은 라벤더 글자는 뼈색,
        /// 진한 보라는 강조(이름에 Sweep, Cursor, Mark 등이 있는 것)만 보라로 남기고 나머지는 검정(판)이나 뼈색(선)으로.
        /// </summary>
        static void Repaint()
        {
            foreach (var g in All<Graphic>())
            {
                var c = Neutral(g.color, g.name, out bool changed);
                if (!changed) continue;
                g.color = c;
                EditorUtility.SetDirty(g);
            }
            foreach (var s in All<Shadow>()) // Outline도 Shadow다
            {
                Color.RGBToHSV(s.effectColor, out float h, out float sat, out float v);
                if (sat < 0.22f || h < 0.62f || h > 0.82f) continue;
                s.effectColor = s is Outline ? Bone.WithAlpha(s.effectColor.a * 0.5f) : new Color(0, 0, 0, s.effectColor.a);
                EditorUtility.SetDirty(s);
            }
        }

        static Color Neutral(Color c, string name, out bool changed)
        {
            changed = false;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (s < 0.22f || h < 0.62f || h > 0.82f) return c;
            changed = true;
            if (v < 0.3f) return new Color(v * 0.52f, v * 0.48f, v * 0.44f, c.a);
            if (s < 0.45f) return new Color(Bone.r * v, Bone.g * v, Bone.b * v, c.a);
            foreach (string key in HighlightNames)
                if (name.Contains(key)) return Purple.WithAlpha(c.a);
            if (c.a < 0.7f) return Bone.WithAlpha(c.a * 0.7f);
            return new Color(0.05f, 0.045f, 0.04f, c.a);
        }

        // ================================================================ 타이틀

        static void BuildTitle(TitleMenu menu)
        {
            var canvas = (RectTransform)menu.transform;
            for (int i = canvas.childCount - 1; i >= 0; i--) Object.DestroyImmediate(canvas.GetChild(i).gameObject);

            // ---- 배경 사진
            var back = UIKit.Img("Backdrop", canvas, new Color(0.78f, 0.78f, 0.78f));
            UIKit.SetField(menu, "backdrop", back.rectTransform);
            back.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TitleBackground);
            UIKit.Stretch(back.rectTransform);

            // ---- 인물: 화면 오른쪽에 크게, 어둡게. 아래쪽은 화면 밖으로 잘린다
            var figureSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FigureDir + "Victoria_dark.png");
            var figure = UIKit.Img("Figure", canvas, new Color(0.60f, 0.60f, 0.60f));
            figure.sprite = figureSprite;
            figure.preserveAspect = true;
            UIKit.SetRect(figure.rectTransform, UIKit.BottomRight, UIKit.BottomRight, UIKit.Bottom, new Vector2(-560, -640), new Vector2(1245, 1760));
            var alts = new List<Object>();
            foreach (string n in new[] { "Victoria_dark_smile", "Victoria_dark_angry", "Victoria_glow" })
            {
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(FigureDir + n + ".png");
                if (s != null) alts.Add(s);
            }

            // ---- 어둠: 왼쪽(메뉴 자리)과 아래를 검게 눌러 준다
            var left = UIKit.Sprite("ShadeLeft", canvas, "ui_grad_h", new Color(0.02f, 0.018f, 0.016f, 0.97f));
            UIKit.SetRect(left.rectTransform, UIKit.BottomLeft, UIKit.TopLeft, UIKit.Left, Vector2.zero, new Vector2(1500, 0));
            var bottom = UIKit.Sprite("ShadeBottom", canvas, "ui_grad_v", new Color(0.02f, 0.018f, 0.016f, 0.95f));
            UIKit.SetRect(bottom.rectTransform, UIKit.BottomLeft, UIKit.BottomRight, UIKit.Bottom, Vector2.zero, new Vector2(0, 520));
            bottom.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 1f);

            // ---- 로고
            var logo = UIKit.Rect("Logo", canvas);
            UIKit.Place(logo, UIKit.TopLeft, new Vector2(132, -128), new Vector2(900, 380));
            var logoGroup = logo.gameObject.AddComponent<CanvasGroup>();
            var pre = Txt("Pre", logo, "PROJECT", 34, BoneDim, TextAlignmentOptions.TopLeft, false, 46f);
            UIKit.Place(pre.rectTransform, UIKit.TopLeft, new Vector2(8, 0), new Vector2(800, 44));
            var name = Txt("Name", logo, "VITA", 250, UITheme.White, TextAlignmentOptions.TopLeft, true, 6f);
            UIKit.Place(name.rectTransform, UIKit.TopLeft, new Vector2(-6, -34), new Vector2(900, 290));
            name.textWrappingMode = TextWrappingModes.NoWrap;
            var rule = Brush("Rule", logo, BoneDim.WithAlpha(0.8f), 12f);
            UIKit.Place(rule.rectTransform, UIKit.TopLeft, new Vector2(6, -322), new Vector2(560, 12));

            // ---- 메뉴
            var menuRoot = UIKit.Rect("Menu", canvas);
            UIKit.Place(menuRoot, UIKit.BottomLeft, new Vector2(132, 150), new Vector2(620, 400));
            var buttons = new List<Button>();
            string[] labels = { "처음부터", "이어하기", "불러오기", "설정", "종료" };
            string[] ids = { "NEW_GAME", "CONTINUE", "LOAD", "SETTINGS", "QUIT" };
            for (int i = 0; i < labels.Length; i++)
            {
                var plate = UIKit.Img("Item_" + ids[i], menuRoot, Clear, raycast: true);
                UIKit.Place(plate.rectTransform, UIKit.TopLeft, new Vector2(0, -i * 78), new Vector2(620, 74));
                plate.gameObject.AddComponent<CanvasGroup>();
                var button = plate.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                var mark = Brush("Mark", plate.transform, Purple, 62f);
                UIKit.SetRect(mark.rectTransform, UIKit.Left, UIKit.Left, UIKit.Left, new Vector2(-34, -2), new Vector2(430 + labels[i].Length * 26, 62));
                mark.rectTransform.localScale = new Vector3(0f, 1f, 1f);
                var label = Txt("Label", plate.transform, labels[i], 48, BoneDim, TextAlignmentOptions.Left, true, 4f);
                UIKit.SetRect(label.rectTransform, UIKit.Left, UIKit.Left, UIKit.Left, new Vector2(4, 0), new Vector2(600, 64));
                buttons.Add(button);
            }

            // ---- 조작 안내, 최근 기록
            var hint = Txt("Hint", canvas, "↑↓ 고르기      Enter 결정", 22, Bone.WithAlpha(0.8f), TextAlignmentOptions.BottomLeft, true);
            UIKit.Place(hint.rectTransform, UIKit.BottomLeft, new Vector2(138, 64), new Vector2(700, 28));
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            var last = UIKit.Rect("LastSave", canvas);
            UIKit.Place(last, UIKit.BottomRight, new Vector2(-70, 56), new Vector2(520, 176));
            last.localRotation = Quaternion.Euler(0, 0, 1.4f);
            var lastGroup = last.gameObject.AddComponent<CanvasGroup>();
            var slip = GImg("Slip", last, "grim_panel", Paper, Image.Type.Sliced, 2.2f);
            UIKit.Stretch(slip.rectTransform);
            var slipPaper = Tile("Paper", last, "grim_paper", Paper, new Vector2(476, 136));
            UIKit.Stretch(slipPaper.rectTransform, 22, 20, 22, 20);
            var tape = GImg("Tape", last, "grim_tape", new Color(0.72f, 0.66f, 0.48f, 0.9f));
            UIKit.Place(tape.rectTransform, UIKit.Top, new Vector2(-120, 14), new Vector2(130, 36));
            tape.rectTransform.localRotation = Quaternion.Euler(0, 0, -5f);
            var lastText = Txt("Text", last, "", 27, PaperInk, TextAlignmentOptions.Left, true);
            UIKit.Stretch(lastText.rectTransform, 40, 22, 30, 22);
            lastText.lineSpacing = 8f;

            // ---- 개발용 에피소드 선택
            var dev = TextButton("DevToggle", canvas, "에피소드 고르기 (개발용)", 22, Bone, new Color(0.72f, 0.55f, 1f), bold: true, align: TextAlignmentOptions.Right);
            UIKit.Place((RectTransform)dev.transform, UIKit.TopRight, new Vector2(-64, -48), new Vector2(320, 40));

            var panel = GImg("EpisodePanel", canvas, "grim_panel", Soot, Image.Type.Tiled, 1f, raycast: true);
            UIKit.Place(panel.rectTransform, UIKit.TopRight, new Vector2(-56, -100), new Vector2(480, 820));
            var scratch = Tile("Scratch", panel.transform, "grim_scratch", Bone.WithAlpha(0.10f), new Vector2(440, 780));
            UIKit.Stretch(scratch.rectTransform, 20, 20, 20, 20);
            var head = Txt("Header", panel.transform, "에피소드", 28, Bone, TextAlignmentOptions.Left, true);
            UIKit.SetRect(head.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(44, -36), new Vector2(-88, 40));
            var headRule = Brush("Rule", panel.transform, BoneDim.WithAlpha(0.7f), 8f);
            UIKit.SetRect(headRule.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(40, -82), new Vector2(-80, 8));
            var list = UIKit.Rect("List", panel.transform);
            UIKit.Stretch(list, 44, 40, 40, 104);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.spacing = 4;
            var template = TextButton("EpisodeButtonTemplate", list, "에피소드", 26, Bone, new Color(0.72f, 0.55f, 1f), align: TextAlignmentOptions.Left);
            template.gameObject.AddComponent<LayoutElement>().preferredHeight = 78;
            template.GetComponentInChildren<TMP_Text>().lineSpacing = 6f;

            // ---- 처음에 화면을 덮는 어둠
            var blackout = UIKit.Img("Blackout", canvas, Color.black);
            UIKit.Stretch(blackout.rectTransform);
            var blackGroup = blackout.gameObject.AddComponent<CanvasGroup>();
            blackGroup.alpha = 0f;
            blackGroup.blocksRaycasts = false;
            
            // ---- 연결
            UIKit.SetField(menu, "startButton", buttons[0]);
            UIKit.SetField(menu, "continueButton", buttons[1]);
            UIKit.SetField(menu, "loadButton", buttons[2]);
            UIKit.SetField(menu, "settingsButton", buttons[3]);
            UIKit.SetField(menu, "quitButton", buttons[4]);
            UIKit.SetField(menu, "blackout", blackGroup);
            UIKit.SetField(menu, "logo", logoGroup);
            UIKit.SetArray(menu, "lateGroups", new Object[] { hintGroup, lastGroup });
            UIKit.SetField(menu, "lastSaveText", lastText);
            UIKit.SetField(menu, "figure", figure);
            UIKit.SetField(menu, "figureNormal", figureSprite);
            UIKit.SetArray(menu, "figureAlt", alts.ToArray());
            UIKit.SetField(menu, "episodePanel", panel.gameObject);
            UIKit.SetField(menu, "episodeListRoot", list);
            UIKit.SetField(menu, "episodeButtonTemplate", template);
            UIKit.SetField(menu, "episodeToggle", dev);
            SetColor(menu, "labelNormal", BoneDim);
            SetColor(menu, "labelSelected", UITheme.White);
            EditorUtility.SetDirty(menu);
        }

        // ================================================================ 대사창

        static void RestyleDialogue(StoryPresenter presenter)
        {
            var boxGo = GetRef<GameObject>(presenter, "dialogueBox");
            if (boxGo == null) return;
            var box = (RectTransform)boxGo.transform;

            // ---- 판: 가장자리가 거친 검은 판. 얇은 테두리와 장식은 지운다
            Kill(box, "Line", "Ticks", "CornerH", "CornerV", "Scratch", "TopRule");
            UIKit.SetRect(box, UIKit.Bottom, UIKit.Bottom, UIKit.Bottom, new Vector2(0, 34), new Vector2(1600, 270));
            var boxImage = box.GetComponent<Image>();
            SetSprite(boxImage, "grim_panel", Image.Type.Tiled);
            boxImage.color = BoxColor;
            var scratch = Tile("Scratch", box, "grim_scratch", Bone.WithAlpha(0.10f), new Vector2(1560, 230));
            UIKit.Stretch(scratch.rectTransform, 20, 20, 20, 20);
            scratch.transform.SetAsFirstSibling();
            // 위쪽 가장자리의 굵고 거친 줄 (어두운 배경에서 판이 묻히지 않게)
            var topRule = Brush("TopRule", box, BoneDim.WithAlpha(0.85f), 9f);
            UIKit.SetRect(topRule.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(30, -12), new Vector2(-60, 9));
            topRule.transform.SetSiblingIndex(1);

            // ---- 화자 색 띠: 왼쪽 안쪽의 굵고 거친 세로 막대
            var accent = GetRef<Image>(presenter, "accentBar");
            if (accent != null)
            {
                SetSprite(accent, "grim_block", Image.Type.Sliced, 2f);
                UIKit.SetRect(accent.rectTransform, UIKit.Left, UIKit.Left, UIKit.Left, new Vector2(44, -14), new Vector2(9, 132));
            }

            // ---- 이름표: 테이프로 붙인 종이 쪽지
            var plateGo = GetRef<GameObject>(presenter, "namePlate");
            if (plateGo != null)
            {
                Remove<UISkew>(plateGo);
                Remove<Shadow>(plateGo);
                UIKit.SetField(presenter, "namePlateShadow", null);
                var plate = (RectTransform)plateGo.transform;
                UIKit.SetRect(plate, UIKit.TopLeft, UIKit.TopLeft, new Vector2(0f, 0.5f), new Vector2(58, 6), new Vector2(200, 66));
                plate.localRotation = Quaternion.Euler(0, 0, 1.6f);
                var plateImage = plateGo.GetComponent<Image>();
                SetSprite(plateImage, "grim_panel", Image.Type.Sliced, 3.2f);
                plateImage.color = Paper;
                var hlg = plateGo.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    hlg.padding = new RectOffset(34, 38, 12, 12);
                    hlg.spacing = 12;
                }
                var chip = GetRef<Image>(presenter, "nameChipImage");
                if (chip != null) chip.color = Clear;
                var chipText = GetRef<TMP_Text>(presenter, "nameTagText");
                if (chipText != null) Serif(chipText, 20, PaperInk);
                var nameText = GetRef<TMP_Text>(presenter, "nameText");
                if (nameText != null) Serif(nameText, 32, PaperInk, bold: true);
            }

            // ---- 본문
            var body = GetRef<TMP_Text>(presenter, "bodyText");
            if (body != null)
            {
                Serif(body, 35, UITheme.White);
                body.lineSpacing = 14f;
                UIKit.Stretch(body.rectTransform, 84, 44, 110, 62);
            }
            var cursor = GetRef<RectTransform>(presenter, "typingCursor");
            if (cursor != null && cursor.TryGetComponent(out Image cursorImage)) cursorImage.color = Bone;
            var arrow = GetRef<RectTransform>(presenter, "nextArrow");
            if (arrow != null && arrow.TryGetComponent(out Image arrowImage))
            {
                arrowImage.color = Purple;
                arrow.sizeDelta = new Vector2(20, 22);
            }
            var next = GetRef<CanvasGroup>(presenter, "nextIndicator");
            if (next != null) UIKit.Place((RectTransform)next.transform, UIKit.BottomRight, new Vector2(-44, 40), new Vector2(60, 30));

            SetColor(presenter, "speechColor", UITheme.White);
            SetColor(presenter, "narrationColor", new Color(0.74f, 0.71f, 0.63f));
            SetColor(presenter, "defaultNameColor", BoneDim);
            SetColor(presenter, "plateColor", Paper);
            SetColor(presenter, "unknownPlateColor", new Color(0.035f, 0.03f, 0.028f));
            SetColor(presenter, "nameTextColor", PaperInk);
            SetColor(presenter, "unknownNameTextColor", Bone);

            RestyleChoices(presenter);
            EditorUtility.SetDirty(presenter);
        }

        static void RestyleChoices(StoryPresenter presenter)
        {
            var backdrop = GetRef<RectTransform>(presenter, "choiceBackdrop");
            if (backdrop != null) backdrop.gameObject.SetActive(false);
            var header = GetRef<CanvasGroup>(presenter, "choiceHeader");
            if (header != null)
            {
                foreach (Transform t in header.transform)
                {
                    if (t.TryGetComponent(out TMP_Text text) && t.name == "Text") Serif(text, 26, BoneDim, bold: true);
                    else t.gameObject.SetActive(false);
                }
            }
            var dim = GetRef<CanvasGroup>(presenter, "choiceDim");
            if (dim != null)
                foreach (var g in dim.GetComponentsInChildren<Image>(true))
                    g.color = new Color(0f, 0f, 0f, Mathf.Min(g.color.a, 0.78f));

            var option = GetRef<ChoiceOptionView>(presenter, "optionTemplate");
            if (option == null) return;
            var slabT = option.transform.Find("Slab");
            if (slabT != null)
            {
                Remove<UISkew>(slabT.gameObject);
                Remove<Outline>(slabT.gameObject);
                Remove<Shadow>(slabT.gameObject);
                var slab = slabT.GetComponent<Image>();
                SetSprite(slab, "grim_panel", Image.Type.Sliced, 2.2f);
                slab.color = Soot;
            }
            foreach (var skew in option.GetComponentsInChildren<UISkew>(true)) Object.DestroyImmediate(skew);

            var sweep = option.transform.Find("Slab/Sweep");
            if (sweep != null)
            {
                var img = sweep.GetComponent<Image>();
                MakeBrush(img, Purple, 86f);
                UIKit.Stretch(img.rectTransform, 14, 10, 14, 10);
                img.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            var chosen = GetRef<RectTransform>(option, "chosenFill");
            if (chosen != null && chosen.TryGetComponent(out Image chosenImage))
            {
                SetSprite(chosenImage, "grim_panel", Image.Type.Sliced, 2.2f);
                chosenImage.color = Paper;
            }
            var keyChip = GetRef<Image>(option, "keyChip");
            if (keyChip != null) keyChip.color = Clear;
            UIKit.SetField(option, "keyChip", null);
            var keyText = GetRef<TMP_Text>(option, "keyText");
            if (keyText != null) Serif(keyText, 30, BoneDim, bold: true);
            var label = GetRef<TMP_Text>(option, "labelText");
            if (label != null) Serif(label, 31, Bone);
            var sub = GetRef<TMP_Text>(option, "subText");
            if (sub != null) sub.gameObject.SetActive(false);
            UIKit.SetField(option, "subText", null);
            var redact = GetRef<RectTransform>(option, "redactBar");
            if (redact != null && redact.TryGetComponent(out Image redactImage))
            {
                MakeBrush(redactImage, new Color(0.01f, 0.01f, 0.01f), 54f);
                foreach (Transform t in redact) t.gameObject.SetActive(false);
            }
            var stamp = GetRef<RectTransform>(option, "stamp");
            if (stamp != null) stamp.gameObject.SetActive(false);
            UIKit.SetField(option, "stamp", null);
            UIKit.SetField(option, "stampGroup", null);
            SetColor(option, "chosenText", PaperInk);
            var hover = option.GetComponent<UIHoverFx>();
            if (hover != null) SetColor(hover, "hoverColor", UITheme.White);
            EditorUtility.SetDirty(option);
        }

        /// <summary>왼쪽 위: 깜빡이는 REC를 지우고 "에피소드 · 장소"만 조용히 둔다.</summary>
        static void RestyleHud(HudPanel hud)
        {
            Kill(hud.transform, "RecDot", "Rec");
            UIKit.SetField(hud, "recDot", null);
            var ep = GetRef<TMP_Text>(hud, "episodeText");
            if (ep != null)
            {
                Serif(ep, 26, Bone, bold: true);
                UIKit.SetRect(ep.rectTransform, UIKit.TopLeft, UIKit.TopLeft, UIKit.TopLeft, Vector2.zero, new Vector2(900, 34));
            }
            var meta = GetRef<TMP_Text>(hud, "metaText");
            if (meta != null) meta.gameObject.SetActive(false);
            UIKit.SetField(hud, "metaText", null);
        }

        /// <summary>오른쪽 위 버튼: 판과 아이콘을 빼고 글자만. 켜진 것(자동, 넘기기)은 보라 붓 자국이 밑에 그어진다.</summary>
        static void RestyleQuickBar(Transform quick)
        {
            var names = new Dictionary<string, string> { { "AutoButton", "자동" }, { "SkipButton", "넘기기" }, { "LogButton", "기록" }, { "MenuButton", "메뉴" }, { "MapButton", "지도" } };
            foreach (var button in quick.GetComponentsInChildren<Button>(true))
            {
                if (!names.TryGetValue(button.name, out string text)) continue;
                var fill = button.GetComponent<Image>();
                fill.sprite = null;
                fill.color = Color.white;
                UIKit.Colors(button, Clear, Clear, Clear);
                var c = button.colors;
                c.disabledColor = Clear;
                button.colors = c;
                var le = button.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.preferredWidth = 92;
                    le.preferredHeight = 50;
                }
                var content = button.transform.Find("Content");
                if (content == null) continue;
                var line = content.Find("Line")?.GetComponent<Image>();
                var icon = content.Find("Icon");
                var label = content.Find("Label")?.GetComponent<TMP_Text>();
                if (icon != null) icon.gameObject.SetActive(false);
                if (line != null)
                {
                    MakeBrush(line, Purple.WithAlpha(0f), 30f);
                    UIKit.SetRect(line.rectTransform, UIKit.Left, UIKit.Right, UIKit.Center, new Vector2(0, -2), new Vector2(8, 30));
                    line.transform.SetAsFirstSibling();
                }
                if (label != null)
                {
                    Serif(label, 24, Bone, bold: true);
                    label.text = text;
                    label.alignment = TextAlignmentOptions.Center;
                    UIKit.Stretch(label.rectTransform);
                }
                var hover = button.GetComponent<UIHoverFx>();
                if (hover != null)
                {
                    UIKit.SetArray(hover, "tint", label != null ? new Object[] { label } : new Object[0]);
                    UIKit.SetArray(hover, "lineTint", new Object[0]);
                    SetColor(hover, "hoverColor", UITheme.White);
                }
            }
            foreach (var group in quick.GetComponentsInChildren<HorizontalLayoutGroup>(true)) group.spacing = 6;
        }

        // ================================================================ 종이 창 (설정, 확인)

        sealed class PaperWin
        {
            public RectTransform window, body;
            public TextMeshProUGUI title;
            public Button close;
        }

        /// <summary>낡은 종이 문서 창. 화면을 어둡게 덮는 바탕(panel)의 자식 Window를 새로 만든다.</summary>
        static PaperWin PaperWindow(UIPanelAnim anim, Vector2 size, string title, bool closeButton, float tilt)
        {
            var root = anim.transform;
            Kill(root, "Window");
            if (root.TryGetComponent(out Image overlay)) overlay.color = UITheme.Overlay;

            var w = new PaperWin();
            var win = GImg("Window", root, "grim_panel", Paper, Image.Type.Tiled, 1f, raycast: true);
            UIKit.Place(win.rectTransform, UIKit.Center, Vector2.zero, size);
            win.rectTransform.localRotation = Quaternion.Euler(0, 0, tilt);
            w.window = win.rectTransform;

            var paper = Tile("Paper", win.transform, "grim_paper", Paper, size - new Vector2(44, 44));
            UIKit.Stretch(paper.rectTransform, 22, 22, 22, 22);
            var stain = GImg("Stain", win.transform, "grim_stain", new Color(0.24f, 0.16f, 0.08f, 0.30f));
            UIKit.Place(stain.rectTransform, UIKit.BottomRight, new Vector2(-40, 30), new Vector2(Mathf.Min(300, size.x * 0.4f), Mathf.Min(300, size.x * 0.4f)));
            var stain2 = GImg("Stain2", win.transform, "grim_stain", new Color(0.10f, 0.08f, 0.06f, 0.22f));
            UIKit.Place(stain2.rectTransform, UIKit.TopLeft, new Vector2(-30, 40), new Vector2(240, 200));
            stain2.rectTransform.localRotation = Quaternion.Euler(0, 0, 70f);
            var tape = GImg("Tape", win.transform, "grim_tape", new Color(0.70f, 0.64f, 0.46f, 0.92f));
            UIKit.Place(tape.rectTransform, UIKit.Top, new Vector2(size.x * 0.22f, 18), new Vector2(170, 46));
            tape.rectTransform.localRotation = Quaternion.Euler(0, 0, 4f);

            w.title = Txt("Title", win.transform, title, 46, PaperInk, TextAlignmentOptions.Left, true, 2f);
            UIKit.SetRect(w.title.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(60, -48), new Vector2(-180, 60));
            var rule = Brush("TitleRule", win.transform, PaperInk, 12f);
            UIKit.SetRect(rule.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(54, -116), new Vector2(-108, 12));

            w.body = UIKit.Rect("Body", win.transform);
            UIKit.Stretch(w.body, 60, 44, 60, 140);

            if (closeButton)
            {
                var plate = UIKit.Img("CloseButton", win.transform, Clear, raycast: true);
                UIKit.Place(plate.rectTransform, UIKit.TopRight, new Vector2(-40, -40), new Vector2(64, 64));
                var icon = GImg("Icon", plate.transform, "grim_x", Color.white);
                UIKit.Place(icon.rectTransform, UIKit.Center, Vector2.zero, new Vector2(44, 44));
                w.close = plate.gameObject.AddComponent<Button>();
                w.close.targetGraphic = icon;
                TintColors(w.close, PaperInk, Purple);
            }

            UIKit.SetField(anim, "window", w.window);
            EditorUtility.SetDirty(anim);
            return w;
        }

        static void RebuildSettings(SettingsPanel sp)
        {
            var anim = GetRef<UIPanelAnim>(sp, "panel");
            if (anim == null) return;
            var w = PaperWindow(anim, new Vector2(900, 930), "설정", true, -0.5f);

            var rows = UIKit.Rect("Rows", w.body);
            UIKit.Stretch(rows);
            var vlg = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlHeight = vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            if (GetRef<RectTransform>(anim, "staggerRoot") != null) UIKit.SetField(anim, "staggerRoot", rows);

            Group(rows, "텍스트");
            var (textSpeed, textSpeedValue) = PaperSlider(Row(rows, "텍스트 속도"));
            var (autoSpeed, autoSpeedValue) = PaperSlider(Row(rows, "오토 속도"));
            var skipRead = PaperToggle(Row(rows, "읽은 대사만 스킵"));
            Group(rows, "화면");
            var scan = PaperToggle(Row(rows, "스캔라인과 화면 떨림"));
            var grain = PaperToggle(Row(rows, "노이즈"));
            var shake = PaperToggle(Row(rows, "화면 흔들림"));
            var full = PaperToggle(Row(rows, "전체 화면"));
            Group(rows, "사운드");
            var (bgm, bgmValue) = PaperSlider(Row(rows, "BGM"));
            var (sfx, sfxValue) = PaperSlider(Row(rows, "효과음"));

            UIKit.SetField(sp, "textSpeedSlider", textSpeed);
            UIKit.SetField(sp, "textSpeedValue", textSpeedValue);
            UIKit.SetField(sp, "autoSpeedSlider", autoSpeed);
            UIKit.SetField(sp, "autoSpeedValue", autoSpeedValue);
            UIKit.SetField(sp, "skipReadOnlyToggle", skipRead);
            UIKit.SetField(sp, "scanlinesToggle", scan);
            UIKit.SetField(sp, "filmGrainToggle", grain);
            UIKit.SetField(sp, "screenShakeToggle", shake);
            UIKit.SetField(sp, "fullscreenToggle", full);
            UIKit.SetField(sp, "bgmSlider", bgm);
            UIKit.SetField(sp, "bgmValue", bgmValue);
            UIKit.SetField(sp, "sfxSlider", sfx);
            UIKit.SetField(sp, "sfxValue", sfxValue);
            UIKit.SetField(sp, "closeButton", w.close);
            EditorUtility.SetDirty(sp);
        }

        static void Group(Transform rows, string text)
        {
            var row = UIKit.Rect("Group_" + text, rows);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;
            var t = Txt("Label", row, text, 22, PaperInk.WithAlpha(0.72f), TextAlignmentOptions.BottomLeft, true, 10f);
            UIKit.SetRect(t.rectTransform, UIKit.BottomLeft, UIKit.BottomRight, UIKit.BottomLeft, new Vector2(2, 14), new Vector2(0, 32));
            var mark = Brush("Mark", row, UITheme.PaperInkDim.WithAlpha(0.75f), 7f);
            UIKit.SetRect(mark.rectTransform, UIKit.BottomLeft, UIKit.BottomRight, UIKit.BottomLeft, new Vector2(0, 5), new Vector2(0, 7));
        }

        static RectTransform Row(Transform rows, string label)
        {
            var row = UIKit.Rect("Row_" + label, rows);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 62;
            var l = Txt("Label", row, label, 28, PaperInk, TextAlignmentOptions.Left, true);
            UIKit.SetRect(l.rectTransform, UIKit.Left, UIKit.Left, UIKit.Left, new Vector2(8, 0), new Vector2(430, 40));
            return row;
        }

        /// <summary>굵은 먹 막대 슬라이더. 값은 오른쪽 끝에 적힌다. 손잡이는 마우스를 올리면 보라가 된다.</summary>
        static (Slider, TMP_Text) PaperSlider(RectTransform row)
        {
            var value = Txt("Value", row, "0", 26, PaperInk, TextAlignmentOptions.Right, true);
            UIKit.SetRect(value.rectTransform, UIKit.Right, UIKit.Right, UIKit.Right, new Vector2(-6, 0), new Vector2(90, 40));
            var root = UIKit.Rect("Slider", row);
            UIKit.SetRect(root, UIKit.Right, UIKit.Right, UIKit.Right, new Vector2(-112, 0), new Vector2(260, 46));
            var rail = Brush("Rail", root, PaperInk.WithAlpha(0.28f), 14f, raycast: true);
            UIKit.SetRect(rail.rectTransform, UIKit.Left, UIKit.Right, UIKit.Center, Vector2.zero, new Vector2(0, 14));
            // 누르는 영역은 막대보다 넉넉하게
            rail.raycastPadding = new Vector4(0, -16, 0, -16);

            // Slider는 Fill과 Handle을 부모 높이에 맞춰 늘린다. 부모를 막대 두께와 높이 0으로 둔다.
            var fillArea = UIKit.Rect("FillArea", root);
            UIKit.SetRect(fillArea, UIKit.Left, UIKit.Right, UIKit.Center, Vector2.zero, new Vector2(0, 16));
            var fill = GImg("Fill", fillArea, "grim_block", PaperInk, Image.Type.Sliced, 3f);
            fill.rectTransform.sizeDelta = Vector2.zero;
            var handleArea = UIKit.Rect("HandleArea", root);
            UIKit.SetRect(handleArea, UIKit.Left, UIKit.Right, UIKit.Center, Vector2.zero, Vector2.zero);
            var handle = GImg("Handle", handleArea, "grim_block", Color.white, Image.Type.Sliced, 2.4f, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(20, 44);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            TintColors(slider, PaperInk, Purple);
            return (slider, value);
        }

        /// <summary>손으로 그린 네모 칸. 켜면 보라 X가 찍힌다.</summary>
        static UIToggleSwitch PaperToggle(RectTransform row)
        {
            var box = GImg("Toggle", row, "grim_box", PaperInk, raycast: true);
            UIKit.SetRect(box.rectTransform, UIKit.Right, UIKit.Right, UIKit.Right, new Vector2(-10, 0), new Vector2(46, 46));
            box.raycastPadding = new Vector4(-12, -8, -12, -8);
            var mark = GImg("Mark", box.transform, "grim_x", Purple);
            UIKit.Place(mark.rectTransform, UIKit.Center, new Vector2(3, 2), new Vector2(64, 64));
            var sw = box.gameObject.AddComponent<UIToggleSwitch>();
            UIKit.SetField(sw, "mark", mark.rectTransform);
            UIKit.SetField(sw, "markGraphic", mark);
            return sw;
        }

        static void RebuildConfirm(ConfirmDialog cd)
        {
            var anim = GetRef<UIPanelAnim>(cd, "panel");
            if (anim == null) return;
            var w = PaperWindow(anim, new Vector2(700, 420), "확인", false, 0.7f);
            w.title.fontSize = 38;

            // 코드가 글자를 넣는 자리라 남겨 두지만 보이지 않는다 (영문 머리글은 쓰지 않는다)
            var eyebrow = Txt("Eyebrow", w.window, "", 10, Clear, TextAlignmentOptions.Left);
            eyebrow.gameObject.SetActive(false);

            var message = Txt("Message", w.body, "", 27, PaperInk, TextAlignmentOptions.TopLeft);
            UIKit.Stretch(message.rectTransform, 4, 84, 4, 6);
            message.lineSpacing = 12f;

            var yesPlate = UIKit.Img("YesButton", w.body, Clear, raycast: true);
            UIKit.Place(yesPlate.rectTransform, UIKit.BottomRight, new Vector2(0, 0), new Vector2(210, 62));
            var yesFill = Brush("Fill", yesPlate.transform, PaperInk, 62f);
            UIKit.Stretch(yesFill.rectTransform);
            var yesLabel = Txt("Label", yesPlate.transform, "예", 26, Color.white, TextAlignmentOptions.Center, true);
            UIKit.Stretch(yesLabel.rectTransform, 10, 0, 24, 0);
            var yes = yesPlate.gameObject.AddComponent<Button>();
            yes.targetGraphic = yesLabel;
            TintColors(yes, Bone, new Color(0.76f, 0.60f, 1f));

            var no = TextButton("NoButton", w.body, "아니오", 26, PaperInk, Purple, bold: true);
            UIKit.Place((RectTransform)no.transform, UIKit.BottomRight, new Vector2(-230, 0), new Vector2(150, 62));

            UIKit.SetField(cd, "eyebrowText", eyebrow);
            UIKit.SetField(cd, "titleText", w.title);
            UIKit.SetField(cd, "messageText", message);
            UIKit.SetField(cd, "yesButton", yes);
            UIKit.SetField(cd, "yesLabel", yesLabel);
            UIKit.SetField(cd, "yesFill", yesFill);
            UIKit.SetField(cd, "noButton", no);
            EditorUtility.SetDirty(cd);
        }

        // ================================================================ 검은 창 (일시정지, 저장, 대사 기록)

        /// <summary>있는 창의 모양만 바꾼다: 거친 검은 판, 얇은 테두리와 꺾쇠와 테이프 제거, 명조 제목.</summary>
        static void RestyleDarkWindow(UIPanelAnim anim)
        {
            if (anim.TryGetComponent(out Image overlay)) overlay.color = UITheme.Overlay;
            var win = anim.transform.Find("Window");
            if (win == null) return;
            Kill(win, "Line", "Corners", "Tape", "TopLine", "Scratch");
            var image = win.GetComponent<Image>();
            SetSprite(image, "grim_panel", Image.Type.Tiled);
            image.color = BoxColor;
            var size = ((RectTransform)win).sizeDelta;
            var scratch = Tile("Scratch", win, "grim_scratch", Bone.WithAlpha(0.09f), size - new Vector2(40, 40));
            UIKit.Stretch(scratch.rectTransform, 20, 20, 20, 20);
            scratch.transform.SetAsFirstSibling();

            var eyebrow = win.Find("Eyebrow");
            if (eyebrow != null) eyebrow.gameObject.SetActive(false);
            var title = win.Find("Title")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                Serif(title, 42, Bone, bold: true);
                // 씬에 저장된 제목에서 영문 꼬리표를 뗀다 ("<b>일시정지</b> ... PAUSED" -> "일시정지")
                var m = System.Text.RegularExpressions.Regex.Match(title.text, "<b>(.*?)</b>");
                if (m.Success) title.text = m.Groups[1].Value;
                UIKit.SetRect(title.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(56, -44), new Vector2(-180, 56));
            }
            var headerLine = win.Find("HeaderLine")?.GetComponent<Image>();
            if (headerLine != null)
            {
                MakeBrush(headerLine, BoneDim.WithAlpha(0.7f), 9f);
                UIKit.SetRect(headerLine.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(48, -116), new Vector2(-96, 9));
            }
            var close = win.Find("CloseButton");
            if (close != null)
            {
                Kill(close, "Line");
                if (close.TryGetComponent(out Image closeFill)) closeFill.sprite = null;
                var icon = close.Find("Icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    SetSprite(icon, "grim_x");
                    icon.color = Bone;
                    icon.rectTransform.sizeDelta = new Vector2(36, 36);
                }
                var hover = close.GetComponent<UIHoverFx>();
                if (hover != null)
                {
                    UIKit.SetArray(hover, "lineTint", new Object[0]);
                    SetColor(hover, "hoverColor", Purple);
                }
                if (close.TryGetComponent(out Button closeButton)) UIKit.Colors(closeButton, Clear, Clear, Clear);
            }

            // 창 안의 글자는 명조로
            foreach (var t in win.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t == title) continue;
                bool bold = t.font != null && (t.font.name.Contains("Bold") || t.font.name.Contains("Michroma"));
                t.font = bold ? GrimArt.SerifBold : GrimArt.Serif;
                t.characterSpacing = Mathf.Min(t.characterSpacing, 2f);
                EditorUtility.SetDirty(t);
            }

            // 일시정지 메뉴 항목: 기울어진 판 대신 보라 붓 자국
            foreach (var slab in win.GetComponentsInChildren<Image>(true))
            {
                var go = slab.gameObject;
                if (go.name != "Slab" || go.transform.parent == null || !go.transform.parent.name.StartsWith("Item_")) continue;
                float h = Mathf.Max(30f, slab.rectTransform.rect.height);
                MakeBrush(slab, Purple.WithAlpha(slab.color.a), h);
                foreach (Transform child in go.transform)
                    if (child.TryGetComponent(out Image childImage)) childImage.enabled = false;
            }
        }

        /// <summary>에피소드 카드: 영문 도장과 경고 테이프를 빼고 명조 글자만 남긴다.</summary>
        static void RestyleEpisodeCard(EpisodeTitleCard card)
        {
            foreach (var t in card.GetComponentsInChildren<Transform>(true))
                if (t.name == "Stamp" || t.name == "Tape" || t.name == "Halftone") t.gameObject.SetActive(false);
            foreach (var img in card.GetComponentsInChildren<Image>(true))
                if (img.name == "Edge") img.color = BoneDim.WithAlpha(img.color.a);
            foreach (var t in card.GetComponentsInChildren<TMP_Text>(true))
            {
                t.font = GrimArt.SerifBold;
                t.characterSpacing = Mathf.Min(t.characterSpacing, 6f);
                EditorUtility.SetDirty(t);
            }
            foreach (var skew in card.GetComponentsInChildren<UISkew>(true)) Object.DestroyImmediate(skew);
        }

        static void RestyleToast(UIToast toast)
        {
            var box = GetRef<RectTransform>(toast, "box");
            if (box == null) return;
            Remove<UISkew>(box.gameObject);
            Remove<Outline>(box.gameObject);
            Remove<Shadow>(box.gameObject);
            if (box.TryGetComponent(out Image image))
            {
                SetSprite(image, "grim_panel", Image.Type.Sliced, 3f);
                image.color = Paper;
            }
            var text = GetRef<TMP_Text>(toast, "text");
            if (text != null) Serif(text, 24, PaperInk, bold: true);
        }
    }
}
