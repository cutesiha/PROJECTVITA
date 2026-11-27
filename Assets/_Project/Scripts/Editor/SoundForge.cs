using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// 직접 만드는 효과음 (Tools > Project Vita > 합성 효과음 만들기). 실행할 때마다 아래 파일을 다시 만든다.
    /// - type_tick.wav: 대사 타이핑 소리 (아주 짧은 딸깍)
    /// - sting_win.wav / sting_lose.wav: 전투 결과 (낮은 화음이 울리고 사라짐 / 내려앉는 낮은 소리)
    /// - footsteps.wav / footsteps_far.wav: 이동 중 발소리. Kenney 발소리(step_1~4.ogg, CC0)를 이어 붙인 것
    /// 출처 정리: Docs/소리_출처.md
    /// </summary>
    public static class SoundForge
    {
        const int Rate = 44100;
        const string Dir = AssetCatalogBuilder.SfxDir;

        [MenuItem("Tools/Project Vita/합성 효과음 만들기 (타이핑, 전투 결과, 발소리)", priority = 32)]
        public static void Generate()
        {
            Write("type_tick", TypeTick());
            Write("sting_win", StingWin());
            Write("sting_lose", StingLose());
            var steps = LoadSteps();
            if (steps != null)
            {
                Write("footsteps", Steps(steps, 1f, false));
                Write("footsteps_far", Steps(steps, 0.4f, true));
            }
            else Debug.LogWarning("[SoundForge] step_1~4.ogg가 Audio/SFX에 없어서 발소리는 건너뛰었다.");
            AssetDatabase.Refresh();
            AssetCatalogBuilder.Rebuild(log: true);
            Debug.Log("[SoundForge] 합성 효과음을 만들었다.");
        }

        // ---------------------------------------------------------------- 소리

        static float[] TypeTick()
        {
            var rnd = new System.Random(11);
            var s = new float[(int)(Rate * 0.03f)];
            float prev = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rnd.NextDouble() * 2 - 1);
                float hp = noise - prev; // 고역만 남겨 딸깍 소리처럼
                prev = noise;
                float env = Mathf.Exp(-t / 0.004f);
                s[i] = (hp * 0.5f + Mathf.Sin(2 * Mathf.PI * 1900f * t) * 0.35f) * env;
            }
            return Normalize(s, 0.6f);
        }

        /// <summary>제압 완료: 이긴 기분보다 "끝났다"는 낮고 무거운 울림. 낮은 화음 + 금속 종 같은 배음 + 공간 울림.</summary>
        static float[] StingWin()
        {
            float len = 3.2f;
            var s = new float[(int)(Rate * len)];
            float[] chord = { 55f, 82.41f, 110f, 130.81f }; // A1 E2 A2 C3 (어두운 단조 느낌)
            float[] bell = { 440f * 1f, 440f * 2.76f, 440f * 5.4f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.04f);
                float v = 0f;
                foreach (float f in chord) v += Tri(f * t) * 0.22f;
                v *= attack * Mathf.Exp(-t / 1.2f);
                float b = 0f;
                for (int k = 0; k < bell.Length; k++) b += Mathf.Sin(2 * Mathf.PI * bell[k] * t) * (0.18f / (k + 1)) * Mathf.Exp(-t / (0.9f / (k + 1)));
                s[i] = v + b * attack;
            }
            return Normalize(Room(s), 0.85f);
        }

        /// <summary>전멸: 낮은 소리가 천천히 내려앉으며 떨리다 사라진다.</summary>
        static float[] StingLose()
        {
            float len = 3.4f;
            var rnd = new System.Random(5);
            var s = new float[(int)(Rate * len)];
            double phase = 0, phase2 = 0;
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Rate;
                float f = Mathf.Lerp(98f, 41f, Mathf.SmoothStep(0f, 1f, t / len));
                phase += f / Rate;
                phase2 += f * 1.007f / Rate; // 살짝 어긋난 두 번째 음 (맥놀이)
                float saw = (float)(2 * (phase - Math.Floor(phase + 0.5)) + 2 * (phase2 - Math.Floor(phase2 + 0.5))) * 0.5f;
                lp += (saw - lp) * 0.08f; // 날카로움을 깎는다
                float trem = 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 5.5f * t);
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((len - t) / 1.4f);
                float noise = (float)(rnd.NextDouble() * 2 - 1) * 0.06f * Mathf.Exp(-t / 0.6f);
                s[i] = (lp * trem + noise) * env;
            }
            return Normalize(Room(s), 0.85f);
        }

        static float[] Steps(float[][] steps, float volume, bool far)
        {
            float[] times = { 0f, 0.44f, 0.86f, 1.31f, 1.74f };
            float[] gains = { 0.9f, 1f, 0.85f, 1f, 0.8f };
            int length = (int)(Rate * 2.4f);
            var s = new float[length];
            for (int k = 0; k < times.Length; k++)
            {
                var step = steps[k % steps.Length];
                int at = (int)(times[k] * Rate);
                for (int i = 0; i < step.Length && at + i < length; i++) s[at + i] += step[i] * gains[k];
            }
            if (far)
            {
                // 멀리서: 고역을 깎고 작게
                float lp = 0f;
                for (int i = 0; i < s.Length; i++) { lp += (s[i] - lp) * 0.12f; s[i] = lp; }
            }
            return Normalize(s, 0.9f * volume);
        }

        // ---------------------------------------------------------------- 도구

        static float Tri(float x)
        {
            float p = x - Mathf.Floor(x);
            return 4f * Mathf.Abs(p - 0.5f) - 1f;
        }

        /// <summary>짧은 울림: 지연된 사본 몇 개를 섞는다.</summary>
        static float[] Room(float[] dry)
        {
            int[] delays = { (int)(Rate * 0.043f), (int)(Rate * 0.071f), (int)(Rate * 0.113f), (int)(Rate * 0.167f) };
            float[] gains = { 0.35f, 0.28f, 0.2f, 0.14f };
            var wet = new float[dry.Length];
            Array.Copy(dry, wet, dry.Length);
            for (int d = 0; d < delays.Length; d++)
                for (int i = delays[d]; i < dry.Length; i++) wet[i] += wet[i - delays[d]] * gains[d] * 0.5f + dry[i - delays[d]] * gains[d] * 0.5f;
            return wet;
        }

        static float[] Normalize(float[] s, float peak)
        {
            float max = 0f;
            foreach (float v in s) max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0f) return s;
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }

        /// <summary>Kenney 발소리 4개를 모노 44.1kHz 샘플로 읽는다.</summary>
        static float[][] LoadSteps()
        {
            var list = new float[4][];
            for (int k = 0; k < 4; k++)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/step_{k + 1}.ogg");
                if (clip == null) return null;
                if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
                var raw = new float[clip.samples * clip.channels];
                if (!clip.GetData(raw, 0)) return null;
                var mono = new float[clip.samples];
                for (int i = 0; i < clip.samples; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < clip.channels; c++) sum += raw[i * clip.channels + c];
                    mono[i] = sum / clip.channels;
                }
                list[k] = clip.frequency == Rate ? mono : Resample(mono, clip.frequency);
            }
            return list;
        }

        static float[] Resample(float[] src, int from)
        {
            var dst = new float[(int)((long)src.Length * Rate / from)];
            for (int i = 0; i < dst.Length; i++)
            {
                float pos = i * (float)from / Rate;
                int a = Mathf.Min((int)pos, src.Length - 1), b = Mathf.Min(a + 1, src.Length - 1);
                dst[i] = Mathf.Lerp(src[a], src[b], pos - a);
            }
            return dst;
        }

        static void Write(string name, float[] samples)
        {
            string path = $"{Dir}/{name}.wav";
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            int bytes = samples.Length * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + bytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write((short)1); // 모노
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(bytes);
            foreach (float v in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
        }
    }
}
