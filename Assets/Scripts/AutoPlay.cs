using UnityEngine;

// AUTOPLAY BOT za testiranje. Igra sam: baci kocku -> odaberi prvi legalan pijun ->
// kraj poteza. Koristi ISTE ulazne tocke kao pravi klik (DiceRoll.PokusajBaciti,
// Kepec.OnClicked, NetGame.RequestEndTurn), pa testira pravi put kroz mrezu, ne shortcut.
//
// Pali se tipkom F8 (u svakom prozoru zasebno).
//  - LOKALNO (bez mreze): bot igra SVA 4 igraca -> brzo izvrti jedenje, cilj, pobjedu.
//  - NA MREZI: svaki instance igra SAMO svog igraca (NetGame.CanAct() to cuva),
//    pa upali F8 u svima. Onda partija ide sama, a StateCheck logira hasheve za desync.
//
// Namjerno "glup" bot: prvi legalan potez. Cilj je pokriti edge caseove, ne igrati dobro.
public class AutoPlay : MonoBehaviour
{
    public static bool ENABLED = true;   // false = ni F8 ne radi (finalna igra)
    public static bool Running = false;

    // Za automatizirani test bez ljudskog klika (Claude ga pokrece preko MCP-a):
    public static bool AUTOSTART = false;  // true = bot krene sam (Claude ga tako pokrece preko MCP-a)
    public static float TIME_SCALE = 6f;   // ubrzaj igru dok bot radi (6 = ~6x brze)

    public KeyCode toggleKey = KeyCode.F8;
    public KeyCode zavrsiKey = KeyCode.F9;   // odmah zavrsi partiju (da se vidi ekran pobjednika)
    public float interval = 0.35f;       // pauza izmedju akcija

    [Header("Karte")]
    public bool igrajKarte = true;       // false = bot igra samo base game
    public float sansaZaKartu = 0.5f;    // koliko cesto pokusa odigrati kartu

    float cooldown;
    readonly System.Collections.Generic.List<int> igriveBuf = new();

    // Karte koje su OVAJ potez pokusane a nisu prosle. Otkad se neuspjela karta vraca
    // u ruku, bot bi je inace vrtio unedogled i potez ne bi nikad zavrsio.
    readonly System.Collections.Generic.HashSet<CardType> neuspjele = new();
    int potezZaNeuspjele = -1;
    static readonly System.Collections.Generic.List<Kepec> kandidati = new();

    void Start()
    {
        if (AUTOSTART) Postavi(true);
    }

    void OnDisable()
    {
        Time.timeScale = 1f; // da ubrzanje ne ostane nakon izlaska iz Play modea
    }

    void Postavi(bool on)
    {
        Running = on;

        // NA MREZI ubrzanje mora ostat 1x. Instance se ne pale u isti tren pa bi jedna
        // isla 6x brze od ostalih i bila cijeli potez ispred, a to onda nije test mreze
        // nego rucno napravljen lag. Ubrzanje ide samo za lokalni test.
        float ts = NetGame.NetActive ? 1f : Mathf.Max(0.1f, TIME_SCALE);
        Time.timeScale = on ? ts : 1f;

        Debug.Log($"[BOT] {(on ? "UPALJEN" : "UGASEN")} (timeScale={Time.timeScale})");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("AutoPlay (auto)").AddComponent<AutoPlay>();
    }

    void Update()
    {
        if (Input.GetKeyDown(toggleKey)) Postavi(!Running);
        if (Input.GetKeyDown(zavrsiKey)) ZavrsiOdmah();

        if (!Running) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // igra gotova -> bot staje sam (inace bi igrao iza ekrana pobjednika)
        if (gm.IgraGotova) { Running = false; Time.timeScale = 1f; return; }

        // ne diraj nista dok se kocka vrti ili pijun hoda
        if (TurnLock.Busy) { cooldown = interval; return; }

        // na mrezi: samo kad je MOJ potez i kad je igra pocela
        if (!NetGame.CanAct()) return;

        cooldown -= Time.deltaTime;
        if (cooldown > 0f) return;
        cooldown = interval;

        Player ja = gm.players[gm.currentPlayer];

        // Karte: pokusaj odigrati prije akcije. CanPlay sam pazi na prozor
        // (prije/nakon bacanja), pa isti poziv radi u oba stanja.
        if (igrajKarte && ProbajKartu(gm, ja)) return;

        switch (gm.gameState)
        {
            case GameState.BacanjeKockice:
                if (gm.dice != null) gm.dice.PokusajBaciti();
                break;

            case GameState.OdabirKepeca:
                if (!gm.canMove) { KrajPoteza(); break; } // vec sam pomakao ovaj potez

                int idx = PrviLegalan(gm, ja);
                if (idx >= 0) ja.kepeci[idx].OnClicked();
                else KrajPoteza();                        // nema legalnog poteza -> skip
                break;
        }
    }

    // F9 = ODMAH ZAVRSI IGRU. Cisto testna stvar, igra zna trajati 600+ poteza pa se
    // ekran pobjednika inace prakticki ne moze vidjeti. Pobjednik je onaj koji vodi,
    // najvise pijuna u cilju pa najveci napredak po ruti.
    // SAMO LOKALNO. Na mrezi bi jedna instanca zavrsila igru a ostale ne.
    void ZavrsiOdmah()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.IgraGotova) return;
        if (NetGame.NetActive) { Debug.Log("[BOT] F9 radi samo u lokalnoj igri."); return; }

        Player naj = null;
        int najRez = int.MinValue;
        foreach (Player p in gm.players)
        {
            int duljina = (p.igracevaRuta != null) ? p.igracevaRuta.childNodeList.Count : 0;
            int uCilju = 0, napredak = 0;
            foreach (Kepec k in p.kepeci)
            {
                if (k.zavrsio) { uCilju++; napredak += duljina; }
                else if (k.routePosition >= 0 && k.routePosition < duljina) napredak += k.routePosition + 1;
            }
            int rez = uCilju * 100000 + napredak;   // cilj je uvijek jaci od napretka
            if (rez > najRez) { najRez = rez; naj = p; }
        }

        if (naj == null) return;
        Running = false;
        Time.timeScale = 1f;
        Debug.Log("[BOT] F9: partija prekinuta, pobjednik po vodstvu = " + naj.getIme());
        gm.ProglasiPobjednika(naj);
    }

    // ---------------- karte ----------------

    // Namjerno glup, uzme NASUMICNU igrivu kartu i nasumicne legalne ciljeve.
    // Nije mu cilj dobro igrati nego proci kroz sto vise kombinacija. Na mrezi
    // ovak kroz StateCheck hasheve ulovi razlike koje rukom nikad ne bi pogodio.
    bool ProbajKartu(GameManager gm, Player ja)
    {
        CardManager cm = CardManager.Instance;
        if (cm == null) return false;

        // Zaostalo ciljanje (npr. iz rucnog testa) bi zaglavilo bota: klikao bi pijune,
        // a KlikNaPijuna bi svaki klik trosio na odbijenicu i potez nikad ne bi zavrsio.
        if (cm.CekaCilj != null) { cm.Odustani(); return true; }

        if (gm.numberOfTurns != potezZaNeuspjele) { potezZaNeuspjele = gm.numberOfTurns; neuspjele.Clear(); }
        if (Random.value > sansaZaKartu) return false;

        var ruka = cm.CurrentHand();
        igriveBuf.Clear();
        for (int i = 0; i < ruka.Count; i++)
            if (cm.CanPlay(i) && !neuspjele.Contains(ruka[i])) igriveBuf.Add(i);
        if (igriveBuf.Count == 0) return false;

        int idx = igriveBuf[Random.Range(0, igriveBuf.Count)];
        CardType tip = ruka[idx];
        int prijeKarata = ruka.Count;
        Cilj cilj = CardDB.Get(tip).cilj;
        cm.Play(idx);

        if (cm.CekaCilj != null) NahraniCiljeve(gm, ja, cilj);
        if (cm.CekaCilj != null) cm.Odustani();   // cilj se nije dao ispuniti -> ne zaglavi

        // Ruka se nije smanjila -> karta nije prosla. Ne diraj je vise ovaj potez.
        if (cm.CurrentHand().Count >= prijeKarata) neuspjele.Add(tip);

        return true;
    }

    // Posalje klikove kroz PRAVI put (Kepec.OnClicked), ne shortcut.
    void NahraniCiljeve(GameManager gm, Player ja, Cilj cilj)
    {
        switch (cilj)
        {
            case Cilj.MojPijun:
                Klik(NasumicanMoj(ja));
                break;

            case Cilj.MojPaProtivnicki:
                Klik(NasumicanMoj(ja));
                Klik(NasumicanTudji(gm, ja));
                break;

            case Cilj.Protivnik:
                Klik(NasumicanTudji(gm, ja));
                break;
        }
    }

    static void Klik(Kepec k) { if (k != null) k.OnClicked(); }

    static Kepec NasumicanMoj(Player ja, Kepec osim = null)
    {
        kandidati.Clear();
        foreach (Kepec k in ja.kepeci)
            if (k != osim && ja.BoardIndex(k) >= 0) kandidati.Add(k);
        if (kandidati.Count == 0) return null;
        return kandidati[Random.Range(0, kandidati.Count)];
    }

    static Kepec NasumicanTudji(GameManager gm, Player ja)
    {
        kandidati.Clear();
        foreach (Player p in gm.players)
        {
            if (p == ja) continue;
            foreach (Kepec k in p.kepeci)
                if (p.BoardIndex(k) >= 0) kandidati.Add(k);
        }
        if (kandidati.Count == 0) return null;
        return kandidati[Random.Range(0, kandidati.Count)];
    }

    // tiho:true da probavanje svih pijuna ne zatrpa konzolu odbijenicama
    static int PrviLegalan(GameManager gm, Player ja)
    {
        for (int i = 0; i < ja.kepeci.Length; i++)
            if (gm.MozeLiSePomaknuti(ja, ja.kepeci[i], out _, tiho: true))
                return i;
        return -1;
    }

    static void KrajPoteza()
    {
        if (NetGame.NetActive) NetGame.RequestEndTurn();
        else if (GameManager.Instance != null) GameManager.Instance.EndTurn();
    }
}
