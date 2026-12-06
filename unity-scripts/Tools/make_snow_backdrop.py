r"""白嶺の雪山の背景画像を作る（make_art.py の雪山版）。

使い方: python -I make_snow_backdrop.py <lago_disola.jpg> <出力フォルダ>
Poly Haven「lago_disola」(CC0) の tonemapped JPG の山側（方位 180 度）を、仰角 -0.8〜35.2 度で切り出して
夕景の色に直し、backdrop_snow.jpg にする。空と山の境目は、縦方向の明暗の変化が大きい最初の行として求める。
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

Image.MAX_IMAGE_PIXELS = None
ELEV_LOW, ELEV_HIGH = -0.8, 35.2
WIDTH, HEIGHT = 2048, 512
SUN_U = 0.17


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def main(source, outdir):
    pano = Image.open(source).convert("RGB")
    w, h = pano.size
    top, bottom = (90.0 - ELEV_HIGH) / 180.0 * h, (90.0 - ELEV_LOW) / 180.0 * h
    crop = pano.resize((WIDTH, HEIGHT), Image.LANCZOS, box=(w / 2, top, w, bottom))
    img = np.asarray(crop, np.float32) / 255.0
    lum = img @ np.array([0.30, 0.59, 0.11], np.float32)

    # 空と地形の境目：ぼかした明暗の縦方向の変化が強い最初の行
    blur = np.asarray(crop.filter(ImageFilter.GaussianBlur(2.0)).convert("L"), np.float32) / 255.0
    grad = np.abs(np.diff(blur, axis=0, prepend=blur[:1]))
    edge = (grad > 0.03) | (blur < 0.40)  # 明暗の変化が強い所、または暗い所（森）から先は地形
    first = np.argmax(edge, axis=0).astype(np.float32)
    first[~edge.any(axis=0)] = HEIGHT
    padded = np.pad(first, 8, mode="edge")
    first = np.min(np.stack([padded[i:i + WIDTH] for i in range(17)]), axis=0)  # 隣の列より上にある所を優先（梢のすき間を空にしない）
    first = np.convolve(np.pad(first, 4, mode="edge"), np.ones(9) / 9, mode="valid")
    rows = np.arange(HEIGHT)[:, None] * np.ones((1, WIDTH))
    # 境目を少し下げ、暗い画素（森・影）は空にしない
    sky = (1.0 - smooth(-3.0, 3.0, rows - first[None, :] - 4.0)) * smooth(0.30, 0.50, lum)

    elev = np.linspace(ELEV_HIGH, ELEV_LOW, HEIGHT)[:, None] * np.ones((1, WIDTH))
    u = np.ones((HEIGHT, 1)) * np.linspace(0.0, 1.0, WIDTH)[None, :]

    stops = np.array([-1.0, 5.0, 12.0, 22.0, 36.0])
    colors = np.array([[1.00, 0.80, 0.66], [0.99, 0.76, 0.70], [0.88, 0.72, 0.86], [0.62, 0.68, 0.92], [0.46, 0.55, 0.88]])
    grad_col = np.stack([np.interp(elev, stops, colors[:, c]) for c in range(3)], axis=-1)
    detail = np.clip(1.0 + (lum - 0.62) * 1.2, 0.8, 1.25)
    new_sky = mix(grad_col * detail[..., None], img, np.full(lum.shape, 0.10))

    # 地形：夕日を浴びた雪はほんのり桃色、影と森は青紫へ。遠いほどもやをかける
    warm = np.array([1.06, 0.88, 0.86], np.float32)
    cool = np.array([0.78, 0.82, 1.02], np.float32)
    shade = smooth(0.25, 0.7, lum)
    land = img * mix(np.ones_like(img) * cool, np.ones_like(img) * warm, shade)
    haze = np.array([0.72, 0.62, 0.80], np.float32)
    land = mix(land, np.ones_like(img) * haze, 0.14 + 0.16 * smooth(0.0, 14.0, elev))

    out = mix(land, new_sky, sky)

    du = (u - SUN_U) * 180.0
    glow = np.exp(-((du / 12.0) ** 2) - ((elev - 6.0) / 5.0) ** 2)
    wide = np.exp(-((du / 42.0) ** 2) - ((elev - 6.0) / 10.0) ** 2)
    add = (glow * 0.8 + wide * 0.3)[..., None] * np.array([1.0, 0.62, 0.30], np.float32) * (0.25 + 0.75 * sky)[..., None]
    out = 1.0 - (1.0 - out) * (1.0 - np.clip(add, 0.0, 1.0))
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(outdir, "backdrop_snow.jpg"), quality=90)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
