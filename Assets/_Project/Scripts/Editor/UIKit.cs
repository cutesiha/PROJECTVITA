using ProjectVita.Core;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// 씬 생성용 UI 부품. 무드 시안(Docs/Dev/UI_Mood/vita_mood.html, 울트라바이올렛)의 모양을 옮긴 것.
    /// 평소 겹 = 얇은 테두리 판, 작은 모노 라벨. 결정 겹 = 기울어진 판(Slab) + 딱딱한 그림자, 검열 바, 경고 테이프, 도장.
    /// DialogueSetup이 씬을 만들 때 쓴다. 그림은 Art/UI(UIArtGenerator), 색은 UITheme.
    /// 크기는 1920x1080 기준이고 시안의 px 값과 같다.
    /// </summary>
    static class UIKit
    {
        // ================================================================ 기본

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>단색 이미지. 클릭을 막지 않도록 raycastTarget은 기본으로 끈다 (대사 넘기기 클릭 판정 때문).</summary>
        public static Image Img(string name, Transform parent, Color color, bool raycast = false)
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Art/UI 그림. sliced면 9-slice (패널).</summary>
        public static Image Sprite(string name, Transform parent, string sprite, Color color, bool sliced = false, bool raycast = false)
        {
            var img = Img(name, parent, color, raycast);
            img.sprite = UIArtGenerator.Load(sprite);
            if (sliced)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f;
            }
            return img;
        }

        /// <summary>글자. bold면 에이투지체 Bold (이름, 제목), 아니면 기본 폰트 (에이투지체 Medium).</summary>
        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, TMP_FontAsset font = null, float spacing = 0f, bool bold = false)
        {
            var tmp = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font == null && bold) font = UIArtGenerator.KoreanBold;
            tmp.font = font != null ? font : TMP_Settings.defaultFontAsset;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.characterSpacing = spacing;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>영문 라벨 (IBM Plex Mono). 시안의 letter-spacing을 TMP 자간(em/100)으로 옮긴다.</summary>
        public static TextMeshProUGUI Mono(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align, float spacing = 18f, bool medium = false)
        {
            // 자간을 넓게 벌린 영문 라벨이 곳곳에 있으면 흔한 SF UI처럼 보인다. 시안 값의 절반쯤, 최대 16으로 누른다.
            spacing = Mathf.Min(spacing * 0.5f, 16f);
            var t = Text(name, parent, text, size, color, align, medium ? UIArtGenerator.MonoMedium : UIArtGenerator.Mono, spacing);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        /// <summary>제목 (Michroma). 한글은 대체 폰트로 그려진다.</summary>
        public static TextMeshProUGUI Display(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, float spacing = 20f)
        {
            var t = Text(name, parent, text, size, color, align, UIArtGenerator.Display, spacing);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        /// <summary>한 점에 붙인다 (anchor = pivot = a).</summary>
        public static void Place(RectTransform rt, Vector2 a, Vector2 pos, Vector2 size) => SetRect(rt, a, a, a, pos, size);

        public static readonly Vector2 TopLeft = new Vector2(0, 1), TopRight = new Vector2(1, 1), BottomLeft = new Vector2(0, 0),
            BottomRight = new Vector2(1, 0), Center = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1), Bottom = new Vector2(0.5f, 0),
            Left = new Vector2(0, 0.5f), Right = new Vector2(1, 0.5f);

        /// <summary>private [SerializeField]에 값을 넣는다. 필드 이름이 틀리면 바로 알 수 있게 에러를 낸다.</summary>
        public static void SetField(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Setup] {target.GetType().Name}에 '{field}' 필드가 없다.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Setup] {target.GetType().Name}에 '{field}' 필드가 없다.");
                return;
            }
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetValue(Object target, string field, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Setup] {target.GetType().Name}에 '{field}' 필드가 없다.");
                return;
            }
            set(prop);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================ 무드 시안 부품

        /// <summary>얇은 테두리 판 (평소 겹): 채우기(이 오브젝트) + 1px 테두리(자식 Line).</summary>
        public static Image FramePanel(string name, Transform parent, Color fill, Color line, bool raycast = false)
        {
            var img = Img(name, parent, fill, raycast);
            var l = Sprite("Line", img.transform, "ui_frame1", line, sliced: true);
            Stretch(l.rectTransform);
            return img;
        }

        /// <summary>
        /// 기울어진 판 (결정 겹): 단색 + UISkew(위쪽이 오른쪽으로 skew px) + 딱딱한 그림자(Shadow, shadowOffset).
        /// 그림자 알파가 0이면 마우스를 올렸을 때 나타나게 쓸 수 있다 (UIHoverFx.shadows).
        /// </summary>
        public static Image Slab(string name, Transform parent, Color color, float skew, Color? shadow = null, Vector2? shadowOffset = null, bool raycast = false, Color? outline = null)
        {
            var img = Img(name, parent, color, raycast);
            img.gameObject.AddComponent<UISkew>().Skew = skew;
            if (outline.HasValue)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = outline.Value;
                o.effectDistance = new Vector2(1.2f, -1.2f);
                o.useGraphicAlpha = false;
            }
            if (shadow.HasValue)
            {
                var s = img.gameObject.AddComponent<Shadow>();
                s.effectColor = shadow.Value;
                s.effectDistance = shadowOffset ?? new Vector2(10, -10);
                s.useGraphicAlpha = false;
            }
            return img;
        }

        /// <summary>기울기 각도(도)를 판 높이에 맞는 skew px로 바꾼다. CSS skewX(-14deg) = 14.</summary>
        public static float SkewFor(float height, float degrees) => height * Mathf.Tan(degrees * Mathf.Deg2Rad);

        public static void Rotate(RectTransform rt, float degrees) => rt.localRotation = Quaternion.Euler(0, 0, degrees);

        /// <summary>판 위의 옅은 하프톤 점 (반복).</summary>
        public static Image Halftone(Transform parent, float alpha = 0.08f)
        {
            var img = Sprite("Halftone", parent, "ui_halftone", Color.white.WithAlpha(alpha));
            img.type = Image.Type.Tiled;
            img.pixelsPerUnitMultiplier = 1f;
            Stretch(img.rectTransform);
            return img;
        }

        /// <summary>경고 테이프: 검은 바탕 + 45도 줄무늬 (반복).</summary>
        public static Image Tape(string name, Transform parent, Color? stripe = null, float stripeScale = 1.4f)
        {
            var bg = Img(name, parent, UITheme.Ink);
            var s = Sprite("Stripes", bg.transform, "ui_stripe", stripe ?? UITheme.Violet);
            s.type = Image.Type.Tiled;
            s.pixelsPerUnitMultiplier = 1f / stripeScale;
            Stretch(s.rectTransform);
            return bg;
        }

        public static Image Barcode(string name, Transform parent, Color color) => Sprite(name, parent, "ui_barcode", color);

        /// <summary>도장: 2px 테두리 + 제목 글꼴. 처음에는 투명(CanvasGroup 알파 0)이고 UIFx.StampIn으로 찍는다.</summary>
        public static RectTransform Stamp(string name, Transform parent, string text, float fontSize, Color color, Vector2 size, float rotation = -8f, Color? fill = null)
        {
            var root = Rect(name, parent);
            root.sizeDelta = size;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            if (fill.HasValue)
            {
                var bg = Img("Fill", root, fill.Value);
                Stretch(bg.rectTransform);
            }
            var frame = Sprite("Frame", root, "ui_frame", color, sliced: true);
            Stretch(frame.rectTransform);
            var t = Display("Text", root, text, fontSize, color, TextAlignmentOptions.Center, 14f);
            Stretch(t.rectTransform, 6, 2, 6, 2);
            Rotate(root, rotation);
            return root;
        }

        /// <summary>작은 칩: 단색 바탕 + 가운데 모노 글자.</summary>
        public static Image Chip(string name, Transform parent, string text, Color bg, Color fg, float fontSize = 13f, float spacing = 14f)
        {
            var img = Img(name, parent, bg);
            var t = Mono("Text", img.transform, text, fontSize, fg, TextAlignmentOptions.Center, spacing, medium: true);
            Stretch(t.rectTransform, 4, 0, 4, 0);
            return img;
        }

        /// <summary>네 모서리 꺾쇠 (대상 표시, 창 모서리). inset이 음수면 바깥으로 나간다.</summary>
        public static RectTransform Brackets(string name, Transform parent, Color color, float length = 34f, float thickness = 4f, float inset = 0f)
        {
            var root = Rect(name, parent);
            Stretch(root, inset, inset, inset, inset);
            foreach (var (corner, a) in new[] { ("TL", TopLeft), ("TR", TopRight), ("BL", BottomLeft), ("BR", BottomRight) })
            {
                var h = Img(corner + "_H", root, color);
                SetRect(h.rectTransform, a, a, a, Vector2.zero, new Vector2(length, thickness));
                var v = Img(corner + "_V", root, color);
                SetRect(v.rectTransform, a, a, a, Vector2.zero, new Vector2(thickness, length));
            }
            return root;
        }

        /// <summary>
        /// 딱딱한 그림자가 있는 큰 글자 (무드 시안의 text-shadow): 묶음 아래에 그림자 TMP, 위에 본문 TMP.
        /// 본문 글자가 바뀌면 UITextShadow가 그림자도 바꾼다. 돌려주는 것은 본문.
        /// </summary>
        public static TextMeshProUGUI ShadowText(string name, Transform parent, string text, float size, Color color, Color shadowColor,
            Vector2 offset, TMP_FontAsset font, TextAlignmentOptions align, out RectTransform group, float spacing = 0f)
        {
            group = Rect(name, parent);
            var shadow = Text("Shadow", group, text, size, shadowColor, align, font, spacing);
            shadow.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = offset;
            var main = Text("Text", group, text, size, color, align, font, spacing);
            main.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(main.rectTransform);
            var sync = group.gameObject.AddComponent<UITextShadow>();
            SetField(sync, "source", main);
            SetField(sync, "shadow", shadow);
            return main;
        }

        // ================================================================ 패널, 버튼

        /// <summary>모서리가 깎인 패널 (왼쪽 위, 오른쪽 아래). 채우기(이 오브젝트)와 테두리(자식 Line)를 따로 칠한다. cut = 16, 10, 6</summary>
        public static Image CutPanel(string name, Transform parent, int cut, Color fill, Color line, bool raycast = false)
        {
            var img = Sprite(name, parent, $"ui_cut{cut}_fill", fill, sliced: true, raycast: raycast);
            var l = Sprite("Line", img.transform, $"ui_cut{cut}_line", line, sliced: true);
            Stretch(l.rectTransform);
            return img;
        }

        /// <summary>버튼 바탕색: 그림은 흰색, 상태 색이 그대로 바탕색이 된다 (평소 → 마우스 올림 → 누름).</summary>
        public static void Colors(Button b, Color normal, Color hover, Color pressed)
        {
            var c = b.colors;
            c.normalColor = normal;
            c.highlightedColor = hover;
            c.pressedColor = pressed;
            c.selectedColor = normal; // 클릭 뒤에 강조가 남지 않게
            c.disabledColor = normal * new Color(1, 1, 1, 0.45f);
            c.colorMultiplier = 1f;
            c.fadeDuration = 0.12f;
            b.colors = c;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// <summary>
        /// 기본 버튼: 깎인 패널 + 테두리 + 글자. 마우스를 올리면 바탕이 밝아지고 테두리와 글자가 밝아진다.
        /// height &gt; 0이면 레이아웃 높이를 준다.
        /// </summary>
        public static Button Button(string name, Transform parent, string label, float fontSize, float height = 0f, int cut = 10,
            Color? accent = null)
        {
            var fill = FramePanel(name, parent, Color.white, UITheme.VioletLine, raycast: true);
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Colors(button, UITheme.Panel, UITheme.PanelHover, UITheme.Deep);
            if (height > 0f) fill.gameObject.AddComponent<LayoutElement>().preferredHeight = height;

            // 마우스를 올리면 왼쪽부터 진한 보라가 차오른다 (검열 바)
            var sweep = Img("Sweep", fill.transform, UITheme.Deep);
            Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0f, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0f, 1f, 1f);
            var edge = Img("Edge", fill.transform, UITheme.White.WithAlpha(0f));
            SetRect(edge.rectTransform, BottomLeft, TopLeft, Left, Vector2.zero, new Vector2(5, 0));
            fill.transform.Find("Line").SetAsLastSibling(); // 테두리는 차오르는 판 위에

            var text = Text("Label", fill.transform, label, fontSize, UITheme.Text, TextAlignmentOptions.Center, spacing: 6f);
            Stretch(text.rectTransform, 20, 4, 20, 4);

            var hover = fill.gameObject.AddComponent<UIHoverFx>();
            var line = fill.transform.Find("Line").GetComponent<Image>();
            SetArray(hover, "tint", new Object[] { text });
            SetValue(hover, "hoverColor", p => p.colorValue = UITheme.White);
            SetArray(hover, "lineTint", new Object[] { line });
            SetValue(hover, "lineHoverColor", p => p.colorValue = accent ?? UITheme.Violet);
            SetArray(hover, "sweep", new Object[] { sweep.rectTransform });
            SetArray(hover, "reveal", new Object[] { edge });
            edge.color = UITheme.White;
            return button;
        }

        /// <summary>
        /// 아이콘 버튼 (AUTO, SKIP, LOG, MENU): 모서리가 깎인 판 + 아이콘 + 작은 모노 라벨. 마우스를 올리면 판이 진한 보라로, 아이콘과 글자가 흰색으로.
        /// 자식 Content 안에 Line, Icon, Label이 있다 (DialogueQuickMenu가 이름으로 찾는다).
        /// </summary>
        public static Button IconButton(string name, Transform parent, string icon, string label, Vector2 size)
        {
            var fill = Sprite(name, parent, "ui_cut6_fill", Color.white, sliced: true, raycast: true);
            var le = fill.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = size.x;
            le.preferredHeight = size.y;
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Colors(button, UITheme.Panel, UITheme.Deep, UITheme.Violet);

            var content = Rect("Content", fill.transform);
            Stretch(content);
            var line = Sprite("Line", content, "ui_cut6_line", UITheme.VioletLine, sliced: true);
            Stretch(line.rectTransform);
            var iconImg = Sprite("Icon", content, icon, UITheme.Lav);
            Place(iconImg.rectTransform, Top, new Vector2(0, -10), new Vector2(24, 24));
            var text = Mono("Label", content, label, 11, UITheme.TextDim, TextAlignmentOptions.Center, 20f);
            SetRect(text.rectTransform, BottomLeft, BottomRight, Bottom, new Vector2(0, 7), new Vector2(0, 16));

            var hover = fill.gameObject.AddComponent<UIHoverFx>();
            SetArray(hover, "tint", new Object[] { iconImg, text });
            SetValue(hover, "hoverColor", p => p.colorValue = UITheme.White);
            SetArray(hover, "lineTint", new Object[] { line });
            SetValue(hover, "lineHoverColor", p => p.colorValue = UITheme.Violet);
            return button;
        }

        /// <summary>창 오른쪽 위의 닫기(X) 버튼. 마우스를 올리면 분홍빨강.</summary>
        public static Button CloseButton(Transform window)
        {
            var fill = Sprite("CloseButton", window, "ui_cut6_fill", Color.white, sliced: true, raycast: true);
            Place(fill.rectTransform, TopRight, new Vector2(-22, -20), new Vector2(48, 48));
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            Colors(button, new Color(0, 0, 0, 0), UITheme.Alert.WithAlpha(0.12f), UITheme.Alert.WithAlpha(0.25f));
            var line = Sprite("Line", fill.transform, "ui_cut6_line", UITheme.VioletLine, sliced: true);
            Stretch(line.rectTransform);
            var x = Sprite("Icon", fill.transform, "icon_close", UITheme.Lav);
            Place(x.rectTransform, Center, Vector2.zero, new Vector2(18, 18));
            var hover = fill.gameObject.AddComponent<UIHoverFx>();
            SetArray(hover, "tint", new Object[] { x });
            SetValue(hover, "hoverColor", p => p.colorValue = UITheme.Alert);
            SetArray(hover, "lineTint", new Object[] { line });
            SetValue(hover, "lineHoverColor", p => p.colorValue = UITheme.Alert.WithAlpha(0.6f));
            return button;
        }

        // ================================================================ 창

        public sealed class Window
        {
            public UIPanelAnim anim;
            public RectTransform overlay;
            public RectTransform window;
            public RectTransform body;
            public TextMeshProUGUI eyebrow;
            public TextMeshProUGUI title;
            public Button close;
        }

        /// <summary>
        /// 오버레이 창: 화면을 어둡게 덮는 바탕(페이드) + 가운데 창(살짝 올라오며 커짐).
        /// 창 = 얇은 테두리 판 + 모서리 꺾쇠 + 위쪽 경고 테이프 조각 + 머리(라벤더 모노 eyebrow, Michroma 제목 + 한글) + 구분선 + 본문(body).
        /// </summary>
        public static Window CreateWindow(Transform canvas, string name, Vector2 size, string eyebrow, string titleEn, string titleKr,
            bool closeButton, float headerHeight = 124f)
        {
            var w = new Window();
            var overlay = Img(name, canvas, UITheme.Overlay, raycast: true);
            Stretch(overlay.rectTransform);
            overlay.gameObject.AddComponent<CanvasGroup>();
            w.overlay = overlay.rectTransform;

            var win = FramePanel("Window", overlay.transform, UITheme.Panel2, UITheme.VioletLine, raycast: true);
            Place(win.rectTransform, Center, Vector2.zero, size);
            w.window = win.rectTransform;
            Brackets("Corners", win.transform, UITheme.Violet, 22f, 3f, -2f);

            var tape = Tape("Tape", win.transform);
            Place(tape.rectTransform, TopLeft, new Vector2(48, -24), new Vector2(96, 12));
            var topLine = Img("TopLine", win.transform, UITheme.Violet);
            Place(topLine.rectTransform, TopLeft, new Vector2(0, 0), new Vector2(Mathf.Min(260f, size.x * 0.3f), 4));

            w.eyebrow = Mono("Eyebrow", win.transform, eyebrow, 14, UITheme.Lav, TextAlignmentOptions.Left, 32f);
            SetRect(w.eyebrow.rectTransform, TopLeft, TopRight, TopLeft, new Vector2(160, -20), new Vector2(-220, 22));
            w.title = Display("Title", win.transform, ConfirmDialog.WindowTitle(titleEn, titleKr), 26, UITheme.White, TextAlignmentOptions.Left, 18f);
            SetRect(w.title.rectTransform, TopLeft, TopRight, TopLeft, new Vector2(48, -58), new Vector2(-120, 44));

            var sep = Img("HeaderLine", win.transform, UITheme.VioletLine);
            SetRect(sep.rectTransform, TopLeft, TopRight, TopLeft, new Vector2(0, -headerHeight), new Vector2(0, 1));

            w.body = Rect("Body", win.transform);
            Stretch(w.body, 0, 0, 0, headerHeight + 2);

            if (closeButton) w.close = CloseButton(win.transform);

            w.anim = overlay.gameObject.AddComponent<UIPanelAnim>();
            SetField(w.anim, "window", w.window);
            return w;
        }

        // ================================================================ 설정 부품

        /// <summary>
        /// 설정 줄: 왼쪽에 한글 이름(세로 가운데), 오른쪽에 조작 부품을 둘 자리(돌려줌). sub는 오브젝트 이름에만 쓴다.
        /// (예전에는 이름 아래에 작은 영문을 달았지만, 줄마다 같은 뜻을 두 번 쓰는 것이 군더더기라 뺐다.)
        /// </summary>
        public static RectTransform SettingRow(Transform parent, string label, string sub, float height = 62f)
        {
            var row = Rect("Row_" + sub, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var l = Text("Label", row, label, 24, UITheme.Text, TextAlignmentOptions.Left, spacing: 2f);
            SetRect(l.rectTransform, Left, Left, Left, new Vector2(2, 0), new Vector2(420, 34));
            var slot = Rect("Control", row);
            SetRect(slot, Right, Right, Right, Vector2.zero, new Vector2(320, height));
            return slot;
        }

        public static RectTransform GroupLabel(Transform parent, string text)
        {
            var row = Rect("Group_" + text, parent);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
            var mark = Img("Mark", row, UITheme.Violet);
            SetRect(mark.rectTransform, BottomLeft, BottomLeft, BottomLeft, new Vector2(0, 14), new Vector2(4, 16));
            var t = Text("Label", row, text, 15, UITheme.Lav, TextAlignmentOptions.BottomLeft, spacing: 2f, bold: true);
            SetRect(t.rectTransform, BottomLeft, BottomRight, BottomLeft, new Vector2(14, 10), new Vector2(-14, 24));
            var line = Img("Line", row, UITheme.VioletLine);
            SetRect(line.rectTransform, BottomLeft, BottomRight, Bottom, Vector2.zero, new Vector2(0, 1));
            return row;
        }

        /// <summary>얇은 막대 + 마름모 손잡이 슬라이더. 값 글자는 손잡이 위에 따라다닌다.</summary>
        public static (Slider, TMP_Text) Slider(RectTransform slot)
        {
            var root = Rect("Slider", slot);
            Place(root, Right, new Vector2(-6, 0), new Vector2(300, 30));
            var rail = Img("Rail", root, UITheme.Rail, raycast: true); // 막대 어디를 눌러도 되게
            SetRect(rail.rectTransform, Left, Right, Center, Vector2.zero, new Vector2(0, 3));

            // Slider는 Fill과 Handle을 부모 높이에 맞춰 늘린다. 그래서 부모를 막대 두께(3)와 높이 0으로 둔다.
            var fillArea = Rect("FillArea", root);
            SetRect(fillArea, Left, Right, Center, Vector2.zero, new Vector2(0, 3));
            var fill = Img("Fill", fillArea, UITheme.Violet);
            fill.rectTransform.sizeDelta = Vector2.zero;

            var handleArea = Rect("HandleArea", root);
            SetRect(handleArea, Left, Right, Center, Vector2.zero, Vector2.zero);
            var handle = Sprite("Handle", handleArea, "ui_diamond", UITheme.Lav, raycast: true);
            handle.rectTransform.sizeDelta = new Vector2(18, 18);
            var value = Mono("Value", handle.transform, "0", 12, UITheme.Lav, TextAlignmentOptions.Center, 4f);
            Place(value.rectTransform, Center, new Vector2(0, 22), new Vector2(80, 18));

            var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            var c = slider.colors;
            c.normalColor = Color.white;
            c.highlightedColor = new Color(1.1f, 1.1f, 1.1f, 1f);
            c.pressedColor = UITheme.Violet;
            c.selectedColor = Color.white;
            c.fadeDuration = 0.12f;
            slider.colors = c;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return (slider, value);
        }

        /// <summary>켜고 끄는 스위치 (마름모 손잡이).</summary>
        public static UIToggleSwitch Toggle(RectTransform slot)
        {
            var box = Sprite("Toggle", slot, "ui_cut6_fill", UITheme.ToggleOff, sliced: true, raycast: true);
            Place(box.rectTransform, Right, new Vector2(-6, 0), new Vector2(74, 32));
            var line = Sprite("Line", box.transform, "ui_cut6_line", UITheme.LineDim, sliced: true);
            Stretch(line.rectTransform);
            var knob = Sprite("Knob", box.transform, "ui_diamond", UITheme.TextDim);
            Place(knob.rectTransform, Center, new Vector2(-20, 0), new Vector2(22, 22));
            var glow = Sprite("Glow", knob.transform, "ui_dot", new Color(0, 0, 0, 0));
            Place(glow.rectTransform, Center, Vector2.zero, new Vector2(46, 46));
            var sw = box.gameObject.AddComponent<UIToggleSwitch>();
            SetField(sw, "fill", box);
            SetField(sw, "line", line);
            SetField(sw, "knob", knob.rectTransform);
            SetField(sw, "knobImage", knob);
            SetField(sw, "knobGlow", glow);
            return sw;
        }

        // ================================================================ 화면 효과

        /// <summary>
        /// 분위기 효과 (무드 시안): fxLayer(화면 위, UI 아래)에 노이즈, 스캔라인, 비네트. sceneLayer는 비워 둔다
        /// (시안에는 떠다니는 육각형과 먼지가 없다. 넣고 싶으면 ScreenFx의 hexes, dust를 연결한다).
        /// </summary>
        public static ScreenFx CreateScreenFx(RectTransform sceneLayer, RectTransform fxLayer)
        {
            var noise = Rect("Noise", fxLayer).gameObject.AddComponent<RawImage>();
            noise.texture = UIArtGenerator.LoadTexture("ui_noise");
            noise.color = new Color(0, 0, 0, 0.2f); // 어둡게 지글거리는 노이즈 (선형 색공간에서 흰 노이즈는 너무 밝다)
            noise.raycastTarget = false;
            Stretch(noise.rectTransform);
            var scan = Rect("Scanlines", fxLayer).gameObject.AddComponent<RawImage>();
            scan.texture = UIArtGenerator.LoadTexture("ui_scanline");
            scan.color = new Color(0, 0, 0, 0.32f);
            scan.raycastTarget = false;
            Stretch(scan.rectTransform);
            var vignette = Sprite("AmbientVignette", fxLayer, "ui_vignette", new Color(0, 0, 0, 0.7f));
            Stretch(vignette.rectTransform);

            var fx = fxLayer.gameObject.AddComponent<ScreenFx>();
            SetField(fx, "scanlines", scan);
            SetField(fx, "noise", noise);
            return fx;
        }

        /// <summary>
        /// 시안의 배경 (그림 자리): 위에서 아래로 검정 → 보라 그라데이션, 지평선 빛, 원근 격자 바닥. 진짜 배경 그림이 뜨면 그 아래에 깔린다.
        /// </summary>
        public static RectTransform MoodBackdrop(Transform parent)
        {
            var root = Rect("MoodBackdrop", parent);
            Stretch(root);
            Stretch(Img("Base", root, UITheme.Bg).rectTransform);
            var sky = Sprite("Sky", root, "ui_grad_v", UITheme.Ink);
            Stretch(sky.rectTransform, 0, 300, 0, 0);
            var glow = Sprite("HorizonGlow", root, "ui_glow", UITheme.Violet.WithAlpha(0.22f));
            Place(glow.rectTransform, Center, new Vector2(160, -80), new Vector2(2200, 560));
            var floor = Rect("Floor", root).gameObject.AddComponent<RawImage>();
            floor.texture = UIArtGenerator.LoadTexture("ui_grid");
            floor.color = UITheme.Violet.WithAlpha(0.16f);
            floor.raycastTarget = false;
            SetRect(floor.rectTransform, BottomLeft, BottomRight, Bottom, new Vector2(0, 0), new Vector2(800, 300));
            floor.uvRect = new Rect(0, 0, 2720f / 120f, 300f / 60f);
            return root;
        }

        public static Color Hex(string hex) => UITheme.Hex(hex);
    }
}
