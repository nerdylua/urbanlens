"""Fetch Sentinel-2 L2A true-colour imagery for 2018 and 2025 onto the ward grid.

Source: Element 84 Earth Search STAC (Sentinel-2 L2A COGs on AWS Open Data, no login),
  collection "sentinel-2-l2a", asset "visual" (TCI: B4/B3/B2, 10 m, 8-bit).
Window: same dry season as the classification (Jan 1 - Mar 31) for each year.
Compositing: per-pixel median of the clearest scenes (scene cloud cover < MAX_CLOUD),
  which removes residual clouds. This is a display texture only; it is NOT the GEE
  surface-reflectance composite used for classification.
Licence: Copernicus Sentinel data [year], processed by ESA (free, attribution).

Outputs (unity_inputs/phase2/): s2_rgb_{year}.png (980x920) and s2_rgb_{year}_2x.png
(1960x1840, Lanczos upsample for smoother close-ups), s2_meta.json.
"""
import json
import sys

import numpy as np
import rasterio
from PIL import Image
from pystac_client import Client
from rasterio.warp import Resampling, reproject

from common import CRS, H, OUT, TRANSFORM, W, bbox_lonlat

STAC = "https://earth-search.aws.element84.com/v1"
MAX_CLOUD = 10
MAX_SCENES = 6
PERIODS = {2018: "2018-01-01/2018-03-31", 2025: "2025-01-01/2025-03-31"}


def fetch_year(year: int):
    client = Client.open(STAC)
    items = list(client.search(collections=["sentinel-2-l2a"], bbox=bbox_lonlat(200),
                               datetime=PERIODS[year],
                               query={"eo:cloud_cover": {"lt": MAX_CLOUD}}).items())
    items.sort(key=lambda it: it.properties.get("eo:cloud_cover", 100))
    # Keep one item per date (avoid duplicate processing-baseline copies).
    seen, chosen = set(), []
    for it in items:
        d = it.datetime.date()
        if d in seen or "visual" not in it.assets:
            continue
        seen.add(d)
        chosen.append(it)
        if len(chosen) >= MAX_SCENES:
            break
    if not chosen:
        raise SystemExit(f"No scenes for {year}")

    stack = []
    for it in chosen:
        dst = np.zeros((3, H, W), dtype=np.uint8)
        with rasterio.open(it.assets["visual"].href) as src:
            for b in range(3):
                reproject(rasterio.band(src, b + 1), dst[b], dst_transform=TRANSFORM,
                          dst_crs=CRS, resampling=Resampling.bilinear, dst_nodata=0)
        valid = dst.sum(axis=0) > 0
        arr = dst.astype(np.float32)
        arr[:, ~valid] = np.nan
        stack.append(arr)
        print(f"  {year} {it.id} cloud={it.properties.get('eo:cloud_cover'):.2f} valid={valid.mean():.3f}", flush=True)

    med = np.nanmedian(np.stack(stack), axis=0)
    if np.isnan(med).any():
        print(f"  warning: {np.isnan(med).sum()} px uncovered", flush=True)
    med = np.nan_to_num(med).clip(0, 255).astype(np.uint8)
    img = Image.fromarray(np.moveaxis(med, 0, -1), "RGB")
    img.save(OUT / f"s2_rgb_{year}.png")
    img.resize((W * 2, H * 2), Image.LANCZOS).save(OUT / f"s2_rgb_{year}_2x.png")
    return [dict(id=it.id, date=str(it.datetime.date()),
                 cloud_cover=it.properties.get("eo:cloud_cover")) for it in chosen]


def main():
    years = [int(a) for a in sys.argv[1:]] or list(PERIODS)
    meta_path = OUT / "s2_meta.json"
    meta = json.loads(meta_path.read_text()) if meta_path.exists() else {}
    meta.update(source="Earth Search STAC sentinel-2-l2a 'visual' (TCI) COGs, AWS Open Data",
                compositing=f"per-pixel median of up to {MAX_SCENES} scenes with eo:cloud_cover < {MAX_CLOUD}%",
                purpose="display texture only; classification used the GEE S2_SR_HARMONIZED composite",
                licence="Contains modified Copernicus Sentinel data [2018, 2025], processed by ESA")
    for y in years:
        meta[str(y)] = fetch_year(y)
    meta_path.write_text(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
