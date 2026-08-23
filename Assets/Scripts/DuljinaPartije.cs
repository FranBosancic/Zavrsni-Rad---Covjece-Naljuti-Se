using System.Collections.Generic;
using UnityEngine;

// DULJINA RUTE, bira se u lobbyju prije pocetka.
//
// Ruta je 41 cvor a svaki ima 4 pijuna, znaci 164 koraka do pobjede. Na punoj ruti
// nakon 291 poteza najbolji je imao tek 2/4 pijuna u cilju i igra jos nije bila gotova.
// Na prepolovljenoj zavrsi u 248 poteza.
//
// PRORJEDJIVANJE: izbaci se svaki P-ti cvor. Ploca se ne dira, pijun samo preskoci to
// polje u jednom koraku a izbacena polja se prigase (vidi PrigusiIzbacena).
//
// ZASTO SAMO P = 2, 5 ILI 10: igraci krecu na poljima 0/10/20/30 u petlji od 40.
// Da SVI izgube ista polja i da se i dalje sretaju na istima (inace nema jedenja!),
// P mora dijeliti 10. Isprobano:
//     P=2  -> ruta 21  simetricno DA
//     P=3  -> ruta 28  simetricno NE
//     P=4  -> ruta 31  simetricno NE   <- zato "svako 4." ne ide
//     P=5  -> ruta 33  simetricno DA
public static class DuljinaPartije
{
    public enum Vrsta { Duga = 0, Srednja = 1, Kratka = 2 }

    public static Vrsta Izbor = Vrsta.Duga;
    static bool primijenjeno;

    // koliko polja preskace: 0 = nista, inace "makni svako P-to"
    public static int Period(Vrsta v)
    {
        switch (v)
        {
            case Vrsta.Kratka: return 2;    // 41 -> 21
            case Vrsta.Srednja: return 5;   // 41 -> 33
            default: return 0;              // sva polja
        }
    }

    public static string Opis(Vrsta v)
    {
        switch (v)
        {
            case Vrsta.Kratka: return "KRATKA";
            case Vrsta.Srednja: return "SREDNJA";
            default: return "DUGA";
        }
    }

    public static string Detalj(Vrsta v)
    {
        switch (v)
        {
            case Vrsta.Kratka: return "bez svakog 2. polja";
            case Vrsta.Srednja: return "bez svakog 5. polja";
            default: return "sva polja";
        }
    }

    public static Vrsta Sljedeca(Vrsta v) => (Vrsta)(((int)v + 1) % 3);

    // Zove se TOCNO JEDNOM na pocetku partije (lokalno iz lobbyja, na mrezi iz
    // NetGame.ApplyStart s vrijednoscu koju je poslao host). Mora biti prije prvog
    // pomaka: svi pijuni su tada doma (routePosition -1), pa se nista ne preracunava.
    public static void Primijeni(Vrsta v)
    {
        if (primijenjeno) return;
        primijenjeno = true;
        Izbor = v;

        int P = Period(v);
        if (P <= 1) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        var ostaju = new HashSet<int>();

        foreach (Player p in gm.players)
        {
            if (p == null || p.igracevaRuta == null) continue;
            var stara = p.igracevaRuta.childNodeList;
            if (stara == null || stara.Count < 4) continue;

            var nova = new List<RouteNode>(stara.Count);
            for (int i = 0; i < stara.Count; i++)
                if (i % P != P - 1) { nova.Add(stara[i]); ostaju.Add(stara[i].vidljivoPoljeIndex); }

            p.igracevaRuta.childNodeList = nova;
        }

        PrigusiIzbacena(ostaju);

        Debug.Log("[DULJINA] " + Opis(v) + " (" + Detalj(v) + "): ruta "
                  + gm.players[0].igracevaRuta.childNodeList.Count + " polja.");
    }

    // polja koja vise nisu ni na cijoj ruti ostaju vidljiva al prigusena, da se vidi
    // da ploca nije okrnjena nego da se preko njih preskace
    static void PrigusiIzbacena(HashSet<int> ostaju)
    {
        if (VidljivaPloca.Instance == null) return;

        var polja = VidljivaPloca.Instance.vidljivaPolja;
        for (int i = 0; i < polja.Count; i++)
        {
            if (polja[i] == null || ostaju.Contains(i)) continue;
            foreach (Renderer r in polja[i].GetComponentsInChildren<Renderer>(true))
                Prozirno(r, 0.5f);
        }
    }

    // URP Lit je po defaultu neproziran, sama alpha u boji ne radi nista dok se
    // materijal ne prebaci u Transparent (blend, bez ZWrite, render queue 3000).
    static void Prozirno(Renderer r, float alpha)
    {
        Material m = r.material;   // instanca, ne dira shared asset
        if (m == null) return;

        m.SetOverrideTag("RenderType", "Transparent");
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);   // 1 = Transparent
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
        c.a = alpha;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);

        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        primijenjeno = false;
        Izbor = Vrsta.Duga;
    }
}
