using System.Text.RegularExpressions;
using ProjectVita.Battle;
using ProjectVita.Core;
using ProjectVita.Exploration;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// GrimUIBuilder의 전투, 탐색 화면 부분. 있는 오브젝트의 모양만 바꾼다 (스크립트 연결과 배치는 그대로).
    /// 전투: 적 = 어두운 칸 + 종이 이름표, 아군 = 거친 검은 판, 스킬 = 종이 카드(마우스를 올리면 보라 붓 자국), 적 정보와 결과 = 종이 문서,
    ///       교전 배너 = 흑백 경고 테이프 + 종이 판. 탐색: 표식 = 손으로 그린 동그라미 + 종이 이름표, 지도 = 검은 판.
    /// </summary>
    static partial class GrimUIBuilder
    {
        static Color InkDim => UITheme.PaperInkDim;
        static readonly Color BarBack = new Color(0.20f, 0.19f, 0.17f, 1f);
        /// <summary>전투 화면의 어두운 판. 배경이 검을 때도 판이 보이게 대사창보다 조금 밝다</summary>
        static readonly Color PanelLight = new Color(0.30f, 0.28f, 0.25f, 1f);

        // ================================================================ 공통

        static Transform F(Transform root, string path) => root != null ? root.Find(path) : null;

        static Image Im(Transform root, string path)
        {
            var t = path == null ? root : F(root, path);
            return t != null ? t.GetComponent<Image>() : null;
        }

        static TMP_Text Tx(Transform root, string path, float size, Color color, bool bold = true, string text = null)
        {
            var t = F(root, path);
            if (t == null || !t.TryGetComponent(out TMP_Text tmp)) return null;
            Serif(tmp, size, color, bold);
            if (text != null) tmp.text = text;
            return tmp;
        }

        static void Off(Transform root, params string[] paths)
        {
            foreach (string p in paths)
            {
                var t = F(root, p);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        static void PanelSprite(Image img, Color color, float ppu, bool tiled = false)
        {
            if (img == null) return;
            img.enabled = true;
            SetSprite(img, "grim_panel", tiled ? Image.Type.Tiled : Image.Type.Sliced, tiled ? 1f : ppu);
            img.color = color;
        }

        static void BlockSprite(Image img, Color color, float ppu = 3f)
        {
            if (img == null) return;
            SetSprite(img, "grim_block", Image.Type.Sliced, ppu);
            img.color = color;
        }

        static void BrushOf(Image img, Color color, float height)
        {
            if (img == null) return;
            img.enabled = true;
            MakeBrush(img, color, height);
        }

        /// <summary>종이 질감을 판 안에 한 겹 깐다 (이미 있으면 다시 만든다).</summary>
        static void AddPaper(Transform panel, Vector2 size, float inset = 20f)
        {
            Kill(panel, "Paper");
            var paper = Tile("Paper", panel, "grim_paper", Paper, size - new Vector2(inset * 2f, inset * 2f));
            UIKit.Stretch(paper.rectTransform, inset, inset, inset, inset);
            paper.transform.SetAsFirstSibling();
            if (paper.TryGetComponent(out LayoutElement le)) le.ignoreLayout = true;
        }

        static void AddScratch(Transform panel, Vector2 size)
        {
            Kill(panel, "Scratch");
            var scratch = Tile("Scratch", panel, "grim_scratch", Bone.WithAlpha(0.09f), size - new Vector2(40, 40));
            UIKit.Stretch(scratch.rectTransform, 20, 20, 20, 20);
            scratch.transform.SetAsFirstSibling();
        }

        /// <summary>
        /// 씬 전체: 기울이기(UISkew), 얇은 테두리(Outline), 판 그림자(Shadow)를 떼고, 얇은 선 그림(ui_frame, *_line)과 모서리 꺾쇠를 숨긴다.
        /// 스크립트가 색을 넣는 것이 있어서 오브젝트는 지우지 않고 그림만 끈다.
        /// </summary>
        static void StripThinLines()
        {
            foreach (var c in All<UISkew>()) Object.DestroyImmediate(c);
            foreach (var c in All<Shadow>()) Object.DestroyImmediate(c); // Outline 포함
            foreach (var img in All<Image>())
            {
                string sprite = img.sprite != null ? img.sprite.name : "";
                if (sprite.StartsWith("ui_frame") || sprite.EndsWith("_line") || sprite == "ui_halftone") img.enabled = false;
            }
            foreach (var t in All<RectTransform>())
                if (t.name == "Corners") t.gameObject.SetActive(false);
        }

        /// <summary>글자를 전부 명조로 맞춘다. 영문 모노/미크로마 라벨은 굵은 명조로. 너무 작은 글자는 17까지 키운다 (노이즈 속에서 읽히게).</summary>
        static void UnifyFonts()
        {
            var serif = GrimArt.Serif;
            var serifBold = GrimArt.SerifBold;
            foreach (var t in All<TMP_Text>())
            {
                if (t.GetComponent<ProjectVita.Story.DevOverlay>() != null || t.font == null) continue;
                if (t.font != serif && t.font != serifBold)
                {
                    string n = t.font.name;
                    bool bold = n.Contains("Bold") || n.Contains("Michroma") || n.Contains("Mono") || (t.fontStyle & FontStyles.Bold) != 0;
                    t.font = bold ? serifBold : serif;
                    t.fontStyle &= ~FontStyles.Bold;
                }
                t.characterSpacing = Mathf.Min(t.characterSpacing, 4f);
                if (!t.enableAutoSizing && t.fontSize < 17f) t.fontSize = 17f;
                EditorUtility.SetDirty(t);
            }
        }

        static readonly string[] HighlightFields = { "hover", "current", "pulse", "glow", "sweep", "select", "active", "cursor" };

        /// <summary>스크립트 인스펙터에 저장된 보라 계열 색도 무채색으로 (강조에 쓰는 것만 보라로 남김).</summary>
        static void RepaintFields()
        {
            foreach (var mb in All<MonoBehaviour>())
            {
                if (mb == null) continue;
                string ns = mb.GetType().Namespace ?? "";
                if (!ns.StartsWith("ProjectVita")) continue;
                var so = new SerializedObject(mb);
                var prop = so.GetIterator();
                bool any = false;
                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.Color) continue;
                    var c = prop.colorValue;
                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    if (s < 0.22f || h < 0.62f || h > 0.82f) continue;
                    string lower = prop.name.ToLowerInvariant();
                    bool highlight = false;
                    foreach (string key in HighlightFields) highlight |= lower.Contains(key);
                    Color to = highlight ? Purple.WithAlpha(Mathf.Max(c.a, 0.3f))
                        : v < 0.3f ? new Color(v * 0.52f, v * 0.48f, v * 0.44f, c.a)
                        : s < 0.45f ? new Color(Bone.r * v, Bone.g * v, Bone.b * v, c.a)
                        : Bone.WithAlpha(c.a);
                    prop.colorValue = to;
                    any = true;
                }
                if (any) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>글자 안에 박아 둔 색 태그(옛 라벤더 등)를 흐린 뼈색으로 바꾼다.</summary>
        static void FixColorTags(TMP_Text t)
        {
            if (t == null) return;
            t.text = Regex.Replace(t.text, "<color=#[0-9A-Fa-f]{6,8}>", $"<color={UITheme.ToHex(BoneDim)}>");
        }

        /// <summary>배경 그림이 없을 때 보이는 바탕: 보라 빛과 격자 바닥을 빼고 검정에 가까운 어둠만 남긴다.</summary>
        static void RestyleBackdrops()
        {
            foreach (var t in All<RectTransform>())
            {
                if (t.name != "MoodBackdrop") continue;
                foreach (var g in t.GetComponentsInChildren<Graphic>(true))
                {
                    if (g.name == "Floor") g.enabled = false;
                    else if (g.name == "HorizonGlow") g.color = new Color(0.30f, 0.28f, 0.24f, 0.22f);
                    else g.color = new Color(0.02f, 0.018f, 0.016f, g.color.a);
                    EditorUtility.SetDirty(g);
                }
            }
        }

        // ================================================================ 전투

        static void RestyleBattle(BattleController bc)
        {
            var root = bc.transform;

            // ---- 적 카드: 어두운 칸 + 테이프로 붙인 종이 이름표
            var enemy = F(root, "ShakeRoot/EnemyRow/EnemyTemplate/Body");
            if (enemy != null)
            {
                PanelSprite(Im(enemy, "Art"), PanelLight, 1.7f);
                Off(enemy, "Art/PortraitLabel", "Art/Halftone");
                var holder = Im(enemy, "Art/Placeholder");
                if (holder != null) holder.color = Bone.WithAlpha(0.85f);
                var plate = Im(enemy, "Plate");
                PanelSprite(plate, Paper, 3f);
                if (plate != null) plate.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.4f);
                Tx(enemy, "Plate/Name", 25, PaperInk);
                Tx(enemy, "Plate/TypeChip/Type", 17, InkDim);
                BrushOf(Im(enemy, "Plate/DownBar"), new Color(0.02f, 0.02f, 0.02f), 50f);
                Tx(enemy, "Plate/DownBar/Text", 22, Bone, true, "제압");
                StyleHpBar(enemy, 16f);
                Tx(enemy, "HpText", 18, BoneDim);
                Tx(enemy, "Status/ChipTemplate", 18, Bone);
                StyleTargetMarks(enemy);
                StylePopups(enemy);
            }

            // ---- 아군 카드: 거친 검은 판
            var ally = F(root, "ShakeRoot/AllyRow/AllyTemplate");
            if (ally != null)
            {
                var body = F(ally, "Body");
                PanelSprite(Im(body, "Panel"), PanelLight, 2.2f);
                var face = Im(body, "Face");
                if (face != null) face.color = new Color(0.05f, 0.045f, 0.04f);
                var sil = Im(body, "Face/Placeholder");
                if (sil != null) sil.color = BarBack;
                Tx(body, "NameRow/Name", 27, Bone);
                Tx(body, "NameRow/Id", 17, BoneDim, false);
                StyleHpBar(body, 13f);
                Tx(body, "HpText", 18, BoneDim);
                Tx(body, "Status/ChipTemplate", 18, Bone);
                BlockSprite(Im(body, "Gauge/Pip"), Bone);
                StylePopups(body);
                BlockSprite(Im(ally, "ActiveTab"), Purple, 2f);
                Off(ally, "ActiveTab/Text");
                var view = ally.GetComponent<BattleUnitView>();
                if (view != null) UIKit.SetValue(view, "activeOffset", p => p.vector2Value = new Vector2(22f, 0f));
            }

            // ---- 위쪽: 라운드, 행동 순서
            foreach (Transform tag in F(root, "BattleTags") ?? root)
            {
                if (tag.name != "Tag") continue;
                if (tag.TryGetComponent(out Image tagImage)) tagImage.color = Clear;
                Tx(tag, "Text", 22, Bone, true, "");
            }
            var order = F(root, "OrderBar");
            if (order != null)
            {
                Tx(order, "Label", 19, BoneDim);
                Tx(order, "ChipTemplate/Arrow", 20, BoneDim);
                // 붓 자국은 자식으로 둔다 (Body에 그림을 넣으면 레이아웃이 그림 크기만큼 칸을 벌린다)
                var chipBody = F(order, "ChipTemplate/Body");
                var chip = F(order, "ChipTemplate")?.GetComponent<BattleOrderChip>();
                if (chipBody != null && chip != null)
                {
                    var bodyImage = chipBody.GetComponent<Image>();
                    bodyImage.sprite = null;
                    bodyImage.color = Clear;
                    Kill(chipBody, "Brush");
                    var brush = Brush("Brush", chipBody, Clear, 44f);
                    UIKit.Stretch(brush.rectTransform, -10, 1, -14, 1);
                    brush.transform.SetAsFirstSibling();
                    brush.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    UIKit.SetField(chip, "fill", brush);
                }
                Tx(order, "ChipTemplate/Body/Name", 21, Bone);
            }

            // ---- 적 정보: 벽에 붙인 종이 문서
            var scan = F(root, "ScanPanel");
            if (scan != null)
            {
                PanelSprite(Im(scan, null), Paper, 1f, tiled: true);
                AddPaper(scan, ((RectTransform)scan).sizeDelta);
                scan.localRotation = Quaternion.Euler(0, 0, 0.8f);
                Kill(scan, "Tape");
                var tape = GImg("Tape", scan, "grim_tape", new Color(0.70f, 0.64f, 0.46f, 0.92f));
                UIKit.Place(tape.rectTransform, UIKit.Top, new Vector2(110, 16), new Vector2(150, 42));
                tape.rectTransform.localRotation = Quaternion.Euler(0, 0, -4f);
                Tx(scan, "Head", 20, InkDim);
                Tx(scan, "Name", 34, PaperInk);
                for (int i = 0; i < 4; i++)
                {
                    Tx(scan, "Label" + i, 21, InkDim);
                    Tx(scan, "Value" + i, 21, PaperInk);
                }
                BrushOf(Im(scan, "WeakChip"), UITheme.Rust.WithAlpha(0.42f), 22f);
                Tx(scan, "Foot", 17, InkDim, false);
            }

            // ---- 아래: 전투 기록 한 줄 + 명령 판 + 스킬 카드
            var zone = F(root, "CommandZone");
            if (zone != null)
            {
                var logBar = Im(zone, "LogBar");
                if (logBar != null) logBar.color = new Color(0.04f, 0.036f, 0.032f, 0.92f);
                var edge = Im(zone, "LogBar/Edge");
                if (edge != null) edge.color = BoneDim;
                Tx(zone, "LogBar/Tag", 19, BoneDim);
                Tx(zone, "LogBar/Text", 23, UITheme.White, false);

                var panel = F(zone, "CommandPanel");
                PanelSprite(Im(panel, null), PanelLight, 1f, tiled: true);
                AddScratch(panel, ((RectTransform)panel).rect.size);
                Off(panel, "CornerH", "CornerV");
                Tx(panel, "Head", 20, BoneDim);
                var skills = F(panel, "Skills");
                if (skills != null)
                {
                    int i = 0;
                    foreach (Transform skill in skills) StyleSkillCard(skill, (i++ % 2 == 0 ? -1f : 1f) * 0.7f);
                }
                foreach (Transform util in panel)
                {
                    if (!util.name.StartsWith("Util")) continue;
                    var slab = Im(util, "Slab");
                    if (slab != null) slab.color = Clear;
                    BrushOf(Im(util, "Slab/Sweep"), Purple, 34f);
                    var label = Tx(util, "Label", 20, Bone);
                    FixColorTags(label);
                    var hover = util.GetComponent<UIHoverFx>();
                    if (hover != null)
                    {
                        UIKit.SetArray(hover, "lineTint", new Object[0]);
                        SetColor(hover, "hoverColor", UITheme.White);
                    }
                }
                var lockImage = Im(panel, "Lock");
                if (lockImage != null) lockImage.color = new Color(0.02f, 0.018f, 0.016f, 0.9f);
                Off(panel, "Lock/Stripes");
                BrushOf(Im(panel, "Lock/Box"), new Color(0.01f, 0.01f, 0.01f), 56f);
                Tx(panel, "Lock/Box/Text", 25, Bone);
            }

            var hint = F(root, "TargetHint");
            if (hint != null)
            {
                BrushOf(Im(hint, null), new Color(0.02f, 0.02f, 0.02f), 38f);
                Tx(hint, "Text", 20, Bone, true, "대상을 누른다   ·   오른쪽 클릭: 취소");
            }

            // ---- 배너: 흑백 경고 테이프 + 종이 판
            var banners = F(root, "Banners");
            if (banners != null)
            {
                foreach (string tapeName in new[] { "Engage/TapeA", "Engage/TapeB" })
                {
                    var tapeImage = Im(banners, tapeName);
                    if (tapeImage != null) tapeImage.color = new Color(0.03f, 0.03f, 0.03f);
                    var stripes = Im(banners, tapeName + "/Stripes");
                    if (stripes != null) stripes.color = Bone.WithAlpha(0.9f);
                }
                var slab = F(banners, "Engage/Slab");
                if (slab != null)
                {
                    PanelSprite(Im(slab, null), Paper, 1f, tiled: true);
                    AddPaper(slab, ((RectTransform)slab).sizeDelta, 22f);
                    Tx(slab, "Small", 24, InkDim);
                    Tx(slab, "Big", 170, PaperInk, true, "교전");
                    Off(slab, "Ko");
                }
                BrushOf(Im(banners, "Round/Slab"), new Color(0.02f, 0.02f, 0.02f), 100f);
                Tx(banners, "Round/Slab/Number", 58, Bone);
                var comp = banners.GetComponent<BattleBanners>();
                if (comp != null) UIKit.SetValue(comp, "roundFormat", p => p.stringValue = "{0} 라운드");
            }

            // ---- 결과: 종이 보고서
            var result = F(root, "ResultPanel");
            if (result != null)
            {
                if (result.TryGetComponent(out Image overlay)) overlay.color = UITheme.Overlay;
                var win = F(result, "Window");
                PanelSprite(Im(win, null), Paper, 1f, tiled: true);
                AddPaper(win, ((RectTransform)win).sizeDelta, 22f);
                win.localRotation = Quaternion.Euler(0, 0, -0.6f);
                Off(win, "Shade", "Halftone", "Title/Shadow");
                Tx(win, "Eyebrow", 22, InkDim);
                Tx(win, "Title/Text", 118, PaperInk);
                Tx(win, "Sub", 28, PaperInk);
                for (int i = 0; i < 3; i++)
                {
                    Tx(win, $"Row{i}/Label", 25, InkDim);
                    Tx(win, $"Row{i}/Value", 27, PaperInk);
                    var line = Im(win, $"Row{i}/Line");
                    if (line != null)
                    {
                        BrushOf(line, InkDim.WithAlpha(0.6f), 5f);
                        line.rectTransform.sizeDelta = new Vector2(line.rectTransform.sizeDelta.x, 5f);
                    }
                }
                BrushOf(Im(win, "ResultButton"), PaperInk, 58f);
                Tx(win, "ResultButton/Label", 25, Bone);
            }

            // ---- 능력치 창 안쪽
            foreach (var status in All<BattleStatusPanel>())
            {
                var anim = GetRef<UIPanelAnim>(status, "panel");
                var body = anim != null ? F(anim.transform, "Window/Body") : null;
                if (body == null) continue;
                PanelSprite(Im(body, "PortraitFrame"), new Color(0.05f, 0.045f, 0.04f), 2f);
                BlockSprite(Im(body, "HpBar"), BarBack);
                BlockSprite(Im(body, "HpBar/Fill"), Bone);
                foreach (Transform t in body)
                {
                    if (t.name == "Section" && t.TryGetComponent(out TMP_Text section))
                    {
                        Serif(section, 21, BoneDim, true);
                        section.text = Regex.Replace(section.text, @"^[A-Za-z ]+/\s*", "");
                    }
                    else if (t.name == "SectionLine" && t.TryGetComponent(out Image line))
                    {
                        BrushOf(line, BoneDim.WithAlpha(0.6f), 6f);
                        line.rectTransform.sizeDelta = new Vector2(line.rectTransform.sizeDelta.x, 6f);
                    }
                }
                var stat = F(body, "Stats/StatTemplate");
                if (stat != null)
                {
                    BlockSprite(Im(stat, "Bar"), BarBack);
                    BlockSprite(Im(stat, "Bar/Fill"), Bone);
                }
                var skillTemplate = F(body, "Skills/SkillTemplate");
                if (skillTemplate != null) StyleSkillCard(skillTemplate, 0f);
            }
            LayoutBattle(bc);
            EditorUtility.SetDirty(bc);
        }

        /// <summary>
        /// 전투 배치 (2026-11-26 사용자 스케치): 왼쪽 아래에 행동 중인 아군의 큰 뒷모습, 아군 카드는 오른쪽으로 옮겨 명령 판 바로 위에 가로로 늘어놓는다.
        /// </summary>
        static void LayoutBattle(BattleController bc)
        {
            var root = bc.transform;

            // ---- 아군 카드: 세로 줄 -> 명령 판 위의 가로 줄
            var row = F(root, "ShakeRoot/AllyRow") as RectTransform;
            if (row != null)
            {
                var old = row.GetComponent<VerticalLayoutGroup>();
                if (old != null) Object.DestroyImmediate(old);
                var hlg = row.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 18;
                hlg.childAlignment = TextAnchor.UpperLeft;
                hlg.childControlWidth = hlg.childControlHeight = false;
                hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;
                UIKit.SetRect(row, UIKit.TopLeft, UIKit.TopLeft, UIKit.TopLeft, new Vector2(640, -616), new Vector2(1224, 118));
                var card = F(row, "AllyTemplate") as RectTransform;
                if (card != null)
                {
                    card.sizeDelta = new Vector2(396, 118);
                    var body = F(card, "Body");
                    var hp = F(body, "HpBar") as RectTransform;
                    if (hp != null) hp.sizeDelta = new Vector2(232, hp.sizeDelta.y);
                    var tab = F(card, "ActiveTab") as RectTransform;
                    if (tab != null)
                    {
                        // 행동 중 표시: 카드 위쪽의 보라 띠
                        UIKit.SetRect(tab, UIKit.TopLeft, UIKit.TopRight, UIKit.Bottom, new Vector2(0, 2), new Vector2(-8, 10));
                    }
                    var view = card.GetComponent<BattleUnitView>();
                    if (view != null) UIKit.SetValue(view, "activeOffset", p => p.vector2Value = new Vector2(0f, 12f));
                }
            }

            // ---- 적 줄: 말풍선 자리를 내주려고 오른쪽으로 조금 민다
            var enemyRow = F(root, "ShakeRoot/EnemyRow") as RectTransform;
            if (enemyRow != null) enemyRow.anchoredPosition = new Vector2(830, enemyRow.anchoredPosition.y);

            // ---- 뒷모습
            Kill(root, "BackFigure");
            var figure = UIKit.Rect("BackFigure", root);
            UIKit.Stretch(figure);
            var scan = F(root, "ScanPanel");
            figure.SetSiblingIndex(scan != null ? scan.GetSiblingIndex() + 1 : 3);
            var group = figure.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            var bodyRect = UIKit.Rect("Body", figure);
            UIKit.SetRect(bodyRect, UIKit.BottomLeft, UIKit.BottomLeft, UIKit.Bottom, new Vector2(300, -70), new Vector2(620, 1020));
            var art = UIKit.Img("Art", bodyRect, new Color(0.80f, 0.78f, 0.74f));
            art.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Battle/back_placeholder.png") ?? UIArtGenerator.Load("ui_sil_stand");
            UIKit.Stretch(art.rectTransform);
            art.preserveAspect = true;
            var label = Txt("PlaceholderLabel", bodyRect, "", 30, new Color(0.05f, 0.045f, 0.04f), TextAlignmentOptions.Center, true);
            UIKit.Place(label.rectTransform, UIKit.Center, new Vector2(0, -40), new Vector2(360, 120));
            label.text = "";
            label.gameObject.SetActive(false);
            var comp = figure.gameObject.AddComponent<BattleBackFigure>();
            UIKit.SetField(comp, "body", bodyRect);
            UIKit.SetField(comp, "image", art);
            UIKit.SetField(comp, "group", group);
            UIKit.SetField(comp, "placeholder", art.sprite);
            UIKit.SetField(comp, "placeholderLabel", null);
            SetColor(comp, "placeholderColor", new Color(0.80f, 0.78f, 0.74f));
            UIKit.SetField(bc, "backFigure", comp);

            // ---- 전투 대사 말풍선: 뒷모습 머리 오른쪽에 붙는 종이 쪽지
            Kill(root, "Barks");
            var barks = UIKit.Rect("Barks", root);
            UIKit.Stretch(barks);
            barks.SetSiblingIndex(figure.GetSiblingIndex() + 1);
            var barkGroup = barks.gameObject.AddComponent<CanvasGroup>();
            barkGroup.blocksRaycasts = false;
            barkGroup.interactable = false;
            barkGroup.alpha = 0f;
            var slip = GImg("Box", barks, "grim_panel", Paper, Image.Type.Sliced, 2.4f);
            UIKit.SetRect(slip.rectTransform, UIKit.BottomLeft, UIKit.BottomLeft, new Vector2(0f, 0.5f), new Vector2(430, 598), new Vector2(480, 132));
            slip.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.6f);
            var barkName = Txt("Name", slip.transform, "이름", 19, InkDim, TextAlignmentOptions.TopLeft, true);
            UIKit.SetRect(barkName.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(34, -20), new Vector2(-68, 24));
            var barkText = Txt("Text", slip.transform, "", 28, PaperInk, TextAlignmentOptions.Left, true);
            UIKit.Stretch(barkText.rectTransform, 34, 20, 30, 46);
            barkText.enableAutoSizing = true;
            barkText.fontSizeMin = 19;
            barkText.fontSizeMax = 28;
            var barkComp = barks.gameObject.AddComponent<BattleBarks>();
            UIKit.SetField(barkComp, "group", barkGroup);
            UIKit.SetField(barkComp, "box", slip.rectTransform);
            UIKit.SetField(barkComp, "nameText", barkName);
            UIKit.SetField(barkComp, "bodyText", barkText);
            UIKit.SetField(bc, "barks", barkComp);
        }

        static void StyleHpBar(Transform body, float height)
        {
            var bar = Im(body, "HpBar");
            if (bar == null) return;
            BlockSprite(bar, BarBack);
            bar.rectTransform.sizeDelta = new Vector2(bar.rectTransform.sizeDelta.x, height);
            BlockSprite(Im(body, "HpBar/Ghost"), UITheme.Rust);
            BlockSprite(Im(body, "HpBar/Fill"), Bone);
        }

        /// <summary>대상 표시: 굵은 보라 꺾쇠 + "대상" 붓 자국</summary>
        static void StyleTargetMarks(Transform body)
        {
            var marks = F(body, "TargetMarks");
            if (marks != null)
                foreach (Transform m in marks)
                {
                    if (!m.TryGetComponent(out Image img)) continue;
                    img.color = Purple;
                    img.rectTransform.sizeDelta = m.name.EndsWith("_H") ? new Vector2(46, 8) : new Vector2(8, 46);
                }
            BrushOf(Im(body, "TargetLabel"), Purple, 32f);
            Tx(body, "TargetLabel/Text", 20, UITheme.White, true, "대상");
        }

        static void StylePopups(Transform body)
        {
            PanelSprite(Im(body, "Tag"), Paper, 3.4f);
            Tx(body, "Tag/Text", F(body, "Tag/Text") != null && F(body, "Tag/Text").GetComponent<TMP_Text>().fontSize > 20 ? 24 : 20, PaperInk);
        }

        /// <summary>스킬 = 종이 카드. 마우스를 올리면 보라 붓 자국이 덮고 글자가 밝아진다.</summary>
        static void StyleSkillCard(Transform skill, float tilt)
        {
            var slabT = F(skill, "Slab");
            if (slabT == null) return;
            PanelSprite(slabT.GetComponent<Image>(), Paper, 2.4f);
            slabT.localRotation = Quaternion.Euler(0, 0, tilt);
            var sweep = Im(slabT, "Sweep");
            if (sweep != null)
            {
                float h = ((RectTransform)slabT).rect.height;
                BrushOf(sweep, Purple, Mathf.Max(40f, h - 14f));
                UIKit.Stretch(sweep.rectTransform, 8, 7, 8, 7);
                sweep.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            var content = F(slabT, "Content");
            BlockSprite(Im(content, "Key"), PaperInk);
            Tx(content, "Key/Text", 17, Paper);
            var chip = Im(content, "TypeChip");
            if (chip != null)
            {
                chip.enabled = true;
                chip.sprite = null;
                chip.type = Image.Type.Simple;
            }
            Tx(content, "TypeChip/Type", 17, PaperInk);
            Tx(content, "Cost", 17, InkDim);
            BlockSprite(Im(content, "CostPips/Pip"), PaperInk);
            Tx(content, "Name", 30, PaperInk);
            Tx(content, "Desc", 18, InkDim, false);

            var button = skill.GetComponent<BattleSkillButton>();
            if (button != null)
            {
                UIKit.SetField(button, "border", null);
                UIKit.SetField(button, "shadow", null);
            }
            var hover = skill.GetComponent<UIHoverFx>();
            if (hover != null)
            {
                SetColor(hover, "hoverColor", UITheme.White);
                UIKit.SetArray(hover, "lineTint", new Object[0]);
                UIKit.SetArray(hover, "shadows", new Object[0]);
            }
        }

        // ================================================================ 탐색

        /// <summary>지도 = 벽에 붙인 낡은 종이 지도. 장소는 먹으로 그린 동그라미, 지금 있는 곳과 마우스를 올린 곳만 보라.</summary>
        static void RestyleMap(ExplorationMapPanel map)
        {
            if (map.TryGetComponent(out Image overlay)) overlay.color = UITheme.Overlay;
            var win = F(map.transform, "Window");
            if (win == null) return;
            Kill(win, "Scratch", "Tape2");
            PanelSprite(Im(win, null), Paper, 1f, tiled: true);
            AddPaper(win, ((RectTransform)win).sizeDelta, 22f);
            win.localRotation = Quaternion.Euler(0, 0, 0.5f);
            Off(win, "Tape", "TopLine", "Eyebrow");
            var tape = GImg("Tape2", win, "grim_tape", new Color(0.70f, 0.64f, 0.46f, 0.92f));
            UIKit.Place(tape.rectTransform, UIKit.Top, new Vector2(-260, 18), new Vector2(170, 46));
            tape.rectTransform.localRotation = Quaternion.Euler(0, 0, -3f);
            var title = Tx(win, "Title", 46, PaperInk);
            if (title != null)
            {
                var m = Regex.Match(title.text, "<b>(.*?)</b>");
                if (m.Success) title.text = m.Groups[1].Value;
                UIKit.SetRect(title.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(60, -46), new Vector2(-180, 60));
            }
            var header = Im(win, "HeaderLine");
            if (header != null)
            {
                BrushOf(header, PaperInk, 12f);
                UIKit.SetRect(header.rectTransform, UIKit.TopLeft, UIKit.TopRight, UIKit.TopLeft, new Vector2(54, -114), new Vector2(-108, 12));
            }
            Tx(win, "Body/Hint", 21, InkDim);
            var grid = F(win, "Body/Board/Grid");
            if (grid != null && grid.TryGetComponent(out RawImage raw)) raw.color = PaperInk.WithAlpha(0.10f);
            var lineTemplate = F(win, "Body/Board/Lines/LineTemplate");
            if (lineTemplate != null && lineTemplate.TryGetComponent(out RawImage lineRaw))
            {
                lineRaw.color = PaperInk.WithAlpha(0.7f);
                ((RectTransform)lineTemplate).sizeDelta = new Vector2(((RectTransform)lineTemplate).sizeDelta.x, 4f);
            }
            SetColor(map, "lineColor", PaperInk.WithAlpha(0.45f));
            SetColor(map, "lineActiveColor", Purple);
            var close = F(win, "CloseButton");
            if (close != null)
            {
                if (close.TryGetComponent(out Image closeFill)) closeFill.sprite = null;
                if (close.TryGetComponent(out Button closeButton)) UIKit.Colors(closeButton, Clear, Clear, Clear);
                var icon = Im(close, "Icon");
                if (icon != null)
                {
                    SetSprite(icon, "grim_x");
                    icon.color = PaperInk;
                    icon.rectTransform.sizeDelta = new Vector2(40, 40);
                }
                var hover = close.GetComponent<UIHoverFx>();
                if (hover != null)
                {
                    UIKit.SetArray(hover, "lineTint", new Object[0]);
                    SetColor(hover, "hoverColor", Purple);
                }
            }
            EditorUtility.SetDirty(map);
        }

        static void RestyleExploration()
        {
            // ---- 조사 표식: 손으로 그린 동그라미 + 종이 이름표
            foreach (var spot in All<ExplorationHotspot>())
            {
                var marker = F(spot.transform, "Marker");
                if (marker == null) continue;
                var ring = Im(marker, "Ring");
                if (ring != null)
                {
                    SetSprite(ring, "grim_ring");
                    ring.rectTransform.sizeDelta = new Vector2(74, 74);
                }
                var pulse = Im(marker, "Pulse");
                if (pulse != null)
                {
                    SetSprite(pulse, "grim_ring");
                    pulse.rectTransform.sizeDelta = new Vector2(100, 100);
                    pulse.rectTransform.localRotation = Quaternion.Euler(0, 0, 140f);
                }
                var icon = Im(marker, "Icon");
                if (icon != null)
                {
                    BlockSprite(icon, Bone, 4f);
                    icon.rectTransform.sizeDelta = new Vector2(15, 15);
                    icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
                }
                var label = Im(marker, "Label");
                PanelSprite(label, Paper, 3.4f);
                if (label != null)
                {
                    label.rectTransform.localRotation = Quaternion.Euler(0, 0, -1.5f);
                    if (label.TryGetComponent(out HorizontalLayoutGroup hlg)) hlg.padding = new RectOffset(22, 22, 9, 9);
                }
                Tx(marker, "Label/Text", 21, PaperInk);
                SetColor(spot, "ringColor", Bone.WithAlpha(0.8f));
                SetColor(spot, "ringHoverColor", Purple);
                SetColor(spot, "iconColor", Bone);
                SetColor(spot, "pulseColor", Bone.WithAlpha(0.4f));
                SetColor(spot, "glowColor", Purple.WithAlpha(0.2f));
                SetColor(spot, "labelColor", PaperInk);
                SetColor(spot, "labelLineColor", Clear);
                SetColor(spot, "dangerColor", new Color(0.86f, 0.20f, 0.14f));
                SetColor(spot, "doneColor", new Color(0.36f, 0.34f, 0.30f));
                SetColor(spot, "devAreaColor", Bone.WithAlpha(0.02f));
                EditorUtility.SetDirty(spot);
            }

            foreach (var callouts in All<ExplorationCallouts>())
            {
                var c = callouts.transform;
                var tag = Im(c, "ScanTag");
                PanelSprite(tag, Paper, 3.2f);
                if (tag != null && tag.TryGetComponent(out HorizontalLayoutGroup hlg)) hlg.padding = new RectOffset(24, 26, 10, 10);
                Tx(c, "ScanTag/Eyebrow", 18, InkDim);
                Tx(c, "ScanTag/Name", 25, PaperInk);
                SetColor(callouts, "scanColor", InkDim);
                SetColor(callouts, "warningColor", UITheme.Rust);
                SetColor(callouts, "scanLineColor", Clear);
                SetColor(callouts, "warningLineColor", Clear);

                Tx(c, "BattleCta/Label", 21, Bone);
                var slab = F(c, "BattleCta/Button/Slab");
                if (slab != null)
                {
                    PanelSprite(slab.GetComponent<Image>(), Paper, 2.6f);
                    var sweep = Im(slab, "Sweep");
                    if (sweep != null)
                    {
                        BrushOf(sweep, Purple, 48f);
                        UIKit.Stretch(sweep.rectTransform, 8, 6, 8, 6);
                        sweep.rectTransform.pivot = new Vector2(0f, 0.5f);
                    }
                    var arrow = Im(slab, "Arrow");
                    if (arrow != null) arrow.color = PaperInk;
                    Tx(slab, "Text", 27, PaperInk);
                }
                var hover = F(c, "BattleCta/Button")?.GetComponent<UIHoverFx>();
                if (hover != null)
                {
                    SetColor(hover, "hoverColor", UITheme.White);
                    UIKit.SetArray(hover, "shadows", new Object[0]);
                }
                EditorUtility.SetDirty(callouts);
            }

            // ---- 조작 안내: 판 없이 글자만
            foreach (var t in All<RectTransform>())
            {
                if (t.name != "ControlsHint") continue;
                if (t.TryGetComponent(out Image img)) img.color = Clear;
                FixColorTags(Tx(t, "Text", 20, Bone));
            }

            // ---- 이동 연출
            foreach (var travel in All<ExplorationTravelFx>())
            {
                var t = travel.transform;
                var dim = Im(t, "Dim");
                if (dim != null) dim.color = new Color(0.01f, 0.01f, 0.01f, 0.96f);
                Tx(t, "Text", 28, Bone);
                var bar = Im(t, "Bar");
                if (bar != null)
                {
                    BlockSprite(bar, BarBack);
                    bar.rectTransform.sizeDelta = new Vector2(340, 9);
                    BlockSprite(Im(t, "Bar/Fill"), Bone);
                }
            }

            // ---- 지도: 검은 판 위에 손으로 그린 동그라미
            foreach (var node in All<ExplorationMapNode>())
            {
                var n = node.transform;
                var fill = n.GetComponent<Image>();
                if (fill != null)
                {
                    SetSprite(fill, "grim_stain");
                    fill.rectTransform.sizeDelta = new Vector2(78, 78);
                }
                var line = Im(n, "Line");
                if (line != null)
                {
                    line.enabled = true;
                    SetSprite(line, "grim_ring");
                }
                BlockSprite(Im(n, "Core"), PaperInk, 4f);
                BlockSprite(Im(n, "BadgeIcon"), PaperInk, 4f);
                Tx(n, "Name", 25, PaperInk);
                Tx(n, "Sub", 17, InkDim, false);
                Tx(n, "Badge", 19, PaperInk);
                SetColor(node, "fillColor", PaperInk.WithAlpha(0.14f));
                SetColor(node, "lineColor", PaperInk.WithAlpha(0.9f));
                SetColor(node, "hoverFillColor", Purple.WithAlpha(0.5f));
                SetColor(node, "hoverLineColor", Purple);
                SetColor(node, "currentFillColor", Purple.WithAlpha(0.8f));
                SetColor(node, "currentLineColor", PaperInk);
                SetColor(node, "nameColor", PaperInk);
                SetColor(node, "nameHoverColor", UITheme.PurpleDark);
                SetColor(node, "currentNameColor", PaperInk);
                SetColor(node, "subColor", InkDim);
                SetColor(node, "hereColor", PaperInk);
                SetColor(node, "newColor", InkDim);
                UIKit.SetValue(node, "newLabel", p => p.stringValue = "안 가 본 곳");
                EditorUtility.SetDirty(node);
            }
            foreach (var map in All<ExplorationMapPanel>())
            {
                RestyleMap(map);
            }
        }
    }
}
