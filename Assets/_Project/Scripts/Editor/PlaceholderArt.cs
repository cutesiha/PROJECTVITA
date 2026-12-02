using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// 임시 그림과 임시 소리(WAV)를 만든다. 그림은 UI 무드 시안의 팔레트(울트라바이올렛)에 맞춘 실루엣과 도시 윤곽 + 작은 이름표다.
    /// **이미 있는 파일은 건너뛴다.** 최종 아트나 소리를 같은 파일 이름으로 덮어쓰면 그것이 그대로 쓰인다.
    /// "임시 그림 다시 그리기"는 이 도구가 그린 그림(왼쪽 아래 1픽셀 표식)만 다시 그린다. 최종 아트는 건드리지 않는다.
    /// 만들 목록은 아래 표에 있다. 새 임시 리소스가 필요하면 표에 한 줄 추가하고 메뉴를 다시 실행한다.
    /// </summary>
    public static class PlaceholderArt
    {
        const string MenuRoot = "Tools/Project Vita/";

        /// <summary>임시 그림 표식: 왼쪽 아래 첫 픽셀의 RGB ("VIT")</summary>
        static readonly Color32 Marker = new Color32(86, 73, 84, 255);

        // ------------------------------------------------------------ 만들 목록

        // 배경 이름, 빛 색(하늘 아래쪽과 창문), 도시 모양 씨앗
        static readonly (string name, string glow, int seed)[] Backgrounds =
        {
            ("ruins_night", "#7B5CFF", 7),
            ("corridor", "#5D6CFF", 19),
            ("lab", "#3FA7FF", 31),
            // 프롤로그 (문무님 각본 초안 11-28): 폐허 코드 도시 A, 'Yodaka 마트' 근처
            ("city_a_mart", "#B9A98A", 53),
        };

        static readonly (string name, string glow, int seed)[] CGs =
        {
            ("flashback_01", "#A374FF", 43),
            // 프롤로그: 크리처가 가까이 오는 일러스트 / 티아나, 가브리엘, 이반이 같이 있는 일러스트
            ("prologue_creature", "#B0463A", 61),
            ("prologue_finale", "#B9A98A", 67),
        };

        // 대사에서 쓰는 표정 (각본의 '평시, 놀람, 시큰둥, 화남'). 두부님 그림도 같은 파일 이름으로 덮어쓴다.
        static readonly string[] CastExpressions = { "default", "surprised", "annoyed", "angry" };

        // id, Yarn 화자 이름(라벨용), 몸 색, 테두리 빛 색, 표정들
        static readonly (string id, string label, string body, string rim, string[] expressions)[] Characters =
        {
            ("Protagonist", "주인공", "#2A1260", "#7B5CFF", new[] { "default", "surprised", "smile" }),
            ("Stranger", "???", "#0F1733", "#3FA7FF", new[] { "default" }),
            // 플레이어블 (테두리 = Characters.csv 이름표 색). 전투 그림도 그림이 없으면 이 기본 표정을 쓴다.
            ("Tiana", "티아나", "#2A2620", "#B9A98A", CastExpressions),
            ("Gabriel", "가브리엘", "#2A2018", "#C28A55", CastExpressions),
            ("Ivan", "이반", "#1E2228", "#8E9AA8", CastExpressions),
            ("Vivian", "비비안", "#2A2414", "#D8B25A", CastExpressions),
            ("Hosea", "호제아", "#24231F", "#E0DCCF", CastExpressions),
            ("Benjamin", "벤자민", "#281F18", "#B08D6A", CastExpressions),
            ("Suzie", "수지", "#24202A", "#B7A3C9", CastExpressions),
            ("Marika", "마리카", "#2A2018", "#C99A6E", CastExpressions),
        };

        // 전투 더미 유닛 (Art/Battle/{id}.png). 세계관 고유명사를 쓰지 않는다. 적은 선 그림 모양(0 육각, 1 마름모, 2 삼각).
        static readonly (string id, string label, string body, string rim, int shape)[] BattleUnits =
        {
            ("Ally_A", "아군 A", "#2A1260", "#7B5CFF", 0),
            ("Ally_B", "아군 B", "#10224A", "#3FA7FF", 0),
            ("Ally_C", "아군 C", "#2B1048", "#A374FF", 0),
            ("Enemy_Construct_1", "인조 생물 1", "#CBBFFF", "#F5F2FF", 0),
            ("Enemy_Construct_2", "인조 생물 2", "#CBBFFF", "#FF4D7E", 1),
            ("Enemy_Construct_3", "인조 생물 3", "#CBBFFF", "#3FA7FF", 2),
        };

        // ------------------------------------------------------------ 메뉴

        [MenuItem(MenuRoot + "임시 그림과 소리 만들기", priority = 13)]
        public static void Generate() => Run(redraw: false, overwriteUnmarked: false);

        /// <summary>이 도구가 그린 임시 그림(표식이 있는 것)만 지금 모양으로 다시 그린다. overwriteUnmarked면 표식 없는 그림도 (옛 임시 그림을 바꿀 때만).</summary>
        [MenuItem(MenuRoot + "임시 그림 다시 그리기 (최종 아트는 건드리지 않음)", priority = 14)]
        public static void RedrawFromMenu() => Run(redraw: true, overwriteUnmarked: false);

        public static void Run(bool redraw, bool overwriteUnmarked)
        {
            int made = 0, skipped = 0;
            var font = TMP_Settings.defaultFontAsset;
            if (font == null)
            {
                Debug.LogError("[Placeholder] TMP 기본 폰트가 없다. 1단계 기본 세팅을 먼저 실행한다.");
                return;
            }
            drawRedraw = redraw;
            drawOverwriteUnmarked = overwriteUnmarked;

            foreach (var (name, glow, seed) in Backgrounds)
                Make($"{AssetCatalogBuilder.BackgroundsDir}/{name}.png", ref made, ref skipped,
                    () => MakeBackground(font, 1920, 1080, Hex(glow), seed, "BG", name, cg: false));

            foreach (var (name, glow, seed) in CGs)
                Make($"{AssetCatalogBuilder.CGDir}/{name}.png", ref made, ref skipped,
                    () => MakeBackground(font, 1920, 1080, Hex(glow), seed, "CG", name, cg: true));

            foreach (var (id, label, body, rim, expressions) in Characters)
            {
                for (int i = 0; i < expressions.Length; i++)
                {
                    string expr = expressions[i];
                    Make($"{AssetCatalogBuilder.CharactersDir}/{id}/{id}_{expr}.png", ref made, ref skipped,
                        () => MakeStanding(font, Hex(body), Hex(rim), label, expr));
                }
            }

            foreach (var (id, label, body, rim, shape) in BattleUnits)
                Make($"{AssetCatalogBuilder.BattleArtDir}/{id}.png", ref made, ref skipped,
                    () => id.StartsWith("Enemy") ? MakeConstruct(font, Hex(body), Hex(rim), shape, label) : MakeBust(font, Hex(body), Hex(rim), label));

            // 소리는 실제 파일로 바꿨다 (Audio/BGM, Audio/SFX. 출처는 Docs/소리_출처.md, 합성 효과음은 SoundForge).

            AssetDatabase.Refresh();
            // 이름표 글자를 찍느라 Dynamic 폰트에 글자가 늘었다. 커밋 노이즈를 줄이려고 비운다.
            ProjectSetup.ClearDynamicFonts();
            AssetCatalogBuilder.Rebuild(log: true);
            Debug.Log($"[Placeholder] 임시 리소스 {made}개 생성, {skipped}개는 이미 있어서 건너뜀.");
        }

        static bool drawRedraw, drawOverwriteUnmarked;

        static void Make(string path, ref int made, ref int skipped, Func<Texture2D> draw)
        {
            if (File.Exists(path) && !(drawRedraw && (drawOverwriteUnmarked || HasMarker(path))))
            {
                skipped++;
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tex = draw();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            made++;
        }

        /// <summary>이 도구가 그린 그림인지 (왼쪽 아래 첫 픽셀 표식).</summary>
        static bool HasMarker(string path)
        {
            var tex = new Texture2D(2, 2);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) return false;
                Color32 c = tex.GetPixel(0, 0);
                return c.r == Marker.r && c.g == Marker.g && c.b == Marker.b;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // ------------------------------------------------------------ 그림 (무드 시안 팔레트)

        static readonly Color Ink = Hex("#05030A"), Bg = Hex("#0B0716"), Bg2 = Hex("#160D2A"), Deep2 = Hex("#1F0E47"),
            Lav = Hex("#CBBFFF");

        /// <summary>
        /// 배경 자리: 위가 검고 아래로 보라가 번지는 하늘 + 지평선 빛 + 먼 도시와 가까운 도시 윤곽(창 불빛) + 원근 바닥 격자.
        /// 이름(seed)마다 도시 모양이 다르고 빛 색이 다르다. 이름표는 왼쪽 아래에 작게.
        /// </summary>
        static Texture2D MakeBackground(TMP_FontAsset font, int w, int h, Color glow, int seed, string kind, string name, bool cg)
        {
            var c = new Canvas2D(w, h);
            float horizon = h * 0.64f;
            c.VerticalGradient(new[] { (0f, Ink), (0.45f, Bg2), (0.64f, Color.Lerp(Deep2, glow, 0.18f)), (1f, Bg) });
            c.Glow(w * 0.58f, horizon - 30f, w * 0.55f, h * 0.22f, glow, 0.30f);
            var rnd = new System.Random(seed);
            Skyline(c, rnd, horizon, 130f, 330f, Color.Lerp(Deep2, glow, 0.12f), glow, 0.18f, 3);
            Skyline(c, rnd, horizon + 6f, 60f, 300f, Ink, glow, 0.45f, 7);
            // 바닥: 지평선 아래로 원근 격자
            c.Rect(0, horizon, w, h - horizon, Color.Lerp(Bg, Ink, 0.4f), 1f);
            var line = glow;
            float vx = w * 0.58f;
            for (int i = -14; i <= 14; i++)
            {
                float bx = vx + i * 230f;
                c.Line(new Vector2(vx + i * 26f, horizon), new Vector2(bx, h), 1.4f, line, 0.12f);
            }
            for (int i = 1; i <= 9; i++)
            {
                float t = i / 9f;
                float y = horizon + (h - horizon) * t * t;
                c.Line(new Vector2(0, y), new Vector2(w, y), 1.4f, line, 0.06f + 0.08f * t);
            }
            if (cg)
            {
                // CG 자리: 기울어진 진한 판
                c.Polygon(new[] { new Vector2(w * 0.52f, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(w * 0.30f, h) }, Deep2, 0.85f);
                c.Polygon(new[] { new Vector2(w * 0.52f - 22, 0), new Vector2(w * 0.52f, 0), new Vector2(w * 0.30f, h), new Vector2(w * 0.30f - 22, h) }, glow, 0.9f);
            }
            var px = c.ToPixels();
            // 오른쪽 아래 구석 (왼쪽 아래는 탐색 조작 안내, 가운데 아래는 대사창 자리)
            DrawLabel(px, w, h, font, $"{kind}  {name}", 22f, new Vector2(w - 40f, 14f), alignRight: true);
            return Finish(px, w, h);
        }

        /// <summary>도시 윤곽: 높이가 들쭉날쭉한 건물 + 가끔 안테나 + 창 불빛.</summary>
        static void Skyline(Canvas2D c, System.Random rnd, float baseY, float minH, float maxH, Color color, Color window, float windowAlpha, int windows)
        {
            float x = -20f;
            while (x < c.W + 20f)
            {
                float bw = 50f + (float)rnd.NextDouble() * 150f;
                float bh = minH + (float)rnd.NextDouble() * (maxH - minH);
                c.Rect(x, baseY - bh, bw, bh + 2f, color, 1f);
                if (rnd.NextDouble() < 0.3) c.Rect(x + bw * 0.3f, baseY - bh - 30f - (float)rnd.NextDouble() * 40f, bw * 0.12f, 70f, color, 1f);
                for (int k = 0; k < windows; k++)
                    if (rnd.NextDouble() < 0.55)
                        c.Rect(x + 6f + (float)rnd.NextDouble() * (bw - 16f), baseY - bh + 12f + (float)rnd.NextDouble() * (bh - 40f), 6f, 3f, window, windowAlpha);
                x += bw + (rnd.NextDouble() < 0.25 ? (float)rnd.NextDouble() * 24f : 0f);
            }
        }

        /// <summary>
        /// 스탠딩 자리: 서 있는 사람 실루엣(왼쪽 테두리 빛) + 어깨 높이에 이름과 표정 칩.
        /// 대사창에 가려지지 않게 글자는 어깨 높이에 둔다 (예전 임시 그림과 같은 자리).
        /// </summary>
        static Texture2D MakeStanding(TMP_FontAsset font, Color body, Color rim, string label, string expression)
        {
            const int w = 600, h = 1200;
            var c = new Canvas2D(w, h, transparent: true);
            var shape = Standing(new Vector2(100, 40), 400f / 300f);
            c.Polygon(Offset(shape.body, new Vector2(-9, 0)), rim, 1f);
            c.Ellipse(shape.head + new Vector2(-9, 0), shape.headR, rim, 1f);
            c.Polygon(shape.body, body, 1f, Ink, 0.55f);
            c.Ellipse(shape.head, shape.headR, Color.Lerp(body, rim, 0.12f), 1f);
            // 표정 표시: 머리 위 작은 기호 (default 없음, surprised !, smile ^)
            if (expression == "surprised") c.Rect(shape.head.x + 70, shape.head.y - 110, 10, 44, rim, 1f).Rect(shape.head.x + 70, shape.head.y - 58, 10, 10, rim, 1f);
            if (expression == "smile")
            {
                c.Line(shape.head + new Vector2(55, -80), shape.head + new Vector2(72, -100), 7f, rim, 1f);
                c.Line(shape.head + new Vector2(72, -100), shape.head + new Vector2(89, -80), 7f, rim, 1f);
            }
            var px = c.ToPixels();
            DrawText(px, w, h, font, label, 56f, new Vector2(w / 2f, 690f), new Color(0.96f, 0.95f, 1f, 0.92f));
            DrawText(px, w, h, font, expression, 34f, new Vector2(w / 2f, 628f), Lav * new Color(1, 1, 1, 0.85f));
            return Finish(px, w, h);
        }

        /// <summary>아군 전투 그림 자리: 상반신 실루엣 + 테두리 빛 + 아래 이름.</summary>
        static Texture2D MakeBust(TMP_FontAsset font, Color body, Color rim, string label)
        {
            const int w = 500, h = 700;
            var c = new Canvas2D(w, h, transparent: true);
            var s = 500f / 400f;
            var head = new Vector2(250, 200 + 148 * s);
            var bust = Scale(BustBody, s, new Vector2(0, 200));
            c.Polygon(Offset(bust, new Vector2(-10, 0)), rim, 1f);
            c.Ellipse(head + new Vector2(-10, 0), new Vector2(86, 102) * s, rim, 1f);
            c.Polygon(bust, body, 1f, Ink, 0.5f);
            c.Ellipse(head, new Vector2(86, 102) * s, Color.Lerp(body, rim, 0.12f), 1f);
            var px = c.ToPixels();
            // 이름은 전투 카드가 보여 주니 그림에는 쓰지 않는다
            return Finish(px, w, h);
        }

        /// <summary>적 전투 그림 자리: 인조 생물 선 그림 (바깥 틀 + 안쪽 틀 + 고리 + 다리) + 빛나는 핵. shape = 0 육각, 1 마름모, 2 삼각.</summary>
        static Texture2D MakeConstruct(TMP_FontAsset font, Color line, Color core, int shape, string label)
        {
            const int w = 500, h = 700;
            var c = new Canvas2D(w, h, transparent: true);
            var center = new Vector2(250, 300);
            Vector2[] outer = Poly(center, 190f, shape), inner = Poly(center, 116f, shape);
            c.Polygon(outer, Deep2, 0.55f);
            c.Stroke(outer, 5f, line, 1f);
            c.Stroke(inner, 3.5f, line, 0.6f);
            c.Ring(center, 62f, 4f, line, 0.8f);
            for (int i = 0; i < outer.Length; i++)
            {
                var dir = (outer[i] - center).normalized;
                c.Line(outer[i], outer[i] + dir * 54f, 4f, line, 0.7f);
            }
            c.Line(center + new Vector2(-50, 175), center + new Vector2(-66, 300), 4f, line, 0.7f);
            c.Line(center + new Vector2(50, 175), center + new Vector2(66, 300), 4f, line, 0.7f);
            c.Glow(center.x, center.y, 70f, 70f, core, 0.5f);
            c.Ellipse(center, new Vector2(26, 26), core, 1f);
            var px = c.ToPixels();
            // 이름은 전투 카드가 보여 주니 그림에는 쓰지 않는다
            return Finish(px, w, h);
        }

        /// <summary>작은 이름표 (배경, CG). pos = 글자 아래쪽의 왼쪽 끝 (alignRight면 오른쪽 끝).</summary>
        static void DrawLabel(Color32[] px, int w, int h, TMP_FontAsset font, string text, float size, Vector2 pos, bool alignRight = false)
        {
            // DrawText는 가운데 정렬이라 글자 폭의 절반만큼 민다.
            font.TryAddCharacters(text, out _);
            float s = size / font.faceInfo.pointSize, width = 0f;
            foreach (char ch in text)
                if (font.characterLookupTable.TryGetValue(ch, out var c)) width += c.glyph.metrics.horizontalAdvance * s;
            float cx = alignRight ? pos.x - width / 2f : pos.x + width / 2f;
            DrawText(px, w, h, font, text, size, new Vector2(cx, pos.y), new Color(0.80f, 0.75f, 1f, 0.32f));
        }

        static Texture2D Finish(Color32[] px, int w, int h)
        {
            px[0] = new Color32(Marker.r, Marker.g, Marker.b, (byte)Mathf.Max(1, (int)px[0].a)); // 다시 그리기 표식
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // ---- 도형 (위에서 아래로 y가 커지는 좌표)

        static readonly Vector2[] BustBody =
        {
            new Vector2(170, 236), new Vector2(230, 236), new Vector2(238, 284), new Vector2(330, 298), new Vector2(370, 348),
            new Vector2(392, 400), new Vector2(8, 400), new Vector2(30, 348), new Vector2(70, 298), new Vector2(162, 284),
        };

        static readonly Vector2[] StandingBody =
        {
            new Vector2(128, 152), new Vector2(172, 152), new Vector2(176, 192), new Vector2(236, 204), new Vector2(258, 238),
            new Vector2(278, 470), new Vector2(268, 494), new Vector2(248, 496), new Vector2(230, 302), new Vector2(224, 302),
            new Vector2(230, 520), new Vector2(214, 890), new Vector2(168, 890), new Vector2(156, 560), new Vector2(144, 560),
            new Vector2(132, 890), new Vector2(86, 890), new Vector2(70, 520), new Vector2(76, 302), new Vector2(70, 302),
            new Vector2(52, 496), new Vector2(32, 494), new Vector2(22, 470), new Vector2(42, 238), new Vector2(64, 204),
            new Vector2(124, 192),
        };

        static (Vector2[] body, Vector2 head, Vector2 headR) Standing(Vector2 origin, float s) =>
            (Scale(StandingBody, s, origin), origin + new Vector2(150, 96) * s, new Vector2(56, 66) * s);

        static Vector2[] Scale(Vector2[] pts, float s, Vector2 origin)
        {
            var r = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) r[i] = origin + pts[i] * s;
            return r;
        }

        static Vector2[] Offset(Vector2[] pts, Vector2 d)
        {
            var r = new Vector2[pts.Length];
            for (int i = 0; i < pts.Length; i++) r[i] = pts[i] + d;
            return r;
        }

        static Vector2[] Poly(Vector2 center, float radius, int shape)
        {
            int n = shape == 1 ? 4 : shape == 2 ? 3 : 6;
            var r = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = (-90f + 360f / n * i) * Mathf.Deg2Rad;
                r[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            }
            return r;
        }

        /// <summary>
        /// 아주 작은 소프트웨어 그림판 (위가 0인 좌표, 부드러운 가장자리). 다 그린 뒤 ToPixels로 Texture2D 순서(아래가 0)로 바꾼다.
        /// </summary>
        sealed class Canvas2D
        {
            public readonly int W, H;
            readonly Color[] px;

            public Canvas2D(int w, int h, bool transparent = false)
            {
                W = w;
                H = h;
                px = new Color[w * h];
                if (!transparent) for (int i = 0; i < px.Length; i++) px[i] = Color.black;
            }

            void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= W || y >= H || a <= 0f) return;
                int i = y * W + x;
                var d = px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                px[i] = new Color((c.r * a + d.r * d.a * (1f - a)) / outA, (c.g * a + d.g * d.a * (1f - a)) / outA, (c.b * a + d.b * d.a * (1f - a)) / outA, outA);
            }

            public void VerticalGradient((float t, Color c)[] stops)
            {
                for (int y = 0; y < H; y++)
                {
                    float t = y / (float)(H - 1);
                    int k = 0;
                    while (k < stops.Length - 2 && t > stops[k + 1].t) k++;
                    var col = Color.Lerp(stops[k].c, stops[k + 1].c, Mathf.InverseLerp(stops[k].t, stops[k + 1].t, t));
                    col.a = 1f;
                    for (int x = 0; x < W; x++) px[y * W + x] = col;
                }
            }

            public void Glow(float cx, float cy, float rx, float ry, Color c, float strength)
            {
                int x0 = Mathf.Max(0, (int)(cx - rx)), x1 = Mathf.Min(W, (int)(cx + rx)), y0 = Mathf.Max(0, (int)(cy - ry)), y1 = Mathf.Min(H, (int)(cy + ry));
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        float dx = (x - cx) / rx, dy = (y - cy) / ry;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        if (d < 1f) Blend(x, y, c, strength * Mathf.SmoothStep(0f, 1f, 1f - d));
                    }
            }

            public Canvas2D Rect(float x, float y, float w, float h, Color c, float a)
            {
                for (int py = Mathf.Max(0, Mathf.FloorToInt(y)); py < Mathf.Min(H, Mathf.CeilToInt(y + h)); py++)
                    for (int pxX = Mathf.Max(0, Mathf.FloorToInt(x)); pxX < Mathf.Min(W, Mathf.CeilToInt(x + w)); pxX++)
                    {
                        float cov = Mathf.Clamp01(Mathf.Min(pxX + 1 - x, x + w - pxX)) * Mathf.Clamp01(Mathf.Min(py + 1 - y, y + h - py));
                        Blend(pxX, py, c, a * cov);
                    }
                return this;
            }

            /// <summary>다각형 채우기 (짝홀 규칙, 픽셀마다 4줄 표본). bottom이 있으면 아래로 갈수록 그 색으로.</summary>
            public void Polygon(Vector2[] pts, Color c, float a, Color? bottom = null, float bottomMix = 0f)
            {
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var p in pts)
                {
                    minY = Mathf.Min(minY, p.y);
                    maxY = Mathf.Max(maxY, p.y);
                }
                var xs = new List<float>();
                var cover = new float[W];
                for (int py = Mathf.Max(0, Mathf.FloorToInt(minY)); py < Mathf.Min(H, Mathf.CeilToInt(maxY)); py++)
                {
                    Array.Clear(cover, 0, W);
                    for (int sub = 0; sub < 4; sub++)
                    {
                        float sy = py + (sub + 0.5f) / 4f;
                        xs.Clear();
                        for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                        {
                            var p0 = pts[j];
                            var p1 = pts[i];
                            if ((p0.y > sy) != (p1.y > sy)) xs.Add(p0.x + (sy - p0.y) / (p1.y - p0.y) * (p1.x - p0.x));
                        }
                        xs.Sort();
                        for (int k = 0; k + 1 < xs.Count; k += 2)
                        {
                            float xa = Mathf.Max(0, xs[k]), xb = Mathf.Min(W, xs[k + 1]);
                            for (int x = Mathf.FloorToInt(xa); x < Mathf.CeilToInt(xb) && x < W; x++)
                                cover[x] += Mathf.Clamp01(Mathf.Min(x + 1, xb) - Mathf.Max(x, xa)) * 0.25f;
                        }
                    }
                    var col = bottom.HasValue ? Color.Lerp(c, bottom.Value, bottomMix * Mathf.InverseLerp(minY, maxY, py)) : c;
                    for (int x = 0; x < W; x++)
                        if (cover[x] > 0f) Blend(x, py, col, a * Mathf.Clamp01(cover[x]));
                }
            }

            public void Ellipse(Vector2 center, Vector2 radius, Color c, float a)
            {
                for (int y = Mathf.Max(0, (int)(center.y - radius.y - 1)); y < Mathf.Min(H, (int)(center.y + radius.y + 2)); y++)
                    for (int x = Mathf.Max(0, (int)(center.x - radius.x - 1)); x < Mathf.Min(W, (int)(center.x + radius.x + 2)); x++)
                    {
                        var d = new Vector2((x + 0.5f - center.x) / radius.x, (y + 0.5f - center.y) / radius.y);
                        float k = (1f - d.magnitude) * Mathf.Min(radius.x, radius.y);
                        if (k > -1f) Blend(x, y, c, a * Mathf.Clamp01(k + 0.5f));
                    }
            }

            public void Line(Vector2 p0, Vector2 p1, float width, Color c, float a)
            {
                float half = width * 0.5f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.x, p1.x) - half - 1)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(p0.x, p1.x) + half + 1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.y, p1.y) - half - 1)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(p0.y, p1.y) + half + 1));
                var ab = p1 - p0;
                float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - p0, ab) / len2);
                        float d = Vector2.Distance(p, p0 + ab * t);
                        Blend(x, y, c, a * Mathf.Clamp01(half + 0.5f - d));
                    }
            }

            public void Stroke(Vector2[] pts, float width, Color c, float a)
            {
                for (int i = 0; i < pts.Length; i++) Line(pts[i], pts[(i + 1) % pts.Length], width, c, a);
            }

            public void Ring(Vector2 center, float radius, float width, Color c, float a)
            {
                int steps = 72;
                for (int i = 0; i < steps; i++)
                {
                    float a0 = i * Mathf.PI * 2f / steps, a1 = (i + 1) * Mathf.PI * 2f / steps;
                    Line(center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius, width, c, a);
                }
            }

            /// <summary>Texture2D 순서(아래가 0)의 Color32로.</summary>
            public Color32[] ToPixels()
            {
                var r = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        r[(H - 1 - y) * W + x] = px[y * W + x];
                return r;
            }
        }

        /// <summary>
        /// TMP 폰트 아틀라스(SDF)에서 글자 모양을 읽어 픽셀에 직접 찍는다. 가운데 정렬, 여러 줄 지원.
        /// GPU 렌더링을 쓰지 않아서 렌더 파이프라인이나 색 공간의 영향을 받지 않는다.
        /// </summary>
        static void DrawText(Color32[] px, int w, int h, TMP_FontAsset font, string text, float sizePx, Vector2 center, Color color)
        {
            font.TryAddCharacters(text.Replace("\n", ""), out _);
            var face = font.faceInfo;
            float s = sizePx / face.pointSize;
            float k = Mathf.Clamp(0.25f / (font.atlasPadding * s), 0.02f, 0.25f); // 가장자리 부드럽게
            const float edge = 0.47f; // 0.5보다 조금 낮추면 살짝 굵어진다

            var atlasCache = new Dictionary<int, Color32[]>();
            string[] lines = text.Split('\n');
            float lineH = face.lineHeight * s;
            float top = center.y + lines.Length * lineH / 2f;

            for (int li = 0; li < lines.Length; li++)
            {
                string line = lines[li];
                float width = 0f;
                foreach (char ch in line)
                    if (font.characterLookupTable.TryGetValue(ch, out var c)) width += c.glyph.metrics.horizontalAdvance * s;

                float pen = center.x - width / 2f;
                float baseline = top - face.ascentLine * s - li * lineH;

                foreach (char ch in line)
                {
                    if (!font.characterLookupTable.TryGetValue(ch, out var character)) continue;
                    var g = character.glyph;
                    var m = g.metrics;
                    var r = g.glyphRect;
                    if (r.width > 0 && r.height > 0 && m.width > 0 && m.height > 0)
                    {
                        if (!atlasCache.TryGetValue(g.atlasIndex, out var atlas))
                        {
                            atlas = ReadAtlas(font.atlasTextures[g.atlasIndex]);
                            atlasCache[g.atlasIndex] = atlas;
                        }
                        int aw = font.atlasTextures[g.atlasIndex].width;
                        int ah = font.atlasTextures[g.atlasIndex].height;

                        float x0 = pen + m.horizontalBearingX * s;
                        float yTop = baseline + m.horizontalBearingY * s;
                        float gw = m.width * s, gh = m.height * s;
                        float yBottom = yTop - gh;

                        for (int py = Mathf.Max(0, Mathf.FloorToInt(yBottom)); py < Mathf.Min(h, Mathf.CeilToInt(yTop)); py++)
                        for (int pxX = Mathf.Max(0, Mathf.FloorToInt(x0)); pxX < Mathf.Min(w, Mathf.CeilToInt(x0 + gw)); pxX++)
                        {
                            float u = (pxX + 0.5f - x0) / gw;
                            float v = (py + 0.5f - yBottom) / gh;
                            if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                            float a = Sample(atlas, aw, ah, r.x + u * r.width, r.y + v * r.height);
                            float cover = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - k, edge + k, a)) * color.a;
                            if (cover <= 0f) continue;
                            int i = py * w + pxX;
                            Color dst = px[i];
                            var outC = Color.Lerp(dst, color, cover);
                            outC.a = Mathf.Max(dst.a, cover);
                            px[i] = outC;
                        }
                    }
                    pen += m.horizontalAdvance * s;
                }
            }
        }

        static float Sample(Color32[] atlas, int w, int h, float x, float y)
        {
            x -= 0.5f;
            y -= 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(x), 0, w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(y), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float fx = x - Mathf.Floor(x), fy = y - Mathf.Floor(y);
            float a00 = atlas[y0 * w + x0].a, a10 = atlas[y0 * w + x1].a, a01 = atlas[y1 * w + x0].a, a11 = atlas[y1 * w + x1].a;
            return Mathf.Lerp(Mathf.Lerp(a00, a10, fx), Mathf.Lerp(a01, a11, fx), fy) / 255f;
        }

        static Color32[] ReadAtlas(Texture2D tex)
        {
            if (tex.isReadable) return tex.GetPixels32();
            // 읽기 불가 텍스처면 GPU로 복사해서 읽는다.
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var result = copy.GetPixels32();
            UnityEngine.Object.DestroyImmediate(copy);
            return result;
        }

        // ------------------------------------------------------------ 소리 (16bit 모노 WAV)

        const int SampleRate = 22050;

        static void MakeWav(string path, ref int made, ref int skipped, Func<float[]> synth)
        {
            if (File.Exists(path))
            {
                skipped++;
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            WriteWav(path, synth());
            made++;
        }

        /// <summary>낮게 울리는 드론. 8초 정확히 반복되게 주파수를 맞췄다.</summary>
        static float[] Drone()
        {
            const float seconds = 8f;
            var data = new float[(int)(SampleRate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                float trem = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 0.25f * t);
                data[i] = trem * (0.30f * Mathf.Sin(2f * Mathf.PI * 55f * t)
                                + 0.18f * Mathf.Sin(2f * Mathf.PI * 82.5f * t)
                                + 0.06f * Mathf.Sin(2f * Mathf.PI * 110f * t));
            }
            return data;
        }

        /// <summary>심장 박동 같은 저음 펄스. 4초 반복.</summary>
        static float[] Pulse()
        {
            const float seconds = 4f, beat = 0.8f;
            var data = new float[(int)(SampleRate * seconds)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                float local = t % beat;
                float env = Mathf.Exp(-local * 9f) + 0.6f * Mathf.Exp(-Mathf.Max(0f, local - 0.18f) * 12f) * (local > 0.18f ? 1f : 0f);
                data[i] = 0.5f * env * Mathf.Sin(2f * Mathf.PI * 48f * t);
            }
            return data;
        }

        static float[] Footsteps(float volume)
        {
            var rnd = new System.Random(7);
            var data = new float[(int)(SampleRate * 0.7f)];
            foreach (float start in new[] { 0f, 0.36f })
            {
                int s0 = (int)(start * SampleRate);
                float lp = 0f;
                for (int i = 0; i < SampleRate * 0.12f && s0 + i < data.Length; i++)
                {
                    float env = Mathf.Exp(-i / (SampleRate * 0.025f));
                    lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), volume < 0.5f ? 0.15f : 0.35f);
                    data[s0 + i] += 0.8f * volume * env * lp;
                }
            }
            return data;
        }

        static float[] Impact()
        {
            var rnd = new System.Random(11);
            var data = new float[(int)(SampleRate * 0.6f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 8f);
                data[i] = env * (0.55f * Mathf.Sin(2f * Mathf.PI * (70f - 30f * t) * t) + 0.35f * (float)(rnd.NextDouble() * 2 - 1) * Mathf.Exp(-t * 25f));
            }
            return data;
        }

        static void WriteWav(string path, float[] samples)
        {
            using var fs = new FileStream(path, FileMode.Create);
            using var bw = new BinaryWriter(fs);
            int dataBytes = samples.Length * 2;
            bw.Write(new[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + dataBytes);
            bw.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new[] { 'd', 'a', 't', 'a' });
            bw.Write(dataBytes);
            foreach (var f in samples) bw.Write((short)(Mathf.Clamp(f, -1f, 1f) * 32000f));
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
