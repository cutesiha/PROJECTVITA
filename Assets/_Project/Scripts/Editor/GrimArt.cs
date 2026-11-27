using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// "격리 기록물" UI에 쓰는 임시 그림을 만든다 (Assets/_Project/Art/GrimUI/*.png). 얇은 선 대신 거친 가장자리, 종이 얼룩, 붓 자국.
    /// 전부 흰색(또는 회색 얼룩)으로 그려서 Image 색으로 칠한다. 이미 있는 파일은 건너뛴다 (두부님 그림으로 덮어쓰면 그대로 쓴다).
    /// 다시 그리려면 파일을 지우고 메뉴를 실행한다.
    /// </summary>
    sealed class GrimArt : AssetPostprocessor
    {
        public const string Dir = "Assets/_Project/Art/GrimUI";
        const string FontsDir = "Assets/_Project/Art/Fonts/gyun";
        public const string SerifAsset = FontsDir + "/GyunMyeongjo-Regular SDF.asset";
        public const string SerifBoldAsset = FontsDir + "/GyunMyeongjo-Bold SDF.asset";

        /// <summary>9-slice 테두리 (왼쪽, 아래, 오른쪽, 위)</summary>
        static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "grim_panel", new Vector4(64, 64, 64, 64) },
            { "grim_brush", new Vector4(120, 0, 150, 0) },
            { "grim_block", new Vector4(10, 10, 10, 10) },
        };

        static readonly HashSet<string> Repeat = new HashSet<string> { "grim_paper", "grim_scratch", "grim_torn" };

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir + "/", StringComparison.Ordinal)) return;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(settings);
            if (Borders.TryGetValue(name, out var b)) ti.spriteBorder = b;
            ti.wrapMode = Repeat.Contains(name) ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
        }

        public static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/{name}.png");
        public static Texture2D LoadTexture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{name}.png");
        public static TMP_FontAsset Serif => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SerifAsset);
        public static TMP_FontAsset SerifBold => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SerifBoldAsset);

        /// <summary>명조 폰트 에셋(균명조, Dynamic). 없는 글자는 에이투지체로 그린다.</summary>
        public static void EnsureFonts()
        {
            var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.FontAssetRegular);
            var fallbackBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ProjectSetup.FontAssetBold);
            foreach (var (otf, asset, fb) in new[]
            {
                (FontsDir + "/GyunMyeongjo-Regular.otf", SerifAsset, fallback),
                (FontsDir + "/GyunMyeongjo-Bold.otf", SerifBoldAsset, fallbackBold),
            })
            {
                var fa = ProjectSetup.GetOrCreateFontAsset(otf, asset);
                if (fa == null)
                {
                    Debug.LogError($"[GrimUI] 폰트를 못 만들었다: {otf}");
                    continue;
                }
                if (fb != null) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { fb };
                // <b> 태그는 굵은 명조로 그린다 (안 정해 두면 TMP가 가짜 굵기나 다른 폰트를 쓴다)
                var boldAsset = ProjectSetup.GetOrCreateFontAsset(FontsDir + "/GyunMyeongjo-Bold.otf", SerifBoldAsset);
                if (asset == SerifAsset && boldAsset != null)
                {
                    var weights = fa.fontWeightTable;
                    weights[7].regularTypeface = boldAsset;
                }
                EditorUtility.SetDirty(fa);
            }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------ 그리기 도구

        sealed class Canvas
        {
            public readonly int w, h;
            public readonly float[] v; // 밝기 (0~1)
            public readonly float[] a; // 알파

            public Canvas(int w, int h, float value = 1f, float alpha = 0f)
            {
                this.w = w;
                this.h = h;
                v = new float[w * h];
                a = new float[w * h];
                for (int i = 0; i < v.Length; i++)
                {
                    v[i] = value;
                    a[i] = alpha;
                }
            }

            /// <summary>y는 위에서 아래로.</summary>
            public void Each(Func<int, int, (float value, float alpha)> f)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var (value, alpha) = f(x, y);
                        v[y * w + x] = Mathf.Clamp01(value);
                        a[y * w + x] = Mathf.Clamp01(alpha);
                    }
            }

            public void Save(string path)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        byte g = (byte)Mathf.RoundToInt(v[y * w + x] * 255f);
                        px[(h - 1 - y) * w + x] = new Color32(g, g, g, (byte)Mathf.RoundToInt(a[y * w + x] * 255f));
                    }
                tex.SetPixels32(px);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                n = (n ^ (n >> 13)) * 1274126177u;
                n ^= n >> 16;
                return (n & 0xFFFFFF) / 16777215f;
            }
        }

        static int Wrap(int i, int period) => period > 0 ? ((i % period) + period) % period : i;

        /// <summary>값 노이즈. period가 있으면 그 격자 수마다 반복된다 (이어 붙여도 이음매가 없다).</summary>
        static float Noise(float x, float y, int seed, int px = 0, int py = 0)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Wrap(x0, px), Wrap(y0, py), seed), b = Hash(Wrap(x0 + 1, px), Wrap(y0, py), seed);
            float c = Hash(Wrap(x0, px), Wrap(y0 + 1, py), seed), d = Hash(Wrap(x0 + 1, px), Wrap(y0 + 1, py), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>여러 겹 노이즈 (0~1). cells = 한 변에 들어가는 첫 겹 격자 수. tile이면 그림 크기에 맞춰 반복.</summary>
        static float Fbm(float u, float v, int seed, float cellsX, float cellsY, int octaves, bool tile)
        {
            float sum = 0f, amp = 0.5f, total = 0f;
            for (int o = 0; o < octaves; o++)
            {
                int px = tile ? Mathf.RoundToInt(cellsX) : 0, py = tile ? Mathf.RoundToInt(cellsY) : 0;
                sum += Noise(u * cellsX, v * cellsY, seed + o * 31, px, py) * amp;
                total += amp;
                amp *= 0.5f;
                cellsX *= 2f;
                cellsY *= 2f;
            }
            return sum / total;
        }

        static float Smooth(float e0, float e1, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(e0, e1, x));

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        // ------------------------------------------------------------ 그림

        [MenuItem("Tools/Project Vita/새 UI/그림과 폰트 만들기", priority = 60)]
        public static void GenerateMenu()
        {
            int made = Generate();
            EnsureFonts();
            Debug.Log($"[GrimUI] 그림 {made}개를 만들었다 (이미 있는 파일은 건너뜀). 명조 폰트 에셋도 확인했다.");
        }

        public static int Generate()
        {
            Directory.CreateDirectory(Dir);
            int made = 0;
            void Make(string name, Func<Canvas> draw)
            {
                string path = $"{Dir}/{name}.png";
                if (File.Exists(path)) return;
                draw().Save(path);
                made++;
            }

            // 거친 가장자리 판 (9-slice, 가운데 128px가 반복된다). 가장자리가 뜯긴 종이나 마른 먹처럼 들쭉날쭉하다.
            Make("grim_panel", () =>
            {
                var c = new Canvas(256, 256);
                c.Each((x, y) =>
                {
                    float u = x / 128f, v = y / 128f;
                    float d = Mathf.Min(Mathf.Min(x, 255 - x), Mathf.Min(y, 255 - y));
                    float rough = Fbm(u, v, 11, 5, 5, 4, true);
                    float fine = Fbm(u, v, 57, 24, 24, 2, true);
                    float edge = 5f + rough * 20f + fine * 5f;
                    float alpha = Smooth(edge - 1.2f, edge + 1.2f, d);
                    // 가장자리 근처의 마른 구멍
                    float holes = Fbm(u, v, 91, 40, 40, 2, true);
                    if (d < edge + 9f && holes > 0.68f) alpha *= 0.15f;
                    float value = 0.90f + 0.10f * Fbm(u, v, 5, 4, 4, 3, true);
                    // 가장자리는 살짝 어둡게 (때가 탄 것처럼)
                    value *= Mathf.Lerp(0.82f, 1f, Smooth(edge, edge + 26f, d));
                    return (value, alpha);
                });
                return c;
            });

            // 붓 자국 (가로). 왼쪽 끝은 뭉툭하고 오른쪽 끝은 갈라지며 마른다. 가운데는 늘어나도 티가 안 나게 가로 결만 있다.
            Make("grim_brush", () =>
            {
                var c = new Canvas(512, 96);
                c.Each((x, y) =>
                {
                    float v = y / 95f;
                    float row = Fbm(0.37f, v, 3, 1, 26, 3, false);       // 결 (가로줄마다 다름)
                    float rowFine = Fbm(0.11f, v, 8, 1, 60, 2, false);
                    float top = 8f + 10f * Fbm(x / 512f, 0.2f, 21, 9, 1, 3, false);
                    float bottom = 8f + 12f * Fbm(x / 512f, 0.7f, 22, 8, 1, 3, false);
                    float body = Smooth(top - 1.5f, top + 2.5f, y) * Smooth(bottom - 1.5f, bottom + 2.5f, 95 - y);
                    float start = 6f + 34f * Fbm(0.5f, v, 31, 1, 18, 2, false);
                    float end = 512f - 10f - 130f * Mathf.Pow(Fbm(0.5f, v, 32, 1, 22, 3, false), 1.4f);
                    float ends = Smooth(start - 2f, start + 3f, x) * Smooth(end + 6f, end - 26f, x);
                    // 마른 결: 오른쪽으로 갈수록 빈 줄이 늘어난다
                    float dry = Mathf.Lerp(0.18f, 0.62f, Mathf.Pow(x / 512f, 2.2f));
                    float streak = rowFine * 0.6f + row * 0.4f > 1f - dry ? 0.25f : 1f;
                    float alpha = body * ends * streak;
                    float value = 0.86f + 0.14f * row;
                    return (value, alpha);
                });
                return c;
            });

            // 낡은 종이 (512px마다 반복). 얼룩, 결, 잡티.
            Make("grim_paper", () =>
            {
                var c = new Canvas(512, 512, 1f, 1f);
                c.Each((x, y) =>
                {
                    float u = x / 512f, v = y / 512f;
                    float blot = Fbm(u, v, 101, 3, 3, 5, true);
                    float mid = Fbm(u, v, 131, 14, 14, 3, true);
                    float fiber = Fbm(u, v, 151, 6, 160, 2, true);
                    float grain = Hash(x, y, 7);
                    float value = 0.80f + 0.16f * blot + 0.05f * mid + 0.035f * (fiber - 0.5f) + 0.05f * (grain - 0.5f);
                    // 드문 얼룩과 잡티
                    float stain = Fbm(u, v, 171, 5, 5, 4, true);
                    value -= Smooth(0.60f, 0.74f, stain) * 0.13f;
                    if (Hash(x / 2, y / 2, 201) > 0.9972f) value -= 0.28f;
                    return (value, 1f);
                });
                return c;
            });

            // 긁힘과 먼지 (어두운 판 위에 옅게 덮는다, 512px마다 반복)
            Make("grim_scratch", () =>
            {
                var c = new Canvas(512, 512, 1f, 0f);
                var rnd = new System.Random(77);
                var segs = new List<(Vector2 a, Vector2 b, float w, float s)>();
                for (int i = 0; i < 16; i++)
                {
                    var a = new Vector2((float)rnd.NextDouble() * 512f, (float)rnd.NextDouble() * 512f);
                    float ang = (float)(rnd.NextDouble() * Mathf.PI);
                    float len = 8f + (float)rnd.NextDouble() * 46f;
                    segs.Add((a, a + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len, 0.5f + (float)rnd.NextDouble() * 0.7f, 0.25f + (float)rnd.NextDouble() * 0.6f));
                }
                c.Each((x, y) =>
                {
                    float alpha = 0f;
                    foreach (var s in segs)
                    {
                        // 이음매 없이 반복되게 감싼 위치에서도 잰다
                        for (int ox = -512; ox <= 512; ox += 512)
                            for (int oy = -512; oy <= 512; oy += 512)
                            {
                                float d = SegDist(new Vector2(x + ox, y + oy), s.a, s.b);
                                alpha = Mathf.Max(alpha, Smooth(s.w + 0.8f, s.w - 0.3f, d) * s.s);
                            }
                    }
                    float dust = Fbm(x / 512f, y / 512f, 303, 90, 90, 2, true);
                    alpha = Mathf.Max(alpha, Smooth(0.74f, 0.86f, dust) * 0.5f);
                    float smudge = Fbm(x / 512f, y / 512f, 311, 4, 4, 4, true);
                    alpha = Mathf.Max(alpha, Smooth(0.55f, 0.8f, smudge) * 0.22f);
                    return (1f, alpha);
                });
                return c;
            });

            // 뜯긴 가장자리 띠 (가로로 반복). 아래쪽이 꽉 차 있고 위쪽이 들쭉날쭉하다.
            Make("grim_torn", () =>
            {
                var c = new Canvas(512, 48);
                c.Each((x, y) =>
                {
                    float u = x / 512f;
                    float hgt = 8f + 24f * Fbm(u, 0.3f, 401, 10, 1, 4, true) + 5f * Fbm(u, 0.6f, 409, 70, 1, 2, true);
                    return (1f, Smooth(hgt - 1.2f, hgt + 1.2f, y));
                });
                return c;
            });

            // 얼룩 (물 자국, 번진 먹)
            Make("grim_stain", () =>
            {
                var c = new Canvas(256, 256);
                c.Each((x, y) =>
                {
                    float u = x / 255f - 0.5f, v = y / 255f - 0.5f;
                    float r = Mathf.Sqrt(u * u + v * v) * 2f;
                    float wob = Fbm(x / 256f, y / 256f, 501, 4, 4, 4, false);
                    float rr = r + (wob - 0.5f) * 0.55f;
                    float fill = Smooth(0.86f, 0.5f, rr) * (0.45f + 0.55f * Fbm(x / 256f, y / 256f, 511, 9, 9, 3, false));
                    float ring = Smooth(0.10f, 0f, Mathf.Abs(rr - 0.72f)) * 0.7f;
                    return (1f, Mathf.Clamp01(fill * 0.6f + ring) * Smooth(1f, 0.9f, r));
                });
                return c;
            });

            // 손으로 그린 네모 칸
            Make("grim_box", () =>
            {
                var c = new Canvas(96, 96);
                var p = new[] { new Vector2(13, 15), new Vector2(84, 11), new Vector2(81, 85), new Vector2(15, 82) };
                c.Each((x, y) =>
                {
                    var q = new Vector2(x, y) + new Vector2(Noise(x * 0.09f, y * 0.09f, 601) - 0.5f, Noise(x * 0.09f, y * 0.09f, 602) - 0.5f) * 5f;
                    float d = 999f;
                    for (int i = 0; i < 4; i++)
                    {
                        // 선이 모서리를 조금 지나치게
                        var a = p[i];
                        var b = p[(i + 1) % 4];
                        var dir = (b - a).normalized;
                        d = Mathf.Min(d, SegDist(q, a - dir * 5f, b + dir * 6f));
                    }
                    float w = 3.6f + 1.6f * Noise(x * 0.12f, y * 0.12f, 611);
                    float dry = Noise(x * 0.5f, y * 0.5f, 621) > 0.82f ? 0.4f : 1f;
                    return (1f, Smooth(w + 1f, w - 0.6f, d) * dry);
                });
                return c;
            });

            // 손으로 그은 X 표시
            Make("grim_x", () =>
            {
                var c = new Canvas(128, 128);
                c.Each((x, y) =>
                {
                    var q = new Vector2(x, y) + new Vector2(Noise(x * 0.06f, y * 0.06f, 701) - 0.5f, Noise(x * 0.06f, y * 0.06f, 702) - 0.5f) * 7f;
                    float d1 = SegDist(q, new Vector2(18, 22), new Vector2(110, 108));
                    float d2 = SegDist(q, new Vector2(106, 16), new Vector2(24, 112));
                    // 굵기가 끝으로 갈수록 가늘어진다
                    float t1 = Mathf.InverseLerp(18, 110, q.x), t2 = Mathf.InverseLerp(106, 24, q.x);
                    float w1 = Mathf.Lerp(8.5f, 3.5f, t1), w2 = Mathf.Lerp(9f, 3f, t2);
                    float a1 = Smooth(w1 + 1.2f, w1 - 0.8f, d1), a2 = Smooth(w2 + 1.2f, w2 - 0.8f, d2);
                    float dry = Fbm(x / 128f, y / 128f, 711, 40, 40, 2, false) > 0.7f ? 0.35f : 1f;
                    return (1f, Mathf.Max(a1, a2) * dry);
                });
                return c;
            });

            // 손으로 그린 동그라미 (두 번 겹쳐 그은 선. 탐색 표식, 지도)
            Make("grim_ring", () =>
            {
                var c = new Canvas(128, 128);
                c.Each((x, y) =>
                {
                    float dx = x - 64f, dy = y - 64f;
                    float ang = Mathf.Atan2(dy, dx);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float u = ang / (Mathf.PI * 2f) + 0.5f;
                    // 반지름이 각도에 따라 조금씩 흔들리는 선 두 개
                    float r1 = 50f + 4.5f * (Noise(u * 5f, 0.3f, 951, 5, 0) - 0.5f) * 2f;
                    float r2 = 47f + 5.5f * (Noise(u * 4f, 0.7f, 957, 4, 0) - 0.5f) * 2f;
                    float w1 = 2.6f + 1.6f * Noise(u * 9f, 0.2f, 961, 9, 0), w2 = 1.6f + 1.4f * Noise(u * 7f, 0.5f, 967, 7, 0);
                    float a1 = Smooth(w1 + 1f, w1 - 0.6f, Mathf.Abs(r - r1));
                    float a2 = Smooth(w2 + 1f, w2 - 0.6f, Mathf.Abs(r - r2)) * (u > 0.12f && u < 0.8f ? 0.8f : 0f);
                    float dry = Fbm(x / 128f, y / 128f, 971, 42, 42, 2, false) > 0.72f ? 0.4f : 1f;
                    return (1f, Mathf.Max(a1, a2) * dry);
                });
                return c;
            });

            // 거친 네모 덩어리 (슬라이더 손잡이, 굵은 막대)
            Make("grim_block", () =>
            {
                var c = new Canvas(48, 48);
                c.Each((x, y) =>
                {
                    float d = Mathf.Min(Mathf.Min(x, 47 - x), Mathf.Min(y, 47 - y));
                    float edge = 2f + 5f * Fbm(x / 48f, y / 48f, 801, 6, 6, 3, false);
                    return (0.9f + 0.1f * Noise(x * 0.3f, y * 0.3f, 811), Smooth(edge - 1f, edge + 1f, d));
                });
                return c;
            });

            // 마스킹 테이프 조각 (양 끝이 톱니로 잘렸다)
            Make("grim_tape", () =>
            {
                var c = new Canvas(220, 60);
                c.Each((x, y) =>
                {
                    float zig = Mathf.Abs(Mathf.Repeat(y / 7f, 1f) - 0.5f) * 10f;
                    float left = 6f + zig, right = 220f - 6f - (5f - zig);
                    float alpha = Smooth(left - 1f, left + 1f, x) * Smooth(right + 1f, right - 1f, x) * Smooth(1.5f, 3.5f, y) * Smooth(58.5f, 56.5f, y);
                    float value = 0.84f + 0.16f * Fbm(x / 220f, y / 60f, 901, 3, 20, 3, false);
                    float thin = 0.78f + 0.16f * Fbm(x / 220f, y / 60f, 911, 30, 4, 2, false);
                    return (value, alpha * thin);
                });
                return c;
            });

            if (made > 0) AssetDatabase.Refresh();
            return made;
        }
    }
}
