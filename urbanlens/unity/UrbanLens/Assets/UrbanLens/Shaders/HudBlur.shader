// Phase 5.2 glass HUD backdrop: dual Kawase blur (Bjorge 2015). Pass 0 downsamples by two with a 5-tap kernel,
// pass 1 upsamples with an 8-tap tent. Offsets come from the destination pixel size (ddx/ddy of the UV), so no
// texel-size uniforms are needed. Driven by HudBlurFeature; result is the global _UL_HudBlur.
Shader "Hidden/UrbanLens/HudBlur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float3 Tap(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb; }
        float2 DstTexel(float2 uv) { return float2(abs(ddx(uv.x)), abs(ddy(uv.y))); }
        ENDHLSL

        Pass
        {
            Name "Down"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, h = DstTexel(uv) * 0.5;   // one source texel
                float3 c = Tap(uv) * 4 + Tap(uv - h) + Tap(uv + h) + Tap(uv + float2(h.x, -h.y)) + Tap(uv - float2(h.x, -h.y));
                return half4(c / 8, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Up"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord, h = DstTexel(uv);          // half a source texel is one destination texel
                float3 c = Tap(uv + float2(-2 * h.x, 0)) + Tap(uv + float2(2 * h.x, 0))
                         + Tap(uv + float2(0, -2 * h.y)) + Tap(uv + float2(0, 2 * h.y))
                         + (Tap(uv + h) + Tap(uv - h) + Tap(uv + float2(h.x, -h.y)) + Tap(uv - float2(h.x, -h.y))) * 2;
                return half4(c / 12, 1);
            }
            ENDHLSL
        }
    }
}
