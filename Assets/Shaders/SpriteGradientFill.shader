// 스프라이트의 명암(밝기)은 살리고, 색은 두 색(_FillColor = 어두운 쪽, _LightColor = 밝은 쪽) 사이로 다시 칠하는 셰이더.
// 장애물 단계별 스타일(유리, 금속 등)에 사용합니다.
Shader "Veerscape/SpriteGradientFill"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FillColor ("Dark Color (alpha = 투명도)", Color) = (0, 0, 0, 1)
        _LightColor ("Light Color", Color) = (1, 1, 1, 1)
        _LumRange ("Brightness Range (x=min, y=max)", Vector) = (0.25, 1, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _FillColor;
                half4 _LightColor;
                float4 _LumRange;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // 원래 색이 빨강이어도 명암이 살도록 가장 밝은 채널 기준
                half m = max(tex.r, max(tex.g, tex.b));
                half l = saturate((m - _LumRange.x) / max(0.001, _LumRange.y - _LumRange.x));
                half3 rgb = lerp(_FillColor.rgb, _LightColor.rgb, l);
                half a = tex.a * i.color.a * _FillColor.a;
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
