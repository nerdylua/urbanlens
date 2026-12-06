"""Per-year dry-season NDVI on the ward grid, for placing display trees.

Same scenes as fetch_s2_rgb.py (read from s2_meta.json), Earth Search assets "red" (B04) and
"nir" (B08), 10 m. Per-pixel median of per-scene NDVI. Output: unity_inputs/phase2/ndvi_{year}.npy
(float32, 920x980, row 0 = north) and a preview PNG.
This is a display input only (tree density). Classification NDVI lives in the GEE pipeline.
"""
import json

import numpy as np
import rasterio
from PIL import Image
from pystac_client import Client
from rasterio.warp import Resampling, reproject

from common import CRS, H, OUT, TRANSFORM, W

STAC = "https://earth-search.aws.element84.com/v1"


def band(href):
    dst = np.full((H, W), np.nan, dtype=np.float32)
    with rasterio.open(href) as src:
        reproject(rasterio.band(src, 1), dst, dst_transform=TRANSFORM, dst_crs=CRS,
                  resampling=Resampling.bilinear, src_nodata=0, dst_nodata=np.nan)
    return dst


def main():
    meta = json.loads((OUT / "s2_meta.json").read_text())
    col = Client.open(STAC).get_collection("sentinel-2-l2a")
    for year in ("2018", "2025"):
        stack = []
        for sc in meta[year]:
            it = col.get_item(sc["id"])
            red, nir = band(it.assets["red"].href), band(it.assets["nir"].href)
            stack.append((nir - red) / (nir + red + 1e-6))
            print(year, sc["id"], flush=True)
        ndvi = np.nanmedian(np.stack(stack), axis=0).astype(np.float32)
        np.save(OUT / f"ndvi_{year}.npy", ndvi)
        Image.fromarray((np.clip(ndvi, 0, 0.8) / 0.8 * 255).astype(np.uint8)).save(OUT / f"ndvi_{year}_preview.png")
        print(year, "percentiles", np.nanpercentile(ndvi, [50, 75, 90, 95, 99]).round(3), flush=True)


if __name__ == "__main__":
    main()
