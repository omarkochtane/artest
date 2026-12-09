using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// LSF > Setup Real Hand : importe la main Blender (FBX + textures), crée les matériaux URP
// et le prefab Assets/Resources/RealHand.prefab utilisé par SignHand.
public static class RealHandSetup
{
    const string Dir = "Assets/Models/RealHand";

    [MenuItem("LSF/Setup Real Hand")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        SetTex(Dir + "/Skin_Albedo.png", false, 2048);
        SetTex(Dir + "/Skin_Normal.png", true, 2048);
        SetTex(Dir + "/Nail_Albedo.png", false, 512);
        SetTex(Dir + "/Sleeve_Albedo.png", false, 1024);
        SetTex(Dir + "/Sleeve_Normal.png", true, 1024);

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var skin = Mat("M_Skin", lit, "Skin_Albedo", "Skin_Normal", 0.40f, 1.0f);
        var nail = Mat("M_Nail", lit, "Nail_Albedo", null, 0.72f, 1f);
        var sleeve = Mat("M_Sleeve", lit, "Sleeve_Albedo", "Sleeve_Normal", 0.12f, 1.0f);

        string fbx = Dir + "/RealHand.fbx";
        var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (mi == null) { Debug.LogError("LSF: RealHand.fbx introuvable"); return; }
        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.importAnimation = false;
        mi.optimizeGameObjects = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SkinGame"), skin);
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "NailGame"), nail);
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "SleeveGame"), sleeve);
        mi.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "RealHand";
        var byName = new System.Collections.Generic.Dictionary<string, Material>
        {
            { "SkinGame", skin }, { "NailGame", nail }, { "SleeveGame", sleeve },
            { "M_Skin", skin }, { "M_Nail", nail }, { "M_Sleeve", sleeve },
        };
        int smrCount = 0;
        string bonesInfo = "";
        foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smrCount++;
            var mats = smr.sharedMaterials;
            var order = new[] { skin, nail, sleeve };
            for (int i = 0; i < mats.Length; i++)
            {
                Material m;
                if (mats[i] != null && byName.TryGetValue(mats[i].name, out m)) mats[i] = m;
                else if (i < order.Length) mats[i] = order[i];
            }
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = true;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.quality = SkinQuality.Bone4;
            bonesInfo = smr.bones.Length + " os, " + smr.sharedMesh.vertexCount + " sommets, " + mats.Length + " matériaux";
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        PrefabUtility.SaveAsPrefabAsset(inst, "Assets/Resources/RealHand.prefab");
        Object.DestroyImmediate(inst);
        AssetDatabase.SaveAssets();
        Debug.Log("LSF: RealHand prêt (" + smrCount + " SkinnedMeshRenderer, " + bonesInfo + ")");
    }

    [MenuItem("LSF/Capture Poses (Play)")]
    public static void Capture()
    {
        if (!Application.isPlaying) { Debug.LogWarning("LSF: lance Play et attends la main avant la capture."); return; }
        var go = new GameObject("PoseCapture");
        var pc = go.AddComponent<PoseCapture>();
        pc.outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../BlenderHand/poses"));
    }

    [MenuItem("LSF/Capture Pouce (Play)")]
    public static void CaptureThumb()
    {
        if (!Application.isPlaying) { Debug.LogWarning("LSF: lance Play et attends la main avant la capture."); return; }
        var go = new GameObject("PoseCapture");
        var pc = go.AddComponent<PoseCapture>();
        pc.letters = "ABCLORSTY";
        pc.words = false;
        pc.twoViews = true;
        pc.outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../BlenderHand/poses2"));
    }

    static void SetTex(string path, bool normal, int size)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("LSF: texture manquante " + path); return; }
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = !normal;
        ti.maxTextureSize = size;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 2;
        ti.SaveAndReimport();
    }

    static Material Mat(string name, Shader sh, string albedo, string normal, float smooth, float bump)
    {
        string path = Dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + albedo + ".png"));
        m.SetColor("_BaseColor", Color.white);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/" + normal + ".png"));
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
