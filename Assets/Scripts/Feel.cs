using System.Collections.Generic;
using UnityEngine;

// GAME FEEL, sitnice koje se skupe u puno.
//  PREGLED ODREDISTA: kad predjes misem preko pijuna zasvijetli polje na koje bi
//  sletio, plus prsten ak bi tamo nekog pojeo. Vise ne moras brojati u glavi.
//  TITRANJE: pijuni na potezu koji IMAJU legalan potez lagano poskakuju pa odmah
//  vidis sto smijes a sto ne.
//  ENABLED=false gasi sve.
//
// Nista od ovog ne dira logiku igre, samo cita stanje i pomice vizual.
public class Feel : MonoBehaviour
{
    public static bool ENABLED = true;

    [Header("Pregled odredista")]
    public Color bojaOdredista = new Color(1f, 0.85f, 0.25f);
    public Color bojaJela = new Color(0.92f, 0.28f, 0.22f);
    public float dizanjeOdredista = 0.12f;

    [Header("Titranje mogucih poteza")]
    public float bobVisina = 0.07f;
    public float bobBrzina = 4.5f;

    Transform odrediste;            // polje koje trenutno svijetli
    Vector3 odredisteBaza;
    Renderer odredisteR;
    Color odredisteBojaStara;
    bool odredisteImaBoju;

    readonly Dictionary<Transform, Vector3> bobBaza = new();     // gdje pijun mirno stoji
    readonly Dictionary<Transform, Vector3> bobZadnji = new();   // gdje sam ga JA zadnji stavio

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("Feel (auto)").AddComponent<Feel>();
    }

    void LateUpdate()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // Dok se nesto animira ili nije moj potez -> sve mirno.
        if (TurnLock.Busy || !NetGame.CanAct())
        {
            OcistiOdrediste();
            OcistiBob();
            return;
        }

        // Dok karta ceka cilj -> titraju VALJANI CILJEVI, ne pijuni koje mozes pomaknuti.
        // Inace igrac ne zna na sto smije kliknuti (npr. ZAMJENA trazi tudjeg pijuna).
        CardManager cm = CardManager.Instance;
        if (cm != null && cm.CekaCilj != null)
        {
            OcistiOdrediste();
            AzurirajBobCiljeva(gm, cm);
            return;
        }

        AzurirajOdrediste(gm);
        AzurirajBob(gm);
    }

    // ---------- 1) pregled odredista ----------

    void AzurirajOdrediste(GameManager gm)
    {
        Kepec hover = (InputManager.Instance != null) ? InputManager.Instance.HoveraniKepec : null;
        if (hover == null || gm.gameState != GameState.OdabirKepeca) { OcistiOdrediste(); return; }

        Player p = gm.players[gm.currentPlayer];
        if (!gm.MozeLiSePomaknuti(p, hover, out int koraci, tiho: true)) { OcistiOdrediste(); return; }

        Transform cilj = PoljeNakonKoraka(p, hover, koraci, out bool pojestCe);
        if (cilj == null) { OcistiOdrediste(); return; }

        if (cilj != odrediste)
        {
            OcistiOdrediste();
            odrediste = cilj;
            odredisteBaza = cilj.position;
            odredisteR = cilj.GetComponentInChildren<Renderer>();
            if (odredisteR != null)
            {
                Material m = odredisteR.material;
                odredisteImaBoju = m.HasProperty("_BaseColor") || m.HasProperty("_Color");
                if (odredisteImaBoju)
                    odredisteBojaStara = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.color;
            }
        }

        // podigni + oboji (crveno ako tamo nekoga jedes)
        float puls = 1f + Mathf.Sin(Time.time * 8f) * 0.25f;
        odrediste.position = odredisteBaza + Vector3.up * (dizanjeOdredista * puls);
        if (odredisteR != null && odredisteImaBoju)
            Oboji(odredisteR, pojestCe ? bojaJela : bojaOdredista);
    }

    // Gdje kepec zavrsi nakon 'koraci' koraka + hoce li tamo nekoga pojesti.
    Transform PoljeNakonKoraka(Player p, Kepec k, int koraci, out bool pojestCe)
    {
        pojestCe = false;
        int idx = k.routePosition + koraci;
        if (idx < 0 || idx >= p.igracevaRuta.childNodeList.Count) return null;

        int poljeIdx = p.igracevaRuta.childNodeList[idx].vidljivoPoljeIndex;
        var ploca = VidljivaPloca.Instance;
        if (ploca == null || poljeIdx < 0 || poljeIdx >= ploca.vidljivaPolja.Count) return null;

        var polje = ploca.vidljivaPolja[poljeIdx];
        if (polje == null) return null;

        // ima li tamo protivnik?
        GameManager gm = GameManager.Instance;
        foreach (Player drugi in gm.players)
        {
            if (drugi == p) continue;
            foreach (Kepec kk in drugi.kepeci)
                if (drugi.BoardIndex(kk) == poljeIdx) { pojestCe = true; break; }
            if (pojestCe) break;
        }
        return polje.transform;
    }

    void OcistiOdrediste()
    {
        if (odrediste == null) return;
        odrediste.position = odredisteBaza;
        if (odredisteR != null && odredisteImaBoju) Oboji(odredisteR, odredisteBojaStara);
        odrediste = null; odredisteR = null; odredisteImaBoju = false;
    }

    static void Oboji(Renderer r, Color c)
    {
        Material m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        else m.color = c;
    }

    // ---------- 2) titranje pijuna koji mogu igrati ----------

    void AzurirajBob(GameManager gm)
    {
        if (gm.gameState != GameState.OdabirKepeca) { OcistiBob(); return; }

        Player p = gm.players[gm.currentPlayer];
        Kepec hover = (InputManager.Instance != null) ? InputManager.Instance.HoveraniKepec : null;

        HashSet<Transform> aktivni = new HashSet<Transform>();
        for (int i = 0; i < p.kepeci.Length; i++)
        {
            Kepec k = p.kepeci[i];
            if (k == null || k == hover) continue;              // hoverani ima svoj efekt
            if (!gm.MozeLiSePomaknuti(p, k, out _, tiho: true)) continue;

            Transform t = k.transform;
            aktivni.Add(t);
            if (!bobBaza.ContainsKey(t)) bobBaza[t] = t.position;

            float y = Mathf.Abs(Mathf.Sin(Time.time * bobBrzina + i * 0.9f)) * bobVisina;
            Vector3 np = bobBaza[t] + Vector3.up * y;
            t.position = np;
            bobZadnji[t] = np;
        }

        // one koji vise ne titraju vrati na mjesto
        List<Transform> za = null;
        foreach (var kv in bobBaza)
            if (!aktivni.Contains(kv.Key)) (za ??= new List<Transform>()).Add(kv.Key);
        if (za != null)
            foreach (var t in za) Vrati(t);
    }

    // Isto ko AzurirajBob samo sto pijuni dolaze iz CardManager.JeLiValjanCilj,
    // tak da highlight i prihvacanje klika ne mogu reci razlicito.
    void AzurirajBobCiljeva(GameManager gm, CardManager cm)
    {
        HashSet<Transform> aktivni = new HashSet<Transform>();

        for (int p = 0; p < gm.players.Count; p++)
        {
            Player igrac = gm.players[p];
            for (int i = 0; i < igrac.kepeci.Length; i++)
            {
                Kepec k = igrac.kepeci[i];
                if (k == null || !cm.JeLiValjanCilj(k)) continue;

                Transform t = k.transform;
                aktivni.Add(t);
                if (!bobBaza.ContainsKey(t)) bobBaza[t] = t.position;

                // brze i vise nego obicni bob -> "ovo klikni"
                float y = Mathf.Abs(Mathf.Sin(Time.time * (bobBrzina * 1.6f) + i * 0.7f)) * (bobVisina * 1.8f);
                Vector3 np = bobBaza[t] + Vector3.up * y;
                t.position = np;
                bobZadnji[t] = np;
            }
        }

        List<Transform> za = null;
        foreach (var kv in bobBaza)
            if (!aktivni.Contains(kv.Key)) (za ??= new List<Transform>()).Add(kv.Key);
        if (za != null) foreach (var t in za) Vrati(t);
    }

    void OcistiBob()
    {
        if (bobBaza.Count == 0) return;
        List<Transform> svi = new List<Transform>(bobBaza.Keys);
        foreach (var t in svi) Vrati(t);
    }

    // Vrati pijuna na mirnu poziciju, al SAMO ak je jos tam gdje sam ga ja stavio.
    // Ak ga je u medjuvremenu preuzela animacija pomaka ne diram ga, inace trzne natrag.
    void Vrati(Transform t)
    {
        if (t != null && bobBaza.TryGetValue(t, out Vector3 baza))
        {
            // Ako pomak NE animira, pijun ne bi smio biti nigdje osim na bazi -> uvijek ga
            // vrati (sprjecava da ostane odignut pa da se sljedeci put baza uhvati kriva i
            // pijun "odleti" iz mjesta). Dok animacija traje diramo ga samo ako je jos
            // tocno gdje smo ga ostavili (da ne trznemo animaciju pomaka).
            bool gdjeSamGaOstavio = bobZadnji.TryGetValue(t, out Vector3 zadnji)
                                    && (t.position - zadnji).sqrMagnitude < 0.0001f;
            if (!TurnLock.Busy || gdjeSamGaOstavio) t.position = baza;
        }

        bobBaza.Remove(t);
        bobZadnji.Remove(t);
    }
}
