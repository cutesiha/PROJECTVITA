using ProjectVita.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectVita.UI
{
    /// <summary>
    /// 화면 전체 보정(Art/Shaders/GrimScreen)을 돌리는 데 필요한 뒷일을 한다. 게임이 시작될 때 저절로 하나 생긴다.
    /// - UI 캔버스를 전부 "Screen Space - Camera"로 바꾼다. Overlay 캔버스는 카메라 보정을 받지 않아서다.
    ///   (씬 파일의 캔버스는 Overlay 그대로 두고, 실행할 때만 바꾼다. ScreenFader처럼 코드로 만드는 캔버스도 잡는다)
    /// - 설정의 스캔라인/노이즈 토글을 셰이더에 넘긴다.
    /// - 일시정지(timeScale 0) 중에도 노이즈가 움직이게 실제 시간을 넘긴다.
    /// 보정 값(노이즈 세기, 비네팅, 색 등)은 Art/Shaders/GrimScreen.mat 인스펙터에서 고친다.
    /// </summary>
    public sealed class GrimScreen : MonoBehaviour
    {
        static readonly int GrainOffId = Shader.PropertyToID("_GrimGrainOff");
        static readonly int ScanOffId = Shader.PropertyToID("_GrimScanOff");
        static readonly int TimeId = Shader.PropertyToID("_GrimTime");
        static readonly int PulseId = Shader.PropertyToID("_GrimPulse");

        /// <summary>캔버스와 카메라 사이 거리. 카메라의 near(0.3)와 far 사이면 된다.</summary>
        const float PlaneDistance = 5f;

        static GrimScreen instance;
        float pulse;
        float scanTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("GrimScreen");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GrimScreen>();
        }

        /// <summary>화면을 잠깐 크게 일그러뜨린다 (0~1). 충격 연출용.</summary>
        public static void Pulse(float amount = 1f)
        {
            if (instance != null) instance.pulse = Mathf.Max(instance.pulse, Mathf.Clamp01(amount));
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameSettings.Changed += ApplySettings;
            ApplySettings();
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            GameSettings.Changed -= ApplySettings;
            Shader.SetGlobalFloat(GrainOffId, 0f);
            Shader.SetGlobalFloat(ScanOffId, 0f);
            Shader.SetGlobalFloat(TimeId, 0f);
            Shader.SetGlobalFloat(PulseId, 0f);
        }

        void ApplySettings()
        {
            Shader.SetGlobalFloat(GrainOffId, GameSettings.FilmGrain ? 0f : 1f);
            Shader.SetGlobalFloat(ScanOffId, GameSettings.Scanlines ? 0f : 1f);
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BindCanvases();

        void Update()
        {
            // 1부터 시작해서 0(= "전역 시간 없음")과 겹치지 않게 한다
            Shader.SetGlobalFloat(TimeId, 1f + Time.unscaledTime);
            pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 2.5f);
            Shader.SetGlobalFloat(PulseId, pulse);

            // 실행 중에 새로 생긴 캔버스(화면 전환 등)도 잡는다
            scanTimer -= Time.unscaledDeltaTime;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.25f;
                BindCanvases();
            }
        }

        static void BindCanvases()
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas.isRootCanvas) continue;
                if (canvas.renderMode == RenderMode.WorldSpace) continue;
                if (canvas.renderMode == RenderMode.ScreenSpaceCamera && canvas.worldCamera == cam) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = PlaneDistance;
            }
        }
    }
}
