using System;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public DiceRoll dice;
    public Glow diceGlow;

    public List<Player> players = new List<Player>();

    public int currentPlayer = 0;
    public int numberOfTurns = 0;

    // Eventi za UI ili animacije
    public event Action<GameState> OnGameStateChanged;
    public event Action<Player> OnTurnChanged;
    public event Action<Player> OnPobjednik;   // igra je gotova

    public bool IgraGotova { get; private set; }

    // Zove Player kad mu svi pijuni zavrse. Deterministicki je (svaki klijent
    // izracuna isto), pa se ne mora slati preko mreze.
    public void ProglasiPobjednika(Player p)
    {
        if (IgraGotova) return;
        IgraGotova = true;
        Debug.Log($"[KRAJ] Pobjednik: {p.getIme()}");
        OnPobjednik?.Invoke(p);
    }

    public VidljivaPloca vidljivaPloca;

    public GameState gameState = GameState.BacanjeKockice;

    public int zadnjiBaceniBroj;

    public bool dozvoliIzlazakBezSestice = false; // karta Izlazak
    public bool extraTurn = false;                // karta Krada poteza
    public int kartaKorakaZaPomak = 0;            // karta +2/+4: klikni pijuna za pomak

    // Sesticu s KOCKE nagradjujemo dodatnim potezom, sesticu IZ KARTE ne.
    // Inace se dodatni potezi lancaju (PARNO/NEPARNO, +2 do sest...) i swing je nepratljiv.
    public bool zabraniDodatniPotez = false;
   

    // Potrebno da postoji samo jedna instanca ove klase => singleton
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        dice.OnDiceRollComplete += OnDiceRollComplete;

    }

    // Ovo je potrebno samo zato da se UI dobro postavi
    void Start()
    {
        InitGame();

        diceGlow.StartGlow();
    }

    void InitGame()
    {
        ucitajImena();
        Debug.Log("Igra starta, prvi igrac: " + players[currentPlayer].getIme());
        // Potrebno za UI
        Zvuk.Potez();
        OnTurnChanged?.Invoke(players[currentPlayer]);
        OnGameStateChanged?.Invoke(gameState);
    }


    // BACANJE KOCKICE -> ODABIR KEPECA -> KRETANJE

    // metoda koja se poziva kroz event
    private void OnDiceRollComplete(int rolledNumber)
    {
        if (gameState != GameState.BacanjeKockice)
            return;

        Player player = players[currentPlayer];

        zadnjiBaceniBroj = rolledNumber;

        // karte mogu izmijeniti rezultat (SIGURNO / PARNO / NEPARNO)
        if (CardManager.Instance != null)
            zadnjiBaceniBroj = CardManager.Instance.IzmijeniBacanje(zadnjiBaceniBroj);
        Debug.Log($"GameManager primio broj: {zadnjiBaceniBroj} za igraca {player.getIme()}");
        gameState = GameState.OdabirKepeca;
        OnGameStateChanged?.Invoke(gameState);
        diceGlow.StopGlow();
        // Karte se dobivaju ISKLJUCIVO po punom krugu (CardManager.PodijeliZaKrug), NE kad
        // nema legalnog poteza - tako je i opisano u radu.
    }

    // Klik nije prosao -> pijun se trzne, cuje se odbijanje i pise ZASTO.
    // Prije se razlog vidio samo u konzoli, pa je igracu izgledalo kao da igra ne reagira.
    public void PokaziOdbijanje(Kepec kepec, string razlog = null)
    {
        if (!string.IsNullOrEmpty(razlog)) ZadnjiRazlog = razlog;
        Zvuk.Odbijeno();
        if (kepec != null) StartCoroutine(Trzaj(kepec.transform));
        if (TextDisplay.Instance != null && !string.IsNullOrEmpty(ZadnjiRazlog) && kepec != null)
            TextDisplay.Instance.ShowWorldMessage(ZadnjiRazlog, kepec.transform.position, CartoonText.CRVENA);
    }

    static System.Collections.IEnumerator Trzaj(Transform t)
    {
        Vector3 baza = t.position;
        float trajanje = 0.22f, v = 0f;
        while (v < trajanje)
        {
            v += Time.deltaTime;
            float k = 1f - (v / trajanje);                       // amplituda pada
            float x = Mathf.Sin(v * 55f) * 0.12f * k;
            t.position = baza + new Vector3(x, 0f, 0f);
            yield return null;
        }
        t.position = baza;
    }

    // Postoji li ijedan pijun trenutnog igraca koji se smije pomaknuti.
    public bool ImaLegalanPotez()
    {
        Player p = players[currentPlayer];
        foreach (Kepec k in p.kepeci)
            if (MozeLiSePomaknuti(p, k, out _, tiho: true)) return true;
        return false;
    }

    // ODABIR KEPECA

    public int odabraniKepec;
    public bool canMove = true;
    public void OnKepecClicked(Kepec kepec)
    {
        Player player = players[currentPlayer];

        // KARTA POMAKA (+2 / +4): klik na svog pijuna ga pomakne za toliko (neovisno o kocki)
        if (kartaKorakaZaPomak > 0)
        {
            if (!Array.Exists(player.kepeci, k => k == kepec)) { Debug.Log("nije tvoj kepec"); return; }
            if (kepec.zavrsio || kepec.JelKepecNaPocetku()) { Debug.Log("taj pijun ne moze (kucica/zavrsio)"); return; }
            if (kepec.routePosition + kartaKorakaZaPomak + 1 > player.igracevaRuta.childNodeList.Count) { Debug.Log("ne moze preko kraja"); return; }

            int koracaKarta = kartaKorakaZaPomak;
            kartaKorakaZaPomak = 0;
            odabraniKepec = Array.IndexOf(player.kepeci, kepec);
            player.Move(koracaKarta, odabraniKepec);
            return;
        }

        if (!MozeLiSePomaknuti(player, kepec, out int koraci))
        {
            PokaziOdbijanje(kepec);
            return;
        }

        PrimijeniPomak(currentPlayer, Array.IndexOf(player.kepeci, kepec), koraci);
    }

    // SAMO provjera, NE mijenja stanje. Vraca i koliko koraka kepec stvarno hoda.
    // Na mrezi ovo zove samo host i posalje rezultat svima. Klijenti NE provjeravaju
    // opet jer bi najmanja razlika u stanju dala razlicit ishod kod svakog.
    // tiho=true je bez Debug.Loga, to koristi bot koji probava sve pijune da nadje
    // legalan potez pa bi inace zatrpao konzolu odbijenicama.
    // Zadnji razlog zasto potez nije prosao, UI ga pokaze igracu.
    public string ZadnjiRazlog { get; private set; }

    public bool MozeLiSePomaknuti(Player player, Kepec kepec, out int koraci, bool tiho = false)
    {
        koraci = 0;
        ZadnjiRazlog = null;

        if (gameState != GameState.OdabirKepeca || !canMove)
        {
            ZadnjiRazlog = "ne možeš se sada kretati";
            if (!tiho) Debug.Log(ZadnjiRazlog);
            return false;
        }

        if (!Array.Exists(player.kepeci, k => k == kepec))
        {
            ZadnjiRazlog = "nije tvoj pijun";
            if (!tiho) Debug.Log(ZadnjiRazlog);
            return false;
        }

        // ako se klikne na zavrseni kepec
        if (kepec.zavrsio)
        {
            ZadnjiRazlog = "taj pijun je već u cilju";
            return false;
        }

        // Ako igrac ide s kepecom na mjesto svojeg drugog kepeca
        for (int i = 0; i < player.kepeci.Length; i++)
        {
            if (player.kepeci[i] == kepec)
                continue;
            if (player.kepeci[i].routePosition == kepec.routePosition + zadnjiBaceniBroj)
            {
                ZadnjiRazlog = "tamo ti je vlastiti pijun";
                if (!tiho) Debug.Log(ZadnjiRazlog);
                return false;
            }
        }

        if (kepec.routePosition + zadnjiBaceniBroj + 1 > player.igracevaRuta.childNodeList.Count)
        {
            ZadnjiRazlog = "previše za doći do cilja";
            if (!tiho) Debug.Log(ZadnjiRazlog);
            return false;
        }

        bool naPocetku = kepec.JelKepecNaPocetku();
        // izlazak iz kucice: 1 ILI 6 (manje frustrirajuce), ili karta Izlazak
        bool smijeIzaci = zadnjiBaceniBroj == 6 || zadnjiBaceniBroj == 1 || dozvoliIzlazakBezSestice;

        if (naPocetku && !smijeIzaci)
        {
            ZadnjiRazlog = "treba 1 ili 6 za izlazak";
            if (!tiho) Debug.Log(ZadnjiRazlog);
            return false;
        }

        // Koliko koraka kepec stvarno hoda ovaj potez.
        // Kod izlaska iz kucice hoda samo 1 korak, ali 'zadnjiBaceniBroj' ostaje isti
        // (npr. 6) da EndTurn ispravno da igracu jos jedan potez (pravilo sestice).
        koraci = zadnjiBaceniBroj;

        if (naPocetku) // ako je tu, smijeIzaci je nuzno true
        {
            int izlazak = 1;

            for (int i = 0; i < player.kepeci.Length; i++)
            {
                if (player.kepeci[i] == kepec)
                    continue;
                if (player.kepeci[i].routePosition == kepec.routePosition + izlazak)
                {
                    ZadnjiRazlog = "tamo ti je vlastiti pijun";
                if (!tiho) Debug.Log(ZadnjiRazlog);
                    return false;
                }
            }
            koraci = 1;
        }

        return true;
    }

    // IZVRSAVANJE pomaka, bez validacije. Na mrezi ovo pozivaju SVI klijenti s
    // identicnim parametrima koje je poslao host -> svi odigraju isti pomak.
    public void PrimijeniPomak(int playerIdx, int pawnIdx, int koraci)
    {
        if (playerIdx < 0 || playerIdx >= players.Count) return;
        Player player = players[playerIdx];
        if (pawnIdx < 0 || pawnIdx >= player.kepeci.Length) return;

        // Potrosi Izlazak kartu. Prije se to radilo u validaciji, ali validacija sada
        // ne smije mijenjati stanje jer je host zove i kad potez odbije.
        if (player.kepeci[pawnIdx].JelKepecNaPocetku())
            dozvoliIzlazakBezSestice = false;

        odabraniKepec = pawnIdx;
        player.Move(koraci, pawnIdx);
        canMove = false;
    }

    // forsiraniIgrac je za mrezu, host je vec odlucio ko je sljedeci pa klijenti ne
    // racunaju sami. Inace bi klijent kojem animacija kocke jos nije zavrsila imao
    // stari zadnjiBaceniBroj i drugacije primijenio pravilo sestice.
    public void EndTurn(int forsiraniIgrac = -1)
    {
        bool josJednom = (zadnjiBaceniBroj == 6 && !zabraniDodatniPotez) || extraTurn;
        extraTurn = false;
        zabraniDodatniPotez = false;
        if (forsiraniIgrac >= 0)
        {
            currentPlayer = forsiraniIgrac;
        }
        else if (!josJednom)
        {
            currentPlayer = (currentPlayer + 1) % players.Count;
        }

        numberOfTurns++;
        zadnjiBaceniBroj = 0;
        kartaKorakaZaPomak = 0;
        gameState = GameState.BacanjeKockice;

        OnTurnChanged?.Invoke(players[currentPlayer]);
        OnGameStateChanged?.Invoke(gameState);

        Zvuk.Potez();
        Debug.Log("Na redu je: " + players[currentPlayer]);
        diceGlow.StartGlow();
        canMove = true;
    }



    public void SetGameState(GameState newState)
    {
        gameState = newState;
        OnGameStateChanged?.Invoke(gameState);
    }

    public void ucitajImena()
    {
        for (int i = 0; i < players.Count; i++)
        {
            // imena se biraju u lobbyju, ak nista nije upisano Dohvati vrati
            // zadano "Igrac N" pa je isto ko prije
            players[i].ime = Imena.Dohvati(i);
            // U sceni je playerId kod svih ostao 0, pa su svi logovi ispadali "[Igrac 0]".
            // Koristi se samo za ispis, ali bez toga se u logu ne vidi ciji je pomak.
            players[i].playerId = i;
        }
    }
}

