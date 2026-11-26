// 화면 전체 보정 (아날로그 호러 / 낡은 CRT 느낌).
// Renderer2D의 Full Screen Pass Renderer Feature가 GrimScreen.mat으로 돌린다. 값은 그 머티리얼 인스펙터에서 고친다.
// 설정의 스캔라인/노이즈 토글은 전역 값 _GrimGrainOff, _GrimScanOff (1이면 끔)로 들어온다 (Runtime/UI/GrimScreen.cs).
Shader "ProjectVita/GrimScreen"
{
    Properties
    {
        [Header(Lens)]
        _Distort ("볼록 왜곡", Range(0, 0.3)) = 0.06
        _Aberration ("색 번짐 (가장자리)", Range(0, 0.02)) = 0.0032
        _Blur ("가장자리 흐림", Range(0, 0.01)) = 0.001

        [Header(Color)]
        _Desaturate ("채도 빼기", Range(0, 1)) = 0.38
        _Contrast ("대비", Range(0.5, 2.5)) = 1.28
        _Crush ("어둠 뭉개기", Range(0, 0.3)) = 0.045
        _Exposure ("밝기", Range(0.3, 2)) = 0.96
        _ShadowTint ("어두운 곳 색", Color) = (0.42, 0.50, 0.44, 1)
        _LightTint ("밝은 곳 색", Color) = (1.0, 0.95, 0.84, 1)
        _TintAmount ("색 입히기", Range(0, 1)) = 0.55

        [Header(Posterize)]
        _Levels ("색 단계 (0 = 끔)", Range(0, 48)) = 18
        _Dither ("디더 세기", Range(0, 2)) = 0.9
        _PixelSize ("디더 점 크기 (px)", Range(1, 6)) = 1

        [Header(Grain)]
        _Grain ("노이즈 세기", Range(0, 1)) = 0.30
        _GrainSize ("노이즈 알 크기 (px)", Range(1, 6)) = 1.5
        _GrainFps ("노이즈 초당 장수", Range(1, 60)) = 18
        _Speck ("먼지와 긁힘", Range(0, 1)) = 0.35

        [Header(CRT)]
        _Scan ("스캔라인 세기", Range(0, 1)) = 0.16
        _ScanSize ("스캔라인 간격 (px)", Range(2, 8)) = 3
        _Roll ("위로 흐르는 밝은 띠", Range(0, 0.5)) = 0.07
        _Jitter ("가로 줄 떨림", Range(0, 0.02)) = 0.0003
        _Tear ("가끔 찢어지는 줄", Range(0, 0.08)) = 0.018
        _Flicker ("밝기 깜빡임", Range(0, 0.4)) = 0.06

        [Header(Vignette)]
        _Vignette ("비네팅 세기", Range(0, 2)) = 1.0
        _VignetteSize ("비네팅 범위", Range(0.2, 1.5)) = 0.98
        _VignetteBreath ("비네팅 숨쉬기", Range(0, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "GrimScreen"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Distort, _Aberration, _Blur;
            float _Desaturate, _Contrast, _Crush, _Exposure, _TintAmount;
            float4 _ShadowTint, _LightTint;
            float _Levels, _Dither, _PixelSize;
            float _Grain, _GrainSize, _GrainFps, _Speck;
            float _Scan, _ScanSize, _Roll, _Jitter, _Tear, _Flicker;
            float _Vignette, _VignetteSize, _VignetteBreath;
            CBUFFER_END

            // 전역 (GrimScreen.cs). 안 넣으면 0이라 에디터에서도 그대로 보인다.
            float _GrimGrainOff, _GrimScanOff, _GrimTime, _GrimPulse;

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Bayer4(float2 p)
            {
                const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
                int x = (int)fmod(p.x, 4.0);
                int y = (int)fmod(p.y, 4.0);
                return (m[y * 4 + x] + 0.5) / 16.0 - 0.5;
            }

            float3 Sample(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 res = _ScreenParams.xy;
                // 화면이 커져도 알갱이가 같은 크기로 보이게 1080p 기준으로 맞춘다
                float px = max(1.0, res.y / 1080.0);
                float t = _GrimTime > 0.0 ? _GrimTime : _Time.y;
                float scanOn = 1.0 - saturate(_GrimScanOff);
                float grainOn = 1.0 - saturate(_GrimGrainOff);

                // ---- 렌즈: 볼록 왜곡
                float2 c = uv - 0.5;
                float r2 = dot(c, c);
                uv = 0.5 + c * (1.0 + _Distort * r2) / (1.0 + _Distort * 0.25);
                c = uv - 0.5;

                // ---- 줄 떨림과 찢어짐 (스캔라인을 끄면 같이 꺼진다)
                float row = floor(uv.y * res.y / (2.0 * px));
                float frame = floor(t * 24.0);
                float jit = (Hash(float2(row, frame)) - 0.5) * _Jitter;
                float tearSeed = Hash(float2(floor(t * 3.0), 7.0));
                float tearY = Hash(float2(floor(t * 3.0), 3.0));
                float tearBand = step(0.82, tearSeed) * smoothstep(0.035, 0.0, abs(uv.y - tearY));
                jit += tearBand * _Tear * (Hash(float2(row, frame + 5.0)) - 0.3);
                uv.x += jit * scanOn * (1.0 + _GrimPulse * 6.0);

                // ---- 색 번짐: 가장자리로 갈수록 R과 B가 벌어진다
                float2 ab = c * (_Aberration * (0.4 + r2 * 4.0)) * (1.0 + _GrimPulse * 5.0);
                float2 bl = float2(_Blur, 0.0) * r2 * 4.0;
                float3 col;
                col.r = (Sample(uv + ab).r + Sample(uv + ab + bl).r) * 0.5;
                col.g = (Sample(uv).g + Sample(uv - bl).g) * 0.5;
                col.b = (Sample(uv - ab).b + Sample(uv - ab - bl).b) * 0.5;

                // ---- 색: 채도, 대비, 어둠 뭉개기, 색 입히기 (감마 근처에서 계산해야 눈에 보이는 대로 된다)
                col = pow(max(col, 0.0), 1.0 / 2.2);
                float luma = dot(col, float3(0.299, 0.587, 0.114));
                col = lerp(col, luma.xxx, _Desaturate);
                col = (col - 0.5) * _Contrast + 0.5;
                col = max(col - _Crush, 0.0) / (1.0 - _Crush);
                col *= _Exposure;
                luma = saturate(dot(col, float3(0.299, 0.587, 0.114)));
                float3 tint = lerp(_ShadowTint.rgb, _LightTint.rgb, smoothstep(0.0, 0.75, luma));
                col = lerp(col, col * tint * 1.25, _TintAmount);

                // ---- 스캔라인과 흐르는 띠
                float2 pix = input.texcoord * res;
                float scan = 0.5 + 0.5 * cos(pix.y / (_ScanSize * px) * 6.2831853);
                col *= 1.0 - _Scan * scanOn * scan * (0.55 + 0.45 * (1.0 - luma));
                float roll = smoothstep(0.12, 0.0, abs(frac(uv.y * 0.6 + t * 0.07) - 0.5));
                col += roll * _Roll * scanOn * 0.25;

                // ---- 노이즈: 어두운 곳에서 더 잘 보인다
                float2 gp = floor(pix / (_GrainSize * px));
                float gf = floor(t * _GrainFps);
                float n = Hash(gp + gf * 17.13) + Hash(gp * 1.7 + gf * 5.31) - 1.0;
                col += n * _Grain * grainOn * (0.30 + 0.70 * (1.0 - luma)) * 0.5;
                // 먼지: 가끔 튀는 밝은 점과 세로 긁힘
                float sp = Hash(floor(pix / (3.0 * px)) + gf * 3.7);
                col += step(0.9993, sp) * _Speck * grainOn * 0.6;
                float scratchX = Hash(float2(floor(t * 9.0), 11.0));
                float scratch = smoothstep(1.5 * px / res.x, 0.0, abs(uv.x - scratchX)) * step(0.9, Hash(float2(floor(t * 9.0), 2.0)));
                col += scratch * _Speck * grainOn * 0.18;

                // ---- 색 단계 줄이기 + 디더 (거친 느낌)
                if (_Levels > 0.5)
                {
                    float d = Bayer4(floor(pix / (_PixelSize * px)));
                    col = floor(col * _Levels + 0.5 + d * _Dither) / _Levels;
                }

                // ---- 비네팅 (숨쉬듯 조금 움직인다) + 깜빡임
                float breath = 1.0 + sin(t * 0.9) * _VignetteBreath;
                float v = smoothstep(_VignetteSize * breath, _VignetteSize * breath * 0.25, length(c * float2(1.0, 0.72)));
                col *= lerp(1.0, v, saturate(_Vignette));
                col *= 1.0 - saturate(_Vignette - 1.0) * (1.0 - v);
                float flick = Hash(float2(floor(t * 12.0), 1.0));
                col *= 1.0 - _Flicker * (flick * flick) - _GrimPulse * 0.2 * flick;

                // 왜곡으로 화면 밖을 읽은 곳은 검게
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                col *= inside;

                col = pow(saturate(col), 2.2);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
