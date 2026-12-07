using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 大迷宮のシーン（内容は LabyrinthRun が実行時に生成する）。暗い霧とプレイヤーの提灯だけが明かり
public static class BuildLabyrinthScene
{
    [MenuItem("NONO/Build Labyrinth")]
    public static void Run()
    {
        Directory.CreateDirectory(BuildLakesideScene.Gen);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Meadow.Snow = false;
        BuildLakesideScene.AddTag("ShallowWater");

        RenderSettings.skybox = null; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = BuildLakesideScene.Hex(0x141828); RenderSettings.fogStartDistance = 12f; RenderSettings.fogEndDistance = 50f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = BuildLakesideScene.Hex(0x7a84b0); RenderSettings.ambientEquatorColor = BuildLakesideScene.Hex(0x606a98); RenderSettings.ambientGroundColor = BuildLakesideScene.Hex(0x3a4066);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = BuildLakesideScene.Hex(0x9aa8d8); sun.intensity = 1.0f; sun.shadows = LightShadows.None;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(14f, -11f, -5f)); RenderSettings.sun = sun;

        var player = BuildLakesideScene.BuildPlayer(new Vector3(5f, 0f, 5f));
        BuildLakesideScene.AddRegionLabel("大迷宮");
        BuildLakesideScene.AddBgm("labyrinth");
        var lantern = player.transform.Find("Lantern");
        if (lantern != null) { var l = lantern.GetComponent<Light>(); l.intensity = 4.5f; l.range = 9f; l.color = BuildLakesideScene.Hex(0xffb060); }
        BuildLakesideScene.BuildCamera(player.transform, BuildLakesideScene.Hex(0x05050a));
        var follow = Object.FindFirstObjectByType<CameraFollow>();
        BuildLakesideScene.Set(follow, "heightPerDepth", p => p.floatValue = 0f); // 奥へ行ってもカメラの高さは変えない
        BuildLakesideScene.BuildPostProcess(0.8f, "LabyrinthVolume");
        BuildLakesideScene.BuildUI(player.GetComponent<PlayerController>(), withTitle: false);
        new GameObject("Region").AddComponent<RegionArrival>();

        var glow = BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear);
        var floor = BuildLakesideScene.Lit("LabFloor", BuildLakesideScene.Tex(BuildLakesideScene.Env + "gtex_stonefloor_dark.png", true, FilterMode.Bilinear), new Color(0.85f, 0.85f, 0.9f));
        var wall = new Material(Shader.Find("NONO/LabWall"));
        wall.SetTexture("_MainTex", BuildLakesideScene.Tex(BuildLakesideScene.Env + "gtex_brick.png", true, FilterMode.Bilinear));
        wall.SetColor("_Tint", new Color(1.0f, 1.0f, 1.0f));
        wall = BuildLakesideScene.Save(wall, "LabWall");
        var stone = BuildLakesideScene.Lit("LabStone", null, new Color(0.30f, 0.32f, 0.38f));
        var lamp = BuildLakesideScene.Additive("LabLampGlow", glow, new Color(1f, 0.72f, 0.38f, 1f));
        var orb = Emissive("LabOrb", new Color(0.11f, 0.30f, 0.26f), new Color(0.18f, 0.91f, 0.75f) * 1.8f);
        var flame = Emissive("LabFlame", new Color(0.4f, 0.2f, 0.05f), new Color(1.0f, 0.6f, 0.2f) * 2.2f);
        var dark = BuildLakesideScene.Lit("LabHole", null, new Color(0.01f, 0.01f, 0.03f));

        var metal = BuildLakesideScene.Lit("LabMetal", null, new Color(0.78f, 0.78f, 0.84f));
        var gMain = BuildLakesideScene.Lit("GolemStone", BuildLakesideScene.Tex("Assets/ThirdParty/Rock/rock_07_diff_1k.jpg", true, FilterMode.Bilinear), new Color(0.78f, 0.80f, 0.9f));
        var gMoss = BuildLakesideScene.Lit("GolemStoneMoss", BuildLakesideScene.Tex("Assets/ThirdParty/Rock/rock_moss_set_02_diff_1k.jpg", true, FilterMode.Bilinear), new Color(0.8f, 0.9f, 0.8f));
        var gGlow = Emissive("GolemStoneGlow", new Color(0.05f, 0.15f, 0.2f), new Color(0.3f, 0.85f, 1.0f) * 3f);
        var run = new GameObject("Labyrinth").AddComponent<LabyrinthRun>();
        BuildLakesideScene.Set(run, "floorMat", p => p.objectReferenceValue = floor);
        BuildLakesideScene.Set(run, "wallMat", p => p.objectReferenceValue = wall);
        BuildLakesideScene.Set(run, "stoneMat", p => p.objectReferenceValue = stone);
        BuildLakesideScene.Set(run, "lampMat", p => p.objectReferenceValue = lamp);
        BuildLakesideScene.Set(run, "orbMat", p => p.objectReferenceValue = orb);
        BuildLakesideScene.Set(run, "flameMat", p => p.objectReferenceValue = flame);
        BuildLakesideScene.Set(run, "darkMat", p => p.objectReferenceValue = dark);
        BuildLakesideScene.Set(run, "metalMat", p => p.objectReferenceValue = metal);
        const string MN = "Assets/ThirdParty/Creatures/minotaur1/";
        var mPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MN + "Base mesh/minotaur1.fbx");
        if (mPrefab != null)
        {
            var mBody = BuildLakesideScene.Lit("Creature_lab", BuildLakesideScene.Tex(MN + "Textures/t_minotaur1_AlbedoTransparency.png", true, FilterMode.Bilinear), Color.white);
            mBody.SetFloat("_Cull", 0f); mBody.SetFloat("_Smoothness", 0.15f);
            mBody.SetTexture("_BumpMap", BuildLakesideScene.LinearTex(MN + "Textures/t_minotaur1_Normal.png")); mBody.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(mBody);
            var mAxe = BuildLakesideScene.Lit("Creature_lab_axe", BuildLakesideScene.Tex(MN + "Textures/t_minotaur1_axe_AlbedoTransparency.png", true, FilterMode.Bilinear), Color.white);
            BuildLakesideScene.Set(run, "creaturePrefab", p => p.objectReferenceValue = mPrefab);
            BuildLakesideScene.Set(run, "creatureMats", p => { p.arraySize = 2; p.GetArrayElementAtIndex(0).objectReferenceValue = mBody; p.GetArrayElementAtIndex(1).objectReferenceValue = mAxe; });
            BuildLakesideScene.Set(run, "creatureIdle", p => p.objectReferenceValue = BuildRegionScene.ClipOf(MN + "Animations/minotaur1@idle.fbx"));
            BuildLakesideScene.Set(run, "creatureMove", p => p.objectReferenceValue = BuildRegionScene.ClipOf(MN + "Animations/minotaur1@walk_forward.fbx"));
        }
        BuildLakesideScene.Set(run, "golemMat", p => p.objectReferenceValue = gMain);
        BuildLakesideScene.Set(run, "golemAccent", p => p.objectReferenceValue = gMoss);
        BuildLakesideScene.Set(run, "golemGlow", p => p.objectReferenceValue = gGlow);

        BuildLakesideScene.ConfigurePipelines();
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/Labyrinth.unity");
        RegionDefs.RegisterScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("NONO: Labyrinth scene built");
    }

    static Material Emissive(string name, Color baseColor, Color emission)
    {
        var m = BuildLakesideScene.Lit(name, null, baseColor);
        m.SetColor("_EmissionColor", emission); m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return BuildLakesideScene.Save(m, name);
    }
}
