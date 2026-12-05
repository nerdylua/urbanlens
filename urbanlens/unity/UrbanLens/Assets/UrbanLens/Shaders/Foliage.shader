// Trees (Phase 3.6): one shader for every tree LOD so wind and lighting match across LOD switches.
//   - alpha-clipped albedo + tangent-space normal map (near/mid meshes), or
//   - _IMPOSTOR: atlas whose normal map is stored in the card's own frame (image right, image up, toward viewer),
//     see pipeline/phase3/prep_impostor.py. Card mesh: normal = facing, tangent.xyz = image right, B = cross(N,T)*w.
// Wind is illustrative: a slow whole-tree sway that grows with height, plus small leaf flutter, phased per tree.
Shader "UrbanLens/Foliage"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [MainTexture] _BaseMap("Albedo (A = alpha)", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.4
        _Smoothness("Smoothness", Range(0,1)) = 0.15
        _Translucency("Back-light translucency", Range(0,1)) = 0.35
        _WindStrength("Wind sway (m at 20 m height)", Float) = 0.25
        _WindFlutter("Leaf flutter (m)", Float) = 0.04
        _TreeHeight("Tree height (m)", Float) = 19.5
        [Toggle(_IMPOSTOR)] _Impostor("Impostor atlas mode", Float) = 0
        [Toggle] _IsLeaf("Leaf material (flutter)", Float) = 1
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST; half4 _BaseColor;
        half _BumpScale, _Cutoff, _Smoothness, _Translucency;
        float _WindStrength, _WindFlutter, _TreeHeight, _IsLeaf;
    CBUFFER_END
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

    // Object-space wind offset. Per-tree phase from the instance's world position.
    float3 Wind(float3 posOS)
    {
        float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
        float phase = dot(origin.xz, float2(0.013, 0.021));
        float t = _Time.y;
        float h = saturate(posOS.y / max(_TreeHeight, 1));
        float bend = h * h;
        float2 dir = normalize(float2(0.8, 0.6));        // prevailing wind (illustrative)
        float sway = sin(t * 0.9 + phase) * 0.7 + sin(t * 2.1 + phase * 1.7) * 0.3;
        float3 off = float3(dir.x, 0, dir.y) * (sway * _WindStrength * bend);
        float fl = sin(t * 7.0 + dot(posOS, float3(1.7, 2.3, 1.1)) + phase * 3.0);
        off += float3(fl, fl * 0.5, -fl) * (_WindFlutter * _IsLeaf * h);
        // Object space is scaled per instance; keep the motion in metres.
        float s = length(UNITY_MATRIX_M._m00_m10_m20);
        return off / max(s, 1e-3);
    }

    void Clip(float2 uv)
    {
        half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a * _BaseColor.a;
        clip(a - _Cutoff);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _IMPOSTOR
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 tangentWS  : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half   fog        : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 pos = v.positionOS.xyz + Wind(v.positionOS.xyz);
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                clip(tex.a - _Cutoff);
                float3 N = normalize(i.normalWS);
                float3 T = normalize(i.tangentWS.xyz);
                float3 B = cross(N, T) * i.tangentWS.w;
                float3 nWS;
            #if defined(_IMPOSTOR)
                // Atlas normal is already in the card frame (right, up, toward viewer).
                float3 c = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv).rgb * 2 - 1;
                nWS = normalize(T * c.x + B * c.y + N * c.z);
            #else
                if (!front) { N = -N; }
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                nWS = normalize(mul(nTS, float3x3(T, B, N)));
            #endif

                InputData d = (InputData)0;
                d.positionWS = i.positionWS; d.normalWS = nWS;
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                d.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                d.fogCoord = i.fog; d.bakedGI = SampleSH(nWS);
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                d.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = tex.rgb; s.alpha = 1; s.smoothness = _Smoothness; s.occlusion = 1; s.normalTS = float3(0, 0, 1);
                half4 col = UniversalFragmentPBR(d, s);

                // Thin leaves: some sunlight passes through when the sun is behind them.
                Light L = GetMainLight(d.shadowCoord);
                half back = saturate(dot(-L.direction, d.viewDirectionWS)) * saturate(-dot(nWS, L.direction) + 0.3);
                col.rgb += tex.rgb * L.color * (L.shadowAttenuation * back * _Translucency * _IsLeaf);
                col.rgb = MixFog(col.rgb, d.fogCoord);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz + Wind(v.positionOS.xyz));
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - posWS);
            #else
                float3 ld = _LightDirection;
            #endif
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, ld));
                o.positionCS = ApplyShadowClamping(o.positionCS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }
            half4 Frag(V i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz + Wind(v.positionOS.xyz));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half Frag(V i) : SV_Target { Clip(i.uv); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; };
            V Vert(A v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz + Wind(v.positionOS.xyz));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 Frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                Clip(i.uv);
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                return half4(NormalizeNormalPerPixel(n), 0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
