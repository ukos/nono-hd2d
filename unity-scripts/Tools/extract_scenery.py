r"""Asset Store でダウンロードした unitypackage から、使うモデルと画像だけを取り出す。

スクリプト・シェーダー・シーン・プレハブは取り込まない。画像は 1024px 以下の PNG にする。
取り出したファイルは Asset Store の規約があるので、公開リポジトリには入れないこと。
パッケージ内のパスは照合にだけ使い、出力先の名前はこちらで決める。

使い方（出力先は Unity プロジェクトの Assets/ThirdParty）:
    python -I extract_scenery.py "%APPDATA%\Unity\Asset Store-5.x" <出力先>
"""
import io
import os
import struct
import sys
import tarfile

from PIL import Image

PICK = {
    "Big Oak Tree FREE": ("Oak", [
        "Models/OakBigTree01.fbx",
        "Models/Textures/BranchesOak001.tif", "Models/Textures/barkOak001.png",
    ]),
    "Big Poplar Tree FREE": ("Poplar", [
        "Models/Meshes/PoplarTree001.fbx",
        "Models/Textures/BranchesPoplar001.tga", "Models/Textures/Poplar_Bark001.png",
        "Models/Textures/PoplarTree001_Billboard.tga",
    ]),
    "Realistic Pine Tree Pack": ("Pine", [
        "Models/Pine1.fbx", "Models/Pine3.fbx",
        "Textures/bark01.png", "Textures/pine branch.png",
    ]),
    "Gen04-Reeds-FREE": ("Reeds", [
        "Mesh/Reeds01-01.obj", "Mesh/Reeds01-02.obj", "Mesh/Reeds01-05.obj", "Mesh/Reeds01-08.obj",
        "Textures/VL1X8_002.png",
    ]),
    "Yughues Free Bushes": ("Bush", [
        "Meshes/Bush01.FBX", "Meshes/Bush02.FBX", "Meshes/Bush04.FBX",
        "Textures/T_Bush01_d.tga", "Textures/T_Bush02_d.tga", "Textures/T_Bush04_d.tga",
    ]),
}


def keep_tiff_alpha(data):
    """TIFF の4番目のチャンネルが「用途未指定」だと透過が捨てられるので、アルファ指定に直す。"""
    data = bytearray(data)
    e = "<" if data[:2] == b"II" else ">"
    offset = struct.unpack_from(e + "I", data, 4)[0]
    for i in range(struct.unpack_from(e + "H", data, offset)[0]):
        entry = offset + 2 + i * 12
        if struct.unpack_from(e + "H", data, entry)[0] == 338:  # ExtraSamples
            struct.pack_into(e + "H", data, entry + 8, 2)
    return bytes(data)


def main(cache, out):
    packages = {}
    for root, _, files in os.walk(cache):
        for f in files:
            if f.endswith(".unitypackage"):
                packages[f[: -len(".unitypackage")]] = os.path.join(root, f)

    for name, (folder, wanted) in PICK.items():
        dest = os.path.join(out, folder)
        os.makedirs(dest, exist_ok=True)
        with tarfile.open(packages[name], "r:gz") as tar:
            members = {m.name.lstrip("./"): m for m in tar.getmembers() if m.isfile()}
            guids = {}
            for key, m in members.items():
                if key.endswith("/pathname"):
                    path = tar.extractfile(m).read().decode("utf-8", "replace").splitlines()[0]
                    guids[path] = key.split("/")[0]
            for suffix in wanted:
                matches = [p for p in guids if p.endswith("/" + suffix)]
                assert len(matches) == 1, (name, suffix, matches)
                data = tar.extractfile(members[guids[matches[0]] + "/asset"]).read()
                stem, ext = os.path.splitext(os.path.basename(suffix))
                ext = ext.lower()
                if ext in (".png", ".tga", ".tif"):
                    if ext == ".tif":
                        data = keep_tiff_alpha(data)
                    img = Image.open(io.BytesIO(data))
                    img = img.convert("RGBA" if "A" in img.getbands() else "RGB")
                    img.thumbnail((1024, 1024), Image.LANCZOS)
                    target = os.path.join(dest, stem.replace(" ", "_") + ".png")
                    img.save(target)
                else:
                    target = os.path.join(dest, os.path.basename(suffix).replace(" ", "_"))
                    with open(target, "wb") as fh:
                        fh.write(data)
                print(target)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
