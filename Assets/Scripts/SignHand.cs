using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Main qui joue lettres, mots et épellation.
// Le squelette procédural (invisible) calcule les poses de SignLibrary ;
// la main réaliste (Resources/RealHand, modélisée dans Blender) copie ces poses sur ses os.
public class SignHand : MonoBehaviour
{
    const float BaseScale = 0.7f;
    // Pouce : répartition de la "courbure 1" (st[17]) sur les trois os.
    const float ThumbPalmar = 0.55f;   // inclinaison du métacarpien vers la paume
    const float ThumbRoll = 1.45f;     // roulis : oriente le plan de flexion des phalanges
    const float ThumbMcp = 0.15f;      // flexion ajoutée à la 1re phalange
    const float ThumbIp = 0.47f;       // flexion ajoutée à la 2e phalange
    const float ThumbAdduct = 0.15f;   // l'adduction (lacet négatif) vient surtout du roulis
    static readonly Color Skin = new Color(0.90f, 0.70f, 0.56f);
    static readonly Color Sleeve = new Color(0.13f, 0.22f, 0.42f);

    public Action<string> OnCaption;

    class Item { public List<SignLibrary.Step> steps; public string caption; }

    Transform move, orient, palmT;
    readonly Transform[][] joints = new Transform[5][];
    readonly List<Renderer> procRenderers = new List<Renderer>();
    float[] st;
    bool big;
    float scaleCur = BaseScale;
    readonly float[] speeds = { 0.65f, 1f, 1.6f };
    readonly string[] speedNames = { "Lent", "Normal", "Rapide" };
    int speedIdx = 1;
    Coroutine run;
    Action replay;

    // main réaliste
    Transform realRoot;
    Transform[][] rb;
    Quaternion[][] roff;
    static readonly string[] DigitNames = { "thumb", "index", "middle", "ring", "pinky" };
    static readonly Vector3 ThumbNailLocal = new Vector3(0.75f, 0.66f, 0f).normalized;
    bool Mirror { get { return realRoot != null; } }

    float Speed { get { return speeds[speedIdx]; } }

    void Awake()
    {
        Build();
        st = SignLibrary.Rest();
        Apply();
        SetupRealHand();
        transform.localScale = Vector3.one * BaseScale;
    }

    // ---------- Construction (squelette procédural) ----------
    void Build()
    {
        move = new GameObject("Move").transform;
        move.SetParent(transform, false);
        orient = new GameObject("Orient").transform;
        orient.SetParent(move, false);
        var tilt = new GameObject("Tilt").transform;
        tilt.SetParent(orient, false);
        tilt.localRotation = Quaternion.Euler(-90f, 180f, 0f);
        var palm = new GameObject("Palm").transform;
        palm.SetParent(tilt, false);
        palmT = palm;

        Prim(PrimitiveType.Sphere, palm, new Vector3(0, 0, .047f), Vector3.zero, new Vector3(.092f, .03f, .105f), Skin);
        Prim(PrimitiveType.Sphere, palm, new Vector3(.03f, -.005f, .03f), Vector3.zero, new Vector3(.045f, .035f, .06f), Skin);
        Prim(PrimitiveType.Capsule, palm, new Vector3(0, 0, -.06f), new Vector3(90, 0, 0), new Vector3(.058f, .07f, .05f), Skin);
        Prim(PrimitiveType.Cylinder, palm, new Vector3(0, 0, -.14f), new Vector3(90, 0, 0), new Vector3(.078f, .07f, .072f), Sleeve);

        float[] xs = { .031f, .0105f, -.0105f, -.031f };
        float[][] lens =
        {
            new[] { .036f, .023f, .019f },
            new[] { .039f, .026f, .019f },
            new[] { .036f, .024f, .019f },
            new[] { .029f, .019f, .016f },
        };
        float[] ws = { .019f, .02f, .019f, .016f };
        for (int f = 0; f < 4; f++)
            joints[f + 1] = Finger(palm, new Vector3(xs[f], 0, .092f), lens[f], ws[f]);
        joints[0] = Finger(palm, new Vector3(.044f, -.004f, .022f), new[] { .034f, .03f, .024f }, .024f);
    }

    Transform[] Finger(Transform parent, Vector3 basePos, float[] lens, float w)
    {
        var arr = new Transform[lens.Length];
        Vector3 pos = basePos;
        float cw = w;
        for (int i = 0; i < lens.Length; i++)
        {
            var j = new GameObject("j" + i).transform;
            j.SetParent(parent, false);
            j.localPosition = pos;
            Prim(PrimitiveType.Capsule, j, new Vector3(0, 0, lens[i] / 2f), new Vector3(90, 0, 0),
                new Vector3(cw, lens[i] / 2f * 1.04f, cw), Skin);
            Prim(PrimitiveType.Sphere, j, Vector3.zero, Vector3.zero, Vector3.one * cw * 1.02f, Skin);
            arr[i] = j;
            parent = j;
            pos = new Vector3(0, 0, lens[i]);
            cw *= 0.9f;
        }
        return arr;
    }

    static Material baseMat;

    void Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 rot, Vector3 scale, Color c)
    {
        var g = GameObject.CreatePrimitive(type);
        var col = g.GetComponent<Collider>();
        if (col != null) Destroy(col);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(rot);
        g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>();
        if (baseMat == null) baseMat = Resources.Load<Material>("HandMat");
        if (baseMat != null) r.sharedMaterial = new Material(baseMat);
        var m = r.material;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
        procRenderers.Add(r);
    }

    // ---------- Main réaliste ----------
    void SetupRealHand()
    {
        var prefab = Resources.Load<GameObject>("RealHand");
        if (prefab == null) return;

        var saved = st;
        st = new float[25];
        Apply();                                   // pose zéro : doigts tendus, pouce le long de l'index

        realRoot = Instantiate(prefab, palmT, false).transform;
        realRoot.name = "RealHand";
        var map = new Dictionary<string, Transform>();
        foreach (var t in realRoot.GetComponentsInChildren<Transform>(true))
            if (!map.ContainsKey(t.name)) map[t.name] = t;
        Func<string, Transform> B = n => { Transform t; return map.TryGetValue(n, out t) ? t : null; };

        var hand = B("hand"); var pn = B("palm_n"); var tnail = B("thumb_nail");
        rb = new Transform[5][];
        rb[0] = new[] { B("thumb_0"), B("thumb_1"), B("thumb_2"), B("thumb_3") };
        for (int f = 1; f < 5; f++)
            rb[f] = new[] { B(DigitNames[f] + "_1"), B(DigitNames[f] + "_2"), B(DigitNames[f] + "_3"), B(DigitNames[f] + "_4") };
        bool ok = hand != null && pn != null;
        foreach (var chain in rb) foreach (var t in chain) ok &= t != null;
        if (!ok)
        {
            Debug.LogWarning("RealHand: os manquants, main procédurale conservée.");
            Destroy(realRoot.gameObject); realRoot = null;
            st = saved; Apply();
            return;
        }

        // aligner la main réaliste sur le repère de la paume : doigts -> +Z, dos -> +Y, poignet -> origine
        Func<Transform, Vector3> P = t => palmT.InverseTransformPoint(t.position);
        Vector3 wrist = P(hand);
        Vector3 mcp = (P(rb[1][0]) + P(rb[2][0]) + P(rb[3][0]) + P(rb[4][0])) * 0.25f;
        Vector3 fwd = (mcp - wrist).normalized;
        Vector3 pnorm = Vector3.ProjectOnPlane(P(pn) - wrist, fwd).normalized;
        var R = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fwd, -pnorm));
        realRoot.localRotation = R * realRoot.localRotation;
        float len = (mcp - wrist).magnitude;
        realRoot.localScale = realRoot.localScale * (0.092f / Mathf.Max(len, 1e-4f));
        realRoot.localPosition -= P(hand);

        // repère de chaque os au repos : (direction de l'os, dos / ongle)
        roff = new Quaternion[5][];
        Vector3 dorsal = palmT.TransformDirection(Vector3.up);
        for (int f = 0; f < 5; f++)
        {
            roff[f] = new Quaternion[3];
            for (int k = 0; k < 3; k++)
            {
                var b = rb[f][k];
                Vector3 d = (rb[f][k + 1].position - b.position).normalized;
                Vector3 up = (f == 0 && tnail != null) ? (tnail.position - rb[0][2].position) : dorsal;
                up = Vector3.ProjectOnPlane(up, d).normalized;
                roff[f][k] = Quaternion.Inverse(Quaternion.LookRotation(d, up)) * b.rotation;
            }
        }

        foreach (var r in procRenderers) if (r != null) r.enabled = false;
        st = saved;
        Apply();
    }

    // miroir gauche -> droite dans le repère de la paume
    Vector3 Mir(Vector3 w)
    {
        var p = palmT.InverseTransformDirection(w);
        p.x = -p.x;
        return palmT.TransformDirection(p);
    }

    static Vector3 PadTwist(Vector3 nDef, Vector3 d, Vector3 bend)
    {
        Vector3 nd = Vector3.ProjectOnPlane(nDef, d).normalized;
        Vector3 b = Vector3.ProjectOnPlane(bend, d);
        float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.3f, b.magnitude));
        if (w <= 0f || Vector3.Dot(nd, -b.normalized) < -0.85f) return nd;
        return Vector3.Slerp(nd, -b.normalized, w * 0.85f).normalized;
    }

    void Retarget()
    {
        for (int f = 1; f < 5; f++)
        {
            var j = joints[f];
            for (int k = 0; k < 3; k++)
                rb[f][k].rotation = Quaternion.LookRotation(Mir(j[k].forward), Mir(j[k].up)) * roff[f][k];
        }
        var t = joints[0];
        Vector3 d0 = Mir(t[0].forward), d1 = Mir(t[1].forward), d2 = Mir(t[2].forward);
        Vector3 n0 = Vector3.ProjectOnPlane(Mir(t[0].TransformDirection(ThumbNailLocal)), d0).normalized;
        Vector3 n1 = Mir(t[1].TransformDirection(ThumbNailLocal));
        Vector3 n2 = Mir(t[2].TransformDirection(ThumbNailLocal));
        Vector3 bM = Vector3.ProjectOnPlane(d1, d0), bI = Vector3.ProjectOnPlane(d2, d1);
        n1 = PadTwist(n1, d1, bM + bI);
        n2 = PadTwist(n2, d2, bI);
        rb[0][0].rotation = Quaternion.LookRotation(d0, n0) * roff[0][0];
        rb[0][1].rotation = Quaternion.LookRotation(d1, n1) * roff[0][1];
        rb[0][2].rotation = Quaternion.LookRotation(d2, n2) * roff[0][2];
    }

    // Diagnostic : affiche/masque le squelette procédural et la main réaliste.
    public void DebugShow(bool proc, bool real)
    {
        foreach (var r in procRenderers) if (r != null) r.enabled = proc;
        if (realRoot != null)
            foreach (var r in realRoot.GetComponentsInChildren<Renderer>(true)) r.enabled = real;
    }

    // ---------- API ----------
    public void PlayLetter(char c)
    {
        c = char.ToUpperInvariant(c);
        var steps = SignLibrary.Letter(c);
        if (steps == null) return;
        replay = () => PlayLetter(c);
        string cap = c.ToString();
        Begin(Run(new List<Item> { new Item { steps = steps, caption = cap } }, cap));
    }

    public bool PlayWord(string key)
    {
        key = SignLibrary.Normalize(key);
        var steps = SignLibrary.Word(key);
        if (steps == null) return false;
        replay = () => PlayWord(key);
        string cap = SignLibrary.Label(key);
        Begin(Run(new List<Item> { new Item { steps = steps, caption = cap } }, cap));
        return true;
    }

    public void Spell(string text)
    {
        string n = SignLibrary.Normalize(text);
        if (n == "") return;
        replay = () => Spell(text);
        var items = new List<Item>();
        char prev = '\0';
        for (int k = 0; k < n.Length; k++)
        {
            char c = n[k];
            if (c == ' ')
            {
                items.Add(new Item
                {
                    steps = new List<SignLibrary.Step> { new SignLibrary.Step { v = null, dur = 0, hold = 0.5f } },
                    caption = Caption(n, k)
                });
                prev = '\0';
                continue;
            }
            if (c < 'A' || c > 'Z') continue;
            var steps = new List<SignLibrary.Step>();
            var letter = SignLibrary.Letter(c);
            if (c == prev)
                steps.Add(new SignLibrary.Step { v = SignLibrary.WithOffset(letter[0].v, 0, -.03f, 0), dur = .12f, hold = 0 });
            steps.AddRange(letter);
            items.Add(new Item { steps = steps, caption = Caption(n, k) });
            prev = c;
        }
        Begin(Run(items, n));
    }

    public void Replay() { if (replay != null) replay(); }
    public void ToggleSize() { big = !big; }
    public bool IsBig { get { return big; } }
    public string CycleSpeed() { speedIdx = (speedIdx + 1) % speeds.Length; return speedNames[speedIdx]; }

    // ---------- Lecture ----------
    static string Caption(string n, int k)
    {
        var sb = new StringBuilder();
        sb.Append("<color=#FFFFFF>").Append(n.Substring(0, k)).Append("</color>");
        sb.Append("<color=#FFC83D>").Append(n[k]).Append("</color>");
        sb.Append("<color=#8F9BB3>").Append(n.Substring(k + 1)).Append("</color>");
        return sb.ToString();
    }

    void Begin(IEnumerator e)
    {
        if (run != null) StopCoroutine(run);
        run = StartCoroutine(e);
    }

    IEnumerator Run(List<Item> items, string final)
    {
        foreach (var it in items)
        {
            if (OnCaption != null) OnCaption(it.caption);
            foreach (var s in it.steps)
            {
                if (s.v != null) yield return MoveTo(s.v, s.dur);
                if (s.hold > 0) yield return new WaitForSeconds(s.hold / Speed);
            }
        }
        if (OnCaption != null) OnCaption(final);
    }

    IEnumerator MoveTo(float[] target, float dur)
    {
        var start = (float[])st.Clone();
        dur = Mathf.Max(dur, 0.01f);
        float t = 0;
        while (t < dur)
        {
            t += Time.deltaTime * Speed;
            float e = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / dur));
            for (int i = 0; i < st.Length; i++) st[i] = Mathf.Lerp(start[i], target[i], e);
            yield return null;
        }
        Array.Copy(target, st, st.Length);
    }

    // ---------- Rendu ----------
    void Apply()
    {
        for (int f = 0; f < 4; f++)
        {
            int b = f * 3;
            var j = joints[f + 1];
            j[0].localRotation = Quaternion.Euler(85f * st[b], st[12 + f], 0);
            j[1].localRotation = Quaternion.Euler(100f * st[b + 1], 0, 0);
            j[2].localRotation = Quaternion.Euler(65f * st[b + 2], 0, 0);
        }
        // Pouce : un vrai métacarpien de pouce se replie surtout DANS le plan de la paume.
        // st[17] ("courbure 1") devient donc principalement une adduction (lacet) plus un
        // roulis, pour que les phalanges suivantes s'enroulent en travers de la paume
        // et non droit vers l'avant.
        var t = joints[0];
        float tc = st[17];
        float yaw = st[16] * (st[16] > 0f ? 1f : ThumbAdduct);
        t[0].localRotation = Quaternion.Euler(tc * ThumbPalmar, yaw, -tc * ThumbRoll);
        t[1].localRotation = Quaternion.Euler(st[18] + tc * ThumbMcp, 0, 0);
        t[2].localRotation = Quaternion.Euler((st[18] + tc * ThumbIp) * 0.65f, 0, 0);
        float m = Mirror ? -1f : 1f;   // main droite : orientation et trajectoires en miroir
        orient.localRotation = Quaternion.Euler(st[19], m * st[20], m * st[21]);
        move.localPosition = new Vector3(m * st[22], st[23], st[24]);
    }

    void Update()
    {
        Apply();
        float target = big ? BaseScale * 2.5f : BaseScale;
        scaleCur = Mathf.Lerp(scaleCur, target, Time.deltaTime * 6f);
        transform.localScale = Vector3.one * scaleCur;

        // L'orientation est gérée par HandMover : la main reste fixée sur l'image.
    }

    void LateUpdate()
    {
        if (realRoot != null) Retarget();
    }
}
