"""Fetch the Copernicus GLO-30 DEM and resample it onto the ward grid.

Source: Copernicus DEM GLO-30 (DSM), public COGs on AWS Open Data
  https://copernicus-dem-30m.s3.amazonaws.com/
Licence: Copernicus DEM licence (free use with attribution:
  "produced using Copernicus WorldDEM-30 (c) DLR e.V. 2010-2014 and (c) Airbus Defence and
  Space GmbH 2014-2018 provided under COPERNICUS by the European Union and ESA").
Note: GLO-30 is a surface model (DSM): heights include buildings and canopy at 30 m.

Outputs (unity_inputs/phase2/):
  dem_10m.tif          float32, EPSG:32643, 980x920 (bilinear from 30 m)
  dem_height_1025.r16  16-bit little-endian raw heightmap for Unity Terrain (1025x1025)
  dem_meta.json        min/max metres, source, resampling, licence
"""
import json
import math

import numpy as np
import rasterio
from rasterio.warp import Resampling, reproject

from common import CRS, H, OUT, RAW, TRANSFORM, W, bbox_lonlat

BASE = "https://copernicus-dem-30m.s3.amazonaws.com"


def tile_name(lat: int, lon: int) -> str:
    ns = "N" if lat >= 0 else "S"
    ew = "E" if lon >= 0 else "W"
    return f"Copernicus_DSM_COG_10_{ns}{abs(lat):02d}_00_{ew}{abs(lon):03d}_00_DEM"


def main():
    lon0, lat0, lon1, lat1 = bbox_lonlat(margin_m=500)
    tiles = {(math.floor(la), math.floor(lo))
             for la in (lat0, lat1) for lo in (lon0, lon1)}
    dst = np.full((H, W), np.nan, dtype=np.float32)
    used = []
    for la, lo in sorted(tiles):
        name = tile_name(la, lo)
        url = f"/vsicurl/{BASE}/{name}/{name}.tif"
        with rasterio.open(url) as src:
            tmp = np.full((H, W), np.nan, dtype=np.float32)
            reproject(rasterio.band(src, 1), tmp, dst_transform=TRANSFORM, dst_crs=CRS,
                      resampling=Resampling.bilinear, dst_nodata=np.nan)
            dst = np.where(np.isnan(dst), tmp, dst)
            used.append(name)
    if np.isnan(dst).any():
        raise SystemExit(f"DEM has {np.isnan(dst).sum()} empty pixels after mosaicking")

    profile = dict(driver="GTiff", height=H, width=W, count=1, dtype="float32",
                   crs=CRS, transform=TRANSFORM, compress="deflate")
    with rasterio.open(RAW / "dem_10m.tif", "w", **profile) as f:
        f.write(dst, 1)
    with rasterio.open(OUT / "dem_10m.tif", "w", **profile) as f:
        f.write(dst, 1)

    zmin, zmax = float(dst.min()), float(dst.max())
    # Unity Terrain heightmap: square 2^n+1, row 0 = south edge (flip north-up raster).
    from scipy.ndimage import zoom
    N = 1025
    sq = zoom(dst, (N / H, N / W), order=1)[:N, :N]
    norm = (sq - zmin) / (zmax - zmin)
    r16 = np.clip(np.round(norm * 65535), 0, 65535).astype("<u2")
    np.flipud(r16).tofile(OUT / "dem_height_1025.r16")

    meta = dict(source="Copernicus DEM GLO-30 (DSM), AWS Open Data", tiles=used,
                native_resolution_m=30, resampled_to_m=10, resampling="bilinear",
                crs=CRS, grid=[H, W], min_elev_m=round(zmin, 2), max_elev_m=round(zmax, 2),
                mean_elev_m=round(float(dst.mean()), 2),
                heightmap="dem_height_1025.r16 (uint16 LE, 1025x1025, row0=south, 0..65535 -> min..max)",
                note="DSM: includes building and canopy heights at 30 m; not a bare-earth DTM.",
                licence="Copernicus DEM licence; (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the EU and ESA")
    (OUT / "dem_meta.json").write_text(json.dumps(meta, indent=2))
    print(json.dumps(meta, indent=2))


def export_unity_bytes():
    """dem_10m.f32.bytes: float32 LE, 920 rows x 980 cols, row 0 = NORTH edge, metres a.s.l."""
    from common import ROOT
    dst = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Data" / "Phase2"
    dst.mkdir(parents=True, exist_ok=True)
    with rasterio.open(OUT / "dem_10m.tif") as f:
        f.read(1).astype("<f4").tofile(dst / "dem_10m.f32.bytes")
    import shutil
    shutil.copy(OUT / "dem_meta.json", dst / "dem_meta.json")


if __name__ == "__main__":
    if "--unity" not in __import__("sys").argv:
        main()
    export_unity_bytes()
