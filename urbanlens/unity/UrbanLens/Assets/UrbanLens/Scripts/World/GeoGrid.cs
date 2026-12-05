using UnityEngine;

namespace UrbanLens.World
{
    /// <summary>
    /// The ward grid in world space. 1 Unity unit = 1 metre. The ward bounding box
    /// (EPSG:32643, 9800 m x 9200 m, 10 m pixels, 980 x 920) is centred on the origin:
    /// x = east, z = north, y = height above the lowest DEM point (times exaggeration).
    /// Pipeline "local" coordinates are metres from the bbox south-west corner.
    /// </summary>
    public static class GeoGrid
    {
        public const int Cols = 980;
        public const int Rows = 920;
        public const float Cell = 10f;
        public const float WidthM = Cols * Cell;   // 9800
        public const float HeightM = Rows * Cell;  // 9200

        /// <summary>Pipeline local (metres from SW corner) to world XZ.</summary>
        public static Vector2 LocalToWorld(float lx, float lz) =>
            new Vector2(lx - WidthM * 0.5f, lz - HeightM * 0.5f);

        /// <summary>World XZ to texture UV (PNG row 0 = north, so v = 1 at the north edge).</summary>
        public static Vector2 WorldToUV(float x, float z) =>
            new Vector2((x + WidthM * 0.5f) / WidthM, (z + HeightM * 0.5f) / HeightM);
    }
}
