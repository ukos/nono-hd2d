r"""灼砂の砂漠の背景（backdrop_desert.jpg）。青空、うねる砂丘、ピラミッド、遠いオアシスのヤシ。計算で作る。
使い方: python -I make_desert_backdrop.py <出力フォルダ>（2048x512、横180度×縦36度、仰角 -0.8〜35.2）"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
W, H = 2048, 512
LO, HI = -0.8, 35.2
def row_of(e): return (HI - e) / (HI - LO) * H
def col_of(a): return a / 180.0 * W
def noise(shape, scale, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((max(2, int(shape[0] / scale)), max(2, int(shape[1] / scale)))).astype(np.float32)
    return np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((shape[1], shape[0]), Image.BICUBIC), np.float32) / 255.0

def sky():
    rows = np.arange(H)[:, None] * np.ones((1, W))
    e = HI - rows / H * (HI - LO)
    stops = np.array([-1.0, 4.0, 12.0, 24.0, 36.0])
    cols = np.array([[0.93, 0.86, 0.70], [0.80, 0.84, 0.88], [0.55, 0.74, 0.93], [0.36, 0.60, 0.90], [0.28, 0.52, 0.88]])
    base = np.stack([np.interp(e, stops, cols[:, c]) for c in range(3)], -1).astype(np.float32)
    n = 0.6 * noise((H, W), 70, 4) + 0.4 * noise((H, W), 22, 5)
    cloud = np.clip((n - 0.58) * 3.0, 0, 1) * np.clip((e - 8) / 12, 0, 1) * 0.6
    return base * (1 - cloud[..., None]) + np.array([1, 1, 1], np.float32) * cloud[..., None]

def dunes(img, seed, e0, amp, col, shade, haze):
    rng = np.random.default_rng(seed)
    xs = np.linspace(0, 1, W)
    y = np.zeros(W)
    for k, a in ((1.5, 1.0), (3.2, 0.6), (7.0, 0.25), (15.0, 0.08)):
        y += a * np.sin(xs * k * 6.283 + rng.random() * 6.28)
    y = e0 + y / 1.9 * amp
    # 風下側（右）の斜面を少し暗くする：高さの傾きで陰影
    slope = np.gradient(y)
    top = row_of(y)
    rows = np.arange(H)[:, None]
    mask = np.clip((rows - top[None, :]) / 1.6 + 0.5, 0, 1)[..., None]
    c = np.array(col, np.float32) * (1.0 + np.clip(-slope * 90, -0.3, 0.25))[None, :, None]
    c = c * (1 - haze) + np.array([0.86, 0.82, 0.72], np.float32) * haze
    # 砂の細かい波紋
    rip = (noise((H, W), 5, seed) - 0.5) * 0.05
    return img * (1 - mask) + (c + rip[..., None]) * mask

def pyramid(img, az, base_e, half_w, height_e, haze):
    S = 2
    layer = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    cx, by = col_of(az) * S, row_of(base_e) * S
    hw, hh = col_of(half_w) * S, (row_of(base_e) - row_of(base_e + height_e)) * S
    apex = (cx - hw * 0.08, by - hh)
    left, right = (cx - hw, by), (cx + hw, by)
    mid = (cx + hw * 0.06, by + hh * 0.02)
    lit = (232, 196, 140); shade = (150, 118, 84)
    d.polygon([apex, left, mid], fill=lit + (255,))
    d.polygon([apex, mid, right], fill=shade + (255,))
    # 石の段（横線）
    n = 34
    for i in range(1, n):
        t = i / n
        y = by - hh * t
        xl = left[0] + (apex[0] - left[0]) * t; xr = right[0] + (apex[0] - right[0]) * t
        d.line([(xl, y), (xr, y)], fill=(120, 92, 62, 70), width=1)
    lay = layer.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.6))
    a = np.asarray(lay, np.float32) / 255.0
    rgb = a[..., :3]
    tex = (noise((H, W), 3, 8) - 0.5) * 0.10
    rgb = rgb * (1 + tex[..., None])
    rgb = rgb * (1 - haze) + np.array([0.80, 0.78, 0.74], np.float32) * haze
    m = a[..., 3:4]
    return img * (1 - m) + rgb * m

def palms(img, az0, az1, e, n, seed):
    rng = np.random.default_rng(seed)
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)); d = ImageDraw.Draw(pil)
    for i in range(n):
        x = col_of(rng.uniform(az0, az1)); y = row_of(e + rng.uniform(-0.2, 0.3)); h = rng.uniform(26, 46)
        d.line([(x, y), (x + rng.uniform(-4, 4), y - h)], fill=(110, 84, 50), width=3)
        top = (x, y - h)
        for k in range(8):
            ang = k * 0.785 + rng.uniform(-0.2, 0.2); L = rng.uniform(16, 26)
            d.line([top, (top[0] + np.cos(ang) * L, top[1] + np.sin(ang) * L * 0.55 + 4)], fill=(98, 136, 52), width=3)
    pil = pil.filter(ImageFilter.GaussianBlur(0.8))
    return np.asarray(pil, np.float32) / 255.0

def main(out):
    img = sky()
    img = dunes(img, 11, 3.0, 2.4, [0.92, 0.78, 0.52], 0, 0.55)
    img = pyramid(img, 118, 2.4, 9.0, 11.5, 0.30)
    img = pyramid(img, 150, 2.6, 4.2, 5.0, 0.48)
    img = dunes(img, 12, 1.2, 1.8, [0.95, 0.80, 0.52], 0, 0.30)
    img = palms(img, 82, 112, 1.1, 16, 3)
    img = dunes(img, 13, -0.2, 1.1, [0.96, 0.80, 0.50], 0, 0.12)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, 'backdrop_desert.jpg'), quality=88)
main(sys.argv[1])
