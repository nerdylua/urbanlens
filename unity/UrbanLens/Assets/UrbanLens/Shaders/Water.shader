// Water surface (Phase 3.7). Extent = the project's own water class (per year), level from the DEM
// (pipeline/phase3/prepare_water.py). Colour = the Sentinel-2 pixel under the surface, exactly as the ground shows
// it, so the observed lake colour (turbid green/brown) is kept; the shader only adds the optics of a water surface:
// small procedural ripples (illustrative motion), a high smoothness so the studio environment and sun reflect with
// Fresnel, and a soft shoreline (class-mask fade x depth fade).
Shader "UrbanLens/Water"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Sentinel-2 RGB", 2D) = "white" {}
        _GroundMask("Class mask (B water)", 2D) = "black" {}
        _Smoothness("Smoothness", Range(0,1)) = 0.93
        _RippleScale("Ripple wavelength (m)", Float) = 24
        _RippleStrength("Ripple slope", Range(0,0.3)) = 0.05
        _RippleSpeed("Ripple speed (m/s)", Float) = 1.2
        _ShoreDepth("Shore depth fade (m)", Float) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_GroundMask); SAMPLER(sampler_GroundMask);
            float _RippleScale, _RippleStrength, _RippleSpeed, _ShoreDepth;
            #include "YearFront.hlsl"
            float _UL_WaterYear;   // 0 = the 2018 water surface, 1 = 2025 (property block, UrbanLensWorld)

            struct Attributes { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv0        : TEXCOORD1;
                half   fog        : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.uv0 = v.uv0;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Ripples: three octaves of drifting gradient noise (no straight crests). Slope by central differences;
            // each octave fades out once a pixel covers a quarter of its wavelength, so far water becomes a calm mirror.
            float2 Hash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return -1.0 + 2.0 * frac(sin(p) * 43758.5453);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(dot(Hash2(i), f), dot(Hash2(i + float2(1, 0)), f - float2(1, 0)), u.x),
                            lerp(dot(Hash2(i + float2(0, 1)), f - float2(0, 1)), dot(Hash2(i + 1), f - 1), u.x), u.y);
            }
            float2 Ripples(float2 xz, float pix)
            {
                float2 g = 0;
                float t = _Time.y * _RippleSpeed;
                const float2 drift[3] = { float2(0.8, 0.6), float2(-0.5, 0.86), float2(0.3, -0.95) };
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float L = _RippleScale * pow(0.45, k);
                    float fade = saturate((L * 0.25 - pix) / (L * 0.25 - L * 0.08));
                    if (fade <= 0) continue;
                    float2 p = (xz + drift[k] * t) / L + k * 17.3;
                    const float e = 0.05;
                    float hx = Noise(p + float2(e, 0)) - Noise(p - float2(e, 0));
                    float hz = Noise(p + float2(0, e)) - Noise(p - float2(0, e));
                    g += float2(hx, hz) / (2 * e) * fade * pow(0.6, k);
                }
                return g * _RippleStrength;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Year front: each year's water surface only on its own side.
                if (UL_FrontActive() && abs(UL_Side(i.positionWS) - _UL_WaterYear) > 0.5) discard;
                float2 xz = i.positionWS.xz;
                float2 fw = fwidth(xz);
                float pix = max(fw.x, fw.y);

                float3 s2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv0).rgb;
                float mask = SAMPLE_TEXTURE2D(_GroundMask, sampler_GroundMask, i.uv0).b;
                float a = smoothstep(0.25, 0.7, mask);

                // Depth fade: thin where the surface meets the terrain.
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float surfEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                a *= saturate((sceneEye - surfEye) / max(_ShoreDepth, 1e-3) + 0.15);
                clip(a - 0.004);

                float2 g = Ripples(xz, pix);
                float3 n = normalize(float3(-g.x, 1, -g.y));

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = float3(0, 1, 0);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog;
                inputData.bakedGI = SampleSH(float3(0, 1, 0));
                inputData.normalizedScreenSpaceUV = suv;
                inputData.shadowMask = half4(1, 1, 1, 1);

                // Body colour: lit with a flat normal, like the ground (the colour comes from below the surface,
                // so ripples must not shade it). Surface: reflection and sun glint only, from the rippled normal.
                SurfaceData s = (SurfaceData)0;
                s.albedo = s2 * _BaseColor.rgb;
                s.smoothness = 0.5; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0, 0, 1);
                half4 c = UniversalFragmentPBR(inputData, s);

                InputData rin = inputData; rin.normalWS = n; rin.bakedGI = 0;
                SurfaceData r = (SurfaceData)0;
                r.albedo = 0; r.smoothness = _Smoothness; r.occlusion = 1; r.alpha = 1; r.normalTS = float3(0, 0, 1);
                c.rgb += UniversalFragmentPBR(rin, r).rgb;
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                c.a = a;
                return c;
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
