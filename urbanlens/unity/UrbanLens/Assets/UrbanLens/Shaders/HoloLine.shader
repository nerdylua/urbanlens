// Phase 4.5: additive hologram lines for annotations (ward boundary fence, callout poles). Styling only.
// uv.y = 0 at the base, 1 at the top; brightness fades upward (_FadePow) with a bright base edge.
Shader "UrbanLens/HoloLine"
{
    Properties
    {
        _Color("Colour (HDR)", Color) = (0.5, 1.2, 1.8, 1)
        _FadePow("Upward fade power", Float) = 2
        _BaseGlow("Base edge glow", Float) = 2.5
        _Intensity("Intensity", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+25" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "HoloLine"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _FadePow, _BaseGlow, _Intensity;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Frag(V i) : SV_Target
            {
                float fade = pow(saturate(1 - i.uv.y), _FadePow);
                float baseEdge = exp(-i.uv.y * 18) * _BaseGlow;
                float4 vc = saturate(i.color);
                float3 c = _Color.rgb * vc.rgb * vc.a * (fade * 0.35 + baseEdge) * _Intensity;
                // Guard: never emit NaN or extreme HDR values (bloom would spread them across the screen).
                c = any(isnan(c)) ? 0 : clamp(c, 0, 8);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
