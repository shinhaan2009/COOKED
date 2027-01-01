// 멈춘 화면을 세 가지 물감으로 칠한 그림으로 바꾼다. 붓 자국의 순서대로 왼쪽 오른쪽을 오가며 칠해진다 (FilmCard)
Shader "Western/Film Card"
{
    Properties
    {
        [PerRendererData] _MainTex ("Picture", 2D) = "white" {}
        [NoScaleOffset] _Ink ("Ink (R 칠하는 순서, G 종이 결, B 튄 물감)", 2D) = "black" {}
        _Dark ("Dark", Color) = (0.10, 0.06, 0.04, 1)
        _Middle ("Middle", Color) = (0.71, 0.20, 0.11, 1)
        _Light ("Light", Color) = (0.92, 0.69, 0.29, 1)
        _Amount ("Amount", Range(0, 1)) = 1
        _Seed ("Seed", Range(0, 1)) = 0
        _Aspect ("Aspect", Float) = 1.7778
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma editor_sync_compilation
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Ink;
            float4 _MainTex_TexelSize;
            half4 _Dark, _Middle, _Light;
            float _Amount, _Seed, _Aspect;

            struct Input { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Point { float4 vertex : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Point vert(Input i)
            {
                Point o;
                o.vertex = UnityObjectToClipPos(i.vertex);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            // 문턱값은 눈에 보이는 밝기로 정한 것이라, 색 공간이 선형이면 되돌려서 잰다
            half3 Seen(float2 uv)
            {
                half3 c = tex2D(_MainTex, uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                c = LinearToGammaSpace(c);
                #endif
                return c;
            }

            half Brightness(float2 uv) { return dot(Seen(uv), half3(0.45, 0.45, 0.10)); }

            half4 frag(Point i) : SV_Target
            {
                // 카드마다 붓 자국이 달라 보이게 좌우와 위아래를 뒤집는다
                float2 inkUv = i.uv;
                if (frac(_Seed * 2.0) > 0.5) inkUv.x = 1.0 - inkUv.x;
                if (_Seed > 0.5) inkUv.y = 1.0 - inkUv.y;
                half3 ink = tex2D(_Ink, inkUv).rgb;

                // 조금 뭉갠 밝기를 섞어 자잘한 점이 아니라 덩어리로 나뉘게 한다
                float2 spread = float2(1.0 / _Aspect, 1.0) * 0.0035;
                half soft = 0.25 * (Brightness(i.uv + spread) + Brightness(i.uv - spread) + Brightness(i.uv + spread * float2(1, -1)) + Brightness(i.uv + spread * float2(-1, 1)));
                half light = lerp(Brightness(i.uv), soft, 0.35) + (ink.g - 0.5) * 0.16;

                half3 paint = lerp(_Dark.rgb, _Middle.rgb, smoothstep(0.30, 0.36, light));
                paint = lerp(paint, _Light.rgb, smoothstep(0.60, 0.68, light));
                paint *= 0.93 + 0.14 * ink.g;
                paint = lerp(paint, _Dark.rgb, ink.b);

                half gray = dot(Seen(i.uv), half3(0.333, 0.333, 0.333)) * 0.55;
                half3 faded = gray * half3(1.0, 0.93, 0.78);
                #ifndef UNITY_COLORSPACE_GAMMA
                faded = GammaToLinearSpace(faded);
                #endif
                half painted = smoothstep(-0.02, 0.02, _Amount - ink.r);
                return half4(lerp(faded, paint, painted), i.color.a);
            }
            ENDCG
        }
    }
}
