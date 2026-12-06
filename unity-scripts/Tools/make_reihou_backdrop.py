r"""天嶺の霊峰の背景（backdrop_highland.jpg）：朝焼けの空、雪をかぶった山並み、雲海、断崖の上の赤い社。計算で作る。
使い方: python -I make_reihou_backdrop.py <出力フォルダ>"""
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
    cols_ = np.arange(W)[None, :] * np.ones((H, 1))
    e = HI - rows / H * (HI - LO)
    stops = np.array([-1.0, 5.0, 14.0, 26.0, 36.0])
    cols = np.array([[0.98, 0.86, 0.74], [0.86, 0.84, 0.90], [0.66, 0.78, 0.94], [0.50, 0.68, 0.92], [0.42, 0.62, 0.90]])
    base = np.stack([np.interp(e, stops, cols[:, c]) for c in range(3)], -1).astype(np.float32)
    glow = np.exp(-(((cols_ / W * 180 - 20) / 30) ** 2) - ((e - 4) / 9) ** 2)
    return base + glow[..., None] * np.array([0.25, 0.14, 0.04], np.float32)

def peaks(img, seed, base_e, amp, scale, snow, haze):
    """三角の山を並べる：左の面は明るく、右の面は青く陰る。上の方は雪。遠いほどかすむ"""
    rng = np.random.default_rng(seed)
    S = 2
    layer = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); d = ImageDraw.Draw(layer)
    bot = H * S
    x = -80.0
    while x < W + 80:
        hw = rng.uniform(70, 150); hgt = rng.uniform(0.5, 1.0) * amp
        px = x + hw; py = row_of(base_e + hgt) * S; by = row_of(base_e - 2) * S
        lx, rx = (x) * S, (x + 2 * hw) * S
        # 稜線を少しずらして岩肌らしく（頂点を2つ足す）
        mx = px * S / S
        shoulderL = (lx + (px * S - lx) * 0.45, py + (by - py) * 0.38 + rng.uniform(-6, 6) * S)
        shoulderR = (rx - (rx - px * S) * 0.5, py + (by - py) * 0.42 + rng.uniform(-6, 6) * S)
        top = (px * S, py)
        d.polygon([(lx, by), shoulderL, top, (px * S + 6 * S, py + (by - py) * 0.5), (px * S, by)], fill=(176, 188, 214, 255))      # 左：明るい面
        d.polygon([top, shoulderR, (rx, by), (px * S, by), (px * S + 6 * S, py + (by - py) * 0.5)], fill=(104, 120, 168, 255))      # 右：陰
        # 雪：山頂から 38% まで、ぎざぎざに
        sy = py + (by - py) * 0.38 * snow
        pts = [top]
        n = 7
        for i in range(n + 1):
            t = i / n
            pts.append((shoulderL[0] + (top[0] - shoulderL[0]) * (1 - t) * 0.0 + (top[0] - shoulderL[0]) * 0 if False else lx + (top[0] - lx) * (0.30 + 0.0 * t) + (top[0] - lx) * 0.70 * t * 0, sy))
        d.polygon([top, (top[0] - (top[0] - lx) * 0.32, sy + rng.uniform(-5, 9) * S), (top[0] - (top[0] - lx) * 0.16, sy - rng.uniform(0, 10) * S), (top[0] + 4 * S, sy + 8 * S)], fill=(246, 248, 255, 255))
        d.polygon([top, (top[0] + 4 * S, sy + 8 * S), (top[0] + (rx - top[0]) * 0.14, sy + rng.uniform(-4, 8) * S), (top[0] + (rx - top[0]) * 0.30, sy + rng.uniform(0, 12) * S)], fill=(206, 216, 240, 255))
        x += hw * rng.uniform(0.9, 1.5)
    lay = layer.resize((W, H), Image.LANCZOS)
    a = np.asarray(lay, np.float32) / 255.0
    rgb = a[..., :3] * (1 - haze) + np.array([0.82, 0.86, 0.94], np.float32) * haze
    # 地面側（下）は雲に沈むので、下へ行くほどかすませる
    rows = np.arange(H)[:, None, None] / H
    rgb = rgb * (1 - 0.45 * rows) + np.array([0.9, 0.92, 0.97], np.float32) * 0.45 * rows
    return img * (1 - a[..., 3:4]) + rgb * a[..., 3:4]

def clouds(img, e0, e1, seed, strength):
    rows = np.arange(H)[:, None] * np.ones((1, W))
    e = HI - rows / H * (HI - LO)
    band = np.exp(-(((e - (e0 + e1) / 2) / ((e1 - e0) / 2)) ** 2))
    n = 0.55 * noise((H, W), 60, seed) + 0.3 * noise((H, W), 20, seed + 1) + 0.15 * noise((H, W), 7, seed + 2)
    a = np.clip((n - 0.42) * 3.0, 0, 1) * band * strength
    return img * (1 - a[..., None]) + np.array([0.98, 0.97, 1.0], np.float32) * a[..., None]

def shrine(img, az, base_e):
    S = 2
    layer = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); d = ImageDraw.Draw(layer)
    cx, by = col_of(az) * S, row_of(base_e) * S
    K = 1.7
    # 断崖
    pts = [(cx - 70 * S * K, by + 120 * S * K), (cx - 46 * S * K, by + 20 * S * K), (cx - 30 * S * K, by - 4 * S * K), (cx + 30 * S * K, by - 2 * S * K), (cx + 50 * S * K, by + 30 * S * K), (cx + 80 * S * K, by + 120 * S * K)]
    d.polygon(pts, fill=(118, 112, 120, 255))
    d.polygon([(cx - 30 * S * K, by - 4 * S * K), (cx + 30 * S * K, by - 2 * S * K), (cx + 50 * S * K, by + 30 * S * K), (cx + 6 * S * K, by + 40 * S * K)], fill=(150, 144, 150, 255))
    # 社：赤い柱と反った屋根
    d.rectangle([cx - 20 * S * K, by - 24 * S * K, cx + 20 * S * K, by - 4 * S * K], fill=(170, 52, 44, 255))
    d.polygon([(cx - 28 * S * K, by - 24 * S * K), (cx + 28 * S * K, by - 24 * S * K), (cx + 18 * S * K, by - 36 * S * K), (cx - 18 * S * K, by - 36 * S * K)], fill=(70, 62, 66, 255))
    d.polygon([(cx - 14 * S * K, by - 36 * S * K), (cx + 14 * S * K, by - 36 * S * K), (cx + 8 * S * K, by - 44 * S * K), (cx - 8 * S * K, by - 44 * S * K)], fill=(60, 54, 58, 255))
    for dx in (-32, 34):
        d.ellipse([cx + dx * S - 7 * S, by - 14 * S, cx + dx * S + 7 * S, by + 2 * S], fill=(58, 92, 56, 255))
    lay = layer.resize((W, H), Image.LANCZOS)
    a = np.asarray(lay, np.float32) / 255.0
    rgb = a[..., :3] * 0.93 + np.array([0.80, 0.84, 0.92], np.float32) * 0.07
    return img * (1 - a[..., 3:4]) + rgb * a[..., 3:4]

def main(out):
    img = sky()
    img = peaks(img, 21, 3.0, 22.0, 1, 1.0, 0.50)
    img = peaks(img, 22, 2.0, 15.0, 1, 0.9, 0.30)
    img = clouds(img, 3.5, 7.5, 31, 0.9)
    img = shrine(img, 128, 4.0)
    img = clouds(img, -0.8, 2.6, 41, 1.0)
    Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).save(os.path.join(out, 'backdrop_highland.jpg'), quality=88)
main(sys.argv[1])
