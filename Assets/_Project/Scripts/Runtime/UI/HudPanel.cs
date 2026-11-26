using ProjectVita.Story;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.UI
{
    /// <summary>
    /// 왼쪽 위 HUD (무드 시안의 평소 겹): 깜빡이는 ● REC, 에피소드 줄("EP.00 // 프롤로그"), 작은 LOC 줄("LOC ████ — RUINS_NIGHT").
    /// 에피소드 번호는 Episodes.csv의 행 순서(0부터). LOC 줄은 탐색 중이면 장소, 아니면 지금 배경 이름.
    /// 세계관 수치(신호, 배터리 등)는 비디님 설정이 정해지면 넣는다.
    /// </summary>
    public sealed class HudPanel : MonoBehaviour
    {
        [SerializeField] Image recDot;
        [SerializeField] TMP_Text episodeText;
        [SerializeField] TMP_Text metaText;

        Episode shown;
        string shownLocation, shownMeta;
        static string location;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => location = null;

        /// <summary>탐색 중인 장소를 에피소드 줄에 붙인다 ("EP.03 // [예시] 탐색 확인 // 폐허 입구"). null이면 원래대로.</summary>
        public static void SetLocation(string name) => location = name;

        void Update()
        {
            // 1.4초 주기로 깜빡인다
            if (recDot != null)
            {
                float k = Mathf.Repeat(Time.unscaledTime, 1.4f) / 1.4f;
                recDot.color = recDot.color.WithAlpha(k < 0.55f ? 1f : 0.15f);
            }

            var ep = EpisodeFlow.Current;
            if ((ep != shown || location != shownLocation) && episodeText != null)
            {
                shown = ep;
                shownLocation = location;
                string slash = $"<color={UITheme.ToHex(UITheme.Violet)}>  //  </color>";
                int index = ep != null && EpisodeFlow.Table != null ? EpisodeFlow.Table.Episodes.IndexOf(ep) : -1;
                string head = ep == null ? "" : $"EP.{Mathf.Max(0, index):00}{slash}{ep.DisplayName}";
                episodeText.text = location != null ? (head.Length > 0 ? $"{head}{slash}{location}" : location) : head;
            }

            if (metaText != null)
            {
                string where = location;
                if (string.IsNullOrEmpty(where))
                {
                    var stage = StoryStage.Current;
                    where = stage != null && !string.IsNullOrEmpty(stage.BackgroundName) ? stage.BackgroundName.ToUpperInvariant() : "NO SIGNAL";
                }
                if (where != shownMeta)
                {
                    shownMeta = where;
                    metaText.text = $"LOC {UIFx.Redacted(4, metaText.color)}  —  {where}";
                }
            }
        }
    }
}
