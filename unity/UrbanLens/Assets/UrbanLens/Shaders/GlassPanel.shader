// Phase 5.2 glass HUD panel (uGUI). Samples the blurred frame (_UL_HudBlur, HudBlurFeature) in screen space,
// tints it, and adds a top sheen, a 1 px rim, a brighter top edge and faint frost noise. Rounded corners from a
// signed distance in canvas units, so no sprites. Per-panel data comes from the vertices (GlassGraphic):
// uv0 = position in the rect (canvas units), uv1 = rect size, uv2 = (corner radius, blur mix, rim strength, -),
// colour = tint (alpha = tint strength). Without the blur (_UL_HudBlurOn = 0) the tint is drawn more opaque.
Shader "UrbanLens/GlassPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 uv2 : TEXCOORD2; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 p : TEXCOORD0; float2 size : TEXCOORD1; float4 prm : TEXCOORD2; float4 world : TEXCOORD3; };

            sampler2D _UL_HudBlur;
            float _UL_HudBlurOn;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.p = v.uv0; o.size = v.uv1; o.prm = v.uv2;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                float r = i.prm.x;
                float2 hs = i.size * 0.5;
                float2 q = abs(i.p - hs) - (hs - r);
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - r;   // < 0 inside (canvas units)
                float aa = max(fwidth(d), 1e-4);
                float inside = saturate(0.5 - d / aa);
                if (inside <= 0) discard;

                float t = saturate(i.p.y / max(i.size.y, 1));                       // 0 bottom, 1 top
                float3 col; float a;
                if (i.prm.y > 0.5)
                {
                    // Glass panel: the blurred frame behind it, tinted. Without the blur: the tint alone, more opaque.
                    float2 suv = i.pos.xy / _ScreenParams.xy;
                    #if UNITY_UV_STARTS_AT_TOP
                    suv.y = 1 - suv.y;
                    #endif
                    float3 back = tex2D(_UL_HudBlur, suv).rgb;
                    if (_UL_HudBlurOn > 0.5) { col = lerp(back, i.color.rgb, i.color.a); a = 1; }
                    else { col = i.color.rgb; a = saturate(i.color.a * 1.9 + 0.25); }
                    col += 0.06 * smoothstep(0.55, 1.0, t);                         // sheen
                    col += (Hash(floor(i.pos.xy)) - 0.5) * 0.012;                  // frost grain
                }
                else { col = i.color.rgb; a = i.color.a; }                          // pills, swatches, bars
                float3 pm = col * a;                                                // premultiplied
                float rim = saturate(1 - abs(d + 0.6 * aa) / (0.9 * aa)) * i.prm.z * (0.10 + 0.14 * smoothstep(0.75, 1.0, t));
                pm = pm * (1 - rim) + rim; a = a * (1 - rim) + rim;
                a *= inside; pm *= inside;
                #ifdef UNITY_UI_CLIP_RECT
                float clip = UnityGet2DClipping(i.world.xy, _ClipRect);
                a *= clip; pm *= clip;
                #endif
                return fixed4(pm, a);
            }
            ENDCG
        }
    }
}
