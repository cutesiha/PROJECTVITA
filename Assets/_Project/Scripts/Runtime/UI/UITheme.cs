using UnityEngine;

namespace ProjectVita.UI
{
    /// <summary>
    /// UI 색. 무드 시안(Docs/Dev/UI_Mood/vita_mood.html)의 "보라 1 울트라바이올렛" 팔레트 (2026-11-22 확정).
    /// 진한 보라 = 판과 커서, 푸른 보라 = 선과 강조와 그림자, 파랑 = 아군 정보, 흰색 = 적과 큰 글자, Alert = 피해 숫자와 피격에만.
    /// 규칙: 평소(HUD, 대사창, HP)는 얇은 선과 작은 라벨로 조용하게, 결정과 클라이맥스(커서, 선택지, 컷인, 배너)만 굵은 판으로.
    ///
    /// UI는 선형 색공간에서 섞인다. 어두운 반투명 판은 브라우저보다 훨씬 비쳐 보이고, 밝은 반투명 선은 더 밝게 보인다.
    /// 그래서 판은 시안보다 불투명하게(알파 0.98 이상), 선은 시안 알파의 절반쯤으로 잡았다.
    /// 아래쪽의 옛 이름(Cyan, Amber, Periwinkle 등)은 예전 코드가 그대로 돌게 새 색을 가리키는 별칭이다.
    /// </summary>
    public static class UITheme
    {
        // ---- 바탕
        public static readonly Color Ink = Hex("#05030A");
        public static readonly Color Bg = Hex("#0B0716");
        public static readonly Color Bg2 = Hex("#160D2A");
        public static readonly Color Panel = new Color32(13, 9, 26, 251);
        /// <summary>창 바탕. 완전히 불투명하게 (선형 색공간에서는 알파 0.99도 뒤의 글자가 비친다)</summary>
        public static readonly Color Panel2 = new Color32(24, 16, 46, 255);
        public static readonly Color PanelHover = new Color32(40, 20, 92, 252);
        public static readonly Color SlotFill = new Color32(16, 11, 32, 242);
        public static readonly Color SlotHover = new Color32(36, 20, 80, 248);
        public static readonly Color Overlay = new Color32(5, 3, 10, 228);

        // ---- 보라
        /// <summary>진한 보라: 굵은 판, 커서, 이름표</summary>
        public static readonly Color Deep = Hex("#3A1680");
        public static readonly Color Deep2 = Hex("#1F0E47");
        /// <summary>푸른 보라: 강조, 선택, 판 그림자</summary>
        public static readonly Color Violet = Hex("#7B5CFF");
        /// <summary>푸른 보라 테두리 (시안의 violet-a 0.5를 선형 색공간에 맞게 줄임)</summary>
        public static readonly Color VioletLine = new Color32(123, 92, 255, 78);
        /// <summary>아주 옅은 선, 격자 (violet-b)</summary>
        public static readonly Color VioletDim = new Color32(123, 92, 255, 26);
        /// <summary>밝은 라벤더: 작은 라벨, 칩</summary>
        public static readonly Color Lav = Hex("#CBBFFF");
        /// <summary>파랑: 아군 HP, 시스템 정보, 정체불명 화자</summary>
        public static readonly Color Blue = Hex("#3FA7FF");
        public static readonly Color White = Hex("#F5F2FF");
        /// <summary>분홍빨강: 피해 숫자, 피격, REC 점에만</summary>
        public static readonly Color Alert = Hex("#FF4D7E");

        // ---- 글자
        public static readonly Color Text = Hex("#DCD6F2");
        public static readonly Color TextDim = Hex("#8C84AA");
        public static readonly Color TextBright = White;
        public static readonly Color TextFaint = Hex("#4D4668");
        public static readonly Color Narration = Hex("#A89FCB");

        // ---- 부품
        public static readonly Color ToggleOff = Hex("#1A1230");
        public static readonly Color Rail = Hex("#261A44");

        // ---- 옛 이름 (별칭)
        public static readonly Color Line = VioletLine;
        public static readonly Color LineDim = new Color32(123, 92, 255, 36);
        public static readonly Color Periwinkle = Violet;
        public static readonly Color PeriwinkleBright = Lav;
        public static readonly Color Cyan = Lav;
        public static readonly Color CyanDim = VioletDim;
        public static readonly Color CyanLine = new Color32(123, 92, 255, 110);
        public static readonly Color Amber = Lav;
        public static readonly Color Danger = Alert;

        public static Color WithAlpha(this Color c, float a) => new Color(c.r, c.g, c.b, a);

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}
