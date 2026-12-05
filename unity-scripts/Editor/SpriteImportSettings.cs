using UnityEditor;
using UnityEngine;

// Assets/Art/Sprites 以下に置いた画像へ、ドット絵用の取り込み設定を自動適用する。
// （試作仕様 §5：Point フィルタ、圧縮なし、Pivot は下中央）
public class SpriteImportSettings : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Art/Sprites/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None; // 528x1792 等を引き伸ばさない
        importer.alphaIsTransparency = true;
        // キャラシートの分割と Pivot（下中央）は SpriteFrameAnimator が実行時に行う。
    }
}
