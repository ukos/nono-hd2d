r"""遠景の背景画像と、波打ち際の泡の模様を作る。

使い方: python -I make_art.py <bell_park_pier.jpg> <出力フォルダ>

- backdrop_evening.jpg: Poly Haven「bell_park_pier」(CC0) の tonemapped JPG (8192x4096) から、
  方位 180 度・仰角 -0.8〜35.2 度を切り出し、左右反転して夕景の色にしたもの。
- foam_lace.png: 写真ではなく、この場で計算して作るつなぎ目のないレース状の泡の模様。
"""
import os
import sys

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ELEV_LOW, ELEV_HIGH = -0.8, 35.2
WIDTH, HEIGHT = 2048, 512  # 2のべき乗にして圧縮が効くようにする（板の側で縦横比を戻す）


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def backdrop(source):
    pano = Image.open(source).convert("RGB")
    w, h = pano.size
    top, bottom = (90.0 - ELEV_HIGH) / 180.0 * h, (90.0 - ELEV_LOW) / 180.0 * h
    crop = pano.resize((WIDTH, HEIGHT), Image.LANCZOS, box=(w / 2, top, w, bottom))
    img = np.asarray(crop.transpose(Image.FLIP_LEFT_RIGHT), np.float32) / 255.0

    elev = np.linspace(ELEV_HIGH, ELEV_LOW, HEIGHT)[:, None] * np.ones((1, WIDTH))
    u = np.ones((HEIGHT, 1)) * np.linspace(0.0, 1.0, WIDTH)[None, :]
    lum = img @ np.array([0.30, 0.59, 0.11], np.float32)
    blue = np.clip((img[..., 2] - img[..., 0]) * 3.0, 0.0, 1.0)
    sky = smooth(0.46, 0.64, lum)

    # 空：雲の明暗は写真のまま、色を夕焼けの階調に置き換える
    stops = np.array([-1.0, 4.0, 10.0, 18.0, 36.0])
    colors = np.array([[1.00, 0.66, 0.40], [1.00, 0.67, 0.44], [0.97, 0.67, 0.62], [0.70, 0.62, 0.80], [0.40, 0.45, 0.72]])
    grad = np.stack([np.interp(elev, stops, colors[:, c]) for c in range(3)], axis=-1)
    detail = np.clip(1.0 + (lum - 0.74) * 1.5, 0.62, 1.2)
    new_sky = mix(grad * detail[..., None], img, np.full(lum.shape, 0.12))

    # 陸：赤紫寄りに沈め、遠い山ほど夕もやをかける
    land = img * np.array([1.02, 0.80, 0.82], np.float32)
    haze = np.array([0.55, 0.40, 0.52], np.float32)
    land = mix(land, np.ones_like(img) * haze, 0.12 + 0.42 * blue)

    out = mix(land, new_sky, sky)

    # 丘の向こうに沈む夕日の光（左寄り）
    du = (u - SUN_U) * 180.0
    glow = np.exp(-((du / 11.0) ** 2) - ((elev - 8.0) / 5.0) ** 2)
    wide = np.exp(-((du / 38.0) ** 2) - ((elev - 6.0) / 9.0) ** 2)
    light = glow * 0.75 + wide * 0.28
    add = light[..., None] * np.array([1.0, 0.56, 0.20], np.float32) * (0.18 + 0.82 * sky)[..., None]
    out = 1.0 - (1.0 - out) * (1.0 - np.clip(add, 0.0, 1.0))
    return Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8))


SUN_U = 0.19


def worley(px, py, cells, seed):
    """周期的な Worley ノイズ。1番目と2番目に近い点までの距離を返す（単位はセル）。"""
    rng = np.random.default_rng(seed)
    pts = 0.15 + 0.7 * rng.random((cells, cells, 2))  # 点どうしが近すぎると帯が太るので寄せる
    x, y = px * cells, py * cells
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    f1 = np.full(px.shape, 9.0)
    f2 = np.full(px.shape, 9.0)
    for ox in (-1, 0, 1):
        for oy in (-1, 0, 1):
            cx, cy = ix + ox, iy + oy
            p = pts[cx % cells, cy % cells]
            d = np.hypot(cx + p[..., 0] - x, cy + p[..., 1] - y)
            closer = d < f1
            f2 = np.where(closer, f1, np.minimum(f2, d))
            f1 = np.where(closer, d, f1)
    return f1, f2


def periodic_noise(px, py, cells, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((cells, cells))
    x, y = px * cells, py * cells
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = g[ix % cells, iy % cells], g[(ix + 1) % cells, iy % cells]
    c, d = g[ix % cells, (iy + 1) % cells], g[(ix + 1) % cells, (iy + 1) % cells]
    return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy


def foam(size=512):
    t = (np.arange(size) + 0.5) / size
    px, py = np.meshgrid(t, t)
    wx = px + (periodic_noise(px, py, 6, 1) - 0.5) * 0.065 + (periodic_noise(px, py, 19, 2) - 0.5) * 0.014
    wy = py + (periodic_noise(px, py, 6, 3) - 0.5) * 0.065 + (periodic_noise(px, py, 19, 4) - 0.5) * 0.014
    lace = np.zeros_like(px)
    # 大きな網目、中くらいの網目、細かい泡の順に重ねる
    for cells, width, strength, seed in ((6, 0.17, 1.0, 11), (13, 0.15, 0.75, 12), (29, 0.14, 0.45, 13)):
        f1, f2 = worley(wx % 1.0, wy % 1.0, cells, seed)
        lace = np.maximum(lace, (1.0 - smooth(0.02, width, f2 - f1)) * strength)
    f1, _ = worley(wx % 1.0, wy % 1.0, 47, 14)
    bubbles = (1.0 - smooth(0.18, 0.34, f1)) * smooth(0.52, 0.75, periodic_noise(px, py, 9, 5))
    density = 0.55 + 0.75 * periodic_noise(px, py, 5, 6)
    out = np.clip(np.maximum(lace * density, bubbles * 0.9), 0, 1)
    return Image.fromarray((out * 255 + 0.5).astype(np.uint8), "L")


if __name__ == "__main__":
    src, outdir = sys.argv[1], sys.argv[2]
    backdrop(src).save(os.path.join(outdir, "backdrop_evening.jpg"), quality=90)
    foam().save(os.path.join(outdir, "foam_lace.png"))
