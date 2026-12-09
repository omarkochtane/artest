using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Contrôleur de l'interface : onglets Lettres / Mots / Écrire, recherche, contrôles.
public class SignMenu : MonoBehaviour
{
    SignHand hand;
    HandMover mover;
    Text caption;
    InputField input;
    readonly GameObject[] pages = new GameObject[3];
    readonly GameObject[] tabGlow = new GameObject[3];
    readonly Dictionary<string, GameObject> glows = new Dictionary<string, GameObject>();
    string active;

    void Start()
    {
        var hint = GameObject.Find("ScanHint");
        if (hint != null) hint.SetActive(false);

        hand = GetComponentInChildren<SignHand>(true);
        mover = GetComponentInChildren<HandMover>(true);
        var cap = transform.Find("UI/Caption");
        if (cap != null) caption = cap.GetComponent<Text>();
        input = GetComponentInChildren<InputField>(true);

        pages[0] = transform.Find("UI/Panel/Pages/PageLetters").gameObject;
        pages[1] = transform.Find("UI/Panel/Pages/PageWords").gameObject;
        pages[2] = transform.Find("UI/Panel/Pages/PageWrite").gameObject;

        if (hand != null) hand.OnCaption = s => { if (caption != null) caption.text = s; };

        // zones d'interface où un glissement ne doit pas déplacer la main
        if (mover != null)
        {
            foreach (var n in new[] { "UI/Panel", "UI/Controls", "UI/TopBar" })
            {
                var t = transform.Find(n);
                if (t != null) mover.blockers.Add(t as RectTransform);
            }
        }

        foreach (var b in GetComponentsInChildren<Button>(true))
        {
            string n = b.name;
            var label = b.GetComponentInChildren<Text>();
            var g = b.transform.Find("Glow");
            if (g != null) glows[n] = g.gameObject;

            if (n.StartsWith("L_"))
            {
                char c = n[2];
                b.onClick.AddListener(() => { Highlight(n); hand.PlayLetter(c); });
            }
            else if (n.StartsWith("W_"))
            {
                string key = n.Substring(2);
                b.onClick.AddListener(() => { Highlight(n); hand.PlayWord(key); });
            }
            else if (n.StartsWith("Tab_"))
            {
                int idx = n[4] - '0';
                if (g != null) tabGlow[idx] = g.gameObject;
                b.onClick.AddListener(() => ShowTab(idx));
            }
            else if (n == "Btn_Translate") b.onClick.AddListener(() => Translate(false));
            else if (n == "Btn_Spell") b.onClick.AddListener(() => Translate(true));
            else if (n == "Btn_Replay") b.onClick.AddListener(() => hand.Replay());
            else if (n == "Btn_Recenter") b.onClick.AddListener(() => { if (mover != null) mover.Recenter(); });
            else if (n == "Btn_Size")
            {
                b.onClick.AddListener(() =>
                {
                    hand.ToggleSize();
                    if (label != null) label.text = hand.IsBig ? "Réduire" : "Agrandir";
                });
            }
            else if (n == "Btn_Speed")
            {
                b.onClick.AddListener(() =>
                {
                    string s = hand.CycleSpeed();
                    if (label != null) label.text = "Vitesse : " + s;
                });
            }
        }

        ShowTab(1);
        if (caption != null) caption.text = "Choisis un signe";
        StartCoroutine(HideTip());
    }

    IEnumerator HideTip()
    {
        yield return new WaitForSeconds(7f);
        foreach (var n in new[] { "UI/Tip", "UI/TipBg" })
        {
            var t = transform.Find(n);
            if (t != null) t.gameObject.SetActive(false);
        }
    }

    void Highlight(string name)
    {
        GameObject g;
        if (active != null && glows.TryGetValue(active, out g) && g != null) g.SetActive(false);
        active = name;
        if (glows.TryGetValue(name, out g) && g != null) g.SetActive(true);
    }

    void ShowTab(int idx)
    {
        for (int i = 0; i < 3; i++)
        {
            if (pages[i] != null) pages[i].SetActive(i == idx);
            if (tabGlow[i] != null) tabGlow[i].SetActive(i == idx);
            var img = transform.Find("UI/Panel/Tabs/Tab_" + i);
            if (img != null)
            {
                var im = img.GetComponent<Image>();
                if (im != null)
                    im.color = i == idx ? new Color(.878f, .071f, .169f)
                                        : new Color(.094f, .094f, .110f);
            }
        }
    }

    void Translate(bool forceSpell)
    {
        if (input == null || string.IsNullOrWhiteSpace(input.text)) return;
        string text = input.text;
        if (!forceSpell && hand.PlayWord(SignLibrary.Normalize(text))) return;
        hand.Spell(text);
    }
}
