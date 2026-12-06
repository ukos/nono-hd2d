r"""大森林・終末の大地・群青の海の背景画像を作る（make_snow_backdrop.py の一般化）。

使い方: python -I make_region_backdrops.py <パノラマのフォルダ> <出力フォルダ>
Poly Haven (CC0) の tonemapped JPG の半周（方位 180 度）を、仰角 -0.8〜35.2 度で切り出し、
空を地方ごとの夕景の階調に置き換え、地形に色味ともやをかける。空と地形の境目は縦方向の明暗の変化から求める。
  forest_slope     -> backdrop_forest.jpg
  aarfontein_dusk  -> backdrop_wasteland.jpg
  spiaggia_di_mondello -> backdrop_sea.jpg
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

Image.MAX_IMAGE_PIXELS = None
ELEV_LOW, ELEV_HIGH = -0.8, 35.2
WIDTH, HEIGHT = 2048, 512


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


CONFIGS = {
    "forest": dict(
        src="forest_slope", flip=False, dark=0.40, grad_min=0.03, sky_lum=(0.40, 0.62), sun_u=0.30, sun_gain=0.5,
        stops=[-1.0, 6.0, 14.0, 24.0, 36.0],
        colors=[[0.88, 0.66, 0.62], [0.74, 0.60, 0.70], [0.55, 0.52, 0.76], [0.40, 0.44, 0.70], [0.30, 0.36, 0.62]],
        land=[0.55, 0.70, 0.74], land_lit=[0.80, 0.86, 0.74], haze=[0.30, 0.22, 0.38], haze_amt=(0.30, 0.25), exposure=0.62,
    ),
    "wasteland": dict(
        src="aarfontein_dusk", flip=False, dark=0.0, grad_min=0.05, sky_lum=(0.30, 0.55), sun_u=0.70, sun_gain=0.9,
        stops=[-1.0, 4.0, 10.0, 20.0, 36.0],
        colors=[[0.92, 0.52, 0.46], [0.82, 0.48, 0.58], [0.50, 0.38, 0.62], [0.30, 0.28, 0.52], [0.20, 0.20, 0.42]],
        land=[0.62, 0.52, 0.58], land_lit=[0.85, 0.66, 0.60], haze=[0.30, 0.20, 0.32], haze_amt=(0.20, 0.30), exposure=0.80,
    ),
    "sea": dict(
        src="spiaggia_di_mondello", x0=0.62, flip=False, dark=0.0, grad_min=0.04, sky_lum=(0.35, 0.60), sun_u=0.12, sun_gain=0.8,
        stops=[-1.0, 5.0, 12.0, 22.0, 36.0],
        colors=[[0.92, 0.70, 0.66], [0.70, 0.62, 0.82], [0.40, 0.48, 0.80], [0.24, 0.34, 0.70], [0.16, 0.24, 0.58]],
        land=[0.62, 0.70, 0.92], land_lit=[0.90, 0.80, 0.82], haze=[0.34, 0.40, 0.66], haze_amt=(0.18, 0.28), exposure=0.85,
    ),
}


def make(cfg, panos, out):
    pano = Image.open(os.path.join(panos, cfg["src"] + ".jpg")).convert("RGB")
    w, h = pano.size
    top, bottom = (90.0 - ELEV_HIGH) / 180.0 * h, (90.0 - ELEV_LOW) / 180.0 * h
    crop = pano.resize((WIDTH, HEIGHT), Image.LANCZOS, box=(w * cfg.get("x0", 0.5), top, w, bottom))
    img = np.asarray(crop, np.float32) / 255.0
    lum = img @ np.array([0.30, 0.59, 0.11], np.float32)

    blur = np.asarray(crop.filter(ImageFilter.GaussianBlur(2.0)).convert("L"), np.float32) / 255.0
    grad = np.abs(np.diff(blur, axis=0, prepend=blur[:1]))
    edge = (grad > cfg["grad_min"]) | (blur < cfg["dark"])
    first = np.argmax(edge, axis=0).astype(np.float32)
    first[~edge.any(axis=0)] = HEIGHT
    padded = np.pad(first, 8, mode="edge")
    first = np.min(np.stack([padded[i:i + WIDTH] for i in range(17)]), axis=0)
    first = np.convolve(np.pad(first, 4, mode="edge"), np.ones(9) / 9, mode="valid")
    rows = np.arange(HEIGHT)[:, None] * np.ones((1, WIDTH))
    sky = (1.0 - smooth(-3.0, 3.0, rows - first[None, :] - 4.0)) * smooth(*cfg["sky_lum"], lum)

    elev = np.linspace(ELEV_HIGH, ELEV_LOW, HEIGHT)[:, None] * np.ones((1, WIDTH))
    u = np.ones((HEIGHT, 1)) * np.linspace(0.0, 1.0, WIDTH)[None, :]
    stops = np.array(cfg["stops"])
    colors = np.array(cfg["colors"])
    grad_col = np.stack([np.interp(elev, stops, colors[:, c]) for c in range(3)], axis=-1)
    detail = np.clip(1.0 + (lum - 0.6) * 1.1, 0.8, 1.25)
    new_sky = mix(grad_col * detail[..., None], img, np.full(lum.shape, 0.10))

    shade = smooth(0.2, 0.7, lum)
    land = img * mix(np.ones_like(img) * np.array(cfg["land"], np.float32), np.ones_like(img) * np.array(cfg["land_lit"], np.float32), shade)
    haze = np.array(cfg["haze"], np.float32)
    land = mix(land, np.ones_like(img) * haze, cfg["haze_amt"][0] + cfg["haze_amt"][1] * smooth(0.0, 14.0, elev))
    out_img = mix(land, new_sky, sky) * cfg["exposure"]

    du = (u - cfg["sun_u"]) * 180.0
    glow = np.exp(-((du / 12.0) ** 2) - ((elev - 6.0) / 5.0) ** 2)
    wide = np.exp(-((du / 42.0) ** 2) - ((elev - 6.0) / 10.0) ** 2)
    add = (glow * 0.8 + wide * 0.3)[..., None] * np.array([1.0, 0.62, 0.30], np.float32) * (0.25 + 0.75 * sky)[..., None] * cfg["sun_gain"]
    out_img = 1.0 - (1.0 - out_img) * (1.0 - np.clip(add, 0.0, 1.0))
    return Image.fromarray((np.clip(out_img, 0, 1) * 255 + 0.5).astype(np.uint8))


if __name__ == "__main__":
    for name, cfg in CONFIGS.items():
        make(cfg, sys.argv[1], None).save(os.path.join(sys.argv[2], f"backdrop_{name}.jpg"), quality=88)
