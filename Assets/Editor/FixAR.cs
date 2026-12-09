using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARFoundation.InternalUtils;

public static class FixAR
{
    [MenuItem("LSF/Fix AR Build")]
    public static void Run()
    {
        // 1) Material de la main, dans Resources (shader inclus dans le build)
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var sh = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(sh);
        mat.SetColor("_BaseColor", new Color(0.9f, 0.7f, 0.56f));
        AssetDatabase.CreateAsset(mat, "Assets/Resources/HandMat.mat");

        // 2) AR Background Renderer Feature sur tous les renderers URP
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            bool has = false;
            foreach (var f in data.rendererFeatures) if (f is ARBackgroundRendererFeature) has = true;
            if (has) { Debug.Log("LSF: déjà présent dans " + path); continue; }
            var feat = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
            feat.name = "AR Background Renderer Feature";
            AssetDatabase.AddObjectToAsset(feat, data);
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feat, out string g, out long id);
            var so = new SerializedObject(data);
            var feats = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            feats.arraySize++;
            feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = feat;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
            Debug.Log("LSF: AR Background ajouté à " + path);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("LSF: Fix AR terminé.");
    }
}
