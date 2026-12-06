// Diorama cut-section walls (Phase 3.8). ILLUSTRATIVE geology, not borehole data: a generic Bengaluru profile of
// topsoil over red lateritic soil over saprolite (weathered gneiss) over Peninsular Gneiss bedrock, with layer
// thicknesses exaggerated (x5-10) so they read at model scale. Layers follow depth below the wall's top edge
// (skirt UV: u = metres along the perimeter, v = metres below the terrain surface; GeoTerrain.BuildSkirt).
Shader "UrbanLens/Strata"
{
    Properties
    {
        _Detail("Detail (G soil, B gravel; mean 0.5)", 2D) = "gray" {}
        _DetailScale("Detail tile (m)", Float) = 30
        _Depths("Layer bases (m): topsoil, laterite, saprolite, -", Vector) = (8, 55, 125, 0)
        _Wobble("Boundary wobble (m)", Float) = 6
        _Smoothness("Smoothness", Range(0,1)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            CBUFFER_START(UnityPerMaterial)
                float4 _Depths; float _DetailScale, _Wobble, _Smoothness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv0        : TEXCOORD2;
                half   fog        : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv0 = v.uv0; o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float x) { return frac(sin(x * 127.1) * 43758.5453); }
            float Noise1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(Hash(i), Hash(i + 1), f) * 2 - 1; }
            float Fbm(float x) { return Noise1(x) * 0.6 + Noise1(x * 2.7 + 13) * 0.3 + Noise1(x * 7.3 + 41) * 0.1; }
            float3 Lin(float3 c) { return pow(c, 2.2); }

            half4 Frag(Varyings i) : SV_Target
            {
                float u = i.uv0.x, d = i.uv0.y;
                float2 dp = float2(u, -d) / _DetailScale;
                float soil = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, dp).g * 2;
                float grav = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, dp * 0.7 + 0.37).b * 2;

                // Wavy layer bases (each boundary has its own wobble).
                float b0 = _Depths.x + Fbm(u / 140) * _Wobble * 0.5;
                float b1 = _Depths.y + Fbm(u / 260 + 7) * _Wobble * 1.6;
                float b2 = _Depths.z + Fbm(u / 420 + 19) * _Wobble * 3.0;
                float w0 = smoothstep(b0 - 1.5, b0 + 1.5, d), w1 = smoothstep(b1 - 3, b1 + 3, d), w2 = smoothstep(b2 - 6, b2 + 6, d);

                float3 topsoil = Lin(float3(0.24, 0.16, 0.10));
                // Red laterite with pale mottles.
                float mott = smoothstep(0.55, 0.8, Noise1(u / 9 + floor(d / 7) * 3.1) * 0.5 + 0.5 + (soil - 1) * 0.6);
                float3 laterite = lerp(Lin(float3(0.56, 0.24, 0.13)), Lin(float3(0.70, 0.48, 0.30)), mott * 0.6);
                laterite *= lerp(1, 0.85, saturate((d - b0) / max(b1 - b0, 1)));           // darker with depth
                // Saprolite: buff with relict, gently dipping foliation bands.
                float band = sin((d + u * 0.04 + Fbm(u / 300) * 10) * 0.55) * 0.5 + 0.5;
                float3 sap = lerp(Lin(float3(0.66, 0.56, 0.44)), Lin(float3(0.55, 0.45, 0.36)), band * 0.6);
                // Gneiss: grey with pinkish and dark bands, plus joints.
                float fol = sin((d * 1.3 + u * 0.06 + Fbm(u / 200 + 3) * 14)) * 0.5 + 0.5;
                float3 gneiss = lerp(Lin(float3(0.47, 0.45, 0.44)), Lin(float3(0.56, 0.47, 0.45)), smoothstep(0.6, 0.9, fol));
                gneiss = lerp(gneiss, Lin(float3(0.20, 0.20, 0.21)), smoothstep(0.93, 0.99, fol) * 0.7);
                float joint = smoothstep(0.985, 1.0, abs(Noise1(u / 55 + d * 0.004)));
                gneiss *= 1 - joint * 0.5;

                float3 col = lerp(topsoil, laterite, w0);
                col = lerp(col, sap, w1);
                col = lerp(col, gneiss, w2);
                float det = lerp(soil, grav, w2);
                col *= lerp(1.0, det, 0.45);

                float3 n = normalize(i.normalWS);
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog;
                inputData.bakedGI = SampleSH(n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = col; s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0, 0, 1);
                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return c;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
