using System.Linq;
using ProjectVita.Exploration;
using ProjectVita.Menus;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Yarn.Unity;
using K = ProjectVita.EditorTools.UIKit;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// 탐색 화면 UI (임시 UI 시안 explore-b-click.html을 옮긴 것). 씬 생성기(DialogueSetup)가 처음 만들 때 부르고,
    /// ApplyToExplorationScene은 이미 있는 Exploration 씬에서 탐색 UI만 새로 만든다 (대사창, 메뉴 등 다른 부분은 그대로).
    /// 만든 뒤의 배치와 값은 씬에서 직접 고친다.
    /// - 장소 화면: 마커(HotspotTemplate), 왼쪽 아래 조작 안내, 이동 연출, 대사창 위의 조사 머리표와 전투 시작 버튼
    /// - 오른쪽 위 MAP 버튼 (MENU 왼쪽), 일시정지 메뉴의 "지도"
    /// - 지도 창: 격자 바탕, 장소 노드(장소마다 하나씩 미리 놓음, 씬에서 끌어서 옮긴다), 지금 장소에서 뻗는 점선
    /// </summary>
    public static class ExplorationUIBuilder
    {
        const string ScenePath = "Assets/_Project/Scenes/Exploration.unity";
        const string LayerName = "ExplorationLayer";
        const string MapName = "ExplorationMap";

        /// <summary>왼쪽 아래 조작 안내. 키 이름만 라벤더로.</summary>
        internal static readonly string HintText =
            $"<color={UITheme.ToHex(UITheme.Lav)}>클릭</color>  조사      <color={UITheme.ToHex(UITheme.Lav)}>M</color>  지도";

        /// <summary>
        /// 열려 있는 Exploration 씬의 탐색 UI만 다시 만들고 저장한다. 다른 오브젝트(대사창, HUD, 메뉴)는 건드리지 않는다.
        /// 예전 탐색 UI(ExplorationLayer, ExplorationMap, MAP 버튼, 일시정지 메뉴의 지도 항목)는 지우고 새로 만든다.
        /// </summary>
        public static void ApplyToExplorationScene()
        {
            UIArtGenerator.Generate(); // 새 그림(icon_map, ui_dash, ui_grid, ui_hex_ring)만 만든다
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var runner = Object.FindFirstObjectByType<DialogueRunner>(FindObjectsInactive.Include);
            var stage = Object.FindFirstObjectByType<StoryStage>(FindObjectsInactive.Include);
            var presenter = Object.FindFirstObjectByType<StoryPresenter>(FindObjectsInactive.Include);
            var box = (GameObject)new SerializedObject(presenter).FindProperty("dialogueBox").objectReferenceValue;
            var canvas = box.GetComponentInParent<Canvas>(true);

            var oldLayer = canvas.transform.Find(LayerName);
            if (oldLayer != null) Object.DestroyImmediate(oldLayer.gameObject);
            var oldMap = canvas.transform.Find(MapName);
            if (oldMap != null) Object.DestroyImmediate(oldMap.gameObject);

            Build(canvas, (RectTransform)box.transform, runner, stage, runner.gameObject, null);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Exploration 씬의 탐색 UI를 새로 만들었다.");
        }

        /// <summary>
        /// 열려 있는 Exploration 씬에서 조사 머리표와 전투 시작 버튼(Callouts)만 새로 만든다. 지도, 마커 등 다른 탐색 UI는 그대로 둔다.
        /// </summary>
        public static void RebuildCallouts()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<ExplorationController>(FindObjectsInactive.Include);
            var old = (ExplorationCallouts)new SerializedObject(controller).FindProperty("callouts").objectReferenceValue;
            var layer = old.transform.parent;
            int index = old.transform.GetSiblingIndex();
            Object.DestroyImmediate(old.gameObject);
            var c = CreateCallouts(layer);
            c.transform.SetSiblingIndex(index);
            K.SetField(controller, "callouts", c);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Setup] Exploration 씬의 조사 머리표와 전투 시작 버튼을 새로 만들었다.");
        }

        /// <summary>탐색 UI를 만들고 ExplorationController(없으면 추가)에 연결한다. episodesCsv가 null이면 기존 값을 둔다.</summary>
        public static ExplorationController Build(Canvas canvas, RectTransform dialogueBox, DialogueRunner runner, StoryStage stage,
            GameObject system, TextAsset episodesCsv)
        {
            // 장소 화면 요소는 무대 위, 대사창 아래에 둔다.
            var layer = K.Rect(LayerName, canvas.transform);
            K.Stretch(layer);
            layer.SetSiblingIndex(dialogueBox.GetSiblingIndex());

            var hotspots = K.Rect("Hotspots", layer);
            K.Stretch(hotspots);
            var hotspotGroup = hotspots.gameObject.AddComponent<CanvasGroup>();
            var hotspot = CreateHotspotTemplate(hotspots);

            var hint = CreateControlsHint(layer);
            var travel = CreateTravelFx(layer);
            var callouts = CreateCallouts(layer);

            // MAP 버튼: 오른쪽 위 MENU 왼쪽
            var quickBar = canvas.transform.Find("QuickBar") as RectTransform;
            Button mapButton = null;
            if (quickBar != null)
            {
                var old = quickBar.Find("MapButton");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                quickBar.sizeDelta = new Vector2(400, quickBar.sizeDelta.y);
                mapButton = K.IconButton("MapButton", quickBar, "icon_map", "MAP", new Vector2(62, 58));
                var menu = quickBar.Find("MenuButton");
                if (menu != null) mapButton.transform.SetSiblingIndex(menu.GetSiblingIndex());
            }
            else Debug.LogWarning("[Setup] QuickBar를 찾지 못해서 MAP 버튼을 만들지 않았다.");

            // 지도 창: HUD와 버튼 위, 화면 효과(Flash, Fade) 아래
            var map = CreateMap(canvas.transform);
            var flash = canvas.transform.Find("Flash");
            if (flash != null) map.transform.SetSiblingIndex(flash.GetSiblingIndex());

            // 일시정지 메뉴의 "지도" (계속하기 다음)
            var pause = Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
            Button pauseMap = null;
            if (pause != null)
            {
                var resume = (Button)new SerializedObject(pause).FindProperty("resumeButton").objectReferenceValue;
                var list = resume.transform.parent;
                var old = list.Find("Item_MAP");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                else
                {
                    // 항목 하나만큼 창을 늘린다 (Items → Body → Window)
                    var window = (RectTransform)list.parent.parent;
                    window.sizeDelta += new Vector2(0, 66);
                }
                pauseMap = DialogueSetup.PauseItem(list, "지도", "MAP");
                pauseMap.transform.SetSiblingIndex(resume.transform.GetSiblingIndex() + 1);
            }

            var controller = system.GetComponent<ExplorationController>();
            if (controller == null) controller = system.AddComponent<ExplorationController>();
            K.SetField(controller, "runner", runner);
            K.SetField(controller, "stage", stage);
            if (episodesCsv != null) K.SetField(controller, "episodesCsv", episodesCsv);
            K.SetField(controller, "hotspotRoot", hotspots);
            K.SetField(controller, "hotspotGroup", hotspotGroup);
            K.SetField(controller, "hotspotTemplate", hotspot);
            K.SetField(controller, "mapButton", mapButton);
            K.SetField(controller, "controlsHint", hint);
            K.SetField(controller, "callouts", callouts);
            K.SetField(controller, "map", map);
            K.SetField(controller, "pauseMapButton", pauseMap);
            K.SetField(controller, "pauseMenu", pause);
            K.SetField(controller, "travelFx", travel);

            // Esc가 일시정지 메뉴보다 지도를 먼저 닫게 한다.
            if (pause != null)
            {
                var so = new SerializedObject(pause);
                var extra = so.FindProperty("extraPanels");
                bool has = false;
                for (int i = 0; i < extra.arraySize; i++)
                    if (extra.GetArrayElementAtIndex(i).objectReferenceValue == controller) has = true;
                if (!has)
                {
                    extra.arraySize++;
                    extra.GetArrayElementAtIndex(extra.arraySize - 1).objectReferenceValue = controller;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            return controller;
        }

        // ================================================================ 장소 화면

        /// <summary>
        /// 조사 대상: 클릭 영역(이 오브젝트) + 가운데 마커(빛, 맥동 테두리, 육각형, 마름모) + 아래 이름표.
        /// </summary>
        static ExplorationHotspot CreateHotspotTemplate(Transform parent)
        {
            var area = K.Img("HotspotTemplate", parent, Color.clear, raycast: true);
            area.rectTransform.sizeDelta = new Vector2(240, 240);

            var marker = K.Rect("Marker", area.transform);
            K.Place(marker, K.Center, Vector2.zero, new Vector2(64, 72));
            var markerGroup = marker.gameObject.AddComponent<CanvasGroup>();
            var glow = K.Sprite("Glow", marker, "ui_dot", UITheme.Cyan.WithAlpha(0f));
            K.Place(glow.rectTransform, K.Center, Vector2.zero, new Vector2(170, 170));
            var pulse = K.Sprite("Pulse", marker, "ui_hex_ring", UITheme.Cyan.WithAlpha(0.35f));
            K.Place(pulse.rectTransform, K.Center, Vector2.zero, new Vector2(88, 98));
            var ring = K.Sprite("Ring", marker, "ui_hex_fill", UITheme.Periwinkle.WithAlpha(0.06f), raycast: true);
            K.Place(ring.rectTransform, K.Center, Vector2.zero, new Vector2(64, 72));
            var icon = K.Sprite("Icon", marker, "ui_diamond", UITheme.PeriwinkleBright);
            K.Place(icon.rectTransform, K.Center, Vector2.zero, new Vector2(19, 19));

            // 이름표: 마커 아래에서 떠오른다. 글자 길이에 맞게 늘어난다.
            var label = K.CutPanel("Label", marker, 6, UITheme.Panel, UITheme.LineDim);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            label.rectTransform.pivot = new Vector2(0.5f, 1f);
            label.rectTransform.anchoredPosition = new Vector2(0, -28); // 맥동 테두리(98px) 아래
            var labelLine = label.transform.Find("Line").GetComponent<Image>();
            labelLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var labelLayout = label.gameObject.AddComponent<HorizontalLayoutGroup>();
            labelLayout.padding = new RectOffset(18, 16, 7, 7);
            labelLayout.childAlignment = TextAnchor.MiddleCenter;
            labelLayout.childControlWidth = labelLayout.childControlHeight = true;
            labelLayout.childForceExpandWidth = labelLayout.childForceExpandHeight = false;
            var fit = label.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var labelGroup = label.gameObject.AddComponent<CanvasGroup>();
            labelGroup.blocksRaycasts = false;
            var text = K.Text("Text", label.transform, "이름", 17, UITheme.Lav, TextAlignmentOptions.Center, spacing: 2f);
            text.textWrappingMode = TextWrappingModes.NoWrap;

            var h = area.gameObject.AddComponent<ExplorationHotspot>();
            K.SetField(h, "area", area);
            K.SetField(h, "marker", marker);
            K.SetField(h, "markerGroup", markerGroup);
            K.SetField(h, "ring", ring);
            K.SetField(h, "pulse", pulse);
            K.SetField(h, "glow", glow);
            K.SetField(h, "icon", icon);
            K.SetField(h, "labelGroup", labelGroup);
            K.SetField(h, "labelBox", label.rectTransform);
            K.SetField(h, "label", text);
            K.SetField(h, "labelLine", labelLine);
            return h;
        }

        /// <summary>왼쪽 아래 조작 안내 (작은 패널 + 모노 글자).</summary>
        static CanvasGroup CreateControlsHint(Transform layer)
        {
            var panel = K.CutPanel("ControlsHint", layer, 6, UITheme.Panel, UITheme.LineDim);
            K.Place(panel.rectTransform, K.BottomLeft, new Vector2(36, 36), new Vector2(100, 34));
            panel.transform.Find("Line").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var layout = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 7, 7);
            layout.childControlWidth = layout.childControlHeight = true;
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var hintText = K.Text("Text", panel.transform, HintText, 15, UITheme.TextDim, TextAlignmentOptions.Left, spacing: 1f);
            hintText.textWrappingMode = TextWrappingModes.NoWrap;
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            return group;
        }

        /// <summary>이동 연출: 화면을 덮는 어둠 + "이동 중 — 장소" + 차오르는 막대.</summary>
        static ExplorationTravelFx CreateTravelFx(Transform layer)
        {
            var root = K.Rect("TravelFx", layer);
            K.Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var dim = K.Img("Dim", root, UITheme.Bg.WithAlpha(0.94f), raycast: true);
            K.Stretch(dim.rectTransform);
            var text = K.Text("Text", root, "이동 중", 19, UITheme.Lav, TextAlignmentOptions.Center, spacing: 4f, bold: true);
            K.Place(text.rectTransform, K.Center, new Vector2(0, 84), new Vector2(1200, 26));
            var rail = K.Img("Bar", root, UITheme.Rail);
            K.Place(rail.rectTransform, K.Center, new Vector2(0, 52), new Vector2(308, 3));
            var fill = K.Img("Fill", rail.transform, UITheme.Violet);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            fill.rectTransform.localScale = new Vector3(0f, 1f, 1f);

            var fx = root.gameObject.AddComponent<ExplorationTravelFx>();
            K.SetField(fx, "group", group);
            K.SetField(fx, "text", text);
            K.SetField(fx, "fill", fill.rectTransform);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            return fx;
        }

        /// <summary>대사창 오른쪽 위에 뜨는 조사 머리표 [SCAN] 이름, 전투 시작 버튼 (ENEMY ENGAGED [▸ 전투 시작]).</summary>
        static ExplorationCallouts CreateCallouts(Transform layer)
        {
            var root = K.Rect("Callouts", layer);
            K.Stretch(root);
            // 대사창: 아래 44, 높이 226, 너비 1560 (오른쪽 끝이 화면 오른쪽에서 180)
            var anchorPos = new Vector2(-180, 288);

            // ---- 조사 머리표
            var tag = K.CutPanel("ScanTag", root, 6, UITheme.Panel2, UITheme.Line);
            K.SetRect(tag.rectTransform, K.BottomRight, K.BottomRight, new Vector2(1, 0), anchorPos, new Vector2(200, 44));
            var tagLine = tag.transform.Find("Line").GetComponent<Image>();
            tagLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var tagLayout = tag.gameObject.AddComponent<HorizontalLayoutGroup>();
            tagLayout.padding = new RectOffset(18, 22, 8, 8);
            tagLayout.spacing = 16;
            tagLayout.childAlignment = TextAnchor.MiddleLeft;
            tagLayout.childControlWidth = tagLayout.childControlHeight = true;
            tagLayout.childForceExpandWidth = tagLayout.childForceExpandHeight = false;
            var tagFit = tag.gameObject.AddComponent<ContentSizeFitter>();
            tagFit.horizontalFit = tagFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var eyebrow = K.Text("Eyebrow", tag.transform, "조사", 15, UITheme.Lav, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            var name = K.Text("Name", tag.transform, "이름", 22, UITheme.TextBright, TextAlignmentOptions.Left, spacing: 6f, bold: true);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            tag.gameObject.AddComponent<CanvasGroup>();

            // ---- 전투 시작 (결정 겹: 흰 기울어진 판 + 분홍 그림자. 마우스를 올리면 진한 보라 판이 왼쪽부터 차오른다)
            var cta = K.Rect("BattleCta", root);
            K.SetRect(cta, K.BottomRight, K.BottomRight, new Vector2(1, 0), anchorPos, new Vector2(400, 60));
            var ctaLayout = cta.gameObject.AddComponent<HorizontalLayoutGroup>();
            ctaLayout.spacing = 26;
            ctaLayout.childAlignment = TextAnchor.MiddleRight;
            ctaLayout.childControlWidth = ctaLayout.childControlHeight = true;
            ctaLayout.childForceExpandWidth = ctaLayout.childForceExpandHeight = false;
            var ctaFit = cta.gameObject.AddComponent<ContentSizeFitter>();
            ctaFit.horizontalFit = ctaFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ctaLabel = K.Text("Label", cta, "적과 마주쳤다", 17, UITheme.Alert, TextAlignmentOptions.Right, spacing: 2f, bold: true);
            ctaLabel.textWrappingMode = TextWrappingModes.NoWrap;

            // 누름 판(투명, 레이아웃 자리)과 그 첫 자식 Slab. 판 자체를 움직이면 마우스가 들락거린다.
            var hit = K.Img("Button", cta, Color.clear, raycast: true);
            var hitLe = hit.gameObject.AddComponent<LayoutElement>();
            hitLe.preferredWidth = 250;
            hitLe.preferredHeight = 60;
            var button = hit.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = hit;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            float skew = K.SkewFor(60, 14);
            var slab = K.Slab("Slab", hit.transform, UITheme.White, skew, UITheme.Alert, new Vector2(8, -8));
            K.Stretch(slab.rectTransform);
            var sweep = K.Img("Sweep", slab.transform, UITheme.Deep);
            sweep.gameObject.AddComponent<ProjectVita.Core.UISkew>().Skew = skew;
            K.Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0, 1, 1);
            var arrow = K.Sprite("Arrow", slab.transform, "ui_tri", UITheme.Ink);
            K.Place(arrow.rectTransform, K.Left, new Vector2(40, 0), new Vector2(14, 16));
            var label = K.Text("Text", slab.transform, "전투 시작", 24, UITheme.Ink, TextAlignmentOptions.Center, spacing: 6f, bold: true);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            K.Stretch(label.rectTransform, 40, 0, 0, 0);
            var hover = hit.gameObject.AddComponent<UIHoverFx>();
            K.SetArray(hover, "sweep", new Object[] { sweep.rectTransform });
            K.SetArray(hover, "tint", new Object[] { label, arrow });
            K.SetValue(hover, "hoverColor", p => p.colorValue = UITheme.White);
            K.SetArray(hover, "shift", new Object[] { slab.rectTransform });
            K.SetValue(hover, "shiftBy", p => p.vector2Value = new Vector2(-6, 4));
            K.SetValue(hover, "time", p => p.floatValue = 0.16f);
            cta.gameObject.AddComponent<CanvasGroup>();

            var c = root.gameObject.AddComponent<ExplorationCallouts>();
            K.SetField(c, "scanTag", tag.GetComponent<CanvasGroup>());
            K.SetField(c, "scanEyebrow", eyebrow);
            K.SetField(c, "scanName", name);
            K.SetField(c, "scanLine", tagLine);
            K.SetField(c, "battleCta", cta.GetComponent<CanvasGroup>());
            K.SetField(c, "battleButton", button);
            K.SetField(c, "battleArrow", arrow.rectTransform);
            return c;
        }

        // ================================================================ 지도

        /// <summary>
        /// 지도 창: 머리(SURFACE CHART / MAP 지도) + 안내 + 지도판(격자, 테두리, 점선, 노드).
        /// 노드는 지금 데이터의 장소마다 하나씩 놓는다. 위치는 씬에서 끌어서 바꾼다.
        /// </summary>
        static ExplorationMapPanel CreateMap(Transform canvas)
        {
            var size = new Vector2(1150, 840);
            var w = K.CreateWindow(canvas, MapName, size, "", "MAP", "지도", closeButton: true);

            var hint = K.Text("Hint", w.body, "장소를 고르면 그곳으로 이동한다.  M 또는 Esc로 닫는다.", 16, UITheme.TextDim, TextAlignmentOptions.TopLeft, spacing: 1f);
            K.SetRect(hint.rectTransform, K.TopLeft, K.TopRight, K.TopLeft, new Vector2(50, -26), new Vector2(-100, 54));

            var board = K.Rect("Board", w.body);
            K.Stretch(board, 48, 40, 48, 100);
            var boardSize = new Vector2(size.x - 96, size.y - 126 - 140);
            var grid = Rect<RawImage>("Grid", board);
            grid.texture = UIArtGenerator.LoadTexture("ui_grid");
            grid.color = UITheme.Periwinkle.WithAlpha(0.035f);
            grid.uvRect = new Rect(0, 0, boardSize.x / 64f, boardSize.y / 64f);
            K.Stretch(grid.rectTransform);
            var frame = K.Sprite("Frame", board, "ui_cut6_line", UITheme.LineDim, sliced: true);
            K.Stretch(frame.rectTransform);

            var lines = K.Rect("Lines", board);
            K.Stretch(lines);
            var lineTemplate = Rect<RawImage>("LineTemplate", lines);
            lineTemplate.texture = UIArtGenerator.LoadTexture("ui_dash");
            lineTemplate.color = UITheme.Periwinkle.WithAlpha(0.26f);
            K.Place(lineTemplate.rectTransform, K.Center, Vector2.zero, new Vector2(200, 2));

            var nodes = K.Rect("Nodes", board);
            K.Stretch(nodes);
            var template = CreateMapNode(nodes, "NodeTemplate", "", Vector2.zero);

            // 지금 데이터의 장소마다 노드를 하나씩 놓는다 (이후 위치는 씬에서 옮긴다).
            var data = Resources.Load<ExplorationData>(ExplorationData.ResourcePath);
            var places = new[] { new Vector2(-300, -90), new Vector2(10, 110), new Vector2(320, -40), new Vector2(-60, -180), new Vector2(330, 170) };
            if (data != null)
            {
                int i = 0;
                foreach (var loc in data.locations)
                {
                    var pos = i < places.Length ? places[i] : new Vector2(-400 + 160 * (i - places.Length), 200);
                    CreateMapNode(nodes, "Node_" + loc.id, loc.id, pos, loc.displayName);
                    i++;
                }
            }

            var panel = w.overlay.gameObject.AddComponent<ExplorationMapPanel>();
            K.SetField(panel, "panel", w.anim);
            K.SetField(panel, "nodeRoot", nodes);
            K.SetField(panel, "nodeTemplate", template);
            K.SetField(panel, "lineRoot", lines);
            K.SetField(panel, "lineTemplate", lineTemplate);
            K.SetField(panel, "closeButton", w.close);
            return panel;
        }

        /// <summary>지도 노드: 육각형(클릭) + 테두리 + 가운데 마름모, 아래 이름과 영문 id, 위 HERE/NEW.</summary>
        static ExplorationMapNode CreateMapNode(Transform parent, string objName, string locationId, Vector2 pos, string displayName = "장소")
        {
            var fill = K.Sprite(objName, parent, "ui_hex_fill", UITheme.Periwinkle.WithAlpha(0.1f), raycast: true);
            K.Place(fill.rectTransform, K.Center, pos, new Vector2(64, 74));
            var line = K.Sprite("Line", fill.transform, "ui_hex_ring", UITheme.Periwinkle.WithAlpha(0.38f));
            K.Stretch(line.rectTransform);
            var core = K.Sprite("Core", fill.transform, "ui_diamond", UITheme.TextDim);
            K.Place(core.rectTransform, K.Center, Vector2.zero, new Vector2(14, 14));
            // 이름도 누를 수 있게 raycast를 켠다 (클릭은 부모 노드가 받는다).
            var name = K.Text("Name", fill.transform, displayName, 21, UITheme.Text, TextAlignmentOptions.Center, spacing: 2f);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.raycastTarget = true;
            K.Place(name.rectTransform, K.Center, new Vector2(0, -60), new Vector2(240, 30));
            var sub = K.Mono("Sub", fill.transform, locationId.Replace('_', ' ').ToUpperInvariant(), 11, UITheme.TextDim, TextAlignmentOptions.Center, 16f);
            K.Place(sub.rectTransform, K.Center, new Vector2(0, -86), new Vector2(280, 18));
            var badge = K.Text("Badge", fill.transform, "", 14, UITheme.Lav, TextAlignmentOptions.Center, spacing: 2f, bold: true);
            K.Place(badge.rectTransform, K.Center, new Vector2(0, 56), new Vector2(200, 20));
            var badgeIcon = K.Sprite("BadgeIcon", fill.transform, "ui_diamond", UITheme.Amber);
            K.Place(badgeIcon.rectTransform, K.Center, new Vector2(-40, 56), new Vector2(11, 11));
            badgeIcon.enabled = false;

            var node = fill.gameObject.AddComponent<ExplorationMapNode>();
            K.SetValue(node, "locationId", p => p.stringValue = locationId);
            K.SetField(node, "fill", fill);
            K.SetField(node, "line", line);
            K.SetField(node, "core", core);
            K.SetField(node, "nameText", name);
            K.SetField(node, "subText", sub);
            K.SetField(node, "badge", badge);
            K.SetField(node, "badgeIcon", badgeIcon);
            return node;
        }

        static T Rect<T>(string name, Transform parent) where T : Graphic
        {
            var g = K.Rect(name, parent).gameObject.AddComponent<T>();
            g.raycastTarget = false;
            return g;
        }
    }
}
