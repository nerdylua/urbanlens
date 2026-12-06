// Roads and rail (Phase 3.5). Road GEOMETRY is Overture/OSM data with nominal class widths; everything drawn on it
// is ILLUSTRATIVE: asphalt shade per class, lane markings on major classes, dusty shoulders, black-and-yellow
// kerbs on major roads, and for rail a ballast bed with sleepers and broad-gauge (1.676 m) rails.
//
// Mesh contract (RoadNetwork.cs): color.r class/14, color.g width/32 m, color.b segment hash;
// uv0 = (across: 0..1 top, <0 / >1 skirts; metres along).
Shader "UrbanLens/Road"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Unused (URP passes)", 2D) = "white" {}
        _Detail("Detail (B gravel, A asphalt; mean 0.5)", 2D) = "gray" {}
        _AsphaltScale("Asphalt metres per tile", Float) = 15
        _BallastScale("Ballast metres per tile", Float) = 4
        [Toggle] _IsRail("Rail material", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Offset -1, -8      // draped on the terrain: win depth ties at any distance (same offset in every depth pass)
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
            #include "YearFront.hlsl"

            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            float _AsphaltScale, _BallastScale, _IsRail;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;   // x = 1: stretch new since 2018 (RoadNetwork, Phase 5.0b)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv0        : TEXCOORD3;
                half   fog        : TEXCOORD4;
                float  isNew      : TEXCOORD5;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color; o.uv0 = v.uv0; o.isNew = v.uv1.x;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Pulse(float x, float a, float b, float w)
            {
                w = max(w, 1e-4);
                return saturate((min(x + w * 0.5, b) - max(x - w * 0.5, a)) / w);
            }
            // Repeating pulse: on for [0, on) of every `period`, box-filtered over w.
            float RepIntegral(float t, float on, float period) { return floor(t / period) * on + min(frac(t / period) * period, on); }
            float PulseRep(float x, float on, float period, float w)
            {
                w = max(w, 1e-4);
                return saturate((RepIntegral(x + w * 0.5, on, period) - RepIntegral(x - w * 0.5, on, period)) / w);
            }
            float Det(float2 xz, float scale, int ch, float pix)
            {
                float fade = saturate((scale / 10.0 - pix) / (scale / 10.0 - scale / 40.0));
                return lerp(1.0, 2.0 * SAMPLE_TEXTURE2D(_Detail, sampler_Detail, xz / scale)[ch], fade);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Year-aware roads: stretches new since 2018 are absent in 2018 (and behind the 2018 side of the front).
                if (i.isNew > 0.5) clip(UL_YearHere(i.positionWS) - 0.5);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 N = normalize(i.normalWS);
                if (dot(N, V) < 0) N = -N;                       // skirts are double-sided
                int cls = (int)round(i.color.r * 14);
                float width = i.color.g * 32;
                float hash = i.color.b;
                float u = i.uv0.x, along = i.uv0.y;
                bool skirt = u < -1e-3 || u > 1 + 1e-3;
                float a = (u - 0.5) * width;                     // metres from the centre line
                float2 fw = fwidth(float2(a, along));
                float pix = max(max(fw.x, fw.y), 1e-3);
                float2 xz = i.positionWS.xz;

                float3 albedo; float smooth = 0.1;

                if (_IsRail > 0.5)
                {
                    float3 ballast = float3(0.15, 0.14, 0.13) * Det(xz, _BallastScale, 2, pix);
                    albedo = ballast;
                    if (!skirt)
                    {
                        // Rust/oil staining between the rails.
                        albedo *= lerp(float3(1, 1, 1), float3(0.78, 0.66, 0.56), Pulse(a, -1.1, 1.1, pix) * 0.7);
                        float sleeper = PulseRep(along, 0.26, 0.65, max(fw.y, 1e-3)) * Pulse(a, -1.375, 1.375, fw.x);
                        albedo = lerp(albedo, float3(0.28, 0.27, 0.25), sleeper);
                        float rails = Pulse(a, -0.873, -0.803, fw.x) + Pulse(a, 0.803, 0.873, fw.x);
                        albedo = lerp(albedo, float3(0.12, 0.115, 0.11), saturate(rails));
                        smooth = lerp(0.08, 0.65, saturate(rails));
                    }
                }
                else
                {
                    bool major = cls <= 3;
                    bool earth = cls >= 9 && cls <= 12;          // track, footway, path, steps
                    float3 asphalt = major ? float3(0.042, 0.042, 0.045) : float3(0.062, 0.060, 0.058);
                    asphalt *= lerp(0.92, 1.08, hash);
                    float3 dust = float3(0.20, 0.17, 0.135);
                    if (earth) asphalt = float3(0.20, 0.16, 0.12) * lerp(0.9, 1.1, hash);
                    float det = Det(xz, _AsphaltScale, 3, pix);
                    albedo = asphalt * lerp(1.0, det, 0.7);
                    smooth = earth ? 0.04 : 0.07;

                    if (skirt)
                    {
                        // Kerb faces: black and yellow on major roads, plain concrete elsewhere.
                        float stripe = PulseRep(along, 1.0, 2.0, max(fw.y, 1e-3));
                        // Slivers at distance alias, so stripes fade to their average beyond ~0.25 m per pixel.
                        float kerbFade = saturate(1.5 - length(fwidth(i.positionWS)) / 0.25);
                        float3 kerbAvg = float3(0.18, 0.14, 0.03);
                        float3 kerb = lerp(kerbAvg, lerp(float3(0.03, 0.03, 0.03), float3(0.45, 0.34, 0.04), stripe), kerbFade);
                        albedo = major ? kerb : float3(0.25, 0.24, 0.23);
                        smooth = 0.1;
                    }
                    else
                    {
                        // Dusty, broken shoulders (within ~0.8 m of the edge), tyre-polished wheel paths.
                        float edge = width * 0.5 - abs(a);
                        float dusty = saturate(1.0 - edge / 0.8) * (earth ? 0.3 : 0.75);
                        albedo = lerp(albedo, dust * lerp(0.8, 1.2, det - 0.5), dusty);
                        if (!earth) albedo *= 1.0 - 0.06 * Pulse(frac(abs(a) / 1.8), 0.35, 0.65, fw.x / 1.8);

                        if (major && width >= 8)
                        {
                            float paint = 0;
                            // Edge lines 0.15 m wide, 0.5 m in from the edge.
                            paint += Pulse(edge, 0.5, 0.65, fw.x);
                            // Centre dashes (3 m on, 4.5 m off).
                            paint += Pulse(a, -0.075, 0.075, fw.x) * PulseRep(along + hash * 7.5, 3.0, 7.5, max(fw.y, 1e-3));
                            paint = saturate(paint) * lerp(0.55, 0.85, hash);   // worn paint
                            float lineFade = saturate(1.5 - pix / 0.3);          // averaged away in overviews
                            albedo = lerp(albedo, float3(0.55, 0.55, 0.53), paint * lineFade);
                            smooth = lerp(smooth, 0.3, paint * lineFade);
                        }
                    }
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog;
                inputData.bakedGI = SampleSH(N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo * _BaseColor.rgb;
                s.metallic = 0;
                s.smoothness = smooth;
                s.occlusion = 1;
                s.alpha = 1;
                s.normalTS = float3(0, 0, 1);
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
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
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
            ZWrite On ColorMask R Cull Off Offset -1, -8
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
            ZWrite On Cull Off Offset -1, -8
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
