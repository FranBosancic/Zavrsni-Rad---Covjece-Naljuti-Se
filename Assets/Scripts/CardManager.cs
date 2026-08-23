using System.Collections.Generic;
using UnityEngine;

// KARTE. Pravila:
//  1 karta po potezu (DUPLO daje jos jednu)
//  PROZOR (prije/nakon bacanja) -> UI sivi karte i pise zasto
//  nijedna karta ne dira pijune u cilju
//  sestica IZ KARTE ne daje dodatni potez, sestica s kocke daje
//
// Na mrezi karta ide ko komanda: cnl_card_req -> host provjeri -> cnl_card svima.
// Ciljanje je lokalno i cisto UI stvar, klikovi se ne salju nego se posalje karta
// i ciljevi odjednom. Spilom vlada host.
public class CardManager : MonoBehaviour
{
    public static CardManager Instance;
    public static bool ENABLED = true;

    // krece se s 3 karte, svak dobije po jednu nakon SVAKOG PUNOG KRUGA.
    // Kad te pojedu vise NE dobivas kartu, bilo je prejako.
    public const int HAND_LIMIT = 5, START_CARDS = 3;
    public const int KARATA_PO_KRUGU = 1;

    int zadnjiKrug;

    List<CardType>[] hands = new List<CardType>[4];
    public event System.Action OnHandChanged;

    // tko je odigrao koju kartu, UI to pokazuje da se vidi sto rade protivnici
    public event System.Action<int, CardType> OnKartaOdigrana;

    // stanje poteza
    bool kartaOdigranaOvajPotez;
    int duploKarte;                // DUPLO: koliko jos karata smijes odigrati (ne legendary, ne Duplo)
    public bool BacioJeKocku { get; private set; }
    public CardType? ZadnjaOdigrana { get; private set; }   // za DVOJNIK

    // stanje ciljanja
    public CardType? CekaCilj { get; private set; }
    int cekaIndexUruci = -1;
    Kepec prviOdabrani;
    public string Prompt { get; private set; } = "";

    // efekti koji traju
    readonly List<int> skupljeni = new();
    readonly List<int> prazniCiljevi = new();

    readonly bool[] preskaciBacanje = new bool[4];
    readonly bool[] parno = new bool[4], neparno = new bool[4], sigurno = new bool[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("CardManager (auto)").AddComponent<CardManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        for (int i = 0; i < 4; i++) hands[i] = new List<CardType>();
    }

    void Start()
    {
        for (int p = 0; p < 4; p++)
            for (int k = 0; k < START_CARDS; k++)
                hands[p].Add(CardDB.Random());

        GameManager gm = GameManager.Instance;
        if (gm != null) { gm.OnTurnChanged += OnTurn; gm.OnGameStateChanged += OnState; }

        new GameObject("CardHand2D (auto)").AddComponent<CardHand2D>();
        OnHandChanged?.Invoke();
    }

    void OnDestroy()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null) { gm.OnTurnChanged -= OnTurn; gm.OnGameStateChanged -= OnState; }
    }

    void Update()
    {
        if (CekaCilj != null && Input.GetMouseButtonDown(1)) Odustani();
    }

    void OnTurn(Player p)
    {
        kartaOdigranaOvajPotez = false;
        duploKarte = 0;
        BacioJeKocku = false;
        Odustani();

        int idx = GameManager.Instance.currentPlayer;
        if (preskaciBacanje[idx])
        {
            preskaciBacanje[idx] = false;
            Poruka("KRAĐA TEMPA - " + p.getIme() + " preskače red");

            // preskok mijenja tijek poteza pa to smije odluciti samo host,
            // klijent ne radi nista nego ceka cnl_end
            if (!NetGame.NetActive) GameManager.Instance.EndTurn();
            else if (NetGame.IsServer) NetGame.HostForsirajKrajPoteza();
            return;
        }

        PodijeliZaKrug();
        OnHandChanged?.Invoke();
    }

    // Jedna karta svakom po punom krugu. Racuna se iz numberOfTurns a NE ko "svaki
    // cetvrti poziv" jer sestica daje dodatni potez pa krug nema uvijek 4 poteza.
    // Vuci() sam pazi da spilom vlada host tak da se ruke ne mogu razici.
    void PodijeliZaKrug()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.players.Count == 0) return;

        int krug = gm.numberOfTurns / gm.players.Count;
        if (krug <= zadnjiKrug) return;
        zadnjiKrug = krug;

        for (int i = 0; i < gm.players.Count; i++) Vuci(i, KARATA_PO_KRUGU);
        Poruka("Novi krug - svi vuku kartu");
    }

    void OnState(GameState s)
    {
        if (s == GameState.OdabirKepeca) BacioJeKocku = true;
        else if (s == GameState.BacanjeKockice) BacioJeKocku = false;
        Odustani();
        OnHandChanged?.Invoke();
    }

    public List<CardType> CurrentHand()
    {
        GameManager gm = GameManager.Instance;
        return (gm != null) ? hands[gm.currentPlayer] : new List<CardType>();
    }

    public int BrojKarata(int igrac) => (igrac >= 0 && igrac < 4) ? hands[igrac].Count : 0;

    // za StateCheck, ruke su dio stanja koje se na mrezi mora slagati
    static readonly List<CardType> praznaRuka = new();
    public List<CardType> RukaZaProvjeru(int igrac) =>
        (igrac >= 0 && igrac < 4) ? hands[igrac] : praznaRuka;

    // ---------------- smije li se igrati + ZASTO ne ----------------

    public string ZastoNe(int index)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return "-";

        // Kad NIJE tvoj potez -> SVE karte zasivljene (bez obzira na prozor). Server
        // validaciju radi SmijeOdigrati/ZastoNeInterno posebno (po posiljatelju), pa
        // ova provjera smije biti tu (cisti UI), a ne unutar ZastoNeInterno.
        if (!NetGame.CanAct()) return "nije tvoj potez";

        List<CardType> ruka = CurrentHand();
        if (index < 0 || index >= ruka.Count) return "-";
        return ZastoNeInterno(index, ruka[index]);
    }

    // Isti uvjeti al bez UI dijela. Ovo host zove kad provjerava klijentov zahtjev,
    // kod njega CekaCilj nije postavljen jer se ciljalo kod klijenta.
    string ZastoNeInterno(int index, CardType c)
    {
        GameManager gm = GameManager.Instance;
        CardDB.Info info = CardDB.Get(c);
        {

        if (TurnLock.Busy) return "čekaj animaciju";

        if (kartaOdigranaOvajPotez && duploKarte <= 0) return "već si odigrao kartu";
        if (duploKarte > 0 && info.rijetkost == Rijetkost.Legendary) return "DUPLO ne može legendary";
        if (duploKarte > 0 && c == CardType.Duplo) return "DUPLO se ne lanča";

        if (info.prozor == Prozor.PrijeBacanja && BacioJeKocku) return "samo PRIJE bacanja";
        if (info.prozor == Prozor.NakonBacanja && !BacioJeKocku) return "samo NAKON bacanja";

        // SAMO karte koje mijenjaju bacanje ili SU tvoj pomak (+1/+2/+3, PONOVNO, IZLAZAK,
        // UNATRAG) imaju smisla prije nego pomaknes pijuna; nakon pomaka (canMove == false)
        // bi se odigrale u prazno, pa ih zasivimo. Ostale "nakon bacanja" (DUPLO, KRADA
        // TEMPA, ZAMJENA, POMOR, POVLACENJE, POZURI, DVOJNIK) smiju se igrati i poslije pomaka.
        if (!gm.canMove &&
            (c == CardType.PlusJedan || c == CardType.PlusDva || c == CardType.PlusTri
             || c == CardType.Ponovno || c == CardType.Izlazak || c == CardType.Unatrag))
            return "već si pomaknuo pijuna";

        // preduvjeti po karti, karta se sama zasivi kad nema smisla
        switch (c)
        {
            case CardType.Dvojnik:
                if (ZadnjaOdigrana == null) return "nema što kopirati";
                if (CardDB.Get(ZadnjaOdigrana.Value).rijetkost == Rijetkost.Legendary) return "ne kopira legendary";
                // inace bi Dvojnik zaobisao pravilo da se DUPLO ne lanca,
                // kopirao bi DUPLO i opet dobio pravo na jos jednu kartu
                if (ZadnjaOdigrana.Value == CardType.Duplo) return "ne kopira DUPLO";
                break;
            // Preduvjeti moraju biti TOCNI, ne samo "imam pijuna na stazi". Karta koja
            // prodje provjeru a padne u efektu vraca se u ruku (vidi Izvrsi), pa bi je
            // onda mogao igrati unedogled i potez nikad ne bi zavrsio. Bot je to i radio.
            case CardType.Pozuri:
                {
                    Player p = gm.players[gm.currentPlayer];
                    Kepec naj = NajdaljiNaStazi(p);
                    if (naj == null) return "nemaš pijuna na stazi";
                    if (!MozeToliko(p, naj, 3)) return "nema mjesta za +3";
                }
                break;

            case CardType.Unatrag:
                {
                    Player p = gm.players[gm.currentPlayer];
                    if (gm.zadnjiBaceniBroj <= 0) return "prvo baci kocku";
                    bool moze = false;
                    foreach (Kepec k in p.kepeci)
                        if (p.BoardIndex(k) >= 0 && k.routePosition - gm.zadnjiBaceniBroj >= 0) { moze = true; break; }
                    if (!moze) return "nijedan pijun ne može toliko nazad";
                }
                break;

            case CardType.Zamjena:
                {
                    if (NajdaljiNaStazi(gm.players[gm.currentPlayer]) == null) return "nemaš pijuna na stazi";
                    bool meta = false;
                    for (int i = 0; i < gm.players.Count && !meta; i++)
                    {
                        if (i == gm.currentPlayer) continue;
                        foreach (Kepec k in gm.players[i].kepeci)
                            if (gm.players[i].BoardIndex(k) >= 0) { meta = true; break; }
                    }
                    if (!meta) return "protivnici nemaju pijuna na stazi";
                }
                break;
        }
        return null;
        }
    }

    public bool CanPlay(int index) => ZastoNe(index) == null;

    // ---------------- odigravanje ----------------

    public void Play(int index)
    {
        if (!CanPlay(index)) return;

        CardType c = CurrentHand()[index];
        CardDB.Info info = CardDB.Get(c);

        if (info.cilj == Cilj.Nista)
        {
            prazniCiljevi.Clear();
            Odigraj(c, prazniCiljevi);
            return;
        }

        CekaCilj = c;
        cekaIndexUruci = index;
        prviOdabrani = null;
        Prompt = PromptZa(info.cilj);
        OnHandChanged?.Invoke();
    }

    static string PromptZa(Cilj cilj)
    {
        switch (cilj)
        {
            case Cilj.MojPijun: return "Klikni SVOG pijuna";
            case Cilj.MojPaProtivnicki: return "Klikni SVOG pijuna";
            case Cilj.Protivnik: return "Klikni pijuna igrača kojeg zaustavljaš";
            default: return "";
        }
    }

    public void Odustani()
    {
        if (CekaCilj == null) return;
        CekaCilj = null; cekaIndexUruci = -1; prviOdabrani = null; Prompt = "";
        OnHandChanged?.Invoke();
    }

    void PotrosiKartu(int index, CardType c)
    {
        List<CardType> ruka = CurrentHand();
        if (index >= 0 && index < ruka.Count) ruka.RemoveAt(index);

        // DUPLO trosi po jedno "pravo" za svaku iducu kartu
        if (duploKarte > 0 && c != CardType.Duplo) duploKarte--;
        kartaOdigranaOvajPotez = true;

        if (c != CardType.Dvojnik) ZadnjaOdigrana = c;   // dvojnik ne postaje "zadnja"
        CekaCilj = null; cekaIndexUruci = -1; prviOdabrani = null; Prompt = "";
        OnHandChanged?.Invoke();
    }

    public bool KlikNaPijuna(Kepec k)
    {
        if (CekaCilj == null) return false;

        GameManager gm = GameManager.Instance;
        Player ja = gm.players[gm.currentPlayer];
        bool moj = System.Array.IndexOf(ja.kepeci, k) >= 0;
        CardType c = CekaCilj.Value;
        int idx = cekaIndexUruci;   // zapamti PRIJE efekta (efekt moze okinuti Odustani)

        // klikovi SAMO skupljaju ciljeve, efekt ide tek u Odigraj() jer se preko
        // mreze salje jedna poruka (karta + ciljevi) a ne svaki klik posebno
        switch (CardDB.Get(c).cilj)
        {
            case Cilj.MojPijun:
                if (!moj) { Poruka("To nije tvoj pijun"); return true; }
                skupljeni.Clear(); skupljeni.Add(Kod(k));
                Odigraj(c, skupljeni);
                return true;

            case Cilj.MojPaProtivnicki:
                if (prviOdabrani == null)
                {
                    if (!moj) { Poruka("Prvo klikni SVOG pijuna"); return true; }
                    prviOdabrani = k; Prompt = "Sad klikni PROTIVNICKOG pijuna";
                    OnHandChanged?.Invoke(); return true;
                }
                if (moj) { Poruka("Sad treba PROTIVNIČKI pijun"); return true; }
                skupljeni.Clear(); skupljeni.Add(Kod(prviOdabrani)); skupljeni.Add(Kod(k));
                Odigraj(c, skupljeni);
                return true;

            case Cilj.Protivnik:
                if (moj) { Poruka("Odaberi PROTIVNIČKOG pijuna"); return true; }
                skupljeni.Clear(); skupljeni.Add(Kod(k));
                Odigraj(c, skupljeni);
                return true;
        }
        return false;
    }

    // Smije li se OVAJ pijun sad kliknuti ko cilj. Stoji tu a ne u UI-u da highlight
    // i stvarno prihvacanje klika nikad ne kazu razlicito.
    public bool JeLiValjanCilj(Kepec k)
    {
        if (CekaCilj == null || k == null) return false;

        GameManager gm = GameManager.Instance;
        if (gm == null) return false;
        Player ja = gm.players[gm.currentPlayer];
        bool moj = System.Array.IndexOf(ja.kepeci, k) >= 0;

        switch (CardDB.Get(CekaCilj.Value).cilj)
        {
            case Cilj.MojPijun:
                return moj && ja.BoardIndex(k) >= 0;

            case Cilj.MojPaProtivnicki:
                if (prviOdabrani == null) return moj && ja.BoardIndex(k) >= 0;
                if (moj) return false;
                {
                    int v = IndexVlasnika(k);
                    return v >= 0 && gm.players[v].BoardIndex(k) >= 0;
                }

            case Cilj.Protivnik:
                return !moj;
        }
        return false;
    }

    // ---------------- jedino mjesto koje mijenja stanje ----------------

    // lokalno: primijeni odmah. na mrezi: posalji hostu, on provjeri i vrati svima.
    void Odigraj(CardType c, List<int> ciljevi)
    {
        int me = GameManager.Instance.currentPlayer;
        Odustani();   // ciljanje je gotovo

        if (!NetGame.NetActive) { Izvrsi(me, c, ciljevi); return; }
        NetGame.RequestCard((int)c, ciljevi);
    }

    // Host odobrio (ili je lokalna igra) -> primijeni kod SVIH s istim parametrima.
    //
    // KARTA SE TROSI SAMO AKO EFEKT PRODJE. Prije se brisala iz ruke prije efekta pa
    // je npr. UNATRAG na pijuna koji nema mjesta iza sebe ostavljao igraca bez karte
    // i bez ikakvog ucinka. Efekt se i dalje izvodi nakon skidanja karte (PROMIJESAJ
    // racuna ruku bez sebe) al se sve vrati ako vrati false.
    // Neuspjeh ovisi samo o pozicijama i kocki pa svi klijenti odbiju isto.
    public void Izvrsi(int igrac, CardType c, List<int> ciljevi)
    {
        if (igrac < 0 || igrac >= 4) return;

        int i = hands[igrac].IndexOf(c);
        bool bilaURuci = i >= 0;

        // snimka stanja za povratak
        int sDuplo = duploKarte; bool sOdigrana = kartaOdigranaOvajPotez;
        CardType? sZadnja = ZadnjaOdigrana;

        if (bilaURuci) hands[igrac].RemoveAt(i);

        // redoslijed je bitan, DUPLO u svom efektu vraca kartaOdigranaOvajPotez na
        // false pa se zastavice moraju postaviti PRIJE efekta
        if (duploKarte > 0 && c != CardType.Duplo) duploKarte--;
        kartaOdigranaOvajPotez = true;
        if (c != CardType.Dvojnik) ZadnjaOdigrana = c;

        if (!PrimijeniEfekt(igrac, c, ciljevi))
        {
            if (bilaURuci) hands[igrac].Insert(Mathf.Clamp(i, 0, hands[igrac].Count), c);
            duploKarte = sDuplo;
            kartaOdigranaOvajPotez = sOdigrana;
            ZadnjaOdigrana = sZadnja;
            SyncRuku(igrac);
            OnHandChanged?.Invoke();
            return;
        }

        // kopija DVOJNIKA je potrosena pa makni cekanje cilja. Kod klijenta je Odustani()
        // vec pozvan u Odigraj(), al kod HOSTA nije jer on kopiju dobije ko mreznu poruku,
        // pa bi mu CekaCilj ostao visjeti i pustio jos jednu besplatnu kopiju.
        if (CekaCilj == c && cekaIndexUruci == -1) Odustani();

        Zvuk.Karta();
        OnKartaOdigrana?.Invoke(igrac, c);

        SyncRuku(igrac);
        OnHandChanged?.Invoke();
    }

    // smije li igrac SAD odigrati tu kartu, ovo host zove na mrezni zahtjev
    public bool SmijeOdigrati(int igrac, CardType c)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.currentPlayer != igrac) return false;

        // DVOJNIK koji kopira kartu S CILJEM ne salje "DVOJNIK" nego KOPIRANU kartu
        // (KlikNaPijuna -> Odigraj(CekaCilj)). Ta kopija nije u ruci pa ju je provjera
        // "imas li tu kartu" odbijala i potez je na mrezi tiho nestajao, igrac klikne
        // mete i ne dogodi se nista. Lokalno se nije vidjelo jer Odigraj tad ide ravno
        // u Izvrsi, bez hosta.
        //
        // Kopija valja tocno dok host I SAM ceka cilj za nju. To se dogodi jedino unutar
        // vec odobrenog DVOJNIKA, a cekaIndexUruci == -1 znaci "nije karta iz ruke".
        // Zato se ne zove ZastoNeInterno, preduvjeti su provjereni kad je DVOJNIK
        // odobren a sad bi kartaOdigranaOvajPotez ionako lazno odbio kopiju.
        if (CekaCilj == c && cekaIndexUruci == -1) return true;

        if (!hands[igrac].Contains(c)) return false;
        int idx = hands[igrac].IndexOf(c);
        return ZastoNeInterno(idx, c) == null;
    }

    static int Kod(Kepec k)
    {
        GameManager gm = GameManager.Instance;
        for (int p = 0; p < gm.players.Count; p++)
        {
            int j = System.Array.IndexOf(gm.players[p].kepeci, k);
            if (j >= 0) return p * 4 + j;
        }
        return -1;
    }

    static Kepec IzKoda(int kod)
    {
        GameManager gm = GameManager.Instance;
        int p = kod / 4, j = kod % 4;
        if (p < 0 || p >= gm.players.Count) return null;
        if (j < 0 || j >= gm.players[p].kepeci.Length) return null;
        return gm.players[p].kepeci[j];
    }

    // ---------------- efekti bez cilja ----------------

    // 'igrac' je onaj koji je odigrao kartu, ne nuzno lokalni. Bitno na mrezi.
    // Vraca false ako efekt nije prosao, onda Izvrsi() vrati kartu u ruku.
    bool PrimijeniEfekt(int igrac, CardType c, List<int> ciljevi)
    {
        switch (CardDB.Get(c).cilj)
        {
            case Cilj.MojPijun:
                return ciljevi.Count >= 1 && PrimijeniUnatrag(igrac, IzKoda(ciljevi[0]));

            case Cilj.MojPaProtivnicki:
                return ciljevi.Count >= 2 && PrimijeniZamjena(igrac, IzKoda(ciljevi[0]), IzKoda(ciljevi[1]));

            case Cilj.Protivnik:
                if (ciljevi.Count >= 1)
                {
                    int vlasnik = ciljevi[0] / 4;
                    if (vlasnik >= 0 && vlasnik < 4)
                    {
                        preskaciBacanje[vlasnik] = true;
                        Poruka("KRAĐA TEMPA na " + GameManager.Instance.players[vlasnik].getIme());
                        return true;
                    }
                }
                return false;
        }
        return Primijeni(igrac, c);
    }

    bool Primijeni(int igrac, CardType c)
    {
        GameManager gm = GameManager.Instance;
        int me = igrac;

        switch (c)
        {
            case CardType.PlusJedan: PlusN(gm, 1); break;
            case CardType.PlusDva: PlusN(gm, 2); break;
            case CardType.PlusTri: PlusN(gm, 3); break;

            case CardType.Ponovno:
                gm.zadnjiBaceniBroj = 0; gm.canMove = true;
                gm.SetGameState(GameState.BacanjeKockice);
                if (gm.diceGlow != null) gm.diceGlow.StartGlow();
                Poruka("PONOVNO");
                break;

            case CardType.Izlazak:
                gm.dozvoliIzlazakBezSestice = true;
                Poruka("IZLAZAK dozvoljen");
                break;

            case CardType.Parno: parno[me] = true; Poruka("PARNO vrijedi kao 6"); break;
            case CardType.Neparno: neparno[me] = true; Poruka("NEPARNO vrijedi kao 6"); break;
            case CardType.Sigurno: sigurno[me] = true; Poruka("SIGURNO: najmanje 4"); break;

            case CardType.RandomRuka:
                {
                    // SLUCAJNO SMIJE VUCI SAMO HOST. Ovaj efekt se kroz Izvrsi() vrti
                    // na SVAKOM klijentu, pa da svaki zove CardDB.Random svi bi dobili
                    // razlicite karte. Klijent ne dira ruku, dobije je kroz cnl_hand.
                    Poruka("PROMIJEŠAJ");
                    if (NetGame.NetActive && !NetGame.IsServer) break;

                    int n = hands[me].Count;
                    hands[me].Clear();
                    for (int i = 0; i < n; i++) hands[me].Add(CardDB.Random());
                    SyncRuku(me);
                    OnHandChanged?.Invoke();
                }
                break;

            case CardType.Duplo:
                duploKarte = 2;                   // jos DVIJE karte s ucinkom (namjerno se ne pise na kartici)
                kartaOdigranaOvajPotez = false;
                Poruka("DUPLO");
                break;

            case CardType.Pozuri:
                {
                    Kepec k = NajdaljiNaStazi(gm.players[me]);
                    if (k == null) { Poruka("Nemaš pijuna na stazi"); return false; }
                    if (!PomakniDirektno(gm.players[me], k, 3)) { Poruka("Nema mjesta za +3"); return false; }
                    Poruka("POŽURI +3");
                }
                break;

            case CardType.Dvojnik:
                if (ZadnjaOdigrana == null) return false;
                {
                    CardType kopija = ZadnjaOdigrana.Value;
                    Poruka("DVOJNIK kopira " + CardDB.Get(kopija).name);
                    if (CardDB.Get(kopija).cilj == Cilj.Nista) return Primijeni(igrac, kopija);
                    CekaCilj = kopija; cekaIndexUruci = -1; prviOdabrani = null;
                    Prompt = PromptZa(CardDB.Get(kopija).cilj);
                    OnHandChanged?.Invoke();
                }
                break;

            case CardType.Wipe:
                {
                    int n = 0;
                    foreach (Player p in gm.players)
                        foreach (Kepec k in p.kepeci)
                            if (p.BoardIndex(k) >= 0) { StartCoroutine(k.VratiNaStartAnimirano()); n++; }
                    Poruka("POMOR! " + n + " pijuna ide kući");
                }
                break;

            case CardType.SviVracaju:
                {
                    foreach (Player p in gm.players)
                    {
                        Kepec k = NajdaljiNaStazi(p);
                        if (k != null) StartCoroutine(k.VratiNaStartAnimirano());
                    }
                    Poruka("POVLAČENJE");
                }
                break;
        }
        return true;
    }

    // +1 / +2 / +3 dijele isti efekt, razlikuju se samo iznosom i rijetkoscu
    void PlusN(GameManager gm, int n)
    {
        gm.zadnjiBaceniBroj += n;
        // sestica IZ KARTE ne nosi dodatni potez, isto ko PARNO/NEPARNO.
        // Bez ovog se +N igrao NAKON potrosenog pomaka cisto da se kupi jos
        // jedan potez pa su se potezi lancali u nedogled.
        if (gm.zadnjiBaceniBroj == 6) gm.zabraniDodatniPotez = true;
        Poruka("+" + n + "  ->  " + gm.zadnjiBaceniBroj);
    }

    // ---------------- efekti s ciljem ----------------

    bool PrimijeniUnatrag(int igrac, Kepec k)
    {
        GameManager gm = GameManager.Instance;
        if (k == null) return false;
        Player ja = gm.players[igrac];
        int koraka = gm.zadnjiBaceniBroj;

        if (k.zavrsio || k.JelKepecNaPocetku()) { Poruka("Taj pijun nije na stazi"); return false; }
        if (koraka <= 0) { Poruka("Prvo baci kocku"); return false; }
        if (k.routePosition - koraka < 0) { Poruka("Ne može toliko nazad"); return false; }

        k.routePosition -= koraka;
        PostaviNaPolje(ja, k);
        ja.ProvjeriJedenje(k);
        gm.canMove = false;
        Poruka("UNATRAG " + koraka);
        return true;
    }

    bool PrimijeniZamjena(int igrac, Kepec moj, Kepec tudji)
    {
        GameManager gm = GameManager.Instance;
        if (moj == null || tudji == null) return false;
        Player ja = gm.players[igrac];
        int vlasnik = IndexVlasnika(tudji);
        if (vlasnik < 0) return false;
        Player drugi = gm.players[vlasnik];

        if (moj.zavrsio || tudji.zavrsio) { Poruka("Pijun u cilju se ne dira"); return false; }
        if (moj.JelKepecNaPocetku() || tudji.JelKepecNaPocetku()) { Poruka("Oba moraju biti na stazi"); return false; }

        int globMoj = ja.BoardIndex(moj), globTudji = drugi.BoardIndex(tudji);
        if (globMoj < 0 || globTudji < 0) { Poruka("Nisu na stazi"); return false; }

        int novaMoj = IndexNaRuti(ja, globTudji), novaTudji = IndexNaRuti(drugi, globMoj);
        if (novaMoj < 0 || novaTudji < 0) { Poruka("Ta se polja ne mogu zamijeniti"); return false; }

        moj.routePosition = novaMoj; tudji.routePosition = novaTudji;
        PostaviNaPolje(ja, moj); PostaviNaPolje(drugi, tudji);

        // gleda se samo MOJ pijun, oba polja su bila zauzeta bas tim dvama pijunima
        // pa na protivnikovom novom polju (mom starom) nema koga jesti
        ja.ProvjeriJedenje(moj);

        gm.canMove = false;
        Poruka("ZAMJENA");
        return true;
    }

    // ---------------- helperi ----------------

    // pijun koji je najdalje odmakao a jos je na stazi (nije doma ni u cilju)
    static Kepec NajdaljiNaStazi(Player p)
    {
        Kepec naj = null;
        foreach (Kepec k in p.kepeci)
            if (p.BoardIndex(k) >= 0 && (naj == null || k.routePosition > naj.routePosition)) naj = k;
        return naj;
    }

    static bool PomakniDirektno(Player p, Kepec k, int koraka)
    {
        if (!MozeToliko(p, k, koraka)) return false;
        k.routePosition += koraka;
        PostaviNaPolje(p, k);
        p.ProvjeriJedenje(k);   // sletiti kartom na protivnika mora znaciti isto sto i kockom
        return true;
    }

    static void PostaviNaPolje(Player p, Kepec k)
    {
        int idx = p.igracevaRuta.childNodeList[k.routePosition].vidljivoPoljeIndex;
        var polje = VidljivaPloca.Instance.vidljivaPolja[idx];
        if (polje != null) k.TeleportTo(Kepec.GornjaPloha(polje.transform));
    }

    static bool MozeToliko(Player p, Kepec k, int koraka)
    {
        if (k == null || k.zavrsio || k.JelKepecNaPocetku()) return false;
        return k.routePosition + koraka + 1 <= p.igracevaRuta.childNodeList.Count;
    }

    static int IndexNaRuti(Player p, int globalnoPolje)
    {
        var lista = p.igracevaRuta.childNodeList;
        for (int i = 0; i < lista.Count; i++)
            if (lista[i].vidljivoPoljeIndex == globalnoPolje) return i;
        return -1;
    }

    static int IndexVlasnika(Kepec k)
    {
        GameManager gm = GameManager.Instance;
        for (int i = 0; i < gm.players.Count; i++)
            if (System.Array.IndexOf(gm.players[i].kepeci, k) >= 0) return i;
        return -1;
    }

    // ---------------- bacanje: modifikatori iz karata ----------------

    // zove GameManager kad kocka padne. sestica IZ KARTE ne daje dodatni potez.
    public int IzmijeniBacanje(int broj)
    {
        GameManager gm = GameManager.Instance;
        int i = gm.currentPlayer;

        if (sigurno[i]) { sigurno[i] = false; if (broj < 4) { broj = 4; Poruka("SIGURNO -> 4"); } }

        if (parno[i]) { parno[i] = false; if (broj % 2 == 0) { broj = 6; gm.zabraniDodatniPotez = true; Poruka("PARNO -> 6"); } }
        if (neparno[i]) { neparno[i] = false; if (broj % 2 == 1) { broj = 6; gm.zabraniDodatniPotez = true; Poruka("NEPARNO -> 6"); } }

        return broj;
    }

    // ---------------- izvlacenje ----------------

    public void Vuci(int igrac, int kolikoKarata)
    {
        if (igrac < 0 || igrac >= 4) return;

        // SPILOM VLADA HOST, klijent ne vuce sam nego dobije ruku porukom.
        // Inace bi svaki vukao svojim Randomom i ruke bi se razisle.
        if (NetGame.NetActive && !NetGame.IsServer) return;

        for (int i = 0; i < kolikoKarata; i++)
        {
            if (hands[igrac].Count >= HAND_LIMIT) break;
            hands[igrac].Add(CardDB.Random());
        }
        SyncRuku(igrac);
        OnHandChanged?.Invoke();
    }

    // ---------------- sinkronizacija ruku (ruke su OTVORENE) ----------------

    // Host salje CIJELU ruku a ne "izvukao je kartu X". Ruka je max 5 karata pa je
    // jeftino, a ovak nijedna izgubljena ili zakasnjela poruka ne ostavi razliku.
    void SyncRuku(int igrac)
    {
        if (!NetGame.NetActive || !NetGame.IsServer) return;
        var kodovi = new List<int>(hands[igrac].Count);
        foreach (CardType c in hands[igrac]) kodovi.Add((int)c);
        NetGame.PosaljiRuku(igrac, kodovi);
    }

    // host zove na pocetku igre da svi krenu s istim rukama
    // (svaka instanca ih je pri ucitavanju scene izvukla sebi lokalno)
    public void SyncSveRuke()
    {
        if (!NetGame.NetActive || !NetGame.IsServer) return;
        for (int i = 0; i < 4; i++) SyncRuku(i);
    }

    // Klijent primjenjuje hostovu ruku.
    public void PostaviRuku(int igrac, List<int> kodovi)
    {
        if (igrac < 0 || igrac >= 4) return;
        hands[igrac].Clear();
        foreach (int k in kodovi) hands[igrac].Add((CardType)k);
        OnHandChanged?.Invoke();
    }

    // Kad te pojedu NE dobivas kartu, karte idu samo po krugu.
    // Metoda ostaje jer je Player zove, prazna je da izvor karata bude na jednom mjestu.
    public void PijunPojeden(int vlasnikIndex) { }

    // ---------------- poruke ----------------

    // poruke karata idu u dnevnik desno (PorukeLog) a ne vise ko 3D tekst iznad
    // pijuna. Efekt karte cesto nema svoje mjesto na ploci ("PARNO vrijedi kao 6"),
    // a kad se lanca vise efekata u 3D su se preklapali jedan preko drugog.
    void Poruka(string s)
    {
        Debug.Log("[KARTA] " + s);
        if (PorukeLog.Instance != null) PorukeLog.Instance.Dodaj(s);
    }
}
