using ProjectVita.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 버튼 소리를 씬마다 자동으로 붙인다. 씬이 뜰 때 모든 Selectable(버튼, 토글 등)에 UISoundHook을 단다.
    /// 그래서 씬이나 프리팹을 손으로 고칠 필요가 없고, 나중에 복제되는 버튼(선택지, 목록 항목)도 원본에서 따라온다.
    /// 소리를 바꾸려면: 그 버튼에 UISoundHook을 직접 달고 값을 고친다 (이미 달려 있으면 건드리지 않는다).
    /// 기본 소리 이름은 아래 상수. 파일은 Audio/SFX에 있다 (출처: Docs/소리_출처.md).
    /// </summary>
    public static class UISound
    {
        public const string Hover = "ui_hover", Click = "ui_click", Back = "ui_back", Toggle = "ui_toggle", Page = "ui_page";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachAll();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachAll();

        /// <summary>지금 씬의 모든 Selectable에 소리를 단다 (이미 있으면 건너뛴다).</summary>
        public static void AttachAll()
        {
            foreach (var s in Object.FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s.GetComponent<UISoundHook>() != null) continue;
                if (s is Slider || s is Scrollbar || s is InputField) continue;
                var hook = s.gameObject.AddComponent<UISoundHook>();
                hook.Configure(PickClick(s), Hover);
            }
        }

        static string PickClick(Selectable s)
        {
            string n = s.gameObject.name;
            // 선택지는 고를 때 도장 소리를 따로 낸다
            if (s.GetComponentInParent<Story.ChoiceOptionView>(true) != null) return "";
            if (s.GetComponent<UIToggleSwitch>() != null || s is UnityEngine.UI.Toggle) return Toggle;
            if (n.StartsWith("Tab_")) return Page;
            if (n.Contains("Back")) return Back;
            // 닫기 버튼은 창이 닫힐 때 나는 소리(UIPanelAnim)로 충분하다
            if (n.Contains("Close")) return "";
            return Click;
        }
    }

    /// <summary>버튼 하나의 소리: 마우스를 올리면 hover, 누르면 click. 비활성 버튼은 소리를 내지 않는다.</summary>
    public sealed class UISoundHook : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerClickHandler, ISubmitHandler
    {
        [Tooltip("누를 때 (Audio/SFX 파일 이름. 비우면 소리 없음)")]
        [SerializeField] string click = UISound.Click;
        [Tooltip("마우스를 올릴 때")]
        [SerializeField] string hover = UISound.Hover;
        [Range(0f, 1f)] [SerializeField] float clickVolume = 0.55f;
        [Range(0f, 1f)] [SerializeField] float hoverVolume = 0.28f;

        Selectable selectable;
        bool armed; // 누르기 시작할 때 활성이었는지 (누른 결과로 버튼이 꺼져도 소리는 나게)
        static float lastHover;

        public void Configure(string clickSound, string hoverSound)
        {
            click = clickSound;
            hover = hoverSound;
        }

        void Awake() => selectable = GetComponent<Selectable>();

        bool Live => selectable == null || (selectable.IsInteractable() && selectable.isActiveAndEnabled);

        public void OnPointerEnter(PointerEventData e)
        {
            if (!Live || string.IsNullOrEmpty(hover)) return;
            // 목록 위를 쓸고 지나갈 때 소리가 겹쳐 쌓이지 않게
            if (Time.unscaledTime - lastHover < 0.06f) return;
            lastHover = Time.unscaledTime;
            AudioManager.Instance.PlaySfx(hover, hoverVolume);
        }

        public void OnPointerDown(PointerEventData e) => armed = e.button == PointerEventData.InputButton.Left && Live;

        public void OnPointerClick(PointerEventData e)
        {
            if (!armed) return;
            armed = false;
            Play();
        }

        public void OnSubmit(BaseEventData e)
        {
            if (Live) Play();
        }

        void Play()
        {
            if (string.IsNullOrEmpty(click)) return;
            AudioManager.Instance.PlaySfx(click, clickVolume);
        }
    }
}
