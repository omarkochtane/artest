using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class UseGLES
{
    [MenuItem("LSF/Use OpenGLES3")]
    public static void Run()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        AssetDatabase.SaveAssets();
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        Debug.Log("LSF: Android graphics API = " + string.Join(",", apis));
    }
}
