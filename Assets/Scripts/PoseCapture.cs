using System.Collections;
using System.IO;
using UnityEngine;

// Outil de vérification : photographie la main (côté paume) pour chaque lettre et quelques mots.
public class PoseCapture : MonoBehaviour
{
    public string outDir;
    public string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public bool words = true;
    public bool twoViews = false;

    IEnumerator Start()
    {
        var hand = FindFirstObjectByType<SignHand>();
        if (hand == null) { Debug.LogWarning("PoseCapture: aucune main dans la scène"); Destroy(gameObject); yield break; }
        Directory.CreateDirectory(outDir);
        var rt = new RenderTexture(600, 760, 24);
        var go = new GameObject("CaptureCam");
        var cam = go.AddComponent<Camera>();
        cam.targetTexture = rt;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1.2f;

        yield return new WaitForSeconds(0.5f);
        yield return Shot(hand, cam, rt, "00_rest");
        foreach (char c in letters)
        {
            hand.PlayLetter(c);
            yield return new WaitForSeconds(c == 'J' || c == 'Z' ? 1.7f : 0.9f);
            yield return Shot(hand, cam, rt, "L_" + c);
        }
        string[] wl = words ? new[] { "BONJOUR", "MERCI", "JE TAIME", "OUI" } : new string[0];
        foreach (var w in wl)
        {
            hand.PlayWord(w);
            yield return new WaitForSeconds(0.55f);
            yield return Shot(hand, cam, rt, "W_" + w.Replace(" ", "_") + "_a");
            yield return new WaitForSeconds(0.7f);
            yield return Shot(hand, cam, rt, "W_" + w.Replace(" ", "_") + "_b");
        }
        Debug.Log("PoseCapture: terminé -> " + outDir);
        Destroy(go);
        rt.Release();
        Destroy(gameObject);
    }

    IEnumerator Shot(SignHand hand, Camera cam, RenderTexture rt, string name)
    {
        yield return View(hand, cam, rt, name, 0f);
        if (twoViews) yield return View(hand, cam, rt, name + "_s", 55f);
    }

    IEnumerator View(SignHand hand, Camera cam, RenderTexture rt, string name, float yaw)
    {
        var ht = hand.transform;
        float s = ht.lossyScale.x / 0.7f;
        Vector3 center = ht.position + Vector3.up * 0.055f * s;
        Vector3 dir = Quaternion.AngleAxis(yaw, Vector3.up) * (-ht.forward);
        cam.transform.position = center + dir * 0.5f * s + Vector3.up * 0.03f * s;
        cam.transform.LookAt(center);
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
    }
}
