using UnityEngine;

namespace ProjectVita.UI
{
    /// <summary>
    /// UI 색 (2026-11-26 "격리 기록물" 방향으로 교체. 레퍼런스: SCP 문서, Angel Engine, Fear &amp; Hunger, 로보토미, 림버스).
    /// 바탕은 그을린 검정과 낡은 종이색(뼈색)이고, 보라는 강조에만 쓴다: 고른 항목, 마우스를 올린 곳, 켜진 것, 다음 표시.
    /// 붉은 녹색(Alert)은 경고와 피해에만.
    /// 판은 얇은 선 대신 거친 가장자리 그림(Art/GrimUI)으로 만들고, 화면 전체에 노이즈와 비네팅이 걸린다(Art/Shaders/GrimScreen).
    ///
    /// UI는 선형 색공간에서 섞인다. 어두운 반투명 판은 훨씬 비쳐 보이니 판은 알파 1로 쓴다.
    /// 아래쪽의 옛 이름(Deep, Lav, Cyan, Amber 등)은 예전 코드가 그대로 돌게 새 색을 가리키는 별칭이다.
    /// </summary>
    public static class UITheme
    {
        // ---- 새 이름
        /// <summary>그을린 검정: 대사창, 어두운 판</summary>
        public static readonly Color Soot = Hex("#0C0B0A");
        /// <summary>뼈색: 어두운 판 위의 글자</summary>
        public static readonly Color Bone = Hex("#D9D2C0");
        public static readonly Color BoneDim = Hex("#8F8877");
        /// <summary>낡은 종이: 설정, 확인창 같은 문서 판</summary>
        public static readonly Color Paper = Hex("#C4BBA4");
        /// <summary>종이 위의 먹색 글자</summary>
        public static readonly Color PaperInk = Hex("#15120E");
        public static readonly Color PaperInkDim = Hex("#3F392E");
        /// <summary>강조 보라. 여기에만 보라를 쓴다</summary>
        public static readonly Color Purple = Hex("#7A3FF2");
        public static readonly Color PurpleDark = Hex("#3B1A80");
        /// <summary>붉은 녹색: 경고, 피해</summary>
        public static readonly Color Rust = Hex("#A3221A");
        /// <summary>적 이름 (어두운 판 위). 아군과 구분되게 붉은 기가 돈다</summary>
        public static readonly Color EnemyName = Hex("#C98A7E");

        // ---- 바탕
        public static readonly Color Ink = Hex("#070605");
        public static readonly Color Bg = Hex("#0B0A09");
        public static readonly Color Bg2 = Hex("#151311");
        public static readonly Color Panel = new Color32(13, 12, 11, 255);
        public static readonly Color Panel2 = new Color32(22, 20, 18, 255);
        public static readonly Color PanelHover = new Color32(44, 22, 84, 255);
        public static readonly Color SlotFill = new Color32(18, 16, 14, 252);
        public static readonly Color SlotHover = new Color32(40, 22, 76, 252);
        public static readonly Color Overlay = new Color32(4, 3, 3, 232);

        // ---- 옛 보라 이름 (강조에 쓰이던 것은 보라 그대로, 선과 라벨은 뼈색으로)
        public static readonly Color Deep = PurpleDark;
        public static readonly Color Deep2 = Hex("#1D0E40");
        public static readonly Color Violet = Purple;
        public static readonly Color VioletLine = new Color32(217, 210, 192, 60);
        public static readonly Color VioletDim = new Color32(217, 210, 192, 20);
        public static readonly Color Lav = Hex("#A8A08C");
        public static readonly Color Blue = Hex("#6F8FA8");
        public static readonly Color White = Hex("#E8E2D2");
        public static readonly Color Alert = Rust;

        // ---- 글자
        public static readonly Color Text = Bone;
        public static readonly Color TextDim = BoneDim;
        public static readonly Color TextBright = White;
        public static readonly Color TextFaint = Hex("#4C483F");
        public static readonly Color Narration = Hex("#A8A08C");

        // ---- 부품
        public static readonly Color ToggleOff = Hex("#1A1815");
        public static readonly Color Rail = Hex("#2A2622");

        // ---- 옛 이름 (별칭)
        public static readonly Color Line = VioletLine;
        public static readonly Color LineDim = new Color32(217, 210, 192, 30);
        public static readonly Color Periwinkle = Violet;
        public static readonly Color PeriwinkleBright = Lav;
        public static readonly Color Cyan = Lav;
        public static readonly Color CyanDim = VioletDim;
        public static readonly Color CyanLine = new Color32(217, 210, 192, 90);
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
