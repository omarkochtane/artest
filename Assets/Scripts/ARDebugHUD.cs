using UnityEngine;
using UnityEngine.XR.ARFoundation;

// Petit diagnostic affiché 25 s au démarrage : API graphique, état AR, images caméra reçues.
public class ARDebugHUD : MonoBehaviour
{
    float t0;
    int frames;
    ARCameraManager cm;
    ARCameraBackground bg;
    GUIStyle style;

    void Start()
    {
        t0 = Time.time;
        cm = FindFirstObjectByType<ARCameraManager>();
        bg = FindFirstObjectByType<ARCameraBackground>();
        if (cm != null) cm.frameReceived += OnFrame;
    }

    void OnDestroy()
    {
        if (cm != null) cm.frameReceived -= OnFrame;
    }

    void OnFrame(ARCameraFrameEventArgs e) { frames++; }

    void OnGUI()
    {
        if (Time.time - t0 > 25f) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, Mathf.RoundToInt(Screen.height * 0.014f)) };
            style.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
        }
        string s = SystemInfo.graphicsDeviceType + " | AR " + ARSession.state + " | cam " + frames +
                   " | bg " + (bg == null ? "absent" : (bg.enabled ? "ok" : "off"));
        GUI.Label(new Rect(16, Screen.height * 0.065f, Screen.width - 32, Screen.height * 0.04f), s, style);
    }
}
