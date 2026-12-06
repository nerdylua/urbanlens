// Phase 4.1: classification layers as a holographic projection over the miniature.
// DATA: which 10 m cells are lit comes ONLY from _Classes (pipeline/phase4/prepare_holo.py: R built-up,
// G vegetation, B water, exactly the classification masks). The texture is read with Load at the cell the
// fragment lies in: no filtering, no smoothing, boundaries stay on the 10 m grid. Everything else here
// (edge glow, scanlines, sweep, pixel tiles, flicker) is STYLING: it changes how bright a lit cell is, never
// which cells are lit, and never lights an unlit cell (edge lines are drawn on the inside of lit cells).
// Grid: 980 x 920 cells of 10 m, world origin at the grid centre, +z north (GeoGrid).
Shader "UrbanLens/Hologram"
{
    Properties
    {
        _Classes("Classes (R built, G veg, B water)", 2D) = "black" {}
        _ColBuilt("Built-up colour", Color) = (1.0, 0.35, 0.22, 1)
        _ColVeg("Vegetation colour", Color) = (0.25, 1.0, 0.45, 1)
        _ColWater("Water colour", Color) = (0.2, 0.65, 1.0, 1)
        _Visible("Per-class opacity (built, veg, water, -)", Vector) = (1, 1, 1, 0)
        _Style("Style 0 glass, 1 scan, 2 pixel", Float) = 0
        _Fill("Fill opacity", Range(0, 1)) = 0.32
        _Emission("Emission (HDR, for bloom)", Float) = 1.6
        _EdgeWidth("Edge line width (px)", Float) = 1.6
        _EdgeBoost("Edge brightness", Float) = 2.5
        _ScanPeriod("Scanline period (m)", Float) = 8
        _SweepPeriod("Sweep period (s)", Float) = 9
        _Intensity("Master intensity", Range(0, 1)) = 1
        _Mode("Mode 0 classes, 1 change 2018-2025", Float) = 0
        _Change("Change (R 2018 class, G 2025 class, B boundary-adjacent)", 2D) = "black" {}
        _ChangeVis("Change groups shown (veg>built, built>veg, other, boundary-adjacent)", Vector) = (1, 1, 1, 1)
        _ColVegToBuilt("Vegetation to built-up colour", Color) = (1.0, 0.22, 0.78, 1)
        _ColBuiltToVeg("Built-up to vegetation colour", Color) = (0.2, 1.0, 0.65, 1)
        _ColOther("Other change (involves water class)", Color) = (0.72, 0.7, 0.9, 1)
        _Lens("Lens (x, z, radius m, on)", Vector) = (0, 0, 800, 0)
        _Pulse("Change pulse (interior change cells)", Range(0, 0.5)) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Hologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Classes);
            TEXTURE2D(_Change);
            #include "YearFront.hlsl"
            TEXTURE2D(_UL_Classes2018); TEXTURE2D(_UL_Classes2025);   // globals (HologramField), used while the year front is active
            CBUFFER_START(UnityPerMaterial)
                float4 _ColBuilt, _ColVeg, _ColWater, _Visible;
                float4 _ChangeVis, _ColVegToBuilt, _ColBuiltToVeg, _ColOther;
                float _Mode; float4 _Lens; float _Pulse;
                float _Style, _Fill, _Emission, _EdgeWidth, _EdgeBoost, _ScanPeriod, _SweepPeriod, _Intensity;
            CBUFFER_END

            static const float2 GridHalf = float2(4900, 4600);
            static const int2 GridSize = int2(980, 920);
            static const float Cell = 10;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                return o;
            }

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            half4 Frag(Varyings i) : SV_Target
            {
                // Continuous cell coordinates (x east, y north), one unit per 10 m cell.
                float2 g = (i.positionWS.xz + GridHalf) / Cell;
                int2 c = (int2)floor(g);
                if (any(c < 0) || any(c >= GridSize)) discard;
                // Phase 5 data lens (DataLens.cs): data only inside a circle, with a thin ring. Styling only: inside the
                // lens the lit cells are exactly as without it; the ring is drawn on every cell it crosses.
                float lensIn = 1, ring = 0;
                if (_Lens.w > 0.5)
                {
                    float ld = distance(i.positionWS.xz, _Lens.xy);
                    float lw = max(fwidth(ld), 1e-3);
                    lensIn = 1 - smoothstep(_Lens.z - 3 * lw, _Lens.z, ld);
                    ring = exp(-pow((ld - _Lens.z) / (1.4 * lw), 2));   // ~2-3 px line
                }
                float3 col = 0; float lit = 0; float4 tx = 0; float bnd = 0;
                bool dataOff = false;
                if (_Mode > 0.5)
                {
                    // Change view: a cell is lit only if its class differs between the two masks.
                    tx = LOAD_TEXTURE2D(_Change, c);
                    int from = (int)round(tx.r * 3), to = (int)round(tx.g * 3);
                    if (from == to || from == 0 || to == 0) dataOff = true;
                    else
                    {
                        bnd = step(0.5, tx.b);
                        float3 grp = float3(from == 1 && to == 2, from == 2 && to == 1, 0);
                        grp.z = 1 - grp.x - grp.y;
                        lit = dot(grp, _ChangeVis.xyz) * lerp(1, _ChangeVis.w, bnd);
                        if (lit <= 0) dataOff = true;
                        col = grp.x * _ColVegToBuilt.rgb + grp.y * _ColBuiltToVeg.rgb + grp.z * _ColOther.rgb;
                    }
                }
                else
                {
                    tx = !UL_FrontActive() ? LOAD_TEXTURE2D(_Classes, c)
                       : (UL_Side(i.positionWS) > 0.5 ? LOAD_TEXTURE2D(_UL_Classes2025, c) : LOAD_TEXTURE2D(_UL_Classes2018, c));
                    float3 w = step(0.5, tx.rgb) * _Visible.xyz;
                    lit = max(w.x, max(w.y, w.z));
                    if (lit <= 0) dataOff = true;
                    col = (w.x * _ColBuilt.rgb + w.y * _ColVeg.rgb + w.z * _ColWater.rgb) / max(w.x + w.y + w.z, 1e-4);
                }

                // Outside the lens, or an unlit cell: only the lens ring (if any) is drawn.
                if (dataOff || lensIn <= 0)
                {
                    if (ring < 0.01) discard;
                    float ra = ring * 0.35 * _Intensity;
                    return half4(float3(0.55, 0.85, 1.0) * ring * _Emission * 0.55 * _Intensity, ra);
                }
                lit *= lensIn;

                float2 f = g - c;                      // position inside the cell, 0..1
                float2 px = max(fwidth(g), 1e-5);      // cells per screen pixel

                // Edge lines on the inside of the cell, on sides whose neighbour has another class (flags from
                // prepare_holo.py: W 1, E 2, S 4, N 8).
                uint bits = (uint)round(tx.a * 15);
                float edgeD = 1e3;
                if (bits & 1u) edgeD = min(edgeD, f.x / px.x);
                if (bits & 2u) edgeD = min(edgeD, (1 - f.x) / px.x);
                if (bits & 4u) edgeD = min(edgeD, f.y / px.y);
                if (bits & 8u) edgeD = min(edgeD, (1 - f.y) / px.y);
                float edge = 1 - smoothstep(_EdgeWidth * 0.5, _EdgeWidth, edgeD);   // edgeD in screen pixels

                float cellPx = 1 / max(px.x, px.y);    // size of one 10 m cell on screen (pixels)
                float t = _Time.y;
                float fill = _Fill;
                float glow = 0;
                float edgeK = 1;
                // Close to the camera the fill thins out so the model stays readable; the outlines stay.
                float dist = distance(GetCameraPositionWS(), i.positionWS);
                fill *= lerp(0.3, 1, smoothstep(150, 900, dist));
                // Seen edge-on or from below (camera under the lifted sheet) the sheet would smear across the horizon: fade it.
                float graze = smoothstep(0.04, 0.22, normalize(GetCameraPositionWS() - i.positionWS).y);

                if (_Style > 1.5)
                {
                    // Pixel field: every lit cell is its own inset tile, so the 10 m data resolution is visible.
                    // Where cells are too small on screen to separate, the fill drops and the outlines carry the map.
                    float2 d = abs(f - 0.5);
                    float gap = 0.14, soft = 1.2 * max(px.x, px.y);
                    float tile = 1 - smoothstep(0.5 - gap - soft, 0.5 - gap + soft, max(d.x, d.y));
                    float sep = smoothstep(3, 8, cellPx);
                    fill *= lerp(0.55, 0.1 + 1.6 * tile, sep);
                    edgeK = lerp(1.3, 0.8, sep);
                }
                else if (_Style > 0.5)
                {
                    // Scan hologram: scanlines along world z, spaced ~8-16 px on screen at any distance
                    // (period doubles in powers of two), a sweep band west to east, faint flicker.
                    float per = exp2(ceil(log2(max(fwidth(i.positionWS.z), 1e-3) * 8)));
                    float sl = frac(i.positionWS.z / per);
                    float scanLine = smoothstep(0.30, 0.5, 0.5 - abs(sl - 0.5));
                    float sweepX = (frac(t / _SweepPeriod) * 1.4 - 0.2) * GridSize.x;
                    float sweep = exp(-pow((g.x - sweepX) / 30, 2));
                    fill *= (0.2 + 1.6 * scanLine) * 0.7 * (0.95 + 0.05 * sin(t * 23));
                    glow += sweep * 1.2;
                    edgeK = 1.3;
                }
                edge *= edgeK;
                if (bnd > 0)
                {
                    // Boundary-adjacent change (88.9 %, probable classifier noise): dimmed, and hatched up close.
                    float hatch = step(0.5, frac((f.x + f.y) * 2.5));
                    fill *= lerp(1.4, 0.6 + 1.6 * hatch, smoothstep(4, 10, cellPx));
                    edge *= 0.5;
                }
                else if (_Mode > 0.5) { fill *= 3.2 * (1 + _Pulse * sin(t * 2.4)); edge *= 1.6; }   // interior change: the robust part, a slow pulse

                // Glass (style 0) is the plain fill + edges; all styles share the edge line.
                // Light-like: mostly added light, only a little of the model is covered (alpha), so it reads as projected.
                float a = saturate((fill * 0.45 + edge * 0.5 + glow * 0.15) * lit) * _Intensity * graze;
                float3 e = col * _Emission * (fill * lit + edge * lit * _EdgeBoost + glow * lit) * _Intensity * graze;
                e += float3(0.55, 0.85, 1.0) * ring * _Emission * 0.55 * _Intensity;
                a = max(a, ring * 0.35 * _Intensity);
                return half4(e, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
