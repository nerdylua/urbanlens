// Phase 4.3/4.4: the visible "scanner" sheet standing on the year front (styling only, carries no data).
// Additive light, brightest at the ground, fading upwards, with faint horizontal scan bands.
Shader "UrbanLens/FrontCurtain"
{
    Properties
    {
        _Color("Colour (HDR)", Color) = (0.6, 1.4, 2.2, 1)
        _Height("Fade height (m)", Float) = 220
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Curtain"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Height;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            V Vert(A v) { V o; o.positionWS = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half4 Frag(V i) : SV_Target
            {
                float h = saturate(i.positionWS.y / _Height);
                float fade = pow(1 - h, 3);
                float bands = 0.75 + 0.25 * sin(i.positionWS.y * 0.35 - _Time.y * 6);
                float3 viewDir = normalize(GetCameraPositionWS() - i.positionWS);
                float edgeOn = 1 - abs(viewDir.x);           // brighter when seen at a grazing angle (thin sheet)
                return half4(_Color.rgb * fade * bands * (0.12 + 0.35 * edgeOn), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
