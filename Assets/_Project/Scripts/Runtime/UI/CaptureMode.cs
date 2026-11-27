using System;
using System.Collections.Generic;
using System.IO;
using ProjectVita.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProjectVita.UI
{
    /// <summary>
    /// 스크린샷, 영상 캡처용 (공모전 신청서, 트레일러).
    /// - F10: 화면 모드를 바꾼다. 보통 → 개발 표시 숨김 → UI 숨김 → 보통. (개발 빌드가 아니면 보통 ↔ UI 숨김)
    ///   개발 표시 숨김 = 왼쪽 위 DEV 정보, 탐색 클릭 영역, 전투 자동 버튼과 조우 id, 타이틀 DEV 버튼을 숨긴다. 실제 플레이 화면을 녹화할 때.
    ///   UI 숨김 = 위에 더해 대사창, HUD, 메뉴 버튼, 전투 명령 창 등을 숨기고 마우스 커서도 숨긴다. 배경과 인물만 찍을 때.
    /// - F12: 스크린샷 (화면 보정 포함). Shift+F12는 2배 크기. 저장 위치는 스크린샷 폴더 (아래 Folder).
    /// 숨길 오브젝트 이름은 아래 목록에 있다. 씬이 바뀌어도 모드는 유지된다.
    /// </summary>
    public sealed class CaptureMode : MonoBehaviour
    {
        public enum Level { Normal, HideDev, HideUI }

        /// <summary>UI 숨김에서 감추는 오브젝트 이름 (씬의 캔버스 바로 아래 오브젝트)</summary>
        static readonly string[] UiNames =
        {
            // 이야기, 탐색
            "DialogueBox", "Hud", "QuickBar", "Choices", "ExplorationLayer", "ExplorationMap",
            // 전투
            "BattleTags", "OrderBar", "ScanPanel", "CommandZone", "TargetHint", "Barks",
            // 타이틀
            "Menu", "Hint", "LastSave", "EpisodePanel",
        };

        /// <summary>개발 표시 숨김에서 감추는 오브젝트 이름</summary>
        static readonly string[] DevNames = { "DevToggle" };

        /// <summary>이 순서 이상인 캔버스(메뉴, 알림, DEV 정보)는 UI 숨김에서 통째로 끈다</summary>
        const int OverlayCanvasOrder = 50;

        public static Level Current { get; private set; }

        /// <summary>개발용 표시를 지금 보여도 되는지 (개발 빌드이고 캡처 모드가 아닐 때)</summary>
        public static bool DevVisible => Debug.isDebugBuild && Current == Level.Normal;

        /// <summary>모드가 바뀌면 (개발 표시를 직접 그리는 부품들이 듣는다)</summary>
        public static event Action Changed;

        public static string Folder => Path.Combine(Application.persistentDataPath, "Screenshots");

        static CaptureMode instance;
        readonly List<(Transform t, Vector3 scale)> hidden = new List<(Transform, Vector3)>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            Current = Level.Normal;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("[CaptureMode]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CaptureMode>();
            SceneManager.sceneLoaded += (_, _) => { if (instance != null) instance.Apply(); };
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f10Key.wasPressedThisFrame) Cycle();
            if (kb.f12Key.wasPressedThisFrame) Shoot(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? 2 : 1);
        }

        void Cycle()
        {
            var next = Current switch
            {
                Level.Normal => Debug.isDebugBuild ? Level.HideDev : Level.HideUI,
                Level.HideDev => Level.HideUI,
                _ => Level.Normal,
            };
            Current = next;
            Apply();
            Changed?.Invoke();
            // 알림은 보통 모드로 돌아올 때만 (캡처 화면에 찍히지 않게). 모드 이름은 콘솔에.
            Debug.Log($"[캡처] 화면 모드: {Label(next)}");
            if (next == Level.Normal) UIToast.Show("캡처 모드 끔");
        }

        static string Label(Level l) => l switch
        {
            Level.HideDev => "개발 표시 숨김",
            Level.HideUI => "UI 숨김",
            _ => "보통",
        };

        /// <summary>지금 모드를 지금 씬에 적용한다 (먼저 전에 숨긴 것을 되돌린다).</summary>
        void Apply()
        {
            Restore();
            Cursor.visible = Current != Level.HideUI;
            if (Current == Level.Normal) return;

            var names = new HashSet<string>(DevNames);
            if (Current == Level.HideUI) names.UnionWith(UiNames);

            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                bool isDev = canvas.name.StartsWith("Dev");
                if (isDev || (Current == Level.HideUI && canvas.sortingOrder >= OverlayCanvasOrder))
                {
                    if (canvas.enabled)
                    {
                        canvas.enabled = false;
                        hiddenCanvases.Add(canvas);
                    }
                    continue;
                }
                // 캔버스 바로 아래와 한 단계 더 (ShakeRoot 안 등)에서 이름이 맞는 것을 숨긴다
                foreach (Transform child in canvas.transform)
                {
                    TryHide(child, names);
                    foreach (Transform grand in child) TryHide(grand, names);
                }
            }
        }

        void TryHide(Transform t, HashSet<string> names)
        {
            if (!names.Contains(t.name)) return;
            // 끄지(SetActive) 않고 크기를 0으로 줄인다. 대사창처럼 스크립트가 켜고 끄는 것과 부딪히지 않게.
            hidden.Add((t, t.localScale));
            t.localScale = Vector3.zero;
        }

        void Restore()
        {
            foreach (var (t, scale) in hidden)
                if (t != null) t.localScale = scale;
            hidden.Clear();
            foreach (var c in hiddenCanvases)
                if (c != null) c.enabled = true;
            hiddenCanvases.Clear();
        }

        void Shoot(int size)
        {
            Directory.CreateDirectory(Folder);
            string file = Path.Combine(Folder, $"vita_{DateTime.Now:yyyyMMdd_HHmmss}{(size > 1 ? "_x2" : "")}.png");
            ScreenCapture.CaptureScreenshot(file, size);
            Debug.Log($"[캡처] 스크린샷: {file}");
            // 저장 알림은 다음 프레임에 (찍히는 화면에 들어가지 않게). UI 숨김 중에는 알림을 띄우지 않는다.
            if (Current != Level.HideUI) Tween.Forget(ToastLater(file));
        }

        async Awaitable ToastLater(string file)
        {
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            UIToast.Show($"스크린샷 저장  ·  {Path.GetFileName(file)}");
        }
    }
}
