using System.Collections;
using System.IO;
using UnityEngine;

// Diagnostic : photographie quelques poses sous 3 angles, main réaliste puis squelette procédural,
// pour comparer l'orientation des doigts et surtout du pouce.
public class PoseDiag : MonoBehaviour
{
    public string outDir;

    static readonly string[] Letters = { "A", "B", "D", "R", "V" };
    static readonly string[] Words = { "NON", "BONJOUR", "MERCI" };
    // angle autour de l'axe vertical : 0 = face (côté paume), 90 = côté pouce, 180 = dos
    static readonly float[] Angles = { 0f, 90f, 180f };
    static readonly string[] AngleNames = { "face", "cote", "dos" };

    IEnumerator Start()
    {
        var hand = FindFirstObjectByType<SignHand>();
        if (hand == null) { Debug.LogWarning("PoseDiag: aucune main"); Destroy(gameObject); yield break; }
        Directory.CreateDirectory(outDir);
        var rt = new RenderTexture(460, 560, 24);
        var go = new GameObject("DiagCam");
        var cam = go.AddComponent<Camera>();
        cam.targetTexture = rt;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f);
        cam.fieldOfView = 34f;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1.5f;

        yield return new WaitForSeconds(0.6f);

        // 1) main réaliste seule   2) squelette procédural seul
        for (int mode = 0; mode < 2; mode++)
        {
            hand.DebugShow(mode == 1, mode == 0);
            string tag = mode == 0 ? "real" : "proc";

            yield return new WaitForSeconds(0.2f);
            yield return Shots(hand, cam, rt, tag + "_rest");

            foreach (var L in Letters)
            {
                hand.PlayLetter(L[0]);
                yield return new WaitForSeconds(1.0f);
                yield return Shots(hand, cam, rt, tag + "_L" + L);
            }
            foreach (var w in Words)
            {
                hand.PlayWord(w);
                yield return new WaitForSeconds(0.9f);
                yield return Shots(hand, cam, rt, tag + "_W" + w);
            }
        }

        hand.DebugShow(false, true);
        Debug.Log("PoseDiag: termine -> " + outDir);
        Destroy(go);
        rt.Release();
        Destroy(gameObject);
    }

    IEnumerator Shots(SignHand hand, Camera cam, RenderTexture rt, string name)
    {
        for (int a = 0; a < Angles.Length; a++)
        {
            var ht = hand.transform;
            float s = ht.lossyScale.x / 0.7f;
            Vector3 center = ht.position + Vector3.up * 0.055f * s;
            Vector3 dir = Quaternion.AngleAxis(Angles[a], Vector3.up) * (-ht.forward);
            cam.transform.position = center + dir * 0.46f * s + Vector3.up * 0.02f * s;
            cam.transform.LookAt(center);
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(outDir, name + "_" + AngleNames[a] + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
