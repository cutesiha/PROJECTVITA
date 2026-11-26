using ProjectVita.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 위쪽 행동 순서 줄의 칩 하나 (무드 시안): › [기울어진 판 이름].
    /// 아군은 어두운 판 + 라벤더 글자, 적은 흰 테두리(뒤집힌 색). 지금 행동하는 칩은 커지고 꽉 찬 판 + 그림자 (아군 진한 보라, 적 흰색).
    /// </summary>
    public sealed class BattleOrderChip : MonoBehaviour
    {
        [SerializeField] Image fill;
        [SerializeField] Outline line;
        [SerializeField] Shadow shadow;
        [SerializeField] RectTransform body;
        [SerializeField] TMP_Text nameText;
        [SerializeField] GameObject arrow;

        public void Set(string name, bool ally, bool now, bool first)
        {
            nameText.text = name;
            if (ally)
            {
                fill.color = UITheme.Purple.WithAlpha(now ? 1f : 0f);
                if (line != null) line.effectColor = now ? UITheme.Violet : UITheme.VioletLine;
                if (shadow != null) shadow.effectColor = now ? UITheme.Violet : Color.clear;
                nameText.color = now ? UITheme.White : UITheme.BoneDim;
            }
            else
            {
                fill.color = UITheme.Paper.WithAlpha(now ? 1f : 0f);
                if (line != null) line.effectColor = now ? UITheme.White : UITheme.White.WithAlpha(0.3f);
                if (shadow != null) shadow.effectColor = now ? UITheme.Ink : Color.clear;
                nameText.color = now ? UITheme.PaperInk : UITheme.EnemyName;
            }
            if (body != null) body.localScale = Vector3.one * (now ? 1.1f : 1f);
            if (arrow != null) arrow.SetActive(!first);
        }
    }
}
