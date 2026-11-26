using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectVita.Battle;
using ProjectVita.Core;
using ProjectVita.Exploration;
using ProjectVita.Menus;
using ProjectVita.Story;
using ProjectVita.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yarn.Unity;
using Yarn.Unity.Editor;
using K = ProjectVita.EditorTools.UIKit;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// 씬 4개(Title, Story, Exploration, Battle)를 메뉴 하나로 만든다.
    /// - Yarn Project가 없으면 만든다 (Dialogue 폴더 아래 모든 .yarn 포함).
    /// - 임시 UI 그림과 UI 폰트, 리소스 목록, CSV 데이터를 먼저 맞춘다.
    /// - 씬을 처음부터 다시 만든다. 씬을 손으로 고친 내용은 사라진다. 바꿀 것은 이 파일(배치)과 UIKit(부품), UITheme(색)에서 고친다.
    /// - UI는 임시 UI 시안(dystopia-vn-ui.html)을 옮긴 것이다: 어두운 패널, 깎인 모서리, 페리윙클 테두리, 시안 강조, 모노 라벨, 스캔라인.
    /// - Build Settings에 네 씬을 맨 앞에 넣고, Episodes.csv를 검사한다.
    /// 여러 번 실행해도 안전하다. 씬 파일은 지우지 않고 내용만 바꾸므로 GUID가 유지된다.
    /// </summary>
    public static class DialogueSetup
    {
        const string MenuRoot = "Tools/Project Vita/";

        const string DialogueDir = "Assets/_Project/Dialogue";
        const string YarnProjectPath = DialogueDir + "/Dialogue.yarnproject";
        const string EpisodesCsvPath = "Assets/_Project/Data/Episodes.csv";
        const string ScenesDir = "Assets/_Project/Scenes";
        const string TitleScenePath = ScenesDir + "/" + EpisodeFlow.TitleSceneName + ".unity";
        const string StoryScenePath = ScenesDir + "/" + EpisodeFlow.StorySceneName + ".unity";
        const string ExplorationScenePath = ScenesDir + "/" + EpisodeFlow.ExplorationSceneName + ".unity";
        const string BattleScenePath = ScenesDir + "/" + EpisodeFlow.BattleSceneName + ".unity";

        // 기준 해상도. Player Settings(1단계)와 같다.
        static readonly Vector2 RefResolution = new Vector2(1920, 1080);

        static readonly Color ColDev = new Color(0.63f, 1f, 0.63f, 0.9f);

        [MenuItem(MenuRoot + "씬 생성 (Title, Story, Exploration, Battle)", priority = 10)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var yarnProject = EnsureYarnProject();
            var episodesCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(EpisodesCsvPath);
            if (yarnProject == null || episodesCsv == null)
            {
                Debug.LogError($"[Setup] Yarn Project({YarnProjectPath}) 또는 Episodes.csv({EpisodesCsvPath})가 없어서 씬을 만들 수 없다.");
                return;
            }
            UIArtGenerator.Generate();
            UIArtGenerator.EnsureFonts();
            AssetCatalogBuilder.Rebuild(log: false);
            DataImporter.ImportAll();

            BuildStoryScene(episodesCsv);
            BuildExplorationScene(episodesCsv);
            BuildBattleScene(episodesCsv);
            BuildTitleScene(episodesCsv);
            ApplyBuildScenes();

            EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
            Debug.Log("[Setup] 씬 생성 완료: Title, Story, Exploration, Battle. Title 씬에서 플레이한다.");

            ValidateEpisodes();
        }

        // ================================================================ Yarn Project

        static YarnProject EnsureYarnProject()
        {
            if (!File.Exists(YarnProjectPath))
            {
                // Yarn Spinner의 기본 프로젝트와 같은 설정에 언어만 한국어로 바꾼다.
                // sourceFiles 기본값이 "**/*.yarn"이라 Dialogue 폴더 아래의 .yarn이 전부 자동으로 들어간다.
                var project = new Yarn.Compiler.Project();
                project.BaseLanguage = "ko";
                project.ExcludeFilePatterns = new[] { "**/*~/*", "./Samples/Yarn Spinner*/*" };
                // [YarnCommand]에서 생성되는 명령 정의 파일(.ysls.json)을 참조한다. 명령 인자 검사에 쓰인다.
                project.Definitions ??= new();
                project.Definitions.Add("${workspaceRoot}/ProjectSettings/Packages/dev.yarnspinner/**/*.ysls.json");

                YarnEditorUtility.CreateYarnProject(YarnProjectPath, project);
                // 새 프로젝트는 .yarn 파일과 서로 의존해서 한 번 더 임포트된다. 그 전에 잡은 객체는 무효가 되므로
                // 임포트를 끝까지 마친 뒤에 다시 로드한다.
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[Setup] Yarn Project 생성: " + YarnProjectPath);
            }
            return AssetDatabase.LoadAssetAtPath<YarnProject>(YarnProjectPath);
        }

        // ================================================================ Story 씬

        static void BuildStoryScene(TextAsset episodesCsv)
        {
            var d = BuildDialogueScene(StoryScenePath, withTitleCard: true);
            var director = d.system.AddComponent<StoryDirector>();
            K.SetField(director, "runner", d.runner);
            K.SetField(director, "stage", d.stage);
            K.SetField(director, "episodesCsv", episodesCsv);
            K.SetField(director, "titleCard", d.titleCard);

            EditorSceneManager.SaveScene(d.scene, StoryScenePath);
            Debug.Log("[Setup] Story 씬 생성: " + StoryScenePath);
        }

        sealed class DialogueScene
        {
            public Scene scene;
            public Canvas canvas;
            public StoryStage stage;
            public DialogueRunner runner;
            public GameObject system;
            public RectTransform dialogueBox;
            public EpisodeTitleCard titleCard;
        }

        /// <summary>
        /// 대사가 나오는 씬의 공통 부분: 무대, 분위기 효과, 대사창, 선택지, HUD, 오른쪽 위 버튼, 컷인, 일시정지, 개발용 표시, DialogueRunner.
        /// 그리는 순서(아래부터): 시안 배경 → 배경 그림 → 인물 → CG → 비네트/와이프 → 노이즈/스캔라인 → 대사창 → HUD → 선택지 → 컷인 → 에피소드 카드 → 플래시/페이드
        /// </summary>
        static DialogueScene BuildDialogueScene(string path, bool withTitleCard = false)
        {
            var scene = OpenClean(path);
            CreateCameraAndLight();
            CreateEventSystem();

            var canvas = CreateCanvas("StoryCanvas", 0);
            var stage = canvas.gameObject.AddComponent<StoryStage>();

            // ---- 무대 (배경 그림이 없을 때는 시안의 보라 그라데이션과 격자가 보인다)
            K.MoodBackdrop(canvas.transform);
            var shakeRoot = K.Rect("ShakeRoot", canvas.transform);
            K.Stretch(shakeRoot);
            var bgBack = K.Img("BackgroundBack", shakeRoot, Color.white);
            K.Stretch(bgBack.rectTransform);
            var bgFront = K.Img("BackgroundFront", shakeRoot, Color.white);
            K.Stretch(bgFront.rectTransform);
            var ambient = K.Rect("Ambient", shakeRoot);
            K.Stretch(ambient);
            var characters = K.Rect("Characters", shakeRoot);
            K.Stretch(characters);
            var cg = K.Img("CG", shakeRoot, Color.white);
            K.Stretch(cg.rectTransform);

            var vignette = K.Img("Vignette", canvas.transform, Color.white);
            K.Stretch(vignette.rectTransform);
            var wipe = K.Img("Wipe", canvas.transform, Color.black);
            K.Stretch(wipe.rectTransform);

            // ---- 분위기 효과 (육각형, 먼지는 무대 안 / 노이즈, 스캔라인, 비네트는 무대 위)
            var fxLayer = K.Rect("ScreenFx", canvas.transform);
            K.Stretch(fxLayer);
            K.CreateScreenFx(ambient, fxLayer);

            // ---- 대사창
            var box = BuildDialogueBox(canvas.transform, out var parts);

            // ---- HUD (왼쪽 위)와 버튼 (오른쪽 위)
            CreateHud(canvas.transform);
            var quickBar = CreateQuickBar(canvas.transform, box.gameObject, out var menuButton, out var quickMenu);

            // ---- 선택지 (결정 겹), 컷인, 에피소드 카드
            var choice = BuildChoices(canvas.transform);
            var cutIn = CreateCutIn(canvas.transform);
            var titleCard = withTitleCard ? CreateEpisodeCard(canvas.transform, shakeRoot) : null;

            // ---- 화면 효과 (대사창 위)
            var flash = K.Img("Flash", canvas.transform, Color.white);
            K.Stretch(flash.rectTransform);
            var fade = K.Img("Fade", canvas.transform, Color.black);
            K.Stretch(fade.rectTransform);

            K.SetField(stage, "shakeRoot", shakeRoot);
            K.SetField(stage, "backgroundBack", bgBack);
            K.SetField(stage, "backgroundFront", bgFront);
            K.SetField(stage, "characterRoot", characters);
            K.SetField(stage, "cgImage", cg);
            K.SetField(stage, "vignette", vignette);
            K.SetField(stage, "wipeOverlay", wipe.rectTransform);
            K.SetField(stage, "flash", flash);
            K.SetField(stage, "fadeOverlay", fade);

            var backlog = CreatePauseCanvas(menuButton, LogKind.Dialogue).backlog;
            K.SetField(quickMenu, "backlog", backlog);
            CreateDevCanvas();

            // ---- 대화 시스템 (Runner + Presenter)
            var system = new GameObject("DialogueSystem");
            var presenter = system.AddComponent<StoryPresenter>();
            K.SetField(presenter, "dialogueBox", box.gameObject);
            K.SetField(presenter, "boxGroup", parts.group);
            K.SetField(presenter, "namePlate", parts.namePlate);
            K.SetField(presenter, "namePlateGroup", parts.plateGroup);
            K.SetField(presenter, "namePlateImage", parts.plate);
            K.SetField(presenter, "namePlateShadow", parts.plateShadow);
            K.SetField(presenter, "nameTagChip", parts.chip.gameObject);
            K.SetField(presenter, "nameChipImage", parts.chip);
            K.SetField(presenter, "nameTagText", parts.chipText);
            K.SetField(presenter, "nameText", parts.nameText);
            K.SetField(presenter, "accentBar", parts.accent);
            K.SetField(presenter, "bodyText", parts.body);
            K.SetField(presenter, "typingCursor", parts.cursor);
            K.SetField(presenter, "nextIndicator", parts.next);
            K.SetField(presenter, "nextArrow", parts.nextArrow);
            K.SetField(presenter, "optionsRoot", choice.options);
            K.SetField(presenter, "optionTemplate", choice.template);
            K.SetField(presenter, "choiceRoot", choice.root);
            K.SetField(presenter, "choiceBackdrop", choice.backdrop);
            K.SetField(presenter, "choiceHeader", choice.header);
            K.SetField(presenter, "choiceDim", choice.dim);
            K.SetField(presenter, "cutIn", cutIn);
            K.SetValue(presenter, "speechColor", p => p.colorValue = UITheme.Text);
            K.SetValue(presenter, "narrationColor", p => p.colorValue = UITheme.Narration);
            K.SetValue(presenter, "defaultNameColor", p => p.colorValue = UITheme.Violet);
            K.SetValue(presenter, "plateColor", p => p.colorValue = UITheme.Deep);
            K.SetValue(presenter, "unknownPlateColor", p => p.colorValue = UITheme.Lav);

            var runner = system.AddComponent<DialogueRunner>();
            var so = new SerializedObject(runner);
            // 앞 단계의 임포트로 객체가 바뀌었을 수 있으니 연결 직전에 다시 로드한다.
            var yarnProject = AssetDatabase.LoadAssetAtPath<YarnProject>(YarnProjectPath);
            if (yarnProject == null) Debug.LogError("[Setup] Yarn Project를 로드하지 못했다: " + YarnProjectPath);
            so.FindProperty("yarnProject").objectReferenceValue = yarnProject;
            so.FindProperty("autoStart").boolValue = false; // StoryDirector나 ExplorationController가 노드를 골라 시작한다.
            var presenters = so.FindProperty("dialoguePresenters");
            presenters.arraySize = 1;
            presenters.GetArrayElementAtIndex(0).objectReferenceValue = presenter;
            so.ApplyModifiedPropertiesWithoutUndo();

            return new DialogueScene { scene = scene, canvas = canvas, stage = stage, runner = runner, system = system, dialogueBox = box, titleCard = titleCard };
        }

        sealed class BoxParts
        {
            public CanvasGroup group;
            public GameObject namePlate;
            public CanvasGroup plateGroup;
            public Image plate;
            public Shadow plateShadow;
            public Image chip;
            public TMP_Text chipText;
            public TMP_Text nameText;
            public Image accent;
            public TMP_Text meta;
            public TMP_Text body;
            public RectTransform cursor;
            public CanvasGroup next;
            public RectTransform nextArrow;
        }

        /// <summary>
        /// 대사창 (무드 시안의 평소 겹, 조용하게): 얇은 테두리 판, 왼쪽 강조 막대(화자 색), 위쪽 눈금, 오른쪽 아래 꺾쇠, LOG 번호, 본문, 타이핑 커서, CLICK ▸.
        /// 이름표(결정 겹 느낌): 대사창 위쪽에 걸친 기울어진 진한 보라 판 + [식별 칩] + 굵은 이름, 판 그림자 = 화자 색.
        /// </summary>
        static RectTransform BuildDialogueBox(Transform canvas, out BoxParts p)
        {
            p = new BoxParts();
            var box = K.FramePanel("DialogueBox", canvas, UITheme.Panel, UITheme.VioletLine);
            var rt = box.rectTransform;
            K.SetRect(rt, K.Bottom, K.Bottom, K.Bottom, new Vector2(0, 58), new Vector2(1440, 232));
            p.group = box.gameObject.AddComponent<CanvasGroup>();
            p.group.blocksRaycasts = false;

            p.accent = K.Img("AccentBar", rt, UITheme.Violet);
            K.SetRect(p.accent.rectTransform, K.BottomLeft, K.TopLeft, K.Left, new Vector2(-1, 0), new Vector2(5, 2));

            // 위쪽 눈금, 오른쪽 아래 꺾쇠
            var ticks = K.Rect("Ticks", rt).gameObject.AddComponent<RawImage>();
            ticks.texture = UIArtGenerator.LoadTexture("ui_dash");
            ticks.color = UITheme.Violet.WithAlpha(0.8f);
            ticks.raycastTarget = false;
            K.Place(ticks.rectTransform, K.TopRight, new Vector2(-130, 7), new Vector2(260, 6));
            ticks.uvRect = new Rect(0, 0, 26f, 1f);
            var brH = K.Img("CornerH", rt, UITheme.Violet);
            K.Place(brH.rectTransform, K.BottomRight, new Vector2(1, -1), new Vector2(26, 2));
            var brV = K.Img("CornerV", rt, UITheme.Violet);
            K.Place(brV.rectTransform, K.BottomRight, new Vector2(1, -1), new Vector2(2, 26));

            // 줄 번호(LOG 000) 같은 장식 숫자는 두지 않는다. metaText는 비워 둔다.

            // 이름표: 위쪽 테두리에 걸쳐 놓인다. [칩][이름]
            var plate = K.Slab("NamePlate", rt, UITheme.Deep, K.SkewFor(60, 16), UITheme.Violet, new Vector2(8, -8));
            var plateRt = plate.rectTransform;
            plateRt.anchorMin = plateRt.anchorMax = new Vector2(0, 1);
            plateRt.pivot = new Vector2(0, 0);
            plateRt.anchoredPosition = new Vector2(22, -16);
            plateRt.sizeDelta = new Vector2(240, 60);
            var plateLayout = plate.gameObject.AddComponent<HorizontalLayoutGroup>();
            plateLayout.padding = new RectOffset(24, 38, 0, 0);
            plateLayout.spacing = 14;
            plateLayout.childAlignment = TextAnchor.MiddleLeft;
            plateLayout.childControlWidth = plateLayout.childControlHeight = true;
            plateLayout.childForceExpandWidth = plateLayout.childForceExpandHeight = false;
            plate.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            p.plateGroup = plate.gameObject.AddComponent<CanvasGroup>();
            p.plateGroup.blocksRaycasts = false;
            p.namePlate = plate.gameObject;
            p.plate = plate;
            p.plateShadow = plate.GetComponent<Shadow>();

            p.chip = K.Img("Chip", plate.transform, UITheme.Lav);
            var chipLayout = p.chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            chipLayout.padding = new RectOffset(9, 9, 4, 4);
            chipLayout.childAlignment = TextAnchor.MiddleCenter;
            chipLayout.childControlWidth = chipLayout.childControlHeight = true;
            p.chipText = K.Mono("ChipText", p.chip.transform, "ID", 13, UITheme.Ink, TextAlignmentOptions.Center, 14f, medium: true);
            p.nameText = K.Text("NameText", plate.transform, "이름", 30, UITheme.White, TextAlignmentOptions.Left, spacing: 4f, bold: true);
            p.nameText.textWrappingMode = TextWrappingModes.NoWrap;

            // 본문
            p.body = K.Text("BodyText", rt, "", 31, UITheme.Text, TextAlignmentOptions.TopLeft, spacing: 1f);
            p.body.lineSpacing = 30;
            K.Stretch(p.body.rectTransform, 72, 40, 110, 62);
            var cursor = K.Img("TypingCursor", p.body.transform, UITheme.Violet);
            cursor.rectTransform.anchorMin = cursor.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            cursor.rectTransform.pivot = Vector2.zero;
            cursor.rectTransform.sizeDelta = new Vector2(13, 30);
            p.cursor = cursor.rectTransform;

            // 다음 표시 ▸ (글자 없이 화살표만)
            var next = K.Rect("NextIndicator", rt);
            K.Place(next, K.BottomRight, new Vector2(-38, 20), new Vector2(160, 22));
            p.next = next.gameObject.AddComponent<CanvasGroup>();
            var arrow = K.Sprite("Arrow", next, "ui_tri", UITheme.Lav);
            K.Place(arrow.rectTransform, K.Right, Vector2.zero, new Vector2(12, 14));
            p.nextArrow = arrow.rectTransform;
            return rt;
        }

        sealed class ChoiceParts
        {
            public GameObject root;
            public CanvasGroup dim;
            public RectTransform backdrop;
            public CanvasGroup header;
            public RectTransform options;
            public ChoiceOptionView template;
        }

        /// <summary>
        /// 선택지 (무드 시안의 결정 겹): 오른쪽이 어두워지고, 기울어진 진한 보라 판이 깔리고, 그 위에 DECISION REQUIRED // 선택과
        /// 기울어진 검은 선택지 판들. 마우스를 올리면 푸른 보라가 왼쪽부터 차오른다. 고르면 흰 판 + SELECTED, 나머지는 REDACTED.
        /// </summary>
        static ChoiceParts BuildChoices(Transform canvas)
        {
            var c = new ChoiceParts();
            var root = K.Rect("Choices", canvas);
            K.Stretch(root);
            c.root = root.gameObject;

            var dim = K.Rect("Dim", root);
            K.Stretch(dim);
            c.dim = dim.gameObject.AddComponent<CanvasGroup>();
            c.dim.blocksRaycasts = false;
            K.Stretch(K.Img("Base", dim, UITheme.Ink.WithAlpha(0.18f)).rectTransform);
            var grad = K.Sprite("Gradient", dim, "ui_grad_h", UITheme.Ink.WithAlpha(0.75f));
            K.Stretch(grad.rectTransform);
            K.Rotate(grad.rectTransform, 180); // 오른쪽이 어둡게

            // 뒤판: 1500x540, 왼쪽 위 (880, 190), CSS rotate(-4deg)
            var backdrop = K.Img("Backdrop", root, UITheme.Deep);
            K.SetRect(backdrop.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(880 + 750, -(190 + 270)), new Vector2(1500, 540));
            K.Rotate(backdrop.rectTransform, 4);
            var bShadow = backdrop.gameObject.AddComponent<Shadow>();
            bShadow.effectColor = UITheme.Violet;
            bShadow.effectDistance = new Vector2(-16, 0);
            bShadow.useGraphicAlpha = false;
            var bGrad = K.Sprite("Shade", backdrop.transform, "ui_grad_h", UITheme.Deep2);
            K.Stretch(bGrad.rectTransform);
            K.Rotate(bGrad.rectTransform, 180);
            K.Halftone(backdrop.transform, 0.08f);
            c.backdrop = backdrop.rectTransform;

            // 선택지 묶음: 오른쪽 130, 위 300, 폭 820, CSS rotate(-4deg)
            var panel = K.Rect("Panel", root);
            K.SetRect(panel, K.TopRight, K.TopRight, K.TopLeft, new Vector2(-950, -300), new Vector2(820, 420));
            K.Rotate(panel, 4);

            var header = K.Rect("Header", panel);
            K.SetRect(header, K.TopLeft, K.TopRight, K.TopLeft, Vector2.zero, new Vector2(0, 24));
            c.header = header.gameObject.AddComponent<CanvasGroup>();
            var tape = K.Tape("Tape", header);
            K.Place(tape.rectTransform, K.Left, Vector2.zero, new Vector2(96, 14));
            var hKr = K.Text("Text", header, "선택", 20, UITheme.White, TextAlignmentOptions.Left, spacing: 6f, bold: true);
            K.Place(hKr.rectTransform, K.Left, new Vector2(112, 0), new Vector2(200, 28));
            var hEn = K.Mono("En", header, "CHOICE", 12, UITheme.Lav, TextAlignmentOptions.Left, 24f);
            K.Place(hEn.rectTransform, K.Left, new Vector2(170, -1), new Vector2(200, 20));

            var options = K.Rect("Options", panel);
            K.SetRect(options, K.TopLeft, K.TopRight, K.Top, new Vector2(0, -48), new Vector2(0, 0));
            var layout = options.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 22;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            options.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            c.options = options;
            c.template = ChoiceOption(options);
            return c;
        }

        /// <summary>선택지 한 칸: 투명한 누름 판(레이아웃 자리) 안에 움직이는 기울어진 판(Slab, 첫 번째 자식).</summary>
        static ChoiceOptionView ChoiceOption(Transform parent)
        {
            var root = K.Img("OptionTemplate", parent, new Color(0, 0, 0, 0), raycast: true);
            root.gameObject.AddComponent<LayoutElement>().preferredHeight = 106;
            root.gameObject.AddComponent<CanvasGroup>();
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = root;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            float skew = K.SkewFor(106, 14);
            var slab = K.Slab("Slab", root.transform, UITheme.Ink, skew, UITheme.Ink.WithAlpha(0f), new Vector2(12, -12), outline: UITheme.VioletLine);
            K.Stretch(slab.rectTransform);
            var sweep = K.Img("Sweep", slab.transform, UITheme.Violet);
            sweep.gameObject.AddComponent<UISkew>().Skew = skew;
            K.Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0, 1, 1);
            var chosen = K.Img("ChosenFill", slab.transform, UITheme.White);
            chosen.gameObject.AddComponent<UISkew>().Skew = skew;
            K.Stretch(chosen.rectTransform);
            chosen.rectTransform.pivot = new Vector2(0, 0.5f);
            chosen.rectTransform.localScale = new Vector3(0, 1, 1);

            var keyChip = K.Img("Key", slab.transform, UITheme.Lav);
            K.Place(keyChip.rectTransform, K.Left, new Vector2(36, 0), new Vector2(48, 48));
            var key = K.Mono("Text", keyChip.transform, "1", 22, UITheme.Ink, TextAlignmentOptions.Center, 0f, medium: true);
            K.Stretch(key.rectTransform);
            var label = K.Text("Label", slab.transform, "선택지", 38, UITheme.White, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            // 긴 선택지는 글자를 줄여서 넣는다 (그래도 넘치면 …)
            label.enableAutoSizing = true;
            label.fontSizeMin = 26;
            label.fontSizeMax = 38;
            K.SetRect(label.rectTransform, K.Left, K.Right, K.Left, new Vector2(110, 0), new Vector2(-150, 60));
            var redact = K.Img("Redact", slab.transform, UITheme.Ink);
            K.SetRect(redact.rectTransform, K.Left, K.Right, K.Left, new Vector2(104, 0), new Vector2(-148, 54));
            redact.rectTransform.pivot = new Vector2(0, 0.5f);
            redact.rectTransform.localScale = new Vector3(0, 1, 1);
            var rText = K.Mono("Text", redact.transform, "REDACTED", 14, UITheme.TextFaint, TextAlignmentOptions.Left, 50f);
            K.Stretch(rText.rectTransform, 22, 0, 0, 0);
            var stamp = K.Stamp("Stamp", slab.transform, "SELECTED", 16, UITheme.White, new Vector2(170, 38), 6f, UITheme.Violet);
            K.SetRect(stamp, K.TopRight, K.TopRight, K.Center, new Vector2(-110, 4), new Vector2(170, 38));

            var hover = root.gameObject.AddComponent<UIHoverFx>();
            K.SetArray(hover, "sweep", new Object[] { sweep.rectTransform });
            K.SetArray(hover, "shadows", new Object[] { slab.GetComponent<Shadow>() });
            K.SetArray(hover, "shift", new Object[] { slab.rectTransform });
            K.SetValue(hover, "shiftBy", sp => sp.vector2Value = new Vector2(-20, 0));
            K.SetValue(hover, "time", sp => sp.floatValue = 0.18f);
            slab.GetComponent<Shadow>().effectColor = UITheme.Ink; // 알파 1이 기준. 처음엔 UIHoverFx가 0으로 둔다.

            var view = root.gameObject.AddComponent<ChoiceOptionView>();
            K.SetField(view, "button", button);
            K.SetField(view, "hover", hover);
            K.SetField(view, "keyText", key);
            K.SetField(view, "keyChip", keyChip);
            K.SetField(view, "labelText", label);
            K.SetField(view, "chosenFill", chosen.rectTransform);
            K.SetField(view, "redactBar", redact.rectTransform);
            K.SetField(view, "stamp", stamp);
            K.SetField(view, "stampGroup", stamp.GetComponent<CanvasGroup>());
            return view;
        }

        /// <summary>
        /// 컷인 (클라이맥스 겹): 흰 번쩍임 + 기울어진(CSS -7도) 진한 보라 띠(위아래 흰 선, 하프톤) + 아래 보라 줄 +
        /// 얼굴(테두리 빛 + 그림, 정체불명이면 눈에 검열 바) + 태그 / 큰 대사 / 작은 줄 + 바코드. 대사와 전투가 같이 쓴다.
        /// </summary>
        static CutInPresenter CreateCutIn(Transform canvas)
        {
            var root = K.Rect("CutIn", canvas);
            K.Stretch(root);
            var flash = K.Img("Flash", root, UITheme.White.WithAlpha(0f));
            K.Stretch(flash.rectTransform);

            var tilt = K.Rect("Tilt", root);
            K.SetRect(tilt, K.Center, K.Center, K.Center, new Vector2(0, 20), new Vector2(2400, 420));
            K.Rotate(tilt, 7);
            var stripe = K.Img("Stripe", tilt, UITheme.Violet);
            K.SetRect(stripe.rectTransform, K.Bottom, K.Bottom, K.Top, new Vector2(0, 12), new Vector2(2400, 18));

            var band = K.Img("Band", tilt, UITheme.Deep);
            K.SetRect(band.rectTransform, K.Center, K.Center, K.Center, Vector2.zero, new Vector2(2400, 360));
            band.gameObject.AddComponent<Mask>().showMaskGraphic = true; // 기울어져 있어서 RectMask2D 대신 Mask
            K.Halftone(band.transform, 0.1f);
            var top = K.Img("LineTop", band.transform, UITheme.White);
            K.SetRect(top.rectTransform, K.TopLeft, K.TopRight, K.Top, Vector2.zero, new Vector2(0, 3));
            var bottom = K.Img("LineBottom", band.transform, UITheme.White);
            K.SetRect(bottom.rectTransform, K.BottomLeft, K.BottomRight, K.Bottom, Vector2.zero, new Vector2(0, 3));

            // 얼굴: 띠보다 커서 위아래가 잘린다 (띠의 Mask)
            var face = K.Rect("Face", band.transform);
            K.Place(face, K.Right, new Vector2(-250, -10), new Vector2(640, 640));
            var rim = K.Img("Rim", face, UITheme.Blue);
            K.Stretch(rim.rectTransform);
            rim.rectTransform.anchoredPosition = new Vector2(-8, 0);
            var faceImg = K.Img("Image", face, UITheme.Deep2);
            K.Stretch(faceImg.rectTransform);
            var eyes = K.Img("Eyes", face, UITheme.Ink);
            K.Place(eyes.rectTransform, K.Top, new Vector2(0, -204), new Vector2(340, 66));
            var art = K.Mono("ArtLabel", face, "CUT-IN ART  //  컷인 그림 자리", 12, UITheme.Lav.WithAlpha(0.7f), TextAlignmentOptions.Left, 30f);
            K.Place(art.rectTransform, K.TopLeft, new Vector2(150, -470), new Vector2(480, 18));

            var tag = K.Mono("Tag", band.transform, "VOICE // UNIDENTIFIED", 16, UITheme.Lav, TextAlignmentOptions.Left, 40f);
            K.Place(tag.rectTransform, K.TopLeft, new Vector2(420, -66), new Vector2(1200, 22));
            var line = K.ShadowText("Line", band.transform, "대사", 96, UITheme.White, UITheme.Ink, new Vector2(7, -7), UIArtGenerator.KoreanBold, TextAlignmentOptions.Left, out var lineGroup, 2f);
            K.Place(lineGroup, K.TopLeft, new Vector2(420, -100), new Vector2(1400, 120));
            var sub = K.Mono("Sub", band.transform, "", 14, UITheme.TextDim, TextAlignmentOptions.Left, 30f);
            K.Place(sub.rectTransform, K.TopLeft, new Vector2(420, -246), new Vector2(1200, 20));

            var cut = root.gameObject.AddComponent<CutInPresenter>();
            K.SetField(cut, "root", root.gameObject);
            K.SetField(cut, "flash", flash);
            K.SetField(cut, "band", band.rectTransform);
            K.SetField(cut, "stripe", stripe.rectTransform);
            K.SetField(cut, "face", face);
            K.SetField(cut, "faceImage", faceImg);
            K.SetField(cut, "faceRim", rim);
            K.SetField(cut, "eyes", eyes.gameObject);
            K.SetField(cut, "artLabel", art.gameObject);
            K.SetField(cut, "tagText", tag);
            K.SetField(cut, "lineText", line);
            K.SetField(cut, "subText", sub);
            K.SetField(cut, "placeholderFace", UIArtGenerator.Load("ui_sil_bust"));
            K.SetValue(cut, "placeholderTint", sp => sp.colorValue = UITheme.Deep2);
            // CutInPresenter가 Awake에서 끈다. 처음부터 꺼 두면 Awake가 늦어지므로 켠 채로 둔다.
            return cut;
        }

        /// <summary>
        /// 에피소드 시작 카드: 어둡게 + 기울어진(CSS -5도) 보라 판(FILE OPENED, 바코드, EPISODE 00, 제목, NODE) + 경고 테이프 + CLASSIFIED 도장 + 검열 바 네 줄.
        /// </summary>
        static EpisodeTitleCard CreateEpisodeCard(Transform canvas, RectTransform shakeTarget)
        {
            var host = K.Rect("EpisodeCardHost", canvas);
            K.Stretch(host);
            var card = host.gameObject.AddComponent<EpisodeTitleCard>();
            var root = K.Rect("EpisodeCard", host);
            K.Stretch(root);
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var dim = K.Img("Dim", root, UITheme.Ink.WithAlpha(0.6f));
            K.Stretch(dim.rectTransform);
            var dimGroup = dim.gameObject.AddComponent<CanvasGroup>();

            var tape = K.Tape("Tape", root);
            K.SetRect(tape.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -699), new Vector2(2400, 46));
            K.Rotate(tape.rectTransform, 5);

            var slab = K.Img("Slab", root, UITheme.Deep);
            K.SetRect(slab.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(240 + 470, -(320 + 165)), new Vector2(940, 330));
            K.Rotate(slab.rectTransform, 5);
            var sShadow = slab.gameObject.AddComponent<Shadow>();
            sShadow.effectColor = UITheme.Violet;
            sShadow.effectDistance = new Vector2(16, -16);
            sShadow.useGraphicAlpha = false;
            var shade = K.Sprite("Shade", slab.transform, "ui_grad_h", UITheme.Deep2);
            K.Stretch(shade.rectTransform);
            K.Rotate(shade.rectTransform, 180);
            K.Halftone(slab.transform, 0.09f);
            var number = K.Display("Number", slab.transform, "EPISODE 00", 32, UITheme.Lav, TextAlignmentOptions.Left, 20f);
            K.Place(number.rectTransform, K.TopLeft, new Vector2(56, -52), new Vector2(800, 44));
            var title = K.ShadowText("Title", slab.transform, "프롤로그", 112, UITheme.White, UITheme.Ink, new Vector2(8, -8), UIArtGenerator.KoreanBold, TextAlignmentOptions.Left, out var titleGroup, 0f);
            K.Place(titleGroup, K.TopLeft, new Vector2(56, -104), new Vector2(840, 130));

            var stamp = K.Stamp("Stamp", root, "CLASSIFIED", 30, UITheme.White, new Vector2(330, 64), 12f, UITheme.Ink.WithAlpha(0.35f));
            K.SetRect(stamp, K.TopLeft, K.TopLeft, K.Center, new Vector2(820 + 165, -(520 + 32)), new Vector2(330, 64));

            var barsRoot = K.Rect("Bars", root);
            K.SetRect(barsRoot, K.Center, K.Center, K.Center, Vector2.zero, new Vector2(2400, 1080));
            K.Rotate(barsRoot, 5);
            var bars = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var bar = K.Img("Bar" + i, barsRoot, UITheme.Ink);
                K.SetRect(bar.rectTransform, K.TopLeft, K.TopRight, new Vector2(0, 1), new Vector2(0, -(300 + i * 112)), new Vector2(0, 114));
                var edge = K.Img("Edge", bar.transform, UITheme.Violet);
                K.SetRect(edge.rectTransform, K.TopLeft, K.TopRight, K.Bottom, Vector2.zero, new Vector2(0, 4));
                bar.rectTransform.localScale = new Vector3(0, 1, 1);
                bars[i] = bar.rectTransform;
            }

            K.SetField(card, "root", root.gameObject);
            K.SetField(card, "dim", dimGroup);
            K.SetField(card, "slab", slab.rectTransform);
            K.SetField(card, "tape", tape.rectTransform);
            K.SetField(card, "stamp", stamp);
            K.SetField(card, "stampGroup", stamp.GetComponent<CanvasGroup>());
            K.SetField(card, "numberText", number);
            K.SetField(card, "titleText", title);
            K.SetArray(card, "bars", bars);
            K.SetField(card, "shakeTarget", shakeTarget);
            return card;
        }

        /// <summary>왼쪽 위 HUD (평소 겹): ● REC, 에피소드 줄(굵게), LOC 줄(작게).</summary>
        static void CreateHud(Transform canvas)
        {
            var hud = K.Rect("Hud", canvas);
            K.Place(hud, K.TopLeft, new Vector2(56, -42), new Vector2(900, 90));
            var dot = K.Sprite("RecDot", hud, "ui_dot", UITheme.Alert);
            K.Place(dot.rectTransform, K.TopLeft, new Vector2(-3, -1), new Vector2(16, 16));
            var rec = K.Mono("Rec", hud, "REC", 14, UITheme.Lav, TextAlignmentOptions.Left, 30f);
            K.Place(rec.rectTransform, K.TopLeft, new Vector2(20, 0), new Vector2(200, 18));
            var ep = K.Text("Episode", hud, "", 22, UITheme.White, TextAlignmentOptions.Left, spacing: 4f, bold: true);
            ep.textWrappingMode = TextWrappingModes.NoWrap;
            K.Place(ep.rectTransform, K.TopLeft, new Vector2(0, -26), new Vector2(900, 30));
            var panel = hud.gameObject.AddComponent<HudPanel>();
            K.SetField(panel, "recDot", dot);
            K.SetField(panel, "episodeText", ep);
        }

        /// <summary>오른쪽 위 버튼: [AUTO][SKIP][LOG] (대사 중에만) [MENU].</summary>
        static RectTransform CreateQuickBar(Transform canvas, GameObject dialogueBox, out Button menuButton, out DialogueQuickMenu quickMenu)
        {
            var bar = K.Rect("QuickBar", canvas);
            K.Place(bar, K.TopRight, new Vector2(-56, -40), new Vector2(360, 66));
            var layout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10;
            layout.childAlignment = TextAnchor.UpperRight;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            var group = K.Rect("DialogueButtons", bar);
            var groupLayout = group.gameObject.AddComponent<HorizontalLayoutGroup>();
            groupLayout.spacing = 10;
            groupLayout.childControlWidth = groupLayout.childControlHeight = true;
            groupLayout.childForceExpandWidth = groupLayout.childForceExpandHeight = false;
            var groupCanvas = group.gameObject.AddComponent<CanvasGroup>();
            var size = new Vector2(76, 66);
            var auto = K.IconButton("AutoButton", group, "icon_auto", "AUTO", size);
            var skip = K.IconButton("SkipButton", group, "icon_skip", "SKIP", size);
            var log = K.IconButton("LogButton", group, "icon_log", "LOG", size);
            menuButton = K.IconButton("MenuButton", bar, "icon_menu", "MENU", size);

            quickMenu = bar.gameObject.AddComponent<DialogueQuickMenu>();
            K.SetField(quickMenu, "logButton", log);
            K.SetField(quickMenu, "autoButton", auto);
            K.SetField(quickMenu, "skipButton", skip);
            K.SetField(quickMenu, "dialogueBox", dialogueBox);
            K.SetField(quickMenu, "dialogueGroup", groupCanvas);
            return bar;
        }

        // ================================================================ 일시정지와 그 위의 창들

        enum LogKind { None, Dialogue, Battle }

        sealed class PauseParts
        {
            public BacklogPanel backlog;
            public BattleStatusPanel status;
        }

        /// <summary>
        /// 일시정지 메뉴와 그 위에 뜨는 창들(기록, 세이브 슬롯, 설정, 확인창, 알림). 전투 씬이면 전투 기록과 능력치 창도.
        /// </summary>
        static PauseParts CreatePauseCanvas(Button menuButton, LogKind log)
        {
            var canvas = CreateCanvas("PauseCanvas", 50);
            bool withBacklog = log != LogKind.None;
            bool battle = log == LogKind.Battle;

            int items = withBacklog ? 7 : 6;
            var win = K.CreateWindow(canvas.transform, "PausePanel", new Vector2(640, 124 + 20 + items * 66 + 26), "", "PAUSED", "일시정지", closeButton: false);
            var list = K.Rect("Items", win.body);
            K.Stretch(list, 22, 26, 22, 20);
            var listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            listLayout.childControlWidth = listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;
            var resume = PauseItem(list, "계속하기", "RESUME");
            var backlogButton = withBacklog ? PauseItem(list, battle ? "전투 기록" : "대사 기록", battle ? "COMBAT LOG" : "BACKLOG") : null;
            var save = PauseItem(list, "저장", "SAVE");
            var load = PauseItem(list, "불러오기", "LOAD");
            var settingsButton = PauseItem(list, "설정", "SETTINGS");
            var title = PauseItem(list, "타이틀로", "TO TITLE");
            var quit = PauseItem(list, "게임 종료", "QUIT", danger: true);
            K.SetValue(win.anim, "showScale", sp => sp.floatValue = 0.94f);
            K.SetValue(win.anim, "showOffset", sp => sp.vector2Value = new Vector2(0, -26));
            K.SetValue(win.anim, "popEase", sp => sp.boolValue = true);
            K.SetValue(win.anim, "showTime", sp => sp.floatValue = 0.32f);
            K.SetField(win.anim, "staggerRoot", list);

            // 그리는 순서 = 만든 순서. 메뉴 위에 대사 기록, 슬롯, 설정, 확인창, 알림이 뜬다.
            var backlog = withBacklog ? CreateBacklogPanel(canvas, battle) : null;
            var status = battle ? CreateStatusPanel(canvas) : null;
            var confirm = CreateConfirmDialog(canvas);
            var slots = CreateSaveSlotPanel(canvas, confirm);
            var settings = CreateSettingsPanel(canvas);
            CreateToast(canvas);

            var pause = canvas.gameObject.AddComponent<PauseMenu>();
            K.SetField(pause, "panel", win.anim);
            K.SetField(pause, "openButton", menuButton);
            K.SetField(pause, "resumeButton", resume);
            K.SetField(pause, "backlogButton", backlogButton);
            K.SetField(pause, "saveButton", save);
            K.SetField(pause, "loadButton", load);
            K.SetField(pause, "settingsButton", settingsButton);
            K.SetField(pause, "titleButton", title);
            K.SetField(pause, "quitButton", quit);
            K.SetField(pause, "settings", settings);
            K.SetField(pause, "slots", slots);
            K.SetField(pause, "backlog", backlog);
            K.SetField(pause, "confirm", confirm);
            K.SetArray(pause, "extraPanels", status != null ? new Object[] { status } : new Object[0]);
            return new PauseParts { backlog = backlog, status = status };
        }

        /// <summary>
        /// 일시정지 메뉴 항목: 한글 + 오른쪽 영문. 마우스를 올리면 왼쪽 막대, 옅은 강조 띠, ▸가 나타나고 글자가 오른쪽으로 밀린다.
        /// </summary>
        internal static Button PauseItem(Transform list, string kr, string en, bool danger = false)
        {
            var root = K.Img("Item_" + en.Replace(' ', '_'), list, new Color(0, 0, 0, 0), raycast: true);
            root.gameObject.AddComponent<LayoutElement>().preferredHeight = 66;
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = root;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            // 마우스를 올리면 기울어진 판(검열 바)이 왼쪽부터 차오르고 그림자가 생긴다 (타이틀 메뉴 커서와 같은 모양)
            var accent = danger ? UITheme.Alert : UITheme.Violet;
            float skew = K.SkewFor(56, 16);
            var slab = K.Slab("Slab", root.transform, danger ? UITheme.Alert.WithAlpha(0.35f) : UITheme.Deep, skew, accent.WithAlpha(0f), new Vector2(8, -8));
            K.Stretch(slab.rectTransform, -14, 5, 6, 5);
            slab.rectTransform.pivot = new Vector2(0, 0.5f);
            slab.rectTransform.localScale = new Vector3(0, 1, 1);
            var edge = K.Img("Edge", slab.transform, UITheme.White);
            edge.gameObject.AddComponent<UISkew>().Skew = skew;
            K.SetRect(edge.rectTransform, K.BottomLeft, K.TopLeft, K.Left, Vector2.zero, new Vector2(6, 0));
            var label = K.Text("Label", root.transform, kr, 29, danger ? UITheme.Alert : UITheme.Text, TextAlignmentOptions.Left, spacing: 4f, bold: true);
            K.Place(label.rectTransform, K.Left, new Vector2(26, 0), new Vector2(380, 56));
            // 오른쪽 작은 영문(RESUME 등)은 뺐다. en은 오브젝트 이름에만 쓴다.
            var shadow = slab.GetComponent<Shadow>();
            shadow.effectColor = accent; // 알파 1이 기준. UIHoverFx가 처음에 0으로 둔다.

            var hover = root.gameObject.AddComponent<UIHoverFx>();
            K.SetArray(hover, "sweep", new Object[] { slab.rectTransform });
            K.SetArray(hover, "shadows", new Object[] { shadow });
            K.SetArray(hover, "shift", new Object[] { label.rectTransform });
            K.SetValue(hover, "shiftBy", sp => sp.vector2Value = new Vector2(10, 0));
            K.SetArray(hover, "tint", new Object[] { label });
            K.SetValue(hover, "hoverColor", sp => sp.colorValue = UITheme.White);
            K.SetValue(hover, "time", sp => sp.floatValue = 0.18f);
            return button;
        }

        // ================================================================ 대사 기록

        /// <summary>대사 기록 창. battle이면 같은 창으로 전투 기록(BattleLog)을 보여 준다.</summary>
        static BacklogPanel CreateBacklogPanel(Canvas canvas, bool battle)
        {
            var win = battle
                ? K.CreateWindow(canvas.transform, "BattleLogPanel", new Vector2(1220, 840), "이번 전투", "LOG", "전투 기록", closeButton: true)
                : K.CreateWindow(canvas.transform, "BacklogPanel", new Vector2(1220, 840), "최근 300줄 · L 또는 휠 위로", "BACKLOG", "대사 기록", closeButton: true);

            var area = K.Rect("Scroll", win.body);
            K.Stretch(area, 40, 22, 30, 14);
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            var viewport = K.Img("Viewport", area, Color.clear, raycast: true); // 휠과 드래그를 받으려면 레이캐스트 대상이 있어야 한다
            K.Stretch(viewport.rectTransform, 0, 0, 22, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = K.Rect("Content", viewport.transform);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(4, 10, 0, 20);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 기록 한 줄: ▸ 이름 // 칩 / 대사 / 아래 구분선
            var entry = K.Rect("EntryTemplate", content);
            entry.gameObject.AddComponent<CanvasGroup>();
            var entryLayout = entry.gameObject.AddComponent<VerticalLayoutGroup>();
            entryLayout.padding = new RectOffset(6, 6, 18, 22);
            entryLayout.spacing = 8;
            entryLayout.childControlWidth = entryLayout.childControlHeight = true;
            entryLayout.childForceExpandWidth = true;
            entryLayout.childForceExpandHeight = false;
            var nameRow = K.Rect("NameRow", entry);
            nameRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
            var marker = K.Sprite("Marker", nameRow, "ui_tri", UITheme.Periwinkle);
            K.Place(marker.rectTransform, K.Left, new Vector2(0, 0), new Vector2(9, 11));
            var nameText = K.Mono("Name", nameRow, "이름", 16, UITheme.PeriwinkleBright, TextAlignmentOptions.Left, 16f);
            K.SetRect(nameText.rectTransform, K.BottomLeft, K.TopRight, K.Left, new Vector2(20, 0), new Vector2(-20, 0));
            var body = K.Text("Body", entry, "대사", 26, UITheme.Text, TextAlignmentOptions.TopLeft, spacing: 1f);
            body.lineSpacing = 14;
            var sep = K.Img("Separator", entry, UITheme.LineDim);
            sep.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            K.SetRect(sep.rectTransform, K.BottomLeft, K.BottomRight, K.Bottom, Vector2.zero, new Vector2(0, 2));
            var entryView = entry.gameObject.AddComponent<BacklogEntry>();
            K.SetField(entryView, "nameRow", nameRow.gameObject);
            K.SetField(entryView, "marker", marker);
            K.SetField(entryView, "nameText", nameText);
            K.SetField(entryView, "bodyText", body);

            var empty = K.Text("Empty", win.body, battle ? "아직 교전 기록이 없습니다." : "아직 기록된 대사가 없습니다.", 24, UITheme.TextDim, TextAlignmentOptions.Center);
            K.Stretch(empty.rectTransform);

            var barGo = DefaultControls.CreateScrollbar(new DefaultControls.Resources());
            barGo.name = "Scrollbar";
            SetLayerRecursive(barGo, LayerMask.NameToLayer("UI"));
            barGo.transform.SetParent(area, false);
            K.SetRect((RectTransform)barGo.transform, K.BottomRight, K.TopRight, K.Right, Vector2.zero, new Vector2(5, 0));
            var bar = barGo.GetComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            barGo.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            bar.targetGraphic.color = UITheme.Periwinkle;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };

            scroll.content = content;
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var panel = canvas.gameObject.AddComponent<BacklogPanel>();
            K.SetField(panel, "panel", win.anim);
            K.SetField(panel, "scroll", scroll);
            K.SetField(panel, "content", content);
            K.SetField(panel, "entryTemplate", entryView);
            K.SetField(panel, "emptyLabel", empty.gameObject);
            K.SetField(panel, "closeButton", win.close);
            K.SetValue(panel, "battleSource", sp => sp.boolValue = battle);
            return panel;
        }

        // ================================================================ 세이브 슬롯 (타이틀과 일시정지 공용)

        static SaveSlotPanel CreateSaveSlotPanel(Canvas canvas, ConfirmDialog confirm)
        {
            var win = K.CreateWindow(canvas.transform, "SaveSlotPanel", new Vector2(1420, 930), "", "SAVE", "저장", closeButton: true);

            // 2열 x 4행 = 자동 저장 + 슬롯 7개
            var grid = K.Rect("Grid", win.body);
            K.SetRect(grid, K.Top, K.Top, K.Top, new Vector2(0, -26), new Vector2(1324, 734));
            var gridLayout = grid.gameObject.AddComponent<GridLayoutGroup>();
            gridLayout.cellSize = new Vector2(650, 170);
            gridLayout.spacing = new Vector2(24, 18);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 2;
            K.SetField(win.anim, "staggerRoot", grid);
            K.SetValue(win.anim, "staggerStep", sp => sp.floatValue = 0.04f);

            var fill = K.CutPanel("SlotTemplate", grid, 10, Color.white, UITheme.LineDim, raycast: true);
            var button = fill.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            K.Colors(button, UITheme.SlotFill, UITheme.SlotHover, new Color32(28, 33, 46, 250));
            var line = fill.transform.Find("Line").GetComponent<Image>();
            var content = K.Rect("Content", fill.transform);
            K.Stretch(content);
            // 흐리게 하기는 안쪽 묶음에. 카드 자체의 알파는 창이 열릴 때 차례로 나타나는 애니메이션이 쓴다.
            var group = content.gameObject.AddComponent<CanvasGroup>();

            var thumb = K.Rect("Thumbnail", content).gameObject.AddComponent<RawImage>();
            thumb.raycastTarget = false;
            K.Place(thumb.rectTransform, K.Left, new Vector2(16, 0), new Vector2(240, 135));
            var thumbLine = thumb.gameObject.AddComponent<Outline>();
            thumbLine.effectColor = UITheme.LineDim;
            thumbLine.effectDistance = new Vector2(1, -1);
            var thumbLabel = K.Text("ThumbnailLabel", thumb.transform, "", 15, UITheme.TextFaint, TextAlignmentOptions.Center, spacing: 1f);
            K.Stretch(thumbLabel.rectTransform);

            float x = 276;
            var slotText = K.Text("Slot", content, "슬롯 01", 15, UITheme.Lav, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            K.Place(slotText.rectTransform, K.TopLeft, new Vector2(x, -16), new Vector2(240, 20));
            var status = K.Text("Status", content, "빈 칸", 15, UITheme.TextFaint, TextAlignmentOptions.Right, spacing: 2f);
            K.Place(status.rectTransform, K.TopRight, new Vector2(-22, -16), new Vector2(140, 20));
            var chapter = K.Text("Chapter", content, "—", 24, UITheme.Text, TextAlignmentOptions.Left, spacing: 2f);
            chapter.textWrappingMode = TextWrappingModes.NoWrap;
            chapter.overflowMode = TextOverflowModes.Ellipsis;
            K.Place(chapter.rectTransform, K.TopLeft, new Vector2(x, -44), new Vector2(352, 34));
            var preview = K.Text("Preview", content, "", 19, UITheme.TextDim, TextAlignmentOptions.TopLeft, spacing: 1f);
            preview.overflowMode = TextOverflowModes.Ellipsis;
            preview.lineSpacing = 8;
            K.Place(preview.rectTransform, K.TopLeft, new Vector2(x, -82), new Vector2(352, 54));
            var time = K.Mono("Time", content, "", 13, UITheme.Periwinkle, TextAlignmentOptions.Left, 12f);
            K.Place(time.rectTransform, K.BottomLeft, new Vector2(x, 14), new Vector2(260, 20));
            var badge = K.Text("Badge", content, "덮어쓰기", 14, UITheme.Lav, TextAlignmentOptions.Right, spacing: 2f, bold: true);
            K.Place(badge.rectTransform, K.BottomRight, new Vector2(-22, 14), new Vector2(160, 20));

            var hover = fill.gameObject.AddComponent<UIHoverFx>();
            K.SetArray(hover, "shift", new Object[] { content });
            K.SetValue(hover, "shiftBy", sp => sp.vector2Value = new Vector2(0, 3));
            K.SetArray(hover, "lineTint", new Object[] { line });
            K.SetValue(hover, "lineHoverColor", sp => sp.colorValue = UITheme.Cyan.WithAlpha(0.42f));

            var card = fill.gameObject.AddComponent<SaveSlotCard>();
            K.SetField(card, "button", button);
            K.SetField(card, "group", group);
            K.SetField(card, "thumbnail", thumb);
            K.SetField(card, "thumbnailLabel", thumbLabel);
            K.SetField(card, "slotText", slotText);
            K.SetField(card, "statusText", status);
            K.SetField(card, "chapterText", chapter);
            K.SetField(card, "previewText", preview);
            K.SetField(card, "timeText", time);
            K.SetField(card, "badgeText", badge);

            var panel = canvas.gameObject.AddComponent<SaveSlotPanel>();
            K.SetField(panel, "panel", win.anim);
            K.SetField(panel, "eyebrowText", win.eyebrow);
            K.SetField(panel, "titleText", win.title);
            K.SetField(panel, "grid", grid);
            K.SetField(panel, "cardTemplate", card);
            K.SetField(panel, "closeButton", win.close);
            K.SetField(panel, "confirm", confirm);
            return panel;
        }

        // ================================================================ 설정 (타이틀과 일시정지 공용)

        static SettingsPanel CreateSettingsPanel(Canvas canvas)
        {
            var win = K.CreateWindow(canvas.transform, "SettingsPanel", new Vector2(900, 880), "바로 적용되고 자동으로 저장된다", "SETTINGS", "설정", closeButton: true);
            K.SetValue(win.anim, "showScale", sp => sp.floatValue = 1f);
            K.SetValue(win.anim, "showOffset", sp => sp.vector2Value = new Vector2(0, -12));
            K.SetValue(win.anim, "showTime", sp => sp.floatValue = 0.3f);

            var list = K.Rect("Rows", win.body);
            K.Stretch(list, 52, 20, 52, 8);
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            K.GroupLabel(list, "텍스트");
            var (speed, speedValue) = K.Slider(K.SettingRow(list, "텍스트 속도", "TYPE SPEED"));
            var (auto, autoValue) = K.Slider(K.SettingRow(list, "자동 진행 속도", "AUTO SPEED"));
            var skipRead = K.Toggle(K.SettingRow(list, "읽은 대사만 건너뛰기", "SKIP READ ONLY"));
            K.GroupLabel(list, "화면");
            var scan = K.Toggle(K.SettingRow(list, "CRT 스캔라인", "SCANLINES"));
            var grain = K.Toggle(K.SettingRow(list, "필름 노이즈", "FILM GRAIN"));
            var shake = K.Toggle(K.SettingRow(list, "화면 흔들림", "SCREEN SHAKE"));
            var full = K.Toggle(K.SettingRow(list, "전체 화면", "FULLSCREEN"));
            K.GroupLabel(list, "소리");
            var (bgm, bgmValue) = K.Slider(K.SettingRow(list, "배경 음악", "BGM"));
            var (sfx, sfxValue) = K.Slider(K.SettingRow(list, "효과음", "SFX"));
            // "바로 적용되고 자동으로 저장된다"는 창 머리글에 있으니 아래에 또 쓰지 않는다.
            K.SetField(win.anim, "staggerRoot", list);
            K.SetValue(win.anim, "staggerStep", sp => sp.floatValue = 0.025f);

            var panel = canvas.gameObject.AddComponent<SettingsPanel>();
            K.SetField(panel, "panel", win.anim);
            K.SetField(panel, "textSpeedSlider", speed);
            K.SetField(panel, "textSpeedValue", speedValue);
            K.SetField(panel, "autoSpeedSlider", auto);
            K.SetField(panel, "autoSpeedValue", autoValue);
            K.SetField(panel, "skipReadOnlyToggle", skipRead);
            K.SetField(panel, "scanlinesToggle", scan);
            K.SetField(panel, "filmGrainToggle", grain);
            K.SetField(panel, "screenShakeToggle", shake);
            K.SetField(panel, "fullscreenToggle", full);
            K.SetField(panel, "bgmSlider", bgm);
            K.SetField(panel, "bgmValue", bgmValue);
            K.SetField(panel, "sfxSlider", sfx);
            K.SetField(panel, "sfxValue", sfxValue);
            K.SetField(panel, "closeButton", win.close);
            return panel;
        }

        // ================================================================ 확인창, 알림

        static ConfirmDialog CreateConfirmDialog(Canvas canvas)
        {
            var win = K.CreateWindow(canvas.transform, "ConfirmPanel", new Vector2(660, 360), "", "CONFIRM", "확인", closeButton: false);
            K.SetValue(win.anim, "showScale", sp => sp.floatValue = 0.95f);
            K.SetValue(win.anim, "popEase", sp => sp.boolValue = true);
            var message = K.Text("Message", win.body, "메시지", 26, UITheme.Text, TextAlignmentOptions.TopLeft, spacing: 4f);
            message.lineSpacing = 18;
            K.Stretch(message.rectTransform, 48, 100, 48, 30);

            var no = K.Button("NoButton", win.body, "아니오", 24, 0, cut: 6);
            K.Place((RectTransform)no.transform, K.BottomRight, new Vector2(-226, 30), new Vector2(160, 56));
            // 예: 기울어진 흰 판 + 검은 글자 + 검은 그림자 (결정 겹). ConfirmDialog가 위험한 확인이면 판 색을 바꾼다.
            var yesFill = K.Slab("YesButton", win.body, UITheme.White, K.SkewFor(56, 14), UITheme.Ink, new Vector2(8, -8), raycast: true);
            K.Place(yesFill.rectTransform, K.BottomRight, new Vector2(-44, 30), new Vector2(160, 56));
            var yes = yesFill.gameObject.AddComponent<Button>();
            yes.targetGraphic = yesFill;
            K.Colors(yes, Color.white, UITheme.Lav, new Color(0.85f, 0.85f, 0.9f, 1f));
            var yesLabel = K.Text("Label", yesFill.transform, "예", 24, UITheme.Ink, TextAlignmentOptions.Center, spacing: 10f, bold: true);
            K.Stretch(yesLabel.rectTransform);

            var dialog = canvas.gameObject.AddComponent<ConfirmDialog>();
            K.SetField(dialog, "panel", win.anim);
            K.SetField(dialog, "eyebrowText", win.eyebrow);
            K.SetField(dialog, "titleText", win.title);
            K.SetField(dialog, "messageText", message);
            K.SetField(dialog, "yesButton", yes);
            K.SetField(dialog, "yesLabel", yesLabel);
            K.SetField(dialog, "yesFill", yesFill);
            K.SetField(dialog, "noButton", no);
            return dialog;
        }

        static void CreateToast(Canvas canvas)
        {
            var root = K.Rect("Toast", canvas.transform);
            K.Stretch(root);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var box = K.Slab("Box", root, UITheme.Panel2, K.SkewFor(62, 14), UITheme.Deep, new Vector2(8, -8), outline: UITheme.Violet);
            K.Place(box.rectTransform, K.Bottom, new Vector2(0, 300), new Vector2(560, 62));
            var text = K.Text("Text", box.transform, "", 21, UITheme.Text, TextAlignmentOptions.Center, spacing: 8f);
            K.Stretch(text.rectTransform, 16, 4, 16, 4);
            var toast = root.gameObject.AddComponent<UIToast>();
            K.SetField(toast, "group", group);
            K.SetField(toast, "box", box.rectTransform);
            K.SetField(toast, "text", text);
        }

        static void CreateDevCanvas()
        {
            var devCanvas = CreateCanvas("DevCanvas", 100);
            var devText = K.Text("DevOverlay", devCanvas.transform, "", 15, ColDev, TextAlignmentOptions.TopLeft);
            K.SetRect(devText.rectTransform, K.TopLeft, K.TopLeft, K.TopLeft, new Vector2(56, -116), new Vector2(1000, 400));
            var overlay = devText.gameObject.AddComponent<DevOverlay>();
            K.SetField(overlay, "text", devText);
        }

        // ================================================================ Exploration 씬

        static void BuildExplorationScene(TextAsset episodesCsv)
        {
            var d = BuildDialogueScene(ExplorationScenePath);
            // 탐색 UI(마커, 지도 창, 이동 연출, MAP 버튼 등)는 ExplorationUIBuilder가 만든다.
            ExplorationUIBuilder.Build(d.canvas, d.dialogueBox, d.runner, d.stage, d.system, episodesCsv);
            EditorSceneManager.SaveScene(d.scene, ExplorationScenePath);
            Debug.Log("[Setup] Exploration 씬 생성: " + ExplorationScenePath);
        }

        // ================================================================ Battle 씬

        /// <summary>
        /// 전투 화면 (무드 시안). 좌표는 시안(1920x1080, 왼쪽 위 기준)과 같다.
        /// 위: HUD + ROUND/조우 칩, 가운데 행동 순서 줄, LOG/MENU. 왼쪽: 적 분석 창, 아군 카드(세로). 가운데 위: 적 카드.
        /// 아래 오른쪽: 전투 기록 한 줄 + 명령 창(스킬 4칸, 능력치/기록/뒤로/자동, 잠금 덮개). 그 위에 대상 안내, 배너(ENGAGE, ROUND), 컷인, 결과 창.
        /// </summary>
        static void BuildBattleScene(TextAsset episodesCsv)
        {
            var scene = OpenClean(BattleScenePath);
            CreateCameraAndLight();
            CreateEventSystem();

            var canvas = CreateCanvas("BattleCanvas", 0);
            K.MoodBackdrop(canvas.transform);
            // 조우의 배경 그림 (없으면 투명해서 시안 배경이 보인다)
            var bg = K.Img("Background", canvas.transform, new Color(1, 1, 1, 0));
            K.Stretch(bg.rectTransform);
            var ambient = K.Rect("Ambient", canvas.transform);
            K.Stretch(ambient);
            var shake = K.Rect("ShakeRoot", canvas.transform);
            K.Stretch(shake);

            // 적 줄 (위 가운데), 아군 줄 (왼쪽 세로)
            var enemyRow = K.Rect("EnemyRow", shake);
            K.Place(enemyRow, K.TopLeft, new Vector2(700, -130), new Vector2(980, 430));
            var enemyLayout = enemyRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            enemyLayout.spacing = 40;
            enemyLayout.childAlignment = TextAnchor.UpperCenter;
            enemyLayout.childControlWidth = enemyLayout.childControlHeight = false;
            enemyLayout.childForceExpandWidth = enemyLayout.childForceExpandHeight = false;
            var allyRow = K.Rect("AllyRow", shake);
            K.Place(allyRow, K.TopLeft, new Vector2(56, -600), new Vector2(520, 400));
            var allyLayout = allyRow.gameObject.AddComponent<VerticalLayoutGroup>();
            allyLayout.spacing = 14;
            allyLayout.childAlignment = TextAnchor.UpperLeft;
            allyLayout.childControlWidth = allyLayout.childControlHeight = false;
            allyLayout.childForceExpandWidth = allyLayout.childForceExpandHeight = false;

            var enemyTemplate = CreateUnitView("EnemyTemplate", enemyRow, new Vector2(300, 430), enemy: true);
            var allyTemplate = CreateUnitView("AllyTemplate", allyRow, new Vector2(470, 118), enemy: false);

            // 분위기 효과, 피격 시 화면 가장자리 번쩍임
            var fxLayer = K.Rect("ScreenFx", canvas.transform);
            K.Stretch(fxLayer);
            K.CreateScreenFx(ambient, fxLayer);
            var hitVignette = K.Sprite("HitVignette", canvas.transform, "ui_vignette", UITheme.Alert.WithAlpha(0f));
            K.Stretch(hitVignette.rectTransform);

            // ---- 위쪽: HUD + 칩, 행동 순서, LOG/MENU
            CreateHud(canvas.transform);
            var tags = K.Rect("BattleTags", canvas.transform);
            K.Place(tags, K.TopLeft, new Vector2(56, -148), new Vector2(600, 28));
            var tagsLayout = tags.gameObject.AddComponent<HorizontalLayoutGroup>();
            tagsLayout.spacing = 8;
            tagsLayout.childControlWidth = tagsLayout.childControlHeight = true;
            tagsLayout.childForceExpandWidth = tagsLayout.childForceExpandHeight = false;
            var roundTag = TagChip(tags, "ROUND 01");
            var encounterTag = TagChip(tags, "ENCOUNTER");

            var order = K.Rect("OrderBar", canvas.transform);
            K.Place(order, K.Top, new Vector2(0, -36), new Vector2(200, 46));
            var orderLayout = order.gameObject.AddComponent<HorizontalLayoutGroup>();
            orderLayout.spacing = 4;
            orderLayout.childAlignment = TextAnchor.MiddleCenter;
            orderLayout.childControlWidth = orderLayout.childControlHeight = true;
            orderLayout.childForceExpandWidth = orderLayout.childForceExpandHeight = false;
            order.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var orderLabel = K.Text("Label", order, "행동 순서", 14, UITheme.TextDim, TextAlignmentOptions.Center, spacing: 2f);
            orderLabel.margin = new Vector4(0, 0, 14, 0);
            var chipTemplate = OrderChip(order);

            var bar = K.Rect("QuickBar", canvas.transform);
            K.Place(bar, K.TopRight, new Vector2(-56, -40), new Vector2(170, 66));
            var barLayout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            barLayout.spacing = 10;
            barLayout.childAlignment = TextAnchor.UpperRight;
            barLayout.childControlWidth = barLayout.childControlHeight = true;
            barLayout.childForceExpandWidth = barLayout.childForceExpandHeight = false;
            var logButton = K.IconButton("LogButton", bar, "icon_log", "LOG", new Vector2(76, 66));
            var menuButton = K.IconButton("MenuButton", bar, "icon_menu", "MENU", new Vector2(76, 66));

            // ---- 왼쪽: 적 분석 창 (평소 겹)
            var scan = CreateScanPanel(canvas.transform);

            // ---- 아래 오른쪽: 전투 기록 한 줄 + 명령 창
            var zone = K.Rect("CommandZone", canvas.transform);
            K.Place(zone, K.TopLeft, new Vector2(640, -748), new Vector2(1224, 288));
            var logBar = K.Sprite("LogBar", zone, "ui_grad_h", UITheme.Panel);
            K.Place(logBar.rectTransform, K.TopLeft, Vector2.zero, new Vector2(1224, 46));
            var logEdge = K.Img("Edge", logBar.transform, UITheme.Violet);
            K.SetRect(logEdge.rectTransform, K.BottomLeft, K.TopLeft, K.Left, Vector2.zero, new Vector2(4, 0));
            var logTag = K.Mono("Tag", logBar.transform, "ENGAGE", 12, UITheme.Violet, TextAlignmentOptions.Left, 30f);
            K.Place(logTag.rectTransform, K.Left, new Vector2(24, 0), new Vector2(130, 20));
            var logLine = K.Text("Text", logBar.transform, "", 19, UITheme.Text, TextAlignmentOptions.Left, spacing: 1f);
            logLine.textWrappingMode = TextWrappingModes.NoWrap;
            logLine.overflowMode = TextOverflowModes.Ellipsis;
            K.Place(logLine.rectTransform, K.Left, new Vector2(160, 0), new Vector2(1040, 34));

            var cmd = K.FramePanel("CommandPanel", zone, UITheme.Panel, UITheme.VioletLine, raycast: true);
            K.Place(cmd.rectTransform, K.TopLeft, new Vector2(0, -58), new Vector2(1224, 230));
            var cbH = K.Img("CornerH", cmd.transform, UITheme.Violet);
            K.Place(cbH.rectTransform, K.BottomRight, new Vector2(1, -1), new Vector2(26, 2));
            var cbV = K.Img("CornerV", cmd.transform, UITheme.Violet);
            K.Place(cbV.rectTransform, K.BottomRight, new Vector2(1, -1), new Vector2(2, 26));
            var head = K.Mono("Head", cmd.transform, "COMMAND", 13, UITheme.TextDim, TextAlignmentOptions.Left, 28f);
            K.Place(head.rectTransform, K.TopLeft, new Vector2(28, -16), new Vector2(1160, 20));

            var grid = K.Rect("Skills", cmd.transform);
            K.Place(grid, K.TopLeft, new Vector2(44, -50), new Vector2(1130, 118));
            var skillButtons = new BattleSkillButton[4];
            for (int i = 0; i < 4; i++)
            {
                skillButtons[i] = SkillCard("Skill" + (i + 1), grid, interactive: true);
                K.Place((RectTransform)skillButtons[i].transform, K.TopLeft, new Vector2(i * 284, 0), new Vector2(262, 118));
            }

            var utils = new Button[4];
            string[] utilLabels = { "능력치  <size=80%><color=#CBBFFF>I</color></size>", "전투 기록  <size=80%><color=#CBBFFF>L</color></size>", "뒤로", "자동 OFF" };
            float[] utilWidths = { 132, 140, 84, 112 };
            float ux = -30;
            for (int i = 3; i >= 0; i--)
            {
                utils[i] = UtilButton("Util" + i, cmd.transform, utilLabels[i]);
                K.Place((RectTransform)utils[i].transform, K.BottomRight, new Vector2(ux, 14), new Vector2(utilWidths[i], 32));
                ux -= utilWidths[i] + 10;
            }

            // 명령 잠금 덮개: 검은 판 + 옅은 줄무늬 + 지금 상태 (평소 겹이라 조용하게)
            var lockImg = K.Img("Lock", cmd.transform, UITheme.Ink.WithAlpha(0.9f), raycast: true);
            K.Stretch(lockImg.rectTransform, 1, 1, 1, 1);
            var lockGroup = lockImg.gameObject.AddComponent<CanvasGroup>();
            var lockStripes = K.Sprite("Stripes", lockImg.transform, "ui_stripe", UITheme.Deep.WithAlpha(0.28f));
            lockStripes.type = Image.Type.Tiled;
            K.Stretch(lockStripes.rectTransform);
            var lockBox = K.Img("Box", lockImg.transform, UITheme.Ink);
            K.Place(lockBox.rectTransform, K.Center, Vector2.zero, new Vector2(620, 56));
            var lockText = K.Text("Text", lockBox.transform, "교전 준비", 22, UITheme.Lav, TextAlignmentOptions.Center, spacing: 6f, bold: true);
            K.Stretch(lockText.rectTransform);
            lockText.gameObject.AddComponent<UIBlink>();

            // 대상 안내 (대상을 고르는 동안)
            var hint = K.Slab("TargetHint", canvas.transform, UITheme.Violet, K.SkewFor(38, 14));
            K.SetRect(hint.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(1190, -611), new Vector2(760, 38));
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintGroup.blocksRaycasts = false;
            var hintText = K.Text("Text", hint.transform, "TARGET SELECT  —  적을 클릭 · 같은 숫자 한 번 더 = 첫 대상 · 오른쪽 클릭 취소", 15, UITheme.White, TextAlignmentOptions.Center, spacing: 2f);
            K.Stretch(hintText.rectTransform);

            // ---- 배너 (ENGAGE, ROUND), 컷인
            var banners = CreateBattleBanners(canvas.transform);
            var cutIn = CreateCutIn(canvas.transform);

            // ---- 결과 창: 어둡게 + 기울어진(CSS -4도) 진한 보라 판
            var result = K.Img("ResultPanel", canvas.transform, UITheme.Ink.WithAlpha(0.72f), raycast: true);
            K.Stretch(result.rectTransform);
            result.gameObject.AddComponent<CanvasGroup>();
            var resultWin = K.Img("Window", result.transform, UITheme.Deep, raycast: true);
            K.SetRect(resultWin.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -510), new Vector2(1020, 560));
            K.Rotate(resultWin.rectTransform, 4);
            var rwShadow = resultWin.gameObject.AddComponent<Shadow>();
            rwShadow.effectColor = UITheme.Violet;
            rwShadow.effectDistance = new Vector2(18, -18);
            rwShadow.useGraphicAlpha = false;
            var rwShade = K.Sprite("Shade", resultWin.transform, "ui_grad_h", UITheme.Deep2);
            K.Stretch(rwShade.rectTransform);
            K.Rotate(rwShade.rectTransform, 180);
            K.Halftone(resultWin.transform, 0.08f);
            var resultEyebrow = K.Text("Eyebrow", resultWin.transform, "", 18, UITheme.Lav, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            K.Place(resultEyebrow.rectTransform, K.TopLeft, new Vector2(80, -52), new Vector2(860, 22));
            var resultTitle = K.ShadowText("Title", resultWin.transform, "VICTORY", 140, UITheme.White, UITheme.Ink, new Vector2(8, -8), UIArtGenerator.Display, TextAlignmentOptions.TopLeft, out var titleGroup, 5f);
            K.Place(titleGroup, K.TopLeft, new Vector2(80, -84), new Vector2(900, 150));
            resultTitle.gameObject.AddComponent<UIGlitch>();
            var resultSub = K.Text("Sub", resultWin.transform, "전투 종료", 30, UITheme.Lav, TextAlignmentOptions.Left, spacing: 4f, bold: true);
            K.Place(resultSub.rectTransform, K.TopLeft, new Vector2(80, -262), new Vector2(700, 40));
            var stats = new TMP_Text[3];
            string[] statLabels = { "라운드", "준 피해", "남은 체력" };
            for (int i = 0; i < 3; i++)
            {
                var row = K.Rect("Row" + i, resultWin.transform);
                K.Place(row, K.TopLeft, new Vector2(80, -322 - i * 44), new Vector2(560, 40));
                var label = K.Text("Label", row, statLabels[i], 18, UITheme.TextDim, TextAlignmentOptions.Left, spacing: 2f);
                K.Stretch(label.rectTransform);
                stats[i] = K.Mono("Value", row, "0", 16, UITheme.White, TextAlignmentOptions.Right, 10f);
                K.Stretch(stats[i].rectTransform);
                var rowLine = K.Img("Line", row, UITheme.VioletLine);
                K.SetRect(rowLine.rectTransform, K.BottomLeft, K.BottomRight, K.Bottom, Vector2.zero, new Vector2(0, 1));
            }
            var resultFill = K.Slab("ResultButton", resultWin.transform, UITheme.White, K.SkewFor(58, 14), UITheme.Ink, new Vector2(8, -8), raycast: true);
            K.Place(resultFill.rectTransform, K.BottomRight, new Vector2(-80, 56), new Vector2(240, 58));
            var resultButton = resultFill.gameObject.AddComponent<Button>();
            resultButton.targetGraphic = resultFill;
            K.Colors(resultButton, Color.white, UITheme.Lav, new Color(0.85f, 0.85f, 0.9f));
            var resultLabel = K.Text("Label", resultFill.transform, "계속", 22, UITheme.Ink, TextAlignmentOptions.Center, spacing: 6f, bold: true);
            K.Stretch(resultLabel.rectTransform);
            var resultAnim = result.gameObject.AddComponent<UIPanelAnim>();
            K.SetField(resultAnim, "window", resultWin.rectTransform);
            K.SetValue(resultAnim, "showScale", sp => sp.floatValue = 1.4f);
            K.SetValue(resultAnim, "showOffset", sp => sp.vector2Value = Vector2.zero);
            K.SetValue(resultAnim, "popEase", sp => sp.boolValue = true);
            K.SetValue(resultAnim, "showTime", sp => sp.floatValue = 0.32f);

            var flash = K.Img("Flash", canvas.transform, Color.white);
            K.Stretch(flash.rectTransform);

            var pause = CreatePauseCanvas(menuButton, LogKind.Battle);

            var controller = canvas.gameObject.AddComponent<BattleController>();
            K.SetField(controller, "episodesCsv", episodesCsv);
            K.SetField(controller, "background", bg);
            K.SetField(controller, "shakeRoot", shake);
            K.SetField(controller, "enemyRow", enemyRow);
            K.SetField(controller, "allyRow", allyRow);
            K.SetField(controller, "enemyTemplate", enemyTemplate);
            K.SetField(controller, "allyTemplate", allyTemplate);
            K.SetField(controller, "flash", flash);
            K.SetField(controller, "hitVignette", hitVignette);
            K.SetField(controller, "roundTag", roundTag);
            K.SetField(controller, "encounterTag", encounterTag);
            K.SetField(controller, "orderRoot", order);
            K.SetField(controller, "orderChipTemplate", chipTemplate);
            K.SetField(controller, "banners", banners);
            K.SetField(controller, "cutIn", cutIn);
            K.SetField(controller, "scanPanel", scan);
            K.SetField(controller, "targetHint", hintGroup);
            K.SetField(controller, "commandZone", zone);
            K.SetField(controller, "commandLock", lockGroup);
            K.SetField(controller, "commandHead", head);
            K.SetArray(controller, "skillButtons", skillButtons);
            K.SetField(controller, "statusButton", utils[0]);
            K.SetField(controller, "logButton", utils[1]);
            K.SetField(controller, "backButton", utils[2]);
            K.SetField(controller, "autoButton", utils[3]);
            K.SetField(controller, "logTag", logTag);
            K.SetField(controller, "logLine", logLine);
            K.SetField(controller, "statusPanel", pause.status);
            K.SetField(controller, "battleLogPanel", pause.backlog);
            K.SetField(controller, "resultPanel", resultAnim);
            K.SetField(controller, "resultEyebrow", resultEyebrow);
            K.SetField(controller, "resultTitle", resultTitle);
            K.SetField(controller, "resultSub", resultSub);
            K.SetArray(controller, "resultStats", stats);
            K.SetField(controller, "resultButton", resultButton);

            // 위쪽 LOG 버튼도 전투 기록을 연다
            UnityEditor.Events.UnityEventTools.AddPersistentListener(logButton.onClick, pause.backlog.Open);

            EditorSceneManager.SaveScene(scene, BattleScenePath);
            Debug.Log("[Setup] Battle 씬 생성: " + BattleScenePath);
        }

        /// <summary>HUD 아래의 작은 칩 ("ROUND 01", "ENC // id"): 어두운 판 + 보라 테두리 + 라벤더 모노.</summary>
        static TMP_Text TagChip(Transform parent, string text)
        {
            var chip = K.FramePanel("Tag", parent, UITheme.Panel, UITheme.VioletLine);
            chip.transform.Find("Line").gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var layout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 4, 4);
            layout.childControlWidth = layout.childControlHeight = true;
            chip.gameObject.AddComponent<LayoutElement>().flexibleWidth = 0; // 글자 길이만큼만
            return K.Mono("Text", chip.transform, text, 12, UITheme.Lav, TextAlignmentOptions.Center, 24f);
        }

        /// <summary>행동 순서 칩: › [기울어진 판 이름]. 색은 BattleOrderChip이 바꾼다.</summary>
        static BattleOrderChip OrderChip(Transform parent)
        {
            var root = K.Rect("ChipTemplate", parent);
            var layout = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 6;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var arrow = K.Mono("Arrow", root, "›", 14, UITheme.TextFaint, TextAlignmentOptions.Center, 0f);
            arrow.margin = new Vector4(2, 0, 4, 0);
            var body = K.Slab("Body", root, UITheme.Panel, K.SkewFor(42, 14), Color.clear, new Vector2(6, -6), outline: UITheme.VioletLine);
            var bodyLayout = body.gameObject.AddComponent<HorizontalLayoutGroup>();
            bodyLayout.padding = new RectOffset(20, 20, 9, 9);
            bodyLayout.childAlignment = TextAnchor.MiddleCenter;
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            var name = K.Text("Name", body.transform, "이름", 17, UITheme.Lav, TextAlignmentOptions.Center, spacing: 2f, bold: true);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            var chip = root.gameObject.AddComponent<BattleOrderChip>();
            K.SetField(chip, "fill", body);
            K.SetField(chip, "line", body.GetComponent<Outline>());
            K.SetField(chip, "shadow", body.GetComponents<Shadow>().First(s => !(s is Outline)));
            K.SetField(chip, "body", body.rectTransform);
            K.SetField(chip, "nameText", name);
            K.SetField(chip, "arrow", arrow.gameObject);
            return chip;
        }

        /// <summary>
        /// 스킬 카드 (무드 시안): 투명한 누름 판 안에 기울어진 판(Slab). [숫자 키][타입 칩] 비용 / 이름 / 설명.
        /// 마우스를 올리면 진한 보라가 왼쪽부터 차오르고 판이 떠오르며 보라 그림자. interactive가 아니면 능력치 창의 스킬 목록용.
        /// </summary>
        static BattleSkillButton SkillCard(string name, Transform parent, bool interactive)
        {
            var root = K.Img(name, parent, new Color(0, 0, 0, 0), raycast: interactive);
            Button button = null;
            if (interactive)
            {
                button = root.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = root;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                root.gameObject.AddComponent<CanvasGroup>(); // 차례로 나타나기용
            }
            float h = interactive ? 118 : 84;
            float skew = K.SkewFor(h, 10);
            var slab = K.Slab("Slab", root.transform, UITheme.Panel2, skew, UITheme.Violet, new Vector2(10, -10), outline: UITheme.VioletLine);
            K.Stretch(slab.rectTransform);
            var sweep = K.Img("Sweep", slab.transform, UITheme.Deep);
            sweep.gameObject.AddComponent<UISkew>().Skew = skew;
            K.Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0, 1, 1);

            var content = K.Rect("Content", slab.transform);
            K.Stretch(content);
            var contentGroup = content.gameObject.AddComponent<CanvasGroup>();
            contentGroup.blocksRaycasts = false;

            TMP_Text key = null;
            float x = 22;
            if (interactive)
            {
                var keyChip = K.Img("Key", content, UITheme.Lav);
                K.Place(keyChip.rectTransform, K.TopLeft, new Vector2(22, -14), new Vector2(24, 24));
                key = K.Mono("Text", keyChip.transform, "1", 13, UITheme.Ink, TextAlignmentOptions.Center, 0f, medium: true);
                K.Stretch(key.rectTransform);
                x = 56;
            }
            var chip = K.Sprite("TypeChip", content, "ui_frame1", UITheme.VioletLine, sliced: true);
            K.Place(chip.rectTransform, K.TopLeft, new Vector2(x, -15), new Vector2(78, 22));
            var typeText = K.Mono("Type", chip.transform, "무속성", 11, UITheme.Lav, TextAlignmentOptions.Center, 10f);
            K.Stretch(typeText.rectTransform);
            var cost = K.Mono("Cost", content, "", 11, UITheme.Violet, TextAlignmentOptions.Right, 16f);
            K.Place(cost.rectTransform, K.TopRight, new Vector2(-92, -17), new Vector2(110, 18));
            var pips = K.Rect("CostPips", content);
            K.Place(pips, K.TopRight, new Vector2(-24, -19), new Vector2(66, 12));
            var pipsLayout = pips.gameObject.AddComponent<HorizontalLayoutGroup>();
            pipsLayout.spacing = 4;
            pipsLayout.childAlignment = TextAnchor.MiddleRight;
            pipsLayout.childControlWidth = pipsLayout.childControlHeight = false;
            pipsLayout.childForceExpandWidth = pipsLayout.childForceExpandHeight = false;
            var pip = K.Sprite("Pip", pips, "ui_diamond", UITheme.Violet);
            pip.rectTransform.sizeDelta = new Vector2(10, 10);

            var nameText = K.Text("Name", content, "스킬", interactive ? 28 : 24, UITheme.White, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            nameText.textWrappingMode = TextWrappingModes.NoWrap;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            K.SetRect(nameText.rectTransform, K.TopLeft, K.TopRight, K.TopLeft, new Vector2(interactive ? 22 : 120, interactive ? -44 : -10), new Vector2(interactive ? -40 : -260, 36));
            var desc = K.Text("Desc", content, "", 14, UITheme.TextDim, TextAlignmentOptions.TopLeft, spacing: 1f);
            desc.textWrappingMode = TextWrappingModes.NoWrap;
            desc.overflowMode = TextOverflowModes.Ellipsis;
            K.SetRect(desc.rectTransform, K.TopLeft, K.TopRight, K.TopLeft, new Vector2(22, interactive ? -84 : -50), new Vector2(-40, 22));

            UIHoverFx hover = null;
            var slabShadow = slab.GetComponents<Shadow>().First(s => !(s is Outline));
            if (interactive)
            {
                hover = root.gameObject.AddComponent<UIHoverFx>();
                K.SetArray(hover, "sweep", new Object[] { sweep.rectTransform });
                K.SetArray(hover, "shadows", new Object[] { slabShadow });
                K.SetArray(hover, "shift", new Object[] { slab.rectTransform });
                K.SetValue(hover, "shiftBy", sp => sp.vector2Value = new Vector2(0, 10));
                K.SetArray(hover, "tint", new Object[] { desc });
                K.SetValue(hover, "hoverColor", sp => sp.colorValue = UITheme.Lav);
            }
            else
            {
                slabShadow.effectColor = Color.clear;
            }

            var view = root.gameObject.AddComponent<BattleSkillButton>();
            K.SetField(view, "button", button);
            K.SetField(view, "content", contentGroup);
            K.SetField(view, "hover", hover);
            K.SetField(view, "border", slab.GetComponent<Outline>());
            K.SetField(view, "shadow", slabShadow);
            K.SetField(view, "typeChip", chip);
            K.SetField(view, "typeText", typeText);
            K.SetField(view, "nameText", nameText);
            K.SetField(view, "descText", desc);
            K.SetField(view, "costText", cost);
            K.SetField(view, "costPips", pips);
            K.SetField(view, "costPipTemplate", pip);
            K.SetField(view, "keyText", key);
            return view;
        }

        /// <summary>명령 창 아래 줄의 작은 버튼: 기울어진 테두리 판 + 글자. 마우스를 올리면 진한 보라가 차오른다.</summary>
        static Button UtilButton(string name, Transform parent, string label)
        {
            var root = K.Img(name, parent, new Color(0, 0, 0, 0), raycast: true);
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = root;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            float skew = K.SkewFor(32, 10);
            var slab = K.Slab("Slab", root.transform, UITheme.Panel, skew, outline: UITheme.VioletLine);
            K.Stretch(slab.rectTransform);
            var sweep = K.Img("Sweep", slab.transform, UITheme.Deep);
            sweep.gameObject.AddComponent<UISkew>().Skew = skew;
            K.Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0, 1, 1);
            var text = K.Text("Label", root.transform, label, 14, UITheme.TextDim, TextAlignmentOptions.Center, spacing: 2f);
            K.Stretch(text.rectTransform, 6, 0, 6, 0);
            var hover = root.gameObject.AddComponent<UIHoverFx>();
            K.SetArray(hover, "sweep", new Object[] { sweep.rectTransform });
            K.SetArray(hover, "tint", new Object[] { text });
            K.SetValue(hover, "hoverColor", sp => sp.colorValue = UITheme.White);
            return button;
        }

        /// <summary>왼쪽 적 분석 창 (평소 겹): 얇은 테두리 판 + 모서리 꺾쇠, TARGET ANALYSIS / 이름 / TYPE, WEAK, RESIST, HP.</summary>
        static BattleScanPanel CreateScanPanel(Transform canvas)
        {
            var panel = K.FramePanel("ScanPanel", canvas, UITheme.Panel, UITheme.VioletLine);
            K.Place(panel.rectTransform, K.TopLeft, new Vector2(56, -250), new Vector2(500, 300));
            K.Brackets("Corners", panel.transform, UITheme.Violet, 18f, 2f, -2f);
            var head = K.Text("Head", panel.transform, "적 정보", 15, UITheme.Lav, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            K.Place(head.rectTransform, K.TopLeft, new Vector2(26, -22), new Vector2(300, 20));
            var name = K.Text("Name", panel.transform, "—", 30, UITheme.White, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            K.Place(name.rectTransform, K.TopLeft, new Vector2(26, -56), new Vector2(448, 40));
            var values = new TMP_Text[4];
            string[] labels = { "속성", "약점", "내성", "체력" };
            for (int i = 0; i < 4; i++)
            {
                var l = K.Mono("Label" + i, panel.transform, labels[i], 14, UITheme.TextDim, TextAlignmentOptions.Left, 20f);
                K.Place(l.rectTransform, K.TopLeft, new Vector2(26, -112 - i * 30), new Vector2(110, 22));
                if (i == 1)
                {
                    var chipBg = K.Img("WeakChip", panel.transform, UITheme.Deep);
                    K.Place(chipBg.rectTransform, K.TopLeft, new Vector2(134, -112 - i * 30), new Vector2(120, 22));
                }
                values[i] = K.Mono("Value" + i, panel.transform, "—", 14, i == 1 ? UITheme.White : UITheme.Text, TextAlignmentOptions.Left, 20f);
                K.Place(values[i].rectTransform, K.TopLeft, new Vector2(i == 1 ? 142 : 136, -112 - i * 30), new Vector2(300, 22));
            }
            var foot = K.Text("Foot", panel.transform, "카드에 마우스를 올리면 바뀐다", 12, UITheme.TextFaint, TextAlignmentOptions.Left);
            K.Place(foot.rectTransform, K.BottomLeft, new Vector2(26, 14), new Vector2(400, 18));

            var scan = panel.gameObject.AddComponent<BattleScanPanel>();
            K.SetField(scan, "headText", head);
            K.SetField(scan, "nameText", name);
            K.SetField(scan, "typeText", values[0]);
            K.SetField(scan, "weakText", values[1]);
            K.SetField(scan, "resistText", values[2]);
            K.SetField(scan, "hpText", values[3]);
            return scan;
        }

        /// <summary>
        /// 전투 배너. ENGAGE = 어둡게 + 경고 테이프 두 줄(CSS -9도) + 흰 판(HOSTILE ... / ENGAGE / 교전 개시 / 바코드), ROUND = 진한 보라 판(CSS -6도).
        /// </summary>
        static BattleBanners CreateBattleBanners(Transform canvas)
        {
            var host = K.Rect("Banners", canvas);
            K.Stretch(host);
            var banners = host.gameObject.AddComponent<BattleBanners>();

            var engage = K.Rect("Engage", host);
            K.Stretch(engage);
            engage.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var dim = K.Img("Dim", engage, UITheme.Ink.WithAlpha(0.62f));
            K.Stretch(dim.rectTransform);
            var dimGroup = dim.gameObject.AddComponent<CanvasGroup>();
            var tapeA = K.Tape("TapeA", engage, null, 1.8f);
            K.SetRect(tapeA.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -329), new Vector2(2400, 58));
            K.Rotate(tapeA.rectTransform, 9);
            var tapeB = K.Tape("TapeB", engage, null, 1.8f);
            K.SetRect(tapeB.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -751), new Vector2(2400, 58));
            K.Rotate(tapeB.rectTransform, 9);
            var slab = K.Img("Slab", engage, UITheme.White);
            K.SetRect(slab.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -530), new Vector2(1300, 300));
            K.Rotate(slab.rectTransform, 9);
            var sShadow = slab.gameObject.AddComponent<Shadow>();
            sShadow.effectColor = UITheme.Violet;
            sShadow.effectDistance = new Vector2(20, -20);
            sShadow.useGraphicAlpha = false;
            var slabGroup = slab.gameObject.AddComponent<CanvasGroup>();
            // 상대 이름 (BattleController가 채운다)
            var small = K.Text("Small", slab.transform, "", 20, UITheme.Deep, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            K.Place(small.rectTransform, K.TopLeft, new Vector2(96, -64), new Vector2(900, 26));
            var big = K.Display("Big", slab.transform, "ENGAGE", 150, UITheme.Ink, TextAlignmentOptions.Left, 6f);
            K.Place(big.rectTransform, K.TopLeft, new Vector2(90, -96), new Vector2(1100, 160));
            var glitch = big.gameObject.AddComponent<UIGlitch>();
            var ko = K.Text("Ko", slab.transform, "교전 개시", 34, UITheme.Deep, TextAlignmentOptions.Right, spacing: 4f, bold: true);
            K.Place(ko.rectTransform, K.BottomRight, new Vector2(-70, 30), new Vector2(300, 44));

            var round = K.Rect("Round", host);
            K.Stretch(round);
            var roundSlab = K.Img("Slab", round, UITheme.Deep);
            K.SetRect(roundSlab.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(960, -470), new Vector2(560, 100));
            K.Rotate(roundSlab.rectTransform, 6);
            var rShadow = roundSlab.gameObject.AddComponent<Shadow>();
            rShadow.effectColor = UITheme.Violet;
            rShadow.effectDistance = new Vector2(12, -12);
            rShadow.useGraphicAlpha = false;
            var roundGroup = roundSlab.gameObject.AddComponent<CanvasGroup>();
            roundGroup.blocksRaycasts = false;
            // "ROUND 02"를 글자 하나로 (둘로 나누면 글자 폭에 따라 겹친다). 번호 색은 BattleBanners.roundFormat
            var roundNumber = K.Display("Number", roundSlab.transform, "ROUND <color=#CBBFFF>02</color>", 60, UITheme.White, TextAlignmentOptions.Center, 14f);
            K.Place(roundNumber.rectTransform, K.Center, Vector2.zero, new Vector2(540, 80));

            K.SetField(banners, "engageRoot", engage.gameObject);
            K.SetField(banners, "engageDim", dimGroup);
            K.SetField(banners, "tapeA", tapeA.rectTransform);
            K.SetField(banners, "tapeB", tapeB.rectTransform);
            K.SetField(banners, "engageSlab", slab.rectTransform);
            K.SetField(banners, "engageSlabGroup", slabGroup);
            K.SetField(banners, "engageSmall", small);
            K.SetField(banners, "engageGlitch", glitch);
            K.SetField(banners, "roundRoot", round.gameObject);
            K.SetField(banners, "roundSlab", roundSlab.rectTransform);
            K.SetField(banners, "roundGroup", roundGroup);
            K.SetField(banners, "roundNumber", roundNumber);
            return banners;
        }

        /// <summary>
        /// 전투 유닛 카드 (무드 시안).
        /// 적: 큰 그림 칸(하프톤, 그림이 없으면 인조 생물 선 그림) + 기울어진 흰 이름판(검열 바) + 흰 HP 막대 + 대상 꺾쇠.
        /// 아군: 얇은 테두리 판 + 얼굴 칸 + 이름/id + 파란 HP 막대 + 게이지 마름모 + 왼쪽 ACTIVE 탭.
        /// 카드 전체가 Body 안에 있어서 피격, 돌진, 쓰러짐 때 통째로 움직인다.
        /// </summary>
        static BattleUnitView CreateUnitView(string name, Transform parent, Vector2 size, bool enemy)
        {
            var root = K.Img(name, parent, new Color(0, 0, 0, 0), raycast: true);
            root.rectTransform.sizeDelta = size;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            var body = K.Rect("Body", root.transform);
            K.Stretch(body);

            Image border, portrait, placeholder, hitFlash, tint;
            TMP_Text portraitLabel, nameText, idText, typeText, hpText;
            RectTransform hpFill, hpGhost, statusRoot, downBar = null, gaugeRoot = null;
            Image gaugePip = null;
            Shadow cardShadow = null;
            CanvasGroup activeTab = null, targetMarks = null, targetLabel = null;
            RectTransform popup, tagTemplate;

            if (enemy)
            {
                var art = K.FramePanel("Art", body, UITheme.White.WithAlpha(0.04f), UITheme.White.WithAlpha(0.2f));
                K.Place(art.rectTransform, K.TopLeft, Vector2.zero, new Vector2(300, 330));
                art.gameObject.AddComponent<RectMask2D>();
                border = art.transform.Find("Line").GetComponent<Image>();
                K.Halftone(art.transform, 0.06f);
                placeholder = K.Sprite("Placeholder", art.transform, "ui_construct", UITheme.Lav);
                K.Place(placeholder.rectTransform, K.Top, new Vector2(0, -36), new Vector2(240, 240));
                portrait = K.Img("Portrait", art.transform, Color.white);
                K.Stretch(portrait.rectTransform, 8, 8, 8, 8);
                portraitLabel = K.Mono("PortraitLabel", art.transform, "ENEMY ART", 11, UITheme.TextDim, TextAlignmentOptions.Left, 30f);
                K.Place(portraitLabel.rectTransform, K.TopLeft, new Vector2(12, -10), new Vector2(200, 16));
                hitFlash = K.Img("HitFlash", art.transform, new Color(1, 1, 1, 0));
                K.Stretch(hitFlash.rectTransform);
                tint = K.Img("DamageTint", art.transform, UITheme.Alert.WithAlpha(0f));
                K.Stretch(tint.rectTransform);
                art.transform.Find("Line").SetAsLastSibling();

                float plateSkew = K.SkewFor(50, 14);
                var plate = K.Slab("Plate", body, UITheme.White, plateSkew, UITheme.Ink, new Vector2(6, -6));
                K.Place(plate.rectTransform, K.TopLeft, new Vector2(-10, -300), new Vector2(290, 50));
                nameText = K.Text("Name", plate.transform, "이름", 22, UITheme.Ink, TextAlignmentOptions.Left, spacing: 2f, bold: true);
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                nameText.overflowMode = TextOverflowModes.Ellipsis;
                K.SetRect(nameText.rectTransform, K.Left, K.Right, K.Left, new Vector2(24, 0), new Vector2(-120, 36));
                var typeChip = K.Sprite("TypeChip", plate.transform, "ui_frame1", UITheme.Ink, sliced: true);
                K.Place(typeChip.rectTransform, K.Right, new Vector2(-20, 0), new Vector2(76, 22));
                typeText = K.Mono("Type", typeChip.transform, "TYPE", 11, UITheme.Ink, TextAlignmentOptions.Center, 16f);
                K.Stretch(typeText.rectTransform);
                idText = null;
                var down = K.Img("DownBar", plate.transform, UITheme.Ink);
                down.gameObject.AddComponent<UISkew>().Skew = plateSkew;
                K.Stretch(down.rectTransform);
                down.rectTransform.pivot = new Vector2(0, 0.5f);
                down.rectTransform.localScale = new Vector3(0, 1, 1);
                var downText = K.Mono("Text", down.transform, "NEUTRALIZED", 14, UITheme.Lav, TextAlignmentOptions.Center, 40f);
                K.Stretch(downText.rectTransform);
                downBar = down.rectTransform;

                var hpBar = K.Img("HpBar", body, UITheme.White.WithAlpha(0.12f));
                hpBar.gameObject.AddComponent<UISkew>().Skew = 2.5f;
                K.Place(hpBar.rectTransform, K.TopLeft, new Vector2(0, -370), new Vector2(300, 10));
                var ghost = K.Img("Ghost", hpBar.transform, UITheme.Alert);
                var fill = K.Img("Fill", hpBar.transform, UITheme.White);
                foreach (var r in new[] { ghost, fill })
                {
                    r.gameObject.AddComponent<UISkew>().Skew = 2.5f;
                    r.rectTransform.anchorMin = Vector2.zero;
                    r.rectTransform.anchorMax = Vector2.one;
                    r.rectTransform.offsetMin = r.rectTransform.offsetMax = Vector2.zero;
                }
                hpGhost = ghost.rectTransform;
                hpFill = fill.rectTransform;
                hpText = K.Mono("HpText", body, "HP 0 / 0", 13, UITheme.TextDim, TextAlignmentOptions.Left, 16f);
                K.Place(hpText.rectTransform, K.TopLeft, new Vector2(0, -388), new Vector2(300, 18));
                statusRoot = K.Rect("Status", body);
                K.Place(statusRoot, K.TopLeft, new Vector2(0, -410), new Vector2(300, 22));

                var marks = K.Brackets("TargetMarks", body, UITheme.Violet, 36f, 4f, -14f);
                targetMarks = marks.gameObject.AddComponent<CanvasGroup>();
                targetMarks.blocksRaycasts = false;
                var label = K.Slab("TargetLabel", body, UITheme.Violet, K.SkewFor(30, 14));
                K.Place(label.rectTransform, K.Top, new Vector2(0, 50), new Vector2(150, 30));
                targetLabel = label.gameObject.AddComponent<CanvasGroup>();
                targetLabel.blocksRaycasts = false;
                var labelText = K.Display("Text", label.transform, "TARGET", 15, UITheme.White, TextAlignmentOptions.Center, 20f);
                K.Stretch(labelText.rectTransform);

                popup = PopupTemplate(body, new Vector2(150, -165), 92);
                tagTemplate = TagTemplate(body, new Vector2(4 + 130, -56 - 23), new Vector2(260, 46), 22);
            }
            else
            {
                var panel = K.FramePanel("Panel", body, UITheme.Panel, UITheme.VioletLine);
                K.Stretch(panel.rectTransform);
                border = panel.transform.Find("Line").GetComponent<Image>();
                cardShadow = panel.gameObject.AddComponent<Shadow>();
                cardShadow.effectColor = UITheme.Deep;
                cardShadow.effectDistance = new Vector2(10, -10);
                cardShadow.useGraphicAlpha = false;

                var face = K.Img("Face", body, UITheme.Deep2);
                K.Place(face.rectTransform, K.TopLeft, new Vector2(1, -1), new Vector2(116, 116));
                face.gameObject.AddComponent<RectMask2D>();
                placeholder = K.Sprite("Placeholder", face.transform, "ui_sil_bust", UITheme.Deep);
                K.Place(placeholder.rectTransform, K.TopLeft, new Vector2(-12, 6), new Vector2(142, 142));
                portrait = K.Img("Portrait", face.transform, Color.white);
                K.Stretch(portrait.rectTransform);
                portraitLabel = null;
                hitFlash = K.Img("HitFlash", face.transform, new Color(1, 1, 1, 0));
                K.Stretch(hitFlash.rectTransform);
                tint = K.Img("DamageTint", body, UITheme.Alert.WithAlpha(0f));
                K.Stretch(tint.rectTransform);

                var nameRow = K.Rect("NameRow", body);
                K.Place(nameRow, K.TopLeft, new Vector2(140, -14), new Vector2(300, 30));
                var rowLayout = nameRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                rowLayout.spacing = 12;
                rowLayout.childAlignment = TextAnchor.LowerLeft;
                rowLayout.childControlWidth = rowLayout.childControlHeight = true;
                rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
                nameText = K.Text("Name", nameRow, "이름", 24, UITheme.White, TextAlignmentOptions.BottomLeft, spacing: 2f, bold: true);
                nameText.textWrappingMode = TextWrappingModes.NoWrap;
                idText = K.Mono("Id", nameRow, "ID", 12, UITheme.TextDim, TextAlignmentOptions.BottomLeft, 20f);
                typeText = null;

                statusRoot = K.Rect("Status", body);
                K.Place(statusRoot, K.TopRight, new Vector2(-14, -12), new Vector2(200, 22));

                var hpBar = K.Img("HpBar", body, UITheme.Blue.WithAlpha(0.14f));
                K.Place(hpBar.rectTransform, K.TopLeft, new Vector2(140, -54), new Vector2(306, 8));
                var ghost = K.Img("Ghost", hpBar.transform, UITheme.Alert);
                var fill = K.Img("Fill", hpBar.transform, UITheme.Blue);
                foreach (var r in new[] { ghost, fill })
                {
                    r.rectTransform.anchorMin = Vector2.zero;
                    r.rectTransform.anchorMax = Vector2.one;
                    r.rectTransform.offsetMin = r.rectTransform.offsetMax = Vector2.zero;
                }
                hpGhost = ghost.rectTransform;
                hpFill = fill.rectTransform;
                hpText = K.Mono("HpText", body, "HP 0 / 0", 13, UITheme.TextDim, TextAlignmentOptions.Left, 10f);
                K.Place(hpText.rectTransform, K.TopLeft, new Vector2(140, -72), new Vector2(180, 18));

                gaugeRoot = K.Rect("Gauge", body);
                K.Place(gaugeRoot, K.TopRight, new Vector2(-24, -75), new Vector2(160, 12));
                var gl = gaugeRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
                gl.spacing = 6;
                gl.childAlignment = TextAnchor.MiddleRight;
                gl.childControlWidth = gl.childControlHeight = false;
                gl.childForceExpandWidth = gl.childForceExpandHeight = false;
                gaugePip = K.Sprite("Pip", gaugeRoot, "ui_diamond", UITheme.Violet);
                gaugePip.rectTransform.sizeDelta = new Vector2(11, 11);

                var tab = K.Img("ActiveTab", root.transform, UITheme.Violet);
                K.SetRect(tab.rectTransform, K.BottomLeft, K.TopLeft, K.Left, new Vector2(-30, 0), new Vector2(24, 0));
                activeTab = tab.gameObject.AddComponent<CanvasGroup>();
                activeTab.blocksRaycasts = false;
                var tabText = K.Mono("Text", tab.transform, "ACTIVE", 11, UITheme.White, TextAlignmentOptions.Center, 30f);
                K.SetRect(tabText.rectTransform, K.Center, K.Center, K.Center, Vector2.zero, new Vector2(118, 24));
                K.Rotate(tabText.rectTransform, -90);

                popup = PopupTemplate(body, new Vector2(300, -40), 60);
                tagTemplate = TagTemplate(body, new Vector2(330, -2), new Vector2(200, 38), 18);
            }

            // 상태 칩 (모노 + 테두리)
            var chipText = K.Mono("ChipTemplate", statusRoot, "STATE", 12, UITheme.Lav, TextAlignmentOptions.Center, 12f);
            chipText.margin = new Vector4(8, 2, 8, 2);
            var chipBorder = K.Sprite("Border", chipText.transform, "ui_frame1", UITheme.Lav.WithAlpha(0.5f), sliced: true);
            K.Stretch(chipBorder.rectTransform);
            chipBorder.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var statusLayout = statusRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            statusLayout.spacing = 6;
            statusLayout.childAlignment = enemy ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            statusLayout.childControlWidth = statusLayout.childControlHeight = true;
            statusLayout.childForceExpandWidth = statusLayout.childForceExpandHeight = false;

            var view = root.gameObject.AddComponent<BattleUnitView>();
            K.SetField(view, "group", group);
            K.SetField(view, "body", body);
            K.SetField(view, "portrait", portrait);
            K.SetField(view, "portraitLabel", portraitLabel);
            K.SetField(view, "placeholder", placeholder);
            K.SetField(view, "hitFlash", hitFlash);
            K.SetField(view, "damageTint", tint);
            K.SetField(view, "border", border);
            K.SetField(view, "cardShadow", cardShadow);
            K.SetField(view, "nameText", nameText);
            K.SetField(view, "idText", idText);
            K.SetField(view, "typeText", typeText);
            K.SetField(view, "hpFill", hpFill);
            K.SetField(view, "hpGhost", hpGhost);
            K.SetField(view, "hpText", hpText);
            K.SetField(view, "gaugeRoot", gaugeRoot);
            K.SetField(view, "gaugePipTemplate", gaugePip);
            K.SetField(view, "statusRoot", statusRoot);
            K.SetField(view, "statusTemplate", chipText);
            K.SetField(view, "downBar", downBar);
            K.SetField(view, "targetMarks", targetMarks);
            K.SetField(view, "targetLabel", targetLabel);
            K.SetField(view, "activeTab", activeTab);
            K.SetField(view, "popupTemplate", popup);
            K.SetField(view, "tagTemplate", tagTemplate);
            K.SetValue(view, "numberSize", sp => sp.floatValue = enemy ? 92f : 60f);
            return view;
        }

        /// <summary>피해 숫자 틀: 분홍 그림자 + 흰 글자(검은 외곽선). Michroma.</summary>
        static RectTransform PopupTemplate(Transform parent, Vector2 center, float size)
        {
            var root = K.Rect("Popup", parent);
            K.SetRect(root, K.TopLeft, K.TopLeft, K.Center, center, new Vector2(size * 4.5f, size * 1.4f));
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var shadow = K.Display("Shadow", root, "0", size, UITheme.Alert, TextAlignmentOptions.Center, 4f);
            K.Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(6, -6);
            var text = K.Display("Text", root, "0", size, UITheme.White, TextAlignmentOptions.Center, 4f);
            K.Stretch(text.rectTransform);
            text.outlineWidth = 0.18f;
            text.outlineColor = new Color32(5, 3, 10, 255);
            return root;
        }

        /// <summary>판 태그 틀 (WEAK POINT 등): 흰 판(CSS -8도) + 보라 그림자 + 글자. 판 색과 글자색은 BattleUnitView가 바꾼다.</summary>
        static RectTransform TagTemplate(Transform parent, Vector2 center, Vector2 size, float fontSize)
        {
            var tag = K.Img("Tag", parent, UITheme.White);
            K.SetRect(tag.rectTransform, K.TopLeft, K.TopLeft, K.Center, center, size);
            K.Rotate(tag.rectTransform, 8);
            var s = tag.gameObject.AddComponent<Shadow>();
            s.effectColor = UITheme.Violet;
            s.effectDistance = new Vector2(6, -6);
            s.useGraphicAlpha = false;
            tag.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var text = K.Display("Text", tag.transform, "TAG", fontSize, UITheme.Ink, TextAlignmentOptions.Center, 8f);
            K.Stretch(text.rectTransform, 6, 0, 6, 0);
            return tag.rectTransform;
        }

        // ================================================================ 능력치 창

        /// <summary>
        /// 능력치 창 (UNIT STATUS). 왼쪽: 그림, 진영, 타입, 이름, id, HP. 오른쪽: 능력치 줄(Battle_Stat.csv), 상태, 상성. 아래: 스킬 4칸.
        /// </summary>
        static BattleStatusPanel CreateStatusPanel(Canvas canvas)
        {
            var win = K.CreateWindow(canvas.transform, "StatusPanel", new Vector2(1320, 960), "", "STATUS", "능력치", closeButton: true);
            K.SetValue(win.anim, "showScale", sp => sp.floatValue = 0.96f);
            var body = win.body;

            // 왼쪽
            var frame = K.CutPanel("PortraitFrame", body, 10, UITheme.Hex("#0B0D12"), UITheme.LineDim);
            K.Place(frame.rectTransform, K.TopLeft, new Vector2(40, -26), new Vector2(400, 380));
            var portrait = K.Img("Portrait", frame.transform, Color.white);
            K.Stretch(portrait.rectTransform, 14, 14, 14, 14);
            var portraitLabel = K.Mono("PortraitLabel", portrait.transform, "", 15, UITheme.TextDim, TextAlignmentOptions.Center, 8f);
            K.Stretch(portraitLabel.rectTransform);
            var accent = K.Sprite("AccentBar", frame.transform, "ui_grad_v", UITheme.Cyan);
            K.SetRect(accent.rectTransform, K.BottomLeft, K.TopLeft, K.Left, new Vector2(1, -6), new Vector2(3, -12));
            var side = K.Mono("Side", body, "ALLY", 14, UITheme.Cyan, TextAlignmentOptions.Left, 30f);
            K.Place(side.rectTransform, K.TopLeft, new Vector2(42, -424), new Vector2(200, 20));
            var type = K.Mono("Type", body, "TYPE", 14, UITheme.PeriwinkleBright, TextAlignmentOptions.Right, 20f);
            K.Place(type.rectTransform, K.TopLeft, new Vector2(240, -424), new Vector2(200, 20));
            var name = K.Text("Name", body, "이름", 36, UITheme.TextBright, TextAlignmentOptions.Left, spacing: 6f, bold: true);
            name.textWrappingMode = TextWrappingModes.NoWrap;
            K.Place(name.rectTransform, K.TopLeft, new Vector2(40, -450), new Vector2(400, 48));
            var sub = K.Mono("Sub", body, "ID", 13, UITheme.TextDim, TextAlignmentOptions.Left, 16f);
            K.Place(sub.rectTransform, K.TopLeft, new Vector2(42, -500), new Vector2(400, 20));
            var hpLabel = K.Mono("HpLabel", body, "HP", 13, UITheme.TextDim, TextAlignmentOptions.Left, 20f);
            K.Place(hpLabel.rectTransform, K.TopLeft, new Vector2(42, -540), new Vector2(60, 20));
            var hpText = K.Mono("HpText", body, "0 / 0", 17, UITheme.Text, TextAlignmentOptions.Right, 4f);
            K.Place(hpText.rectTransform, K.TopLeft, new Vector2(240, -538), new Vector2(200, 22));
            var hpBar = K.Sprite("HpBar", body, "ui_cut6_fill", UITheme.Hex("#151823"), sliced: true);
            K.Place(hpBar.rectTransform, K.TopLeft, new Vector2(40, -566), new Vector2(400, 18));
            var hpFill = K.Img("Fill", hpBar.transform, UITheme.Cyan);
            hpFill.rectTransform.anchorMin = Vector2.zero;
            hpFill.rectTransform.anchorMax = Vector2.one;
            hpFill.rectTransform.offsetMin = new Vector2(2, 2);
            hpFill.rectTransform.offsetMax = new Vector2(-2, -2);

            // 오른쪽: 능력치
            SectionLabel(body, "STATS / 능력치", new Vector2(490, -26), 790);
            var statRoot = K.Rect("Stats", body);
            K.SetRect(statRoot, K.TopLeft, K.TopLeft, K.TopLeft, new Vector2(490, -74), new Vector2(790, 0));
            var statLayout = statRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            statLayout.childControlWidth = statLayout.childControlHeight = true;
            statLayout.childForceExpandHeight = false;
            statRoot.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var row = K.Rect("StatTemplate", statRoot);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            var rowName = K.Text("Name", row, "스탯", 22, UITheme.Text, TextAlignmentOptions.Left, spacing: 4f);
            K.Place(rowName.rectTransform, K.Left, new Vector2(0, 0), new Vector2(150, 32));
            var rowId = K.Mono("Id", row, "ID", 12, UITheme.TextDim, TextAlignmentOptions.Left, 16f);
            K.Place(rowId.rectTransform, K.Left, new Vector2(150, 0), new Vector2(80, 18));
            var rowBar = K.Img("Bar", row, UITheme.Rail);
            K.Place(rowBar.rectTransform, K.Left, new Vector2(236, 0), new Vector2(330, 8));
            var rowFill = K.Img("Fill", rowBar.transform, UITheme.Periwinkle);
            rowFill.rectTransform.anchorMin = Vector2.zero;
            rowFill.rectTransform.anchorMax = Vector2.one;
            rowFill.rectTransform.offsetMin = rowFill.rectTransform.offsetMax = Vector2.zero;
            var rowValue = K.Mono("Value", row, "0", 18, UITheme.TextBright, TextAlignmentOptions.Right, 4f);
            K.Place(rowValue.rectTransform, K.Left, new Vector2(580, 0), new Vector2(160, 26));
            var rowStage = K.Mono("Stage", row, "", 15, UITheme.Cyan, TextAlignmentOptions.Right, 0f);
            K.Place(rowStage.rectTransform, K.Left, new Vector2(744, 0), new Vector2(44, 22));
            var rowView = row.gameObject.AddComponent<BattleStatRow>();
            K.SetField(rowView, "nameText", rowName);
            K.SetField(rowView, "idText", rowId);
            K.SetField(rowView, "barFill", rowFill.rectTransform);
            K.SetField(rowView, "barImage", rowFill);
            K.SetField(rowView, "valueText", rowValue);
            K.SetField(rowView, "stageText", rowStage);

            // 오른쪽: 상태, 상성 (능력치 6줄까지 겹치지 않는 위치)
            SectionLabel(body, "STATE / 상태", new Vector2(490, -366), 790);
            var statusText = K.Text("StatusText", body, "없음", 21, UITheme.Text, TextAlignmentOptions.Left, spacing: 2f);
            K.Place(statusText.rectTransform, K.TopLeft, new Vector2(490, -410), new Vector2(790, 32));
            SectionLabel(body, "MATCHUP / 상성", new Vector2(490, -450), 790);
            var matchup = K.Text("Matchup", body, "", 20, UITheme.Text, TextAlignmentOptions.TopLeft, spacing: 2f);
            matchup.lineSpacing = 10;
            K.Place(matchup.rectTransform, K.TopLeft, new Vector2(490, -494), new Vector2(790, 70));

            // 아래: 스킬
            // 아래: 스킬 2열 x 2행
            SectionLabel(body, "SKILLS / 스킬", new Vector2(40, -600), 1240);
            var skillRoot = K.Rect("Skills", body);
            K.Place(skillRoot, K.TopLeft, new Vector2(40, -644), new Vector2(1240, 190));
            var skillGrid = skillRoot.gameObject.AddComponent<GridLayoutGroup>();
            skillGrid.cellSize = new Vector2(614, 84);
            skillGrid.spacing = new Vector2(12, 8);
            skillGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            skillGrid.constraintCount = 2;
            var skillTemplate = SkillCard("SkillTemplate", skillRoot, interactive: false);

            var panel = canvas.gameObject.AddComponent<BattleStatusPanel>();
            K.SetField(panel, "panel", win.anim);
            K.SetField(panel, "closeButton", win.close);
            K.SetField(panel, "portrait", portrait);
            K.SetField(panel, "portraitLabel", portraitLabel);
            K.SetField(panel, "accentBar", accent);
            K.SetField(panel, "nameText", name);
            K.SetField(panel, "subText", sub);
            K.SetField(panel, "sideText", side);
            K.SetField(panel, "typeText", type);
            K.SetField(panel, "hpFill", hpFill.rectTransform);
            K.SetField(panel, "hpText", hpText);
            K.SetField(panel, "statRoot", statRoot);
            K.SetField(panel, "statTemplate", rowView);
            K.SetField(panel, "statusText", statusText);
            K.SetField(panel, "matchupText", matchup);
            K.SetField(panel, "skillRoot", skillRoot);
            K.SetField(panel, "skillTemplate", skillTemplate);
            return panel;
        }

        static void SectionLabel(Transform parent, string text, Vector2 pos, float width)
        {
            var label = K.Mono("Section", parent, text, 13, UITheme.TextDim, TextAlignmentOptions.BottomLeft, 30f);
            K.Place(label.rectTransform, K.TopLeft, pos, new Vector2(width, 26));
            var line = K.Img("SectionLine", parent, UITheme.LineDim);
            K.Place(line.rectTransform, K.TopLeft, pos + new Vector2(0, -34), new Vector2(width, 2));
        }

        // ================================================================ Title 씬

        /// <summary>
        /// 타이틀 (무드 시안): 왼쪽 = 로고(PROJECT / VITA + 해독, 가끔 글리치) + 메뉴(검열 바 커서) + 조작 안내.
        /// 오른쪽 = 기울어진 보라 판 + 키 비주얼(그림 자리) + 최근 기록. 장식 문구는 두지 않는다 (의미 있는 정보만).
        /// 좌표는 시안(1920x1080, 왼쪽 위 기준)과 같다. CSS rotate(14deg)(시계 방향)는 Unity에서 -14도다.
        /// </summary>
        static void BuildTitleScene(TextAsset episodesCsv)
        {
            var scene = OpenClean(TitleScenePath);
            CreateCameraAndLight();
            CreateEventSystem();

            var canvas = CreateCanvas("TitleCanvas", 0);
            K.Stretch(K.Img("Background", canvas.transform, UITheme.Bg).rectTransform);
            var glow = K.Sprite("Glow", canvas.transform, "ui_glow", UITheme.Bg2);
            K.Place(glow.rectTransform, K.TopLeft, new Vector2(1382 - 1300, -432 + 900), new Vector2(2600, 1800));
            var grid = K.Rect("Grid", canvas.transform).gameObject.AddComponent<RawImage>();
            grid.texture = UIArtGenerator.LoadTexture("ui_grid");
            grid.color = UITheme.Violet.WithAlpha(0.045f);
            grid.raycastTarget = false;
            K.Stretch(grid.rectTransform);
            grid.uvRect = new Rect(0, 0, 1920f / 80f, 1080f / 80f);
            var gridFade = K.Sprite("GridFade", canvas.transform, "ui_grad_h", UITheme.Bg);
            K.Stretch(gridFade.rectTransform, 600, 0, 0, 0);
            K.Rotate(gridFade.rectTransform, 180); // 왼쪽만 격자가 보이게

            var intro = K.Rect("Intro", canvas.transform);
            K.Stretch(intro);
            var introGroup = intro.gameObject.AddComponent<CanvasGroup>();

            // ---- 오른쪽: 기울어진 판 (왼쪽 1080, 위 -260, 1400x1600, 시계 방향 14도) + 왼쪽 가장자리 세 줄
            var slab = K.Img("Slab", intro, UITheme.Deep);
            K.SetRect(slab.rectTransform, K.TopLeft, K.TopLeft, K.Center, new Vector2(1080 + 700, -(-260 + 800)), new Vector2(1400, 1600));
            K.Rotate(slab.rectTransform, -14);
            var slabShade = K.Sprite("Shade", slab.transform, "ui_grad_v", UITheme.Deep2);
            K.Stretch(slabShade.rectTransform);
            K.Rotate(slabShade.rectTransform, 180);
            K.Halftone(slab.transform, 0.07f);
            foreach (var (n, x, w, c) in new[] { ("EdgeViolet", -22f, 22f, UITheme.Violet), ("EdgeInk", -44f, 22f, UITheme.Ink), ("EdgeLine", -50f, 6f, UITheme.VioletLine) })
            {
                var e = K.Img(n, slab.transform, c);
                K.SetRect(e.rectTransform, K.BottomLeft, K.TopLeft, K.Left, new Vector2(x, 0), new Vector2(w, 0));
            }

            // 키 비주얼 (그림 자리): 보라 테두리 빛 + 어두운 몸
            var kv = K.Rect("KeyVisual", intro);
            K.Place(kv, K.TopLeft, new Vector2(1210, -96), new Vector2(420, 1260));
            var kvGroup = kv.gameObject.AddComponent<CanvasGroup>();
            kvGroup.blocksRaycasts = false;
            var kvRim = K.Sprite("Rim", kv, "title_kv", UITheme.Violet);
            K.Stretch(kvRim.rectTransform);
            kvRim.rectTransform.anchoredPosition = new Vector2(-8, 0);
            kvRim.preserveAspect = true;
            var kvBody = K.Sprite("Body", kv, "title_kv", UITheme.Hex("#150A30"));
            K.Stretch(kvBody.rectTransform);
            kvBody.preserveAspect = true;

            // 팀원용 안내 (개발 빌드에서만 보인다)
            var kvTag = K.Rect("KeyVisualTag", intro);
            K.Place(kvTag, K.TopLeft, new Vector2(880, -318), new Vector2(250, 92));
            var kvTagGroup = kvTag.gameObject.AddComponent<CanvasGroup>();
            K.Stretch(K.Img("Back", kvTag, UITheme.Ink.WithAlpha(0.72f)).rectTransform);
            var kvTagBar = K.Img("Bar", kvTag, UITheme.Lav);
            K.SetRect(kvTagBar.rectTransform, K.BottomLeft, K.TopLeft, K.Left, Vector2.zero, new Vector2(3, 0));
            var kvLine = K.Img("Connector", kvTag, UITheme.Lav);
            K.Place(kvLine.rectTransform, K.TopRight, new Vector2(210, -22), new Vector2(210, 1));
            var kvDot = K.Sprite("Diamond", kvTag, "ui_diamond", UITheme.Lav);
            K.Place(kvDot.rectTransform, K.TopRight, new Vector2(218, -17), new Vector2(11, 11));
            var kvA = K.Display("Title", kvTag, "KEY VISUAL", 15, UITheme.White, TextAlignmentOptions.Left, 14f);
            K.Place(kvA.rectTransform, K.TopLeft, new Vector2(16, -12), new Vector2(230, 20));
            var kvB = K.Text("Sub", kvTag, "캐릭터 일러스트 자리", 16, UITheme.Lav, TextAlignmentOptions.Left, bold: true);
            K.Place(kvB.rectTransform, K.TopLeft, new Vector2(16, -38), new Vector2(230, 22));
            var kvC = K.Text("Note", kvTag, "UI와 겹치는 큰 그림 (사용자 / 두부님)", 12, UITheme.TextDim, TextAlignmentOptions.Left);
            K.Place(kvC.rectTransform, K.TopLeft, new Vector2(16, -62), new Vector2(230, 18));

            // ---- 왼쪽 위: 로고
            var logo = K.Rect("Logo", intro);
            K.Place(logo, K.TopLeft, new Vector2(140, -150), new Vector2(760, 330));
            var pre = K.Mono("Pre", logo, "PROJECT", 22, UITheme.Lav, TextAlignmentOptions.Left, 70f);
            K.Place(pre.rectTransform, K.TopLeft, Vector2.zero, new Vector2(700, 30));
            // 가제 미정. 세계관 문서명을 임시로 쓴다.
            var name = K.ShadowText("Name", logo, "VITA", 176, UITheme.White, UITheme.Deep, new Vector2(10, -10), UIArtGenerator.Display, TextAlignmentOptions.TopLeft, out var nameGroup, 3f);
            K.Place(nameGroup, K.TopLeft, new Vector2(0, -36), new Vector2(760, 210));
            var glitch = name.gameObject.AddComponent<UIGlitch>();
            K.SetValue(glitch, "interval", sp => sp.floatValue = 6f);
            var lineRoot = K.Rect("Line", logo);
            K.SetRect(lineRoot, K.TopLeft, K.TopLeft, new Vector2(0, 0.5f), new Vector2(0, -266), new Vector2(660, 12));
            var line = K.Sprite("Bar", lineRoot, "ui_grad_h", UITheme.Violet);
            K.SetRect(line.rectTransform, K.TopLeft, K.TopRight, K.TopLeft, Vector2.zero, new Vector2(0, 2));
            var lineTicks = K.Rect("Ticks", lineRoot).gameObject.AddComponent<RawImage>();
            lineTicks.texture = UIArtGenerator.LoadTexture("ui_dash");
            lineTicks.color = UITheme.Violet;
            lineTicks.raycastTarget = false;
            K.Place(lineTicks.rectTransform, K.TopLeft, new Vector2(0, -6), new Vector2(120, 4));
            lineTicks.uvRect = new Rect(0, 0, 120f / 9f, 1f);
            var sub = K.Rect("Sub", logo);
            K.Place(sub, K.TopLeft, new Vector2(0, -292), new Vector2(760, 24));
            var subGroup = sub.gameObject.AddComponent<CanvasGroup>();
            var tmp = K.Chip("Temp", sub, "가제", UITheme.Lav, UITheme.Ink, 12, 0f);
            K.Place(tmp.rectTransform, K.Left, Vector2.zero, new Vector2(46, 22));
            var subText = K.Mono("Text", sub, "DEMO BUILD 0.1", 13, UITheme.TextDim, TextAlignmentOptions.Left, 24f);
            K.Place(subText.rectTransform, K.Left, new Vector2(60, 0), new Vector2(400, 22));

            // ---- 왼쪽 아래: 메뉴 (위 560, 항목 76 + 간격 8)
            var menu = K.Rect("Menu", intro);
            K.Place(menu, K.TopLeft, new Vector2(140, -560), new Vector2(660, 420));
            float cursorSkew = K.SkewFor(76, 16);
            var cursor = K.Slab("Cursor", menu, UITheme.Deep, cursorSkew, UITheme.Violet, new Vector2(10, -10));
            K.Place(cursor.rectTransform, K.TopLeft, new Vector2(-34, 0), new Vector2(660, 76));
            var sweep = K.Img("Sweep", cursor.transform, UITheme.Violet);
            sweep.gameObject.AddComponent<UISkew>().Skew = cursorSkew;
            K.Stretch(sweep.rectTransform);
            sweep.rectTransform.pivot = new Vector2(0, 0.5f);
            sweep.rectTransform.localScale = new Vector3(0, 1, 1);
            var edge = K.Img("Edge", cursor.transform, UITheme.White);
            edge.gameObject.AddComponent<UISkew>().Skew = cursorSkew;
            K.SetRect(edge.rectTransform, K.BottomLeft, K.TopLeft, K.Left, Vector2.zero, new Vector2(9, 0));
            var cursorFlash = K.Img("Flash", cursor.transform, UITheme.White.WithAlpha(0f));
            cursorFlash.gameObject.AddComponent<UISkew>().Skew = cursorSkew;
            K.Stretch(cursorFlash.rectTransform);

            var startButton = TitleItem(menu, 0, "NEW GAME", "처음부터", "START");
            var continueButton = TitleItem(menu, 1, "CONTINUE", "이어하기", "RESUME");
            var loadButton = TitleItem(menu, 2, "LOAD", "불러오기", "FILES");
            var settingsButton = TitleItem(menu, 3, "SETTINGS", "설정", "CONFIG");
            var quitButton = TitleItem(menu, 4, "QUIT", "종료", "EXIT");

            // ---- 아래: 조작 안내 (왼쪽), 최근 기록 (오른쪽, TitleMenu가 채운다)
            var hint = K.Mono("Hint", intro, "↑ ↓  선택      ENTER  결정      ESC  닫기", 13, UITheme.TextDim, TextAlignmentOptions.Left, 12f);
            K.Place(hint.rectTransform, K.BottomLeft, new Vector2(140, 44), new Vector2(700, 20));
            var hintGroup = hint.gameObject.AddComponent<CanvasGroup>();

            var last = K.Rect("LastSave", intro);
            K.Place(last, K.BottomRight, new Vector2(-96, 44), new Vector2(460, 84));
            var lastGroup = last.gameObject.AddComponent<CanvasGroup>();
            var lastBar = K.Img("Bar", last, UITheme.Violet);
            K.SetRect(lastBar.rectTransform, K.BottomRight, K.TopRight, K.Right, Vector2.zero, new Vector2(3, 0));
            var lastText = K.Text("Text", last, "", 17, UITheme.Text, TextAlignmentOptions.BottomRight, spacing: 1f);
            lastText.lineSpacing = 8;
            K.Stretch(lastText.rectTransform, 0, 0, 18, 0);

            // ---- 에피소드 선택 (개발용): 오른쪽 위 [DEV] 버튼으로 연다
            var devToggle = K.Button("DevToggle", intro, "DEV  에피소드 선택", 14, 0);
            K.Place((RectTransform)devToggle.transform, K.TopRight, new Vector2(-56, -44), new Vector2(210, 34));
            var panel = K.FramePanel("EpisodePanel", intro, UITheme.Panel2, UITheme.VioletLine, raycast: true);
            K.SetRect(panel.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-56, -20), new Vector2(440, -180));
            K.Brackets("Corners", panel.transform, UITheme.Violet, 22f, 3f, -2f);
            var header = K.Text("Header", panel.transform, "에피소드 선택", 20, UITheme.White, TextAlignmentOptions.TopLeft, spacing: 2f, bold: true);
            K.SetRect(header.rectTransform, K.TopLeft, K.TopRight, K.Top, new Vector2(0, -28), new Vector2(-60, 28));
            var headerSub = K.Text("Sub", panel.transform, "개발용 · Episodes.csv의 행마다 · Esc 닫기", 15, UITheme.TextDim, TextAlignmentOptions.TopLeft);
            K.SetRect(headerSub.rectTransform, K.TopLeft, K.TopRight, K.Top, new Vector2(0, -60), new Vector2(-60, 24));
            var list = K.Rect("List", panel.transform);
            K.Stretch(list, 24, 24, 24, 104);
            var listLayout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 10;
            listLayout.childAlignment = TextAnchor.UpperCenter;
            listLayout.childControlWidth = listLayout.childControlHeight = true;
            listLayout.childForceExpandHeight = false;
            var episodeTemplate = K.Button("EpisodeButtonTemplate", list, "에피소드", 22, 76);

            // ---- 분위기 효과 (맨 위)
            var fxLayer = K.Rect("ScreenFx", canvas.transform);
            K.Stretch(fxLayer);
            K.CreateScreenFx(null, fxLayer);

            // ---- 설정, 불러오기, 확인창, 알림
            var overlayCanvas = CreateCanvas("OverlayCanvas", 50);
            var confirm = CreateConfirmDialog(overlayCanvas);
            var slots = CreateSaveSlotPanel(overlayCanvas, confirm);
            var settings = CreateSettingsPanel(overlayCanvas);
            CreateToast(overlayCanvas);

            var menuComp = canvas.gameObject.AddComponent<TitleMenu>();
            K.SetField(menuComp, "episodesCsv", episodesCsv);
            K.SetField(menuComp, "intro", introGroup);
            K.SetField(menuComp, "startButton", startButton);
            K.SetField(menuComp, "continueButton", continueButton);
            K.SetField(menuComp, "loadButton", loadButton);
            K.SetField(menuComp, "settingsButton", settingsButton);
            K.SetField(menuComp, "quitButton", quitButton);
            K.SetField(menuComp, "settings", settings);
            K.SetField(menuComp, "slots", slots);
            K.SetField(menuComp, "confirm", confirm);
            K.SetField(menuComp, "cursor", cursor.rectTransform);
            K.SetField(menuComp, "cursorSweep", sweep.rectTransform);
            K.SetField(menuComp, "cursorFlash", cursorFlash);
            K.SetField(menuComp, "slab", slab.rectTransform);
            K.SetField(menuComp, "keyVisual", kv);
            K.SetField(menuComp, "keyVisualGroup", kvGroup);
            K.SetField(menuComp, "keyTag", kvTagGroup);
            K.SetField(menuComp, "logoPre", pre);
            K.SetField(menuComp, "logoName", name);
            K.SetField(menuComp, "logoLine", lineRoot);
            K.SetField(menuComp, "logoSub", subGroup);
            K.SetArray(menuComp, "lateGroups", new Object[] { hintGroup, lastGroup });
            K.SetField(menuComp, "lastSaveText", lastText);
            K.SetField(menuComp, "episodePanel", panel.gameObject);
            K.SetField(menuComp, "episodeListRoot", list);
            K.SetField(menuComp, "episodeButtonTemplate", episodeTemplate);
            K.SetField(menuComp, "episodeToggle", devToggle);

            EditorSceneManager.SaveScene(scene, TitleScenePath);
            Debug.Log("[Setup] Title 씬 생성: " + TitleScenePath);
        }

        /// <summary>
        /// 타이틀 메뉴 항목: [번호] 큰 영문(Michroma) 한글(굵게) + 도장. 색과 커서는 TitleMenu가 바꾼다 (마우스, ↑↓).
        /// 자식 이름(Index, En, Ko, Stamp)으로 TitleMenu가 찾는다.
        /// </summary>
        static Button TitleItem(Transform menu, int index, string en, string ko, string stamp)
        {
            var root = K.Img("Item_" + en.Replace(' ', '_'), menu, new Color(0, 0, 0, 0), raycast: true);
            K.Place(root.rectTransform, K.TopLeft, new Vector2(0, -index * 84), new Vector2(660, 76));
            root.gameObject.AddComponent<CanvasGroup>();
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = root;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var idx = K.Mono("Index", root.transform, $"{index + 1:00}", 14, UITheme.TextFaint, TextAlignmentOptions.Left, 20f);
            K.Place(idx.rectTransform, K.Left, new Vector2(0, 0), new Vector2(60, 20));
            // 영문과 한글을 한 줄에: 선택되어 영문 자간이 넓어져도 한글이 밀려난다
            var row = K.Rect("Row", root.transform);
            K.SetRect(row, K.Left, K.Left, K.Left, new Vector2(66, 0), new Vector2(500, 60));
            var rowLayout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 18;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
            var enText = K.Display("En", row, en, 36, UITheme.TextDim, TextAlignmentOptions.Left, 6f);
            enText.textWrappingMode = TextWrappingModes.NoWrap;
            var koText = K.Text("Ko", row, ko, 19, UITheme.TextFaint, TextAlignmentOptions.Left, spacing: 2f, bold: true);
            koText.textWrappingMode = TextWrappingModes.NoWrap;
            var st = K.Stamp("Stamp", root.transform, stamp, 13, UITheme.White, new Vector2(110, 30), 8f);
            K.SetRect(st, K.Right, K.Right, K.Center, new Vector2(-80, 0), new Vector2(110, 30));
            return button;
        }

        // ================================================================ Build Settings

        static void ApplyBuildScenes()
        {
            // 네 씬을 맨 앞에 두고, 그 밖에 이미 등록된 씬(에피소드 전용 씬 등)은 뒤에 유지한다.
            var first = new[] { TitleScenePath, StoryScenePath, ExplorationScenePath, BattleScenePath };
            var scenes = first.Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            scenes.AddRange(EditorBuildSettings.scenes.Where(s => !first.Contains(s.path)));
            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[Setup] 빌드 씬: " + string.Join(", ", scenes.Select(s => Path.GetFileNameWithoutExtension(s.path))));
        }

        // ================================================================ 에피소드 표 검사

        [MenuItem(MenuRoot + "에피소드 표 검사", priority = 11)]
        public static void ValidateEpisodes()
        {
            var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(EpisodesCsvPath);
            var project = AssetDatabase.LoadAssetAtPath<YarnProject>(YarnProjectPath);
            if (csv == null || project == null)
            {
                Debug.LogError($"[검사] {EpisodesCsvPath} 또는 {YarnProjectPath}가 없다.");
                return;
            }

            HashSet<string> nodes;
            try
            {
                nodes = new HashSet<string>(project.NodeNames);
            }
            catch (System.Exception)
            {
                Debug.LogError("[검사] Yarn Project가 컴파일되지 않았다. .yarn 파일의 오류를 먼저 고친다 (Console 또는 Dialogue.yarnproject 인스펙터).");
                return;
            }

            var buildScenes = new HashSet<string>(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => Path.GetFileNameWithoutExtension(s.path)));
            var table = EpisodeTable.Parse(csv);
            int problems = 0;

            foreach (var ep in table.Episodes)
            {
                string where = $"Episodes.csv {ep.LineNumber}행 ({ep.Id})";
                if (!nodes.Contains(ep.StartNode))
                {
                    Debug.LogError($"[검사] {where}: start_node '{ep.StartNode}' 노드가 Yarn에 없다.");
                    problems++;
                }
                if (!string.IsNullOrEmpty(ep.NextEpisode) && table.Find(ep.NextEpisode) == null)
                {
                    Debug.LogError($"[검사] {where}: next_episode '{ep.NextEpisode}'가 표에 없다.");
                    problems++;
                }
                if (!buildScenes.Contains(ep.SceneName))
                {
                    Debug.LogError($"[검사] {where}: 씬 '{ep.SceneName}'이 Build Settings에 없다.");
                    problems++;
                }
            }

            if (problems == 0)
                Debug.Log($"[검사] Episodes.csv 이상 없음. 에피소드 {table.Episodes.Count}개, Yarn 노드 {nodes.Count}개.");
            else
                Debug.LogError($"[검사] Episodes.csv 문제 {problems}개.");
        }

        // ================================================================ 씬 공통

        /// <summary>씬을 열고 루트 오브젝트를 전부 지운다. 없으면 새로 만든다. 파일을 지우지 않으니 GUID가 유지된다.</summary>
        static Scene OpenClean(string path)
        {
            Scene scene;
            if (File.Exists(path))
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                foreach (var root in scene.GetRootGameObjects())
                    Object.DestroyImmediate(root);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            return scene;
        }

        static void CreateCameraAndLight()
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0, 0, -10);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();

            // URP 2D에서 Lit 스프라이트가 검게 나오지 않도록 전역 조명을 둔다.
            var lightGo = new GameObject("Global Light 2D");
            lightGo.AddComponent<Light2D>().lightType = Light2D.LightType.Global;
        }

        static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = RefResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }
    }
}
