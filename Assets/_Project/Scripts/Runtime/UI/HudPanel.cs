using ProjectVita.Story;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 왼쪽 위 HUD: 깜빡이는 REC 표시와 지금 에피소드 ("PROLOGUE // 프롤로그").
    /// 세계관 수치(신호, 배터리 등)는 비디님 설정이 정해지면 넣는다.
    /// </summary>
    public sealed class HudPanel : MonoBehaviour
    {
        [SerializeField] Image recDot;
        [SerializeField] TMP_Text episodeText;

        Episode shown;
        string shownLocation;
        static string location;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => location = null;

        /// <summary>
        /// 탐색 중인 장소를 에피소드 줄에 붙인다 ("[예시] 탐색 확인 // 폐허 입구"). null이면 원래대로 ("EXPLORETEST // [예시] 탐색 확인").
        /// </summary>
        public static void SetLocation(string name) => location = name;

        void Update()
        {
            // 1.6초 주기로 깜빡인다
            if (recDot != null)
            {
                float k = Mathf.Repeat(Time.unscaledTime, 1.6f) / 1.6f;
                float a = k < 0.5f ? Mathf.Lerp(1f, 0.15f, k * 2f) : Mathf.Lerp(0.15f, 1f, (k - 0.5f) * 2f);
                recDot.color = recDot.color.WithAlpha(a);
            }

            var ep = EpisodeFlow.Current;
            if ((ep != shown || location != shownLocation) && episodeText != null)
            {
                shown = ep;
                shownLocation = location;
                string slash = $"<color={UITheme.ToHex(UITheme.Amber)}>//</color>";
                if (ep == null) episodeText.text = location ?? "";
                else if (location != null) episodeText.text = $"{ep.DisplayName} {slash} {location}";
                else episodeText.text = $"{ep.Id.ToUpperInvariant()} {slash} {ep.DisplayName}";
            }
        }
    }
}
