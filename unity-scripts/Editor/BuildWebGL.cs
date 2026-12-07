using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// WebGL ビルド補助。
// メニュー：NONO > Build WebGL
// バッチモード例：
//   Unity -batchmode -quit -projectPath <proj> -executeMethod BuildWebGL.Run
// GitHub Pages 対策として Decompression Fallback を必ず有効化する。
public static class BuildWebGL
{
    static string OutputDir => System.Environment.GetEnvironmentVariable("NONO_OUT") ?? "Build/WebGL"; // 試験ビルドは NONO_OUT で出力先を変える

    [MenuItem("NONO/Build WebGL")]
    public static void Run()
    {
        // Pages は Content-Encoding を返さないため、展開フォールバックが必須
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.companyName = "nono";
        PlayerSettings.productName = "NONO HD-2D";
        // 専用テンプレート（全画面、解像度倍率の上限、?stats で計測表示）があれば使う
        if (Directory.Exists("Assets/WebGLTemplates/NONO"))
            PlayerSettings.WebGL.template = "PROJECT:NONO";

        // アプリアイコン
        const string icon = "Assets/Art/Title/appicon-512.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(icon);
        if (importer == null) throw new FileNotFoundException(icon);
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown,
            new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(icon) }, IconKind.Any);

        // 地方のシーンは RegionDefs の順（先頭がはじまりの野）
        string[] scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(System.Array.ConvertAll(RegionDefs.All, r => $"Assets/Scenes/{r.scene}.unity"), new[] { "Assets/Scenes/Labyrinth.unity" }));
        string first = System.Environment.GetEnvironmentVariable("NONO_FIRST"); // 試験用：このシーンから始める
        if (!string.IsNullOrEmpty(first)) scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.OrderBy(scenes, x => x.EndsWith("/" + first + ".unity") ? 0 : 1));
        foreach (string s in scenes)
            if (!File.Exists(s)) Debug.LogWarning($"シーンが見つかりません: {s}（パスを実際の構成に合わせてください）");

        Directory.CreateDirectory(OutputDir);
        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputDir,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"WebGL build: {report.summary.result}, total size = {report.summary.totalSize / (1024 * 1024)} MB, errors = {report.summary.totalErrors}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
