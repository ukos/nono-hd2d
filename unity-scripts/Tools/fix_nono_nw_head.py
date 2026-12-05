"""nono_sheet8u の北西（行5）中間コマの頭が反対向きなのを直した版を作る。

同じ行の3コマ目（頭の向きが正しく、位置も同じ）の頭と後ろ髪を、中間コマへ貼る。
元の画像は変更しない。

使い方: python fix_nono_nw_head.py <元の nono_sheet8u.png> <出力先>
"""
import sys
from PIL import Image

CW, CH, ROW = 176, 224, 5
# セル内の座標 (左, 上, 右, 下)
PATCHES = [
    (30, 0, 140, 104),   # 頭全体
    (52, 104, 84, 122),  # 左側に描かれた誤った後ろ髪を消す（3コマ目の襟と背景）
    (94, 104, 116, 122), # 右側の正しい後ろ髪
]


def main(src, dst):
    sheet = Image.open(src).convert("RGBA")
    assert sheet.size == (CW * 3, CH * 8), sheet.size
    for left, top, right, bottom in PATCHES:
        box = (2 * CW + left, ROW * CH + top, 2 * CW + right, ROW * CH + bottom)
        sheet.paste(sheet.crop(box), (CW + left, ROW * CH + top))
    sheet.save(dst)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
