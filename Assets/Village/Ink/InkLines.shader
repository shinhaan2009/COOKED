Shader "Hidden/Village/InkLines"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "InkLines"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float4 _InkColor;   // a: 진하기
            float4 _InkShape;   // x: 굵기, y: 모서리, z: 빗금
            float4 _InkFade;    // x: 옅어지기 시작, y: 가장 옅은 거리

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                float2 screen = _BlitTexture_TexelSize.zw;
                float unit = screen.y / 1080.0;

                // 손으로 그은 선처럼 살짝 흔들린다
                float2 q = uv * screen / unit;
                float2 wobble = (float2(Noise(q / 19.0), Noise(q / 19.0 + 37.0)) - 0.5) * 1.6;
                float2 at = uv + wobble * unit / screen;
                float2 px = max(1.0, _InkShape.x * unit) / screen;
                float2 dx = float2(px.x, 0), dy = float2(0, px.y);

                // 깊이의 역수는 평면 위에서 곧게 변하므로, 두 번 뺀 값은 윤곽에서만 커진다
                float c = 1.0 / LinearEyeDepth(SampleSceneDepth(at), _ZBufferParams);
                float l = 1.0 / LinearEyeDepth(SampleSceneDepth(at - dx), _ZBufferParams);
                float r = 1.0 / LinearEyeDepth(SampleSceneDepth(at + dx), _ZBufferParams);
                float d = 1.0 / LinearEyeDepth(SampleSceneDepth(at - dy), _ZBufferParams);
                float u = 1.0 / LinearEyeDepth(SampleSceneDepth(at + dy), _ZBufferParams);
                float nearest = max(c, max(max(l, r), max(d, u)));
                float bend = max(abs(l + r - 2 * c), abs(d + u - 2 * c)) / nearest;
                float outline = smoothstep(0.035, 0.12, bend);

                float3 nl = SampleSceneNormals(at - dx), nr = SampleSceneNormals(at + dx);
                float3 nd = SampleSceneNormals(at - dy), nu = SampleSceneNormals(at + dy);
                float turn = max(1 - dot(nl, nr), 1 - dot(nd, nu));
                float crease = smoothstep(0.35, 0.9, turn) * _InkShape.y;

                float eye = 1.0 / nearest;
                float far01 = saturate((eye - _InkFade.x) / (_InkFade.y - _InkFade.x));
                float edge = max(outline * lerp(1, 0.42, sqrt(far01)), crease * (1 - sqrt(far01)));
                edge *= lerp(0.72, 1.1, Noise(q / 45.0 + 11.0));

                // 그늘의 빗금: 화면에 붙은 가는 선을 어두운 곳에만
                float light = dot(color.rgb, float3(0.3, 0.55, 0.15));
                float shade = 1 - smoothstep(0.03, 0.14, light);
                float stripe = (q.x + q.y + (Noise(q / 60.0) - 0.5) * 7.0) / 7.0;
                float line01 = smoothstep(0.32, 0.45, abs(frac(stripe) - 0.5));
                float hatch = line01 * shade * _InkShape.z * (1 - far01) * step(0.0001, c) * step(eye, 200);

                float a = saturate(max(edge, hatch)) * _InkColor.a;
                // 물체의 색을 머금은 잉크. 잔잎이 많은 풀이 새까매지지 않는다
                float3 stroke = color.rgb * 0.16 + _InkColor.rgb * _InkColor.rgb;
                color.rgb = lerp(color.rgb, stroke, a);
                return color;
            }
            ENDHLSL
        }
    }
}
