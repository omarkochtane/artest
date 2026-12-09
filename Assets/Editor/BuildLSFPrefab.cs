using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

// Construit le prefab posé sur l'image suivie : interface sombre + accents rouges, et la main.
public static class BuildLSFPrefab
{
    static Font font;
    static Sprite round, glow, circle;

    static readonly Color Panel = new Color(.035f, .035f, .042f, .97f);
    static readonly Color Pill = new Color(.094f, .094f, .110f, 1f);
    static readonly Color PillSoft = new Color(.075f, .075f, .090f, 1f);
    static readonly Color Red = new Color(.878f, .071f, .169f, 1f);
    static readonly Color Ink = Color.white;
    static readonly Color Dim = new Color(.55f, .55f, .60f, 1f);

    const int WRef = 1080, HRef = 1920;
    const int PanelH = 1060, Pad = 36;

    [MenuItem("LSF/Build Tracked Prefab")]
    public static void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        round = MakeRounded("Rounded", 42f, 0f);
        glow = MakeRounded("Glow", 46f, 26f);
        circle = MakeRounded("Circle", 64f, 0f);
        ImportIcons();

        var root = new GameObject("LSFTarget");
        root.AddComponent<SignMenu>();
        BuildUI(root.transform);

        var hand = new GameObject("Hand");
        hand.transform.SetParent(root.transform, false);
        hand.transform.localPosition = new Vector3(0, 0.09f, 0);
        hand.AddComponent<SignHand>();
        hand.AddComponent<HandMover>();

        Directory.CreateDirectory("Assets/Prefabs");
        const string path = "Assets/Prefabs/LSFTarget.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);

        var mgr = Object.FindFirstObjectByType<ARTrackedImageManager>();
        if (mgr != null)
        {
            mgr.trackedImagePrefab = prefab;
            EditorUtility.SetDirty(mgr);
        }
        var old = GameObject.Find("ScanHint");
        if (old != null) Object.DestroyImmediate(old);
        BuildScanHint();
        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("LSF: prefab reconstruit (interface sombre + main fixée).");
    }

    // ---------- interface ----------
    static void BuildUI(Transform parent)
    {
        var ui = Node("UI", parent);
        var canvas = ui.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var cs = ui.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(WRef, HRef);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;
        ui.AddComponent<GraphicRaycaster>();

        // ---- bandeau du haut
        var top = Node("TopBar", ui.transform);
        Place(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 120));
        Bg(top, new Color(0, 0, 0, .62f));
        var title = Txt(top.transform, "Title", "LSF  ·  Langue des Signes", 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        title.rectTransform.offsetMin = new Vector2(40, 0);

        // ---- nom du signe joué
        var cap = Txt(ui.transform, "Caption", "Choisis un signe", 92, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        Place(cap.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(0, 170));
        var ol = cap.gameObject.AddComponent<Outline>();
        ol.effectColor = new Color(0, 0, 0, .9f);
        ol.effectDistance = new Vector2(3, -3);

        // ---- astuce de manipulation (masquée au bout de quelques secondes)
        var tip = Txt(ui.transform, "Tip",
            "1 doigt : déplacer la main   ·   2 doigts : tourner / éloigner",
            32, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter);
        Place(tip.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0),
              new Vector2(0, PanelH + 140), new Vector2(0, 60));
        var tipBg = Node("TipBg", ui.transform);
        Place(tipBg, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0),
              new Vector2(0, PanelH + 136), new Vector2(880, 68));
        Bg(tipBg, new Color(0, 0, 0, .55f));
        tipBg.transform.SetSiblingIndex(tip.transform.GetSiblingIndex());

        // ---- barre de contrôles
        var controls = Node("Controls", ui.transform);
        Place(controls, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0),
              new Vector2(0, PanelH + 26), new Vector2(0, 96));
        HRow(controls, 14, Pad, Pad);
        Btn(controls.transform, "Btn_Size", "Agrandir", null, 32, PillSoft);
        Btn(controls.transform, "Btn_Replay", "Rejouer", null, 32, PillSoft);
        Btn(controls.transform, "Btn_Speed", "Vitesse : Normal", null, 30, PillSoft);
        Btn(controls.transform, "Btn_Recenter", "Recentrer", null, 32, PillSoft);

        // ---- panneau du bas
        var panel = Node("Panel", ui.transform);
        Place(panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, PanelH));
        Bg(panel, Panel);
        var edge = Node("Edge", panel.transform);
        Place(edge, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 4));
        var eimg = edge.AddComponent<Image>();
        eimg.color = new Color(Red.r, Red.g, Red.b, .55f);
        eimg.raycastTarget = false;

        // onglets
        var tabs = Node("Tabs", panel.transform);
        Place(tabs, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(0, 112));
        HRow(tabs, 16, Pad, Pad);
        Btn(tabs.transform, "Tab_0", "Lettres", "ic_letters", 38, Pill);
        Btn(tabs.transform, "Tab_1", "Mots", "ic_words", 38, Pill);
        Btn(tabs.transform, "Tab_2", "Écrire", "ic_write", 38, Pill);

        // barre de recherche
        var search = Node("Search", panel.transform);
        Place(search, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -164), new Vector2(-2 * Pad, 124));
        var sBg = Bg(search, Pill);
        Icon(search.transform, "Icon", "ic_search", 52, new Vector2(42, 0), Dim);

        var field = search.AddComponent<InputField>();
        field.targetGraphic = sBg;
        var ph = Txt(search.transform, "Placeholder", "Rechercher un mot…", 42, new Color(.45f, .45f, .5f), TextAnchor.MiddleLeft, FontStyle.Italic);
        var tx = Txt(search.transform, "Text", "", 44, Ink, TextAnchor.MiddleLeft);
        tx.supportRichText = false;
        ph.rectTransform.offsetMin = tx.rectTransform.offsetMin = new Vector2(112, 6);
        ph.rectTransform.offsetMax = tx.rectTransform.offsetMax = new Vector2(-160, -6);
        field.textComponent = tx;
        field.placeholder = ph;
        field.characterLimit = 24;
        field.lineType = InputField.LineType.SingleLine;

        var sep = Node("Sep", search.transform);
        Place(sep, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-142, 0), new Vector2(2, 60));
        var sepImg = sep.AddComponent<Image>();
        sepImg.color = new Color(1, 1, 1, .13f);
        sepImg.raycastTarget = false;

        var go = Node("Btn_Translate", search.transform);
        Place(go, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-12, 0), new Vector2(100, 100));
        var goImg = go.AddComponent<Image>();
        goImg.sprite = circle; goImg.type = Image.Type.Sliced; goImg.color = Red;
        var goBtn = go.AddComponent<Button>();
        goBtn.targetGraphic = goImg;
        Tint(goBtn);
        Icon(go.transform, "Icon", "ic_play", 44, new Vector2(4, 0), Ink, true);

        // pages
        var pages = Node("Pages", panel.transform);
        Stretch(pages);
        var prt = pages.GetComponent<RectTransform>();
        prt.offsetMin = new Vector2(Pad, 104);
        prt.offsetMax = new Vector2(-Pad, -318);

        var pl = Node("PageLetters", pages.transform);
        Stretch(pl);
        var gl = pl.AddComponent<GridLayoutGroup>();
        gl.cellSize = new Vector2(124, 118);
        gl.spacing = new Vector2(16, 14);
        gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gl.constraintCount = 7;
        gl.childAlignment = TextAnchor.UpperCenter;
        for (char c = 'A'; c <= 'Z'; c++) Btn(pl.transform, "L_" + c, c.ToString(), null, 52, Pill);

        var pw = Node("PageWords", pages.transform);
        Stretch(pw);
        var gw = pw.AddComponent<GridLayoutGroup>();
        gw.cellSize = new Vector2(492, 112);
        gw.spacing = new Vector2(20, 16);
        gw.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gw.constraintCount = 2;
        gw.childAlignment = TextAnchor.UpperCenter;
        foreach (var w in SignLibrary.WordList)
            Btn(pw.transform, "W_" + w.key, w.label, WordIcon(w.key), 38, Pill, TextAnchor.MiddleLeft);

        var wr = Node("PageWrite", pages.transform);
        Stretch(wr);
        var hint = Txt(wr.transform, "Hint",
            "Écris un mot dans la barre de recherche puis touche le bouton rouge.\n\n" +
            "· Mot connu (bonjour, merci, oui…) : la main joue le signe.\n" +
            "· Sinon : épellation lettre par lettre.\n" +
            "· « Épeler » force l'épellation lettre par lettre.",
            34, new Color(.72f, .72f, .78f), TextAnchor.UpperLeft);
        Place(hint.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(0, 300));
        var row = Node("Row", wr.transform);
        Place(row, new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -330), new Vector2(0, 112));
        HRow(row, 20, 0, 0);
        Btn(row.transform, "Btn_Spell", "Épeler lettre par lettre", null, 38, Pill);

        // pied de page
        var foot = Node("Footer", panel.transform);
        Place(foot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 18), new Vector2(0, 64));
        Txt(foot.transform, "Text", "LSF  ·  Apprendre  ·  Communiquer  ·  Partager", 30,
            new Color(.58f, .58f, .64f), TextAnchor.MiddleCenter);
        for (int i = 0; i < 2; i++)
        {
            var l = Node("Line" + i, foot.transform);
            Place(l, new Vector2(i, .5f), new Vector2(i, .5f), new Vector2(i, .5f),
                  new Vector2(i == 0 ? 40 : -40, 0), new Vector2(150, 3));
            var li = l.AddComponent<Image>();
            li.color = new Color(Red.r, Red.g, Red.b, i == 0 ? .75f : .75f);
            li.raycastTarget = false;
        }
    }

    static string WordIcon(string key)
    {
        switch (key)
        {
            case "BONJOUR": return "ic_shake";
            case "SALUT": return "ic_wave";
            case "AU REVOIR": return "ic_sunset";
            case "MERCI": return "ic_heart";
            case "SIL VOUS PLAIT": return "ic_point";
            case "OUI": return "ic_check";
            case "NON": return "ic_ban";
            case "JE TAIME": return "ic_ily";
            case "OK": return "ic_ok";
        }
        return null;
    }

    static void BuildScanHint()
    {
        var h = new GameObject("ScanHint", typeof(RectTransform));
        var canvas = h.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var cs = h.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(WRef, HRef);
        var box = Node("Box", h.transform);
        Place(box, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(920, 230));
        Bg(box, new Color(0, 0, 0, .72f));
        var t = Txt(box.transform, "Text", "Pointe la caméra vers l'image\n« Langue des Signes »", 48, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
        t.rectTransform.offsetMin = new Vector2(30, 10);
        t.rectTransform.offsetMax = new Vector2(-30, -10);
    }

    // ---------- outils ----------
    static GameObject Node(string name, Transform parent)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        return g;
    }

    static void Stretch(GameObject g)
    {
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static void Place(GameObject g, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = g.GetComponent<RectTransform>();
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Image Bg(GameObject g, Color c)
    {
        var i = g.AddComponent<Image>();
        i.sprite = round;
        i.type = Image.Type.Sliced;
        i.color = c;
        return i;
    }

    static Text Txt(Transform parent, string name, string s, int size, Color col, TextAnchor al, FontStyle fs = FontStyle.Normal)
    {
        var g = Node(name, parent);
        var t = g.AddComponent<Text>();
        t.font = font;
        t.text = s;
        t.fontSize = size;
        t.color = col;
        t.alignment = al;
        t.fontStyle = fs;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        Stretch(g);
        return t;
    }

    static Image Icon(Transform parent, string name, string icon, float size, Vector2 pos, Color col, bool centered = false)
    {
        var g = Node(name, parent);
        var anchor = centered ? new Vector2(.5f, .5f) : new Vector2(0, .5f);
        Place(g, anchor, anchor, new Vector2(.5f, .5f), pos, new Vector2(size, size));
        var im = g.AddComponent<Image>();
        im.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/" + icon + ".png");
        im.color = col;
        im.raycastTarget = false;
        im.preserveAspect = true;
        return im;
    }

    static void Tint(Button b)
    {
        var cb = b.colors;
        cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
        cb.pressedColor = new Color(.72f, .72f, .72f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = .08f;
        b.colors = cb;
    }

    static Button Btn(Transform parent, string name, string label, string icon, int fs, Color bg,
                      TextAnchor align = TextAnchor.MiddleCenter)
    {
        var g = Node(name, parent);

        var halo = Node("Glow", g.transform);
        Stretch(halo);
        var hrt = halo.GetComponent<RectTransform>();
        hrt.offsetMin = new Vector2(-14, -14);
        hrt.offsetMax = new Vector2(14, 14);
        var him = halo.AddComponent<Image>();
        him.sprite = glow;
        him.type = Image.Type.Sliced;
        him.color = new Color(Red.r, Red.g, Red.b, .55f);
        him.raycastTarget = false;
        halo.SetActive(false);

        var img = Bg(g, bg);
        var b = g.AddComponent<Button>();
        b.targetGraphic = img;
        Tint(b);

        float textLeft = 28;
        if (!string.IsNullOrEmpty(icon))
        {
            Icon(g.transform, "Icon", icon, 56, new Vector2(42, 0), Ink);
            textLeft = 112;
        }
        var t = Txt(g.transform, "Label", label, fs, Ink, align, FontStyle.Bold);
        if (align == TextAnchor.MiddleCenter && !string.IsNullOrEmpty(icon))
        {
            t.rectTransform.offsetMin = new Vector2(70, 0);
            t.rectTransform.offsetMax = new Vector2(-12, 0);
        }
        else if (align != TextAnchor.MiddleCenter)
        {
            t.rectTransform.offsetMin = new Vector2(textLeft, 0);
            t.rectTransform.offsetMax = new Vector2(-20, 0);
        }
        return b;
    }

    static void HRow(GameObject g, float spacing, int padL, int padR)
    {
        var h = g.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = new RectOffset(padL, padR, 0, 0);
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
    }

    // rayon des coins + dégradé extérieur (halo)
    static Sprite MakeRounded(string name, float radius, float soft)
    {
        string path = "Assets/UI/" + name + ".png";
        Directory.CreateDirectory("Assets/UI");
        const int s = 160;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        float half = s / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = Mathf.Max(Mathf.Abs(x + .5f - half) - (half - radius), 0);
                float dy = Mathf.Max(Mathf.Abs(y + .5f - half) - (half - radius), 0);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = soft > 0.01f
                    ? Mathf.Clamp01(1f - Mathf.Max(0, d - (radius - soft)) / soft)
                    : Mathf.Clamp01(radius - d + .5f);
                if (soft > 0.01f) a *= a;
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spriteBorder = new Vector4(radius + 4, radius + 4, radius + 4, radius + 4);
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void ImportIcons()
    {
        if (!Directory.Exists("Assets/UI/Icons")) return;
        foreach (var f in Directory.GetFiles("Assets/UI/Icons", "*.png"))
        {
            string p = f.Replace('\\', '/');
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) { AssetDatabase.ImportAsset(p); imp = AssetImporter.GetAtPath(p) as TextureImporter; }
            if (imp == null) continue;
            if (imp.textureType == TextureImporterType.Sprite &&
                imp.spriteImportMode == SpriteImportMode.Single) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.SaveAndReimport();
        }
    }
}
