// Terrain surface (Phase 3.4). The Sentinel-2 image is the ONLY source of colour. Near the camera it is
// multiplied by a luminance-only detail map (mean 0.5, so x2 keeps the mean), chosen per pixel from the real
// land-cover class masks: vegetation -> grass/rock, built-up -> gravel/concrete, everything else -> bare soil,
// water -> no detail. Detail fades out by pixel footprint, so overview shots (and the S6 map check) show the
// unmodified satellite image. Detail texture is illustrative display texture, not data.
Shader "UrbanLens/Ground"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Sentinel-2 RGB", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.06
        _GroundMask("Class mask (R built, G veg, B water)", 2D) = "black" {}
        _Detail("Detail (R grass, G soil, B urban; mean 0.5)", 2D) = "gray" {}
        _NormGrass("Normal grass/rock", 2D) = "bump" {}
        _NormSoil("Normal soil", 2D) = "bump" {}
        _NormUrban("Normal urban", 2D) = "bump" {}
        _Scales("Tile metres (grass, soil, urban, -)", Vector) = (15, 20, 6, 0)
        _DetailStrength("Detail strength", Range(0,1)) = 0.8
        _NormalStrength("Normal strength", Range(0,2)) = 0.7
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GroundMask); SAMPLER(sampler_GroundMask);
            #include "YearFront.hlsl"
            // Both years, set globally by YearFront.cs; used only while the year front is active.
            TEXTURE2D(_UL_S2_2018); TEXTURE2D(_UL_S2_2025); TEXTURE2D(_UL_Mask_2018); TEXTURE2D(_UL_Mask_2025);
            float4 _UL_FrontColor;
            TEXTURE2D(_Detail);     SAMPLER(sampler_Detail);
            TEXTURE2D(_NormGrass);  SAMPLER(sampler_NormGrass);
            TEXTURE2D(_NormSoil);   SAMPLER(sampler_NormSoil);
            TEXTURE2D(_NormUrban);  SAMPLER(sampler_NormUrban);
            float4 _Scales; float _DetailStrength, _NormalStrength;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv0        : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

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
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv0 = v.uv0;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Two rotated octaves per layer hide tiling; both have mean ~0.5 so their product x4 has mean ~1.
            float Det(float2 xz, float scale, int ch)
            {
                float2 a = xz / scale;
                float2 b = float2(a.x * 0.8 - a.y * 0.6, a.x * 0.6 + a.y * 0.8) * 0.37 + 0.31;
                float d1 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, a)[ch];
                float d2 = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, b)[ch];
                return (2.0 * d1) * lerp(1.0, 2.0 * d2, 0.5);
            }

            // Footprint fade: full detail while a pixel covers < scale/40 m, none above scale/10 m.
            float Fade(float pix, float scale) { return saturate((scale / 10.0 - pix) / (scale / 10.0 - scale / 40.0)); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 N = normalize(i.normalWS);
                float2 xz = i.positionWS.xz;
                float2 fw = fwidth(xz);
                float pix = max(fw.x, fw.y);

                float3 s2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv0).rgb;
                float3 m = SAMPLE_TEXTURE2D(_GroundMask, sampler_GroundMask, i.uv0).rgb;
                if (UL_FrontActive())
                {
                    // Year front: each side shows its own observed year (hard split at the line).
                    bool y25 = UL_Side(i.positionWS) > 0.5;
                    s2 = y25 ? SAMPLE_TEXTURE2D(_UL_S2_2025, sampler_BaseMap, i.uv0).rgb : SAMPLE_TEXTURE2D(_UL_S2_2018, sampler_BaseMap, i.uv0).rgb;
                    m = y25 ? SAMPLE_TEXTURE2D(_UL_Mask_2025, sampler_GroundMask, i.uv0).rgb : SAMPLE_TEXTURE2D(_UL_Mask_2018, sampler_GroundMask, i.uv0).rgb;
                }

                // Class weights from the real masks; steep slopes read as rock.
                float slope = saturate((1.0 - N.y) * 6.0);
                float wWater = m.b;
                float wVeg = saturate(max(m.g, slope)) * (1 - wWater);
                float wUrban = m.r * (1 - wVeg) * (1 - wWater);
                float wSoil = saturate(1 - wVeg - wUrban - wWater);

                float fG = Fade(pix, _Scales.x), fS = Fade(pix, _Scales.y), fU = Fade(pix, _Scales.z);
                float dG = lerp(1, Det(xz, _Scales.x, 0), fG);
                float dS = lerp(1, Det(xz, _Scales.y, 1), fS);
                float dU = lerp(1, Det(xz, _Scales.z, 2), fU);
                float lum = wVeg * dG + wSoil * dS + wUrban * dU + wWater;
                float3 albedo = s2 * lerp(1.0, lum, _DetailStrength);

                float3 nG = UnpackNormal(SAMPLE_TEXTURE2D(_NormGrass, sampler_NormGrass, xz / _Scales.x));
                float3 nS = UnpackNormal(SAMPLE_TEXTURE2D(_NormSoil, sampler_NormSoil, xz / _Scales.y));
                float3 nU = UnpackNormal(SAMPLE_TEXTURE2D(_NormUrban, sampler_NormUrban, xz / _Scales.z));
                float2 dxy = (nG.xy * wVeg * fG + nS.xy * wSoil * fS + nU.xy * wUrban * fU) * _NormalStrength;
                float3 nTS = normalize(float3(dxy, 1));

                float3 T = normalize(float3(1, 0, 0) - N * N.x);
                float3 B = cross(N, T);
                // Tangent frame maps texture +v to world +z.
                if (B.z < 0) B = -B;
                float3 nWS = normalize(mul(nTS, float3x3(T, B, N)));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog;
                inputData.bakedGI = SampleSH(nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo * _BaseColor.rgb;
                s.metallic = 0;
                s.smoothness = lerp(_Smoothness, 0.5, wWater);
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = nTS;
                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb += _UL_FrontColor.rgb * UL_FrontGlow(i.positionWS);   // the scan line itself (styling)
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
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
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
