using System.Collections.Generic;
using System.Linq;
using ProjectVita.UI;
using TMPro;
using UnityEngine;

namespace ProjectVita.Battle
{
    /// <summary>
    /// 왼쪽의 적 분석 창 (무드 시안의 평소 겹 HUD): TARGET ANALYSIS / 이름 / TYPE, WEAK, RESIST, HP.
    /// 카드에 마우스를 올리면 그 유닛으로 바뀐다. 상성은 Battle_TypeChart.csv에서 계산한다 (배율 &gt; 1 약점, &lt; 1 내성).
    /// </summary>
    public sealed class BattleScanPanel : MonoBehaviour
    {
        [SerializeField] TMP_Text headText;
        [SerializeField] TMP_Text nameText;
        [SerializeField] TMP_Text typeText;
        [SerializeField] TMP_Text weakText;
        [SerializeField] TMP_Text resistText;
        [SerializeField] TMP_Text hpText;

        Unit shown;

        public void Show(Unit u, BattleDatabase db)
        {
            if (u == null || db == null) return;
            shown = u;
            if (headText != null) headText.text = u.Side == Side.Ally ? "아군 정보" : "적 정보";
            nameText.text = u.Name;
            string type = u.Def.type;
            typeText.text = string.IsNullOrEmpty(type) ? "—" : type.ToUpperInvariant();
            var attackTypes = db.typeChart.Select(r => r.attackType).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList();
            var weak = new List<string>();
            var resist = new List<string>();
            if (!string.IsNullOrEmpty(type))
            {
                foreach (var a in attackTypes)
                {
                    float m = db.TypeMultiplier(a, type);
                    if (m > 1.01f) weak.Add(a.ToUpperInvariant());
                    else if (m < 0.99f) resist.Add(a.ToUpperInvariant());
                }
            }
            weakText.text = weak.Count > 0 ? string.Join(" ", weak) : "—";
            resistText.text = resist.Count > 0 ? string.Join(" ", resist) : "—";
            Refresh();
        }

        public void Refresh()
        {
            if (shown != null && hpText != null) hpText.text = $"{Mathf.Max(0, shown.Hp)} / {shown.MaxHp}";
        }
    }
}
