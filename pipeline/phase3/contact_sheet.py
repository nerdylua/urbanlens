"""Contact sheets for the Phase 3 lookdev shots (Unity LookdevRunner output).

  uv run --project ../phase2 python contact_sheet.py <tag>                 -> 3x2 sheet of S1-S6
  uv run --project ../phase2 python contact_sheet.py <tag> --vs <old_tag>  -> before/after, one row per shot

Reads  unity/UrbanLens/Screenshots/lookdev/<tag>/{S1..S6.png, stats.json}
Writes reports/phase3_lookdev/<tag>.jpg (or <old>_vs_<tag>.jpg). Small JPGs, meant to be committed.
"""
import argparse
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
SHOTS = ROOT / "unity" / "UrbanLens" / "Screenshots" / "lookdev"
OUT = ROOT / "reports" / "phase3_lookdev"
TW, TH = 800, 450


def font(size):
    for name in ("segoeui.ttf", "arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def load(tag):
    d = SHOTS / tag
    stats = json.loads((d / "stats.json").read_text())
    return d, stats


def tile(d, shot, caption):
    im = Image.open(d / f"{shot['id']}.png").convert("RGB").resize((TW, TH), Image.LANCZOS)
    dr = ImageDraw.Draw(im)
    f = font(20)
    text = f"{shot['id']}  {shot['label']}  |  {shot['fps']:.0f} fps{caption}"
    dr.rectangle([0, TH - 34, TW, TH], fill=(0, 0, 0))
    dr.text((10, TH - 30), text, fill=(255, 255, 255), font=f)
    return im


def header(w, text):
    im = Image.new("RGB", (w, 44), (24, 24, 28))
    ImageDraw.Draw(im).text((12, 8), text, fill=(240, 240, 240), font=font(24))
    return im


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("tag")
    ap.add_argument("--vs")
    a = ap.parse_args()
    OUT.mkdir(parents=True, exist_ok=True)
    d, st = load(a.tag)
    if a.vs:
        d0, st0 = load(a.vs)
        rows = len(st["shots"])
        sheet = Image.new("RGB", (TW * 2, 44 + TH * rows), (0, 0, 0))
        sheet.paste(header(TW * 2, f"{a.vs}  (left)   vs   {a.tag}  (right)   [{st['quality']}, {st['resolution']}]"), (0, 0))
        for i, (s0, s1) in enumerate(zip(st0["shots"], st["shots"])):
            sheet.paste(tile(d0, s0, f"  [{a.vs}]"), (0, 44 + i * TH))
            sheet.paste(tile(d, s1, f"  [{a.tag}]"), (TW, 44 + i * TH))
        path = OUT / f"{a.vs}_vs_{a.tag}.jpg"
    else:
        sheet = Image.new("RGB", (TW * 3, 44 + TH * 2), (0, 0, 0))
        sheet.paste(header(TW * 3, f"{a.tag}   [{st['quality']}, {st['resolution']}]"), (0, 0))
        for i, s in enumerate(st["shots"][:6]):
            sheet.paste(tile(d, s, ""), ((i % 3) * TW, 44 + (i // 3) * TH))
        path = OUT / f"{a.tag}.jpg"
    sheet.save(path, quality=85)
    print(path)


if __name__ == "__main__":
    main()
