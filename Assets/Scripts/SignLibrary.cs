using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Bibliothèque de signes : alphabet manuel complet (A–Z) + quelques mots animés.
// Une pose = 25 valeurs :
//  0-11  courbure (base, milieu, bout) de index, majeur, annulaire, auriculaire (0 = tendu, 1 = fermé)
//  12-15 écartement latéral (degrés) index..auriculaire
//  16-18 pouce : abduction (Y), courbure 1, courbure 2
//  19-21 orientation de la main (degrés X,Y,Z)
//  22-24 décalage de position (X droite, Y haut, Z loin de la caméra)
public static class SignLibrary
{
    public class Step { public float[] v; public float dur; public float hold; }

    static readonly float[] O = { 0f, 0f, 0f };
    static readonly float[] X = { 1f, 1f, 1f };
    static readonly Dictionary<char, float[]> P = new Dictionary<char, float[]>();
    static readonly Dictionary<string, List<Step>> W = new Dictionary<string, List<Step>>();

    public static readonly (string key, string label)[] WordList =
    {
        ("BONJOUR", "Bonjour"), ("SALUT", "Salut"),
        ("AU REVOIR", "Au revoir"), ("MERCI", "Merci"),
        ("SIL VOUS PLAIT", "S'il vous plaît"), ("OUI", "Oui"),
        ("NON", "Non"), ("JE TAIME", "Je t'aime"), ("OK", "OK"),
    };

    static float[] F(float b, float m, float t) { return new[] { b, m, t }; }
    static float[] T(float a, float b, float c) { return new[] { a, b, c }; }
    static float[] S4(float a, float b, float c, float d) { return new[] { a, b, c, d }; }

    static float[] H(float[] i, float[] m, float[] r, float[] p, float[] sp, float[] th, float[] ori = null)
    {
        var v = new float[25];
        System.Array.Copy(i, 0, v, 0, 3);
        System.Array.Copy(m, 0, v, 3, 3);
        System.Array.Copy(r, 0, v, 6, 3);
        System.Array.Copy(p, 0, v, 9, 3);
        if (sp != null) System.Array.Copy(sp, 0, v, 12, 4);
        System.Array.Copy(th, 0, v, 16, 3);
        if (ori != null) System.Array.Copy(ori, 0, v, 19, 3);
        return v;
    }

    static float[] Mod(float[] v, float[] ori, float[] off)
    {
        var n = (float[])v.Clone();
        if (ori != null) System.Array.Copy(ori, 0, n, 19, 3);
        if (off != null) System.Array.Copy(off, 0, n, 22, 3);
        return n;
    }

    public static float[] WithOffset(float[] v, float x, float y, float z)
    {
        return Mod(v, null, T(x, y, z));
    }

    static Step St(float[] v, float dur, float hold = 0f) { return new Step { v = v, dur = dur, hold = hold }; }

    static SignLibrary()
    {
        var c4 = F(.3f, .4f, .3f);
        var d3 = F(.7f, .8f, .5f);
        var e3 = F(.6f, 1f, .7f);
        var m3 = F(.9f, 1f, .6f);
        var o3 = F(.5f, .7f, .5f);

        P['A'] = H(X, X, X, X, null, T(5, 10, 0));
        P['B'] = H(O, O, O, O, null, T(-55, 50, 20));
        P['C'] = H(c4, c4, c4, c4, null, T(20, 20, 10), T(0, -45, 0));
        P['D'] = H(O, d3, d3, d3, null, T(-35, 45, 30));
        P['E'] = H(e3, e3, e3, e3, null, T(-45, 60, 40));
        P['F'] = H(F(.5f, .7f, .5f), O, O, O, S4(0, -4, -8, -12), T(-30, 40, 35));
        P['G'] = H(O, X, X, X, null, T(10, 0, 0), T(0, 0, -90));
        P['H'] = H(O, O, X, X, null, T(-50, 55, 30), T(0, 0, -90));
        P['I'] = H(X, X, X, O, null, T(-55, 60, 35));
        P['J'] = P['I'];
        P['K'] = H(O, O, X, X, S4(6, -10, 0, 0), T(-12, 25, 0));
        P['L'] = H(O, X, X, X, null, T(70, 0, 0));
        P['M'] = H(m3, m3, m3, X, null, T(-50, 70, 40));
        P['N'] = H(m3, m3, X, X, null, T(-50, 70, 40));
        P['O'] = H(o3, o3, o3, o3, null, T(-35, 40, 30), T(0, -40, 0));
        P['P'] = Mod(P['K'], T(0, 0, 180), null);
        P['Q'] = Mod(P['G'], T(0, 0, -160), null);
        P['R'] = H(O, O, X, X, S4(-6, 6, 0, 0), T(-55, 55, 30));
        P['S'] = H(X, X, X, X, null, T(-60, 50, 30));
        P['T'] = H(X, X, X, X, null, T(-25, 60, 20));
        P['U'] = H(O, O, X, X, null, T(-55, 55, 30));
        P['V'] = H(O, O, X, X, S4(12, -12, 0, 0), T(-55, 55, 30));
        P['W'] = H(O, O, O, X, S4(16, 0, -16, 0), T(-60, 60, 40));
        P['X'] = H(F(.15f, .9f, .3f), X, X, X, null, T(-55, 55, 30));
        P['Y'] = H(X, X, X, O, null, T(70, 0, 0));
        P['Z'] = H(O, X, X, X, null, T(-50, 55, 30));

        var flat = P['B'];
        var fist = P['A'];

        var hello = new List<Step>
        {
            St(Mod(flat, T(0, 0, 10), T(-.01f, .075f, 0)), .4f, .25f),
            St(Mod(flat, T(0, 0, -25), T(.08f, .1f, 0)), .5f, .8f),
        };
        W["BONJOUR"] = hello;
        W["SALUT"] = hello;

        var wave = new List<Step>();
        float[] zs = { -25, 25, -25, 25, 0 };
        foreach (var z in zs) wave.Add(St(Mod(flat, T(0, 0, z), null), .25f, z == 0 ? .5f : 0f));
        W["AU REVOIR"] = wave;

        W["MERCI"] = new List<Step>
        {
            St(Mod(flat, T(-15, 0, 0), T(0, .05f, 0)), .4f, .2f),
            St(Mod(flat, T(-15, 0, 0), T(0, -.03f, -.05f)), .55f, .7f),
        };

        W["OUI"] = new List<Step>
        {
            St(fist, .3f), St(Mod(fist, T(35, 0, 0), null), .2f), St(fist, .2f),
            St(Mod(fist, T(35, 0, 0), null), .2f), St(fist, .2f, .6f),
        };

        var idx = H(O, X, X, X, null, T(-50, 55, 30));
        W["NON"] = new List<Step>
        {
            St(Mod(idx, T(0, 0, -25), null), .25f), St(Mod(idx, T(0, 0, 25), null), .25f),
            St(Mod(idx, T(0, 0, -25), null), .25f), St(Mod(idx, T(0, 0, 25), null), .25f),
            St(Mod(idx, T(0, 0, 0), null), .25f, .5f),
        };

        var ily = H(O, X, X, O, S4(8, 0, 0, -8), T(70, 0, 0));
        W["JE TAIME"] = new List<Step>
        {
            St(ily, .4f, .5f), St(WithOffset(ily, 0, .02f, 0), .2f),
            St(ily, .2f), St(WithOffset(ily, 0, .02f, 0), .2f), St(ily, .2f, .6f),
        };

        W["SIL VOUS PLAIT"] = new List<Step>
        {
            St(Mod(flat, T(-10, 0, 0), T(0, .03f, 0)), .4f),
            St(Mod(flat, T(-10, 0, 0), T(.04f, 0, 0)), .35f),
            St(Mod(flat, T(-10, 0, 0), T(0, -.03f, 0)), .35f),
            St(Mod(flat, T(-10, 0, 0), T(-.04f, 0, 0)), .35f),
            St(Mod(flat, T(-10, 0, 0), T(0, .03f, 0)), .35f, .5f),
        };

        W["OK"] = new List<Step> { St(P['F'], .4f, 1.2f) };
    }

    public static float[] Rest()
    {
        var r = F(.15f, .2f, .15f);
        return H(r, r, r, r, null, T(-10, 20, 10));
    }

    public static List<Step> Letter(char c)
    {
        c = char.ToUpperInvariant(c);
        if (!P.TryGetValue(c, out var pose)) return null;
        if (c == 'J')
            return new List<Step>
            {
                St(Mod(pose, T(0, 0, 0), T(0, .05f, 0)), .3f, .05f),
                St(Mod(pose, T(0, 0, 10), T(0, -.03f, 0)), .35f),
                St(Mod(pose, T(0, 0, 35), T(-.045f, -.05f, 0)), .3f, .45f),
            };
        if (c == 'Z')
            return new List<Step>
            {
                St(WithOffset(pose, -.04f, .04f, 0), .25f),
                St(WithOffset(pose, .04f, .04f, 0), .3f),
                St(WithOffset(pose, -.04f, -.04f, 0), .3f),
                St(WithOffset(pose, .04f, -.04f, 0), .3f, .4f),
            };
        return new List<Step> { St(pose, .3f, .85f) };
    }

    public static List<Step> Word(string key)
    {
        return W.TryGetValue(key, out var l) ? l : null;
    }

    public static bool HasWord(string key) { return W.ContainsKey(key); }

    public static string Label(string key)
    {
        foreach (var w in WordList) if (w.key == key) return w.label;
        return key;
    }

    // Majuscules, sans accents, sans apostrophes/traits d'union, espaces simples.
    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Trim().ToUpperInvariant().Replace('-', ' ').Replace("'", "").Replace("’", "");
        const string from = "ÀÂÄÉÈÊËÎÏÔÖÙÛÜÇ";
        const string to = "AAAEEEEIIOOUUUC";
        var sb = new StringBuilder();
        foreach (char ch in s)
        {
            int k = from.IndexOf(ch);
            sb.Append(k >= 0 ? to[k] : ch);
        }
        string r = sb.ToString();
        while (r.Contains("  ")) r = r.Replace("  ", " ");
        return r.Trim();
    }
}
