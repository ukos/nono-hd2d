using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 確認用：ゴーレムのモデルをポーズ違いで描いて PNG にする（-executeMethod GolemPoseTest.Run、-quit 付き・グラフィックあり）
public static class GolemPoseTest
{
    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Packs/Golem/GiantModel01 - Golem.fbx");
        var lg = new GameObject("L").AddComponent<Light>(); lg.type = LightType.Directional; lg.transform.rotation = Quaternion.Euler(40, 150, 0); lg.intensity = 1.3f;
        var cam = new GameObject("C").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.65f, 0.8f);
        cam.transform.position = new Vector3(0, 2.4f, 9f); cam.transform.LookAt(new Vector3(0, 1.8f, 0)); cam.fieldOfView = 35;
        RenderSettings.ambientLight = new Color(0.6f, 0.6f, 0.65f);
        string tex = "Assets/ThirdParty/Packs/Golem/Textures/Giant01_Texture0" + (System.Environment.GetEnvironmentVariable("GOLEM_TEX") ?? "1");
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex + "-BaseColor.png"));
        Directory.CreateDirectory("Screenshots");
        var variants = new[] { (1f, 0f, "a_down+"), (-1f, 0f, "b_down-"), (1f, 1f, "c_walk") };
        foreach (var (sign, walk, name) in variants)
        {
            var go = (GameObject)Object.Instantiate(asset); go.transform.position = Vector3.zero;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true; }
            var rig = go.AddComponent<GolemRig>(); rig.armSign = sign;
            var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(GolemRig).GetMethod("Awake", bf).Invoke(rig, null);
            var ua = go.transform.Find("Rig/B-root/B-hips/B-spine/B-chest/B-shoulder.L/B-upperArm.L");
            Debug.Log("UA before " + (ua != null ? ua.rotation.eulerAngles.ToString() : "null"));
            if (walk > 0f) { typeof(GolemRig).GetField("phase", bf).SetValue(rig, 1.2f); typeof(GolemRig).GetField("speed", bf).SetValue(rig, 1f); }
            rig.Pose(0.016f);
            Debug.Log("UA after " + (ua != null ? ua.rotation.eulerAngles.ToString() : "null"));
            var rt = new RenderTexture(640, 480, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt; var t2 = new Texture2D(640, 480, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); t2.Apply();
            File.WriteAllBytes($"Screenshots/golem_{name}.png", t2.EncodeToPNG()); RenderTexture.active = null;
            Object.DestroyImmediate(go);
        }
        var goB = (GameObject)Object.Instantiate(asset);
        Debug.Log("GOLEMPOSE done bounds=" + PackModels.Bounds(goB).size);
    }
}
