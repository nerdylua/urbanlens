// Miniature ("tilt-shift") depth of field for the diorama (Phase 3.2).
// Physically shaped defocus: a thin lens focused at distance F gives a blur circle c ~ |1 - F / z| for depth z,
// so everything nearer or farther than the orbit focus point softens, as in a macro photo of a physical model.
// Gather blur on a golden-angle spiral; each tap only counts if its own blur reaches the centre pixel, so sharp
// in-focus edges do not smear into the blurred background. Parameters are set globally by TiltShiftController.
// Used by a Full Screen Pass Renderer Feature before post-processing (HDR colour, needs the depth texture).
Shader "UrbanLens/TiltShiftDOF"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "TiltShiftDOF"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _TS_Enabled;     // 0 or 1
            float _TS_FocusDist;   // eye depth of the focus point (m)
            float _TS_Strength;    // blur diameter at infinity, fraction of screen height
            float _TS_MaxCoC;      // clamp, fraction of screen height
            float _TS_Samples;     // tap count
            float _TS_FocusRange;  // fraction of focus distance kept fully sharp (depth of field "plateau")

            float CoCPixels(float2 uv)
            {
                float z = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float d = abs(1.0 - _TS_FocusDist / max(z, 1e-3));
                d = max(0.0, d - _TS_FocusRange);
                return min(_TS_MaxCoC, _TS_Strength * d) * _ScreenParams.y;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 c0 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_TS_Enabled < 0.5) return c0;

                float coc = CoCPixels(uv) * 0.5;           // radius in pixels
                if (coc < 0.6) return c0;

                float2 px = 1.0 / _ScreenParams.xy;
                int n = (int)_TS_Samples;
                const float GOLDEN = 2.39996323;
                float3 acc = c0.rgb;
                float wsum = 1.0;
                [loop]
                for (int k = 1; k <= n; k++)
                {
                    float r = sqrt((k + 0.5) / n) * coc;
                    float a = k * GOLDEN;
                    float2 suv = uv + float2(cos(a), sin(a)) * r * px;
                    half3 s = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, suv, 0).rgb;
                    float sr = CoCPixels(suv) * 0.5;
                    // The tap's own blur must reach the centre; this keeps in-focus edges crisp.
                    float w = saturate(sr - r + 1.0);
                    // Soften fireflies from very bright taps (HDR) so bokeh does not sparkle.
                    w /= 1.0 + 0.15 * Luminance(s);
                    acc += s * w;
                    wsum += w;
                }
                return half4(acc / wsum, c0.a);
            }
            ENDHLSL
        }
    }
}
