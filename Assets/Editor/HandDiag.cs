using UnityEditor;
using UnityEngine;

// LSF > Diag Main (Play) : lance la capture de diagnostic (3 angles, main réaliste + squelette).
public static class HandDiag
{
    [MenuItem("LSF/Diag Main (Play)")]
    public static void Run()
    {
        if (!Application.isPlaying) { Debug.LogWarning("LSF: lance Play d'abord."); return; }
        var go = new GameObject("PoseDiag");
        var pd = go.AddComponent<PoseDiag>();
        pd.outDir = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../BlenderHand/diag"));
    }
}
