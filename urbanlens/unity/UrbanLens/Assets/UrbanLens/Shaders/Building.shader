// Facades and roofs for the Overture footprint extrusions (Phase 3.3). ILLUSTRATIVE appearance:
// storeys (3.2 m, matching the illustrative heights), windows, slab bands, palette and roof types are generic
// Bengaluru-style dressing chosen by a per-building hash, not observed facts about any building.
//
// Mesh contract (BuildingField.cs):
//   color.r  per-building hash        color.g height source / 2     color.b in ward
//   color.a  part: 1 = building, 0.5 = rooftop stair room, 0 = water tank
//   uv0      walls: (perimeter m, height above base m); roofs: world (x, z)
//   uv1      (base y, roof height above base) — also used by the Phase 4 growth animation (YearFront.hlsl UL_Grow)
// Phase 4.3: _UL_New = 1 (property block on the "new since 2018" renderers) makes a building rise or sink with the
// year front. Shadow, depth and depth-normal passes are custom so they follow the same vertex change.
//   uv2      walls: (distance along this edge m, edge length m); roofs/caps: (0, -1)
Shader "UrbanLens/Building"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Unused (URP passes)", 2D) = "white" {}
        _Smoothness("Wall smoothness", Range(0,1)) = 0.18
        _Palette("Facade palette (16x1)", 2D) = "white" {}
        _FacadeDetail("Facade detail (neutral, mean 0.5)", 2D) = "gray" {}
        _FacadeNormal("Facade normal", 2D) = "bump" {}
        _RoofAlbedo("Roof albedo", 2D) = "gray" {}
        _RoofNormal("Roof normal", 2D) = "bump" {}
        _DetailScale("Facade detail metres per tile", Float) = 4
        _RoofScale("Roof metres per tile", Float) = 6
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
            #include "YearFront.hlsl"
            float _UL_New;

            TEXTURE2D(_Palette);       SAMPLER(sampler_Palette);
            TEXTURE2D(_FacadeDetail);  SAMPLER(sampler_FacadeDetail);
            TEXTURE2D(_FacadeNormal);  SAMPLER(sampler_FacadeNormal);
            TEXTURE2D(_RoofAlbedo);    SAMPLER(sampler_RoofAlbedo);
            TEXTURE2D(_RoofNormal);    SAMPLER(sampler_RoofNormal);
            float _DetailScale, _RoofScale;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : TEXCOORD2;
                float2 uv0        : TEXCOORD3;
                float2 uv1        : TEXCOORD4;
                float2 uv2        : TEXCOORD5;
                half   fog        : TEXCOORD6;
                float  grow       : TEXCOORD7;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 pw = TransformObjectToWorld(v.positionOS.xyz);
                o.grow = UL_Grow(pw, v.uv1.x, _UL_New);
                VertexPositionInputs p = GetVertexPositionInputs(TransformWorldToObject(pw));
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color; o.uv0 = v.uv0; o.uv1 = v.uv1; o.uv2 = v.uv2;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float H1(float x) { return frac(sin(x * 127.1 + 311.7) * 43758.5453); }
            float H2(float2 x) { return frac(sin(dot(x, float2(127.1, 311.7))) * 43758.5453); }

            // Box pulse in [a, b] for coordinate x, filtered by the pixel footprint w (no shimmering at distance).
            float Pulse(float x, float a, float b, float w)
            {
                w = max(w, 1e-4);
                return saturate((min(x + w * 0.5, b) - max(x - w * 0.5, a)) / w);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                clip(i.grow - 0.02);
                float3 N = normalize(i.normalWS);
                float hash = i.color.r;
                float part = i.color.a;
                float roofH = i.uv1.y;                       // roof height above base (m)
                bool isTop = N.y > 0.5;

                float3 albedo; float smooth = _Smoothness; float3 nTS = float3(0, 0, 1); float occl = 1;
                float3 T = normalize(cross(float3(0, 1, 0), N + float3(1e-4, 0, 0)));   // wall tangent (horizontal)
                float3 B = float3(0, 1, 0);

                // Facade colour from the palette (illustrative).
                float3 wallCol = SAMPLE_TEXTURE2D(_Palette, sampler_Palette, float2((floor(hash * 16) + 0.5) / 16, 0.5)).rgb;

                if (part < 0.25)
                {
                    // Black polyethylene water tank: dark, ribbed.
                    float rib = 0.5 + 0.5 * sin(i.positionWS.y * 25.0);
                    albedo = float3(0.035, 0.035, 0.038) * (0.85 + 0.3 * rib);
                    smooth = 0.42;
                }
                else if (isTop)
                {
                    T = float3(1, 0, 0); B = float3(0, 0, 1);
                    float2 ruv = i.uv0 / _RoofScale;
                    float3 conc = SAMPLE_TEXTURE2D(_RoofAlbedo, sampler_RoofAlbedo, ruv).rgb;
                    nTS = UnpackNormal(SAMPLE_TEXTURE2D(_RoofNormal, sampler_RoofNormal, ruv));
                    // Weathered RCC slab, slightly varied per building.
                    albedo = conc * lerp(0.85, 1.1, H1(hash * 91.7)) * float3(1.0, 0.98, 0.95);
                    smooth = 0.12;
                    // Small single-storey buildings: some corrugated metal sheet roofs.
                    if (roofH < 5.0 && H1(hash * 17.3) < 0.35 && part > 0.75)
                    {
                        float k = H1(hash * 5.1);
                        float3 sheet = k < 0.4 ? float3(0.34, 0.42, 0.50) : (k < 0.75 ? float3(0.58, 0.60, 0.61) : float3(0.50, 0.30, 0.20));
                        float ridge = sin(i.uv0.x * 6.2831 / 0.18);
                        albedo = sheet * (0.9 + 0.1 * ridge);
                        nTS = normalize(float3(0.35 * cos(i.uv0.x * 6.2831 / 0.18), 0, 1));
                        smooth = 0.45;
                    }
                }
                else
                {
                    float u = i.uv0.x, v = i.uv0.y;
                    float2 duv = fwidth(float2(i.uv2.x, v));
                    float pix = max(duv.x, duv.y);
                    // Plaster detail (luminance only, so the palette hue is kept).
                    float2 duvDetail = float2(u, v) / _DetailScale;
                    float detail = SAMPLE_TEXTURE2D(_FacadeDetail, sampler_FacadeDetail, duvDetail).r * 2.0;
                    nTS = UnpackNormal(SAMPLE_TEXTURE2D(_FacadeNormal, sampler_FacadeNormal, duvDetail));
                    nTS.xy *= 0.6;
                    albedo = wallCol * lerp(1.0, detail, 0.55);

                    // Rain streaks from the roof edge and splash dirt near the ground.
                    float streak = H2(float2(floor(u * 1.3), floor(hash * 50)));
                    float fromTop = saturate((roofH - v) / max(roofH, 1));
                    albedo *= 1.0 - 0.18 * streak * saturate(1.0 - fromTop * 2.5);
                    albedo *= lerp(0.72, 1.0, saturate((v - 0.6) / 1.4));

                    float storeyV = v - 1.0;                  // base is sunk 1 m into the ground
                    bool belowRoof = v < roofH - 0.05;
                    if (part > 0.75 && belowRoof && storeyV > 0)
                    {
                        float storey = floor(storeyV / 3.2);
                        float ly = storeyV - storey * 3.2;
                        // Slab edge / sunshade band at each floor level, with its shadow line under it.
                        float band = Pulse(ly, 3.02, 3.2, duv.y) + Pulse(ly, 0.0, 0.08, duv.y);
                        float shade = Pulse(ly, 2.55, 3.02, duv.y) * 0.18;
                        // Windows centred on each wall edge.
                        float spacing = roofH > 30 ? 2.4 : 3.1;
                        float len = i.uv2.y;
                        float n = max(0, floor((len - 1.0) / spacing));
                        float x = i.uv2.x - (len - n * spacing) * 0.5;
                        float idx = floor(x / spacing);
                        float lx = x - idx * spacing;
                        float inRange = (idx >= 0 && idx < n) ? 1 : 0;
                        float ww = roofH > 30 ? 0.42 : 0.26;   // half of the free margin
                        float win = inRange * Pulse(lx, spacing * ww, spacing * (1 - ww), duv.x) * Pulse(ly, 0.85, 2.35, duv.y);
                        // Ground floor of some buildings: rolling shutters instead of windows.
                        bool shop = storey < 0.5 && H1(hash * 3.7) < 0.3;
                        float wseed = H2(float2(idx + storey * 31, hash * 97));
                        float3 glass = lerp(float3(0.045, 0.05, 0.055), float3(0.10, 0.11, 0.10), wseed);
                        if (wseed > 0.82) glass = wallCol * 0.55;       // curtains / closed panels
                        float3 shutter = float3(0.42, 0.43, 0.44) * (0.85 + 0.15 * sin(ly * 6.2831 / 0.12));
                        float3 opening = shop ? shutter : glass;
                        // Far away the pattern is averaged instead of aliased.
                        float detailFade = saturate(1.6 - pix * 2.0);
                        float3 near = albedo;
                        near = lerp(near, near * 0.82, band);
                        near *= 1.0 - shade;
                        near = lerp(near, opening, win);
                        float3 avg = lerp(albedo * 0.93, opening, 0.26);
                        albedo = lerp(avg, near, detailFade);
                        smooth = lerp(smooth, shop ? 0.3 : 0.82, win * detailFade);
                        occl = lerp(occl, 0.6, win * detailFade);   // recessed openings
                    }
                    else if (part > 0.25 && part < 0.75)
                    {
                        // Stair room (uv0.y is its own local height): plain plaster, one door on a hash-chosen side.
                        float door = Pulse(i.uv2.x - (i.uv2.y * 0.5), -0.45, 0.45, duv.x) * Pulse(v, 0.0, 2.1, duv.y);
                        door *= step(0.5, H2(float2(floor(u), hash)));
                        albedo = lerp(albedo, float3(0.18, 0.12, 0.08), door);
                    }
                }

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
                s.smoothness = smooth;
                s.occlusion = occl;
                s.alpha = 1;
                s.normalTS = nTS;
                half4 c = UniversalFragmentPBR(inputData, s);
                c.rgb = MixFog(c.rgb, inputData.fogCoord);
                return c;
            }
            ENDHLSL
        }

        // Custom shadow / depth passes: same grow transform as ForwardLit, so rising buildings cast matching
        // shadows and hidden ones leave no SSAO or depth-of-field ghosts.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YearFront.hlsl"
            float _UL_New;
            struct GA { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct GV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float grow : TEXCOORD1; };
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            GV SVert(GA v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                GV o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.grow = UL_Grow(p, v.uv1.x, _UL_New);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - p);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, o.normalWS, ld));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }
            half4 SFrag(GV i) : SV_Target { clip(i.grow - 0.02); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YearFront.hlsl"
            float _UL_New;
            struct GA { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct GV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float grow : TEXCOORD1; };
            GV DVert(GA v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                GV o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.grow = UL_Grow(p, v.uv1.x, _UL_New);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }
            half DFrag(GV i) : SV_Target { clip(i.grow - 0.02); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DVert
            #pragma fragment NFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "YearFront.hlsl"
            float _UL_New;
            struct GA { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct GV { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float grow : TEXCOORD1; };
            GV DVert(GA v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                GV o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.grow = UL_Grow(p, v.uv1.x, _UL_New);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }
            half4 NFrag(GV i) : SV_Target { clip(i.grow - 0.02); return half4(NormalizeNormalPerPixel(normalize(i.normalWS)), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
