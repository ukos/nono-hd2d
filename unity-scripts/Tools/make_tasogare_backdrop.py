r"""終末の大地の背景画像（backdrop_twilight.jpg）を計算で作る。写真は使わない。

血のような赤黒い空、遠い稜線、右寄りの黒い城（尖塔）のシルエット、低い所にたまる赤茶色のもや。
使い方: python -I make_shumatsu_backdrop.py <出力フォルダ>
横180度×縦36度（仰角 -0.8〜35.2 度）を 2048x512 に収める（make_art.py と同じ割り付け）。
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 2048, 512
SS = 2  # 描くときの倍率
ELEV_LOW, ELEV_HIGH = -0.8, 35.2


def row_of(elev):  # 仰角 → 行
    return (ELEV_HIGH - elev) / (ELEV_HIGH - ELEV_LOW) * H


def col_of(az):  # 0〜180 度 → 列
    return az / 180.0 * W


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def noise(shape, scale, seed):
    rng = np.random.default_rng(seed)
    small = rng.random((max(2, int(shape[0] / scale)), max(2, int(shape[1] / scale)))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((shape[1], shape[0]), Image.BICUBIC)
    return np.asarray(img, np.float32) / 255.0


def sky():
    rows = np.arange(H)[:, None] * np.ones((1, W))
    elev = ELEV_HIGH - rows / H * (ELEV_HIGH - ELEV_LOW)
    stops = np.array([-1.0, 3.0, 8.0, 16.0, 36.0])
    cols = np.array([[0.92, 0.55, 0.42], [0.78, 0.40, 0.42], [0.50, 0.28, 0.42], [0.30, 0.20, 0.38], [0.18, 0.13, 0.28]])
    base = np.stack([np.interp(elev, stops, cols[:, c]) for c in range(3)], axis=-1).astype(np.float32)
    # 雲：横に長い筋を重ねて、暗い所と明るい所を作る
    n = 0.5 * noise((H, W), 80, 1) + 0.3 * noise((H, W), 28, 2) + 0.2 * noise((H, W), 9, 3)
    n = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).resize((W, H)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255.0
    cloud = (n - 0.5) * 1.5
    base *= (1.0 + cloud[..., None] * 0.55)
    # 地平線近くの赤い光（城の背後が明るい）
    u = np.ones((H, 1)) * np.linspace(0.0, 180.0, W)[None, :]
    glow = np.exp(-(((u - 112.0) / 26.0) ** 2) - ((elev - 3.0) / 5.0) ** 2)
    base += glow[..., None] * np.array([0.55, 0.30, 0.12], np.float32)
    return np.clip(base, 0, 1)


def ridge(base, seed, elev0, amp, color, haze):
    """遠い山の稜線のシルエット"""
    rng = np.random.default_rng(seed)
    xs = np.linspace(0, 1, W)
    y = np.zeros(W)
    for k, a in ((2, 1.0), (5, 0.55), (13, 0.25), (31, 0.1)):
        ph = rng.random() * 6.28
        y += a * np.sin(xs * k * 6.28 + ph)
    y = elev0 + y / 1.9 * amp
    top = row_of(y)
    rows = np.arange(H)[:, None]
    mask = smooth(-1.5, 1.5, rows - top[None, :])[..., None]
    col = np.array(color, np.float32)
    out = base * (1 - mask) + col * mask
    # もや：稜線に近いほど空の色に溶ける
    return out


def castle(img):
    """黒い城のシルエット（尖塔の群れ）。中心の方位 130 度付近"""
    S = SS
    layer = Image.new("L", (W * S, H * S), 0)
    d = ImageDraw.Draw(layer)
    rng = np.random.default_rng(7)
    cx = col_of(90)
    ground = row_of(1.0)

    K = 1.05
    def X(v): return (cx + (v - cx) * K) * S
    def Y(v): return (ground + (v - ground) * K) * S

    def spire(x, base_y, w, h, tiers=0):
        # 細い尖塔：胴と先端
        d.polygon([(X(x - w / 2), Y(base_y)), (X(x - w / 2), Y(base_y - h * 0.7)), (X(x), Y(base_y - h)), (X(x + w / 2), Y(base_y - h * 0.7)), (X(x + w / 2), Y(base_y))], fill=255)
        for t in range(tiers):  # 胴の小さな出っ張り
            yy = base_y - h * (0.25 + 0.18 * t)
            d.rectangle([X(x - w * 0.9), Y(yy), X(x + w * 0.9), Y(yy + h * 0.04)], fill=255)

    # 本館：幅の広い塊
    body_w = 150
    d.rectangle([X(cx - body_w / 2), Y(ground - 38), X(cx + body_w / 2), Y(ground + 6)], fill=255)
    # 中央の大尖塔と脇の塔
    spire(cx, ground - 30, 20, 120, tiers=3)
    spire(cx - 34, ground - 30, 14, 92, tiers=2)
    spire(cx + 36, ground - 30, 14, 100, tiers=2)
    spire(cx - 62, ground - 20, 11, 70, tiers=1)
    spire(cx + 64, ground - 20, 11, 76, tiers=1)
    # 小さな尖塔を本館の屋根線に並べる
    for i in range(14):
        x = cx - body_w / 2 + 6 + i * (body_w - 12) / 13
        spire(x + rng.uniform(-3, 3), ground - 36, rng.uniform(5, 8), rng.uniform(22, 48))
    # 飛び梁（本館から両脇へ斜めに下りる柱）
    for side in (-1, 1):
        d.polygon([(X(cx + side * body_w / 2), Y(ground - 26)), (X(cx + side * (body_w / 2 + 46)), Y(ground + 6)), (X(cx + side * (body_w / 2 + 46)), Y(ground - 4)), (X(cx + side * body_w / 2), Y(ground - 36))], fill=255)
    # 崩れた壁（右手前の低い塊）
    d.polygon([(X(cx + 80), Y(ground + 6)), (X(cx + 90), Y(ground - 18)), (X(cx + 100), Y(ground - 10)), (X(cx + 112), Y(ground - 24)), (X(cx + 130), Y(ground + 6))], fill=255)
    mask = np.asarray(layer.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.7)), np.float32) / 255.0
    col = np.array([0.21, 0.085, 0.115], np.float32)
    return img * (1 - mask[..., None]) + col * mask[..., None]


def main(out):
    img = sky()
    # 低い夕日の円盤
    rr = np.arange(H)[:, None]; cc = np.arange(W)[None, :]
    d = np.sqrt((cc - col_of(112)) ** 2 + (rr - row_of(3.0)) ** 2)
    disc = np.clip(1.0 - (d - 22) / 6.0, 0, 1)[..., None]
    img = img * (1 - disc) + np.array([1.0, 0.86, 0.62], np.float32) * disc
    img = ridge(img, 3, 1.4, 1.6, [0.32, 0.20, 0.34], 0.5)
    img = ridge(img, 5, 0.5, 1.0, [0.22, 0.14, 0.26], 0.3)
    # 低い所にたまる赤茶色のもや（城の足元をぼかす）
    rows = np.arange(H)[:, None] * np.ones((1, W))
    elev = ELEV_HIGH - rows / H * (ELEV_HIGH - ELEV_LOW)
    fog = np.exp(-np.maximum(elev - 0.2, 0.0) / 3.6)[..., None]
    img = img * (1 - 0.55 * fog) + np.array([0.62, 0.42, 0.50], np.float32) * 0.55 * fog
    # 舞う灰の粒
    rng = np.random.default_rng(11)
    pil = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
    d = ImageDraw.Draw(pil)
    for _ in range(260):
        x, y = rng.uniform(0, W), rng.uniform(H * 0.1, H * 0.85)
        r = rng.uniform(0.8, 2.2)
        d.ellipse([x - r, y - r, x + r, y + r], fill=(60, 40, 56))
    pil.save(os.path.join(out, "backdrop_twilight.jpg"), quality=88)


if __name__ == "__main__":
    main(sys.argv[1])
