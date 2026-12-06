// Phase 4.3/4.4: shared "year front" for the year transition and the comparison wipe (Scripts/World/YearFront.cs).
// A north-south line at world x = _UL_Front.x splits the model: one side shows 2018, the other 2025.
// Only the two observed years exist; positions inside the ramp are a visual blend, not intermediate data.
// When the front is inactive (_UL_Front.y = 0) every shader keeps its normal single-year path.
#ifndef URBANLENS_YEAR_FRONT_INCLUDED
#define URBANLENS_YEAR_FRONT_INCLUDED

// x = front world x (m), y = active (0/1), z = ramp width (m, soft edge), w = year on the WEST side (0 = 2018, 1 = 2025)
float4 _UL_Front;
// Current year when the front is inactive: 0 = 2018, 1 = 2025 (UrbanLensWorld.ApplyState).
float _UL_Year;

// 0 = 2018 .. 1 = 2025 here, whether or not the front is active.
float UL_YearHere(float3 positionWS);

bool UL_FrontActive() { return _UL_Front.y > 0.5; }

// 0 = 2018 .. 1 = 2025 at this world position (soft across the ramp). Only meaningful when the front is active.
float UL_Year01(float3 positionWS)
{
    float east = saturate((positionWS.x - _UL_Front.x) / max(_UL_Front.z, 1e-3) + 0.5);
    return lerp(_UL_Front.w, 1 - _UL_Front.w, east);
}

float UL_YearHere(float3 positionWS) { return UL_FrontActive() ? UL_Year01(positionWS) : _UL_Year; }

// Hard side: 0 = 2018, 1 = 2025.
float UL_Side(float3 positionWS) { return step(0.5, UL_Year01(positionWS)); }

// Glow of the front line on surfaces near it (0..1), a few pixels wide at any distance.
float UL_FrontGlow(float3 positionWS)
{
    if (!UL_FrontActive()) return 0;
    float d = abs(positionWS.x - _UL_Front.x);
    float px = max(fwidth(positionWS.x), 1e-3);
    return exp(-pow(d / (px * 2.5 + 1.5), 2)) + 0.25 * exp(-pow(d / (px * 18 + 12), 2));
}

#endif

#ifndef URBANLENS_YEAR_FRONT_GROW
#define URBANLENS_YEAR_FRONT_GROW
// Buildings in the "new since 2018" set (isNew = 1) grow from their base on the 2025 side of the front and are
// flat (and clipped) on the 2018 side. Persistent buildings and an inactive front: unchanged (g = 1).
// baseY = the building's base height (BuildingField uv1.x). Returns the grow factor g in 0..1.
float UL_Grow(inout float3 positionWS, float baseY, float isNew)
{
    if (isNew < 0.5 || !UL_FrontActive()) return 1;
    float g = smoothstep(0, 1, UL_Year01(positionWS));
    positionWS.y = baseY + (positionWS.y - baseY) * g;
    return g;
}
#endif
