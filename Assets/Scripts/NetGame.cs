using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

// MREZNI SLOJ IGRE. Host odlucuje sve, klijenti samo salju zahtjeve.
//
// Nema NetworkObject/NetworkBehaviour nego se koristi CustomMessagingManager
// (imenovane poruke). Objekti stvoreni u kodu imaju GlobalObjectIdHash = 0 pa se ne
// mogu spawnati, a i ne treba nam jer pijuni/polja/kocka VEC postoje u sceni kod
// svakog. Salju se samo KOMANDE, ne objekti i ne pozicije.
//
// Pravilo: host NIKAD ne ceka da mu se vlastiti broadcast vrati. On efekt primijeni
// kod sebe i posalje ga svima OSTALIMA (vidi Others()).
public class NetGame : MonoBehaviour
{
    public static NetGame Instance;

    // Imena poruka (prefix da se ne sudare s necim tudim)
    const string M_ASSIGN = "cnl_assign";
    const string M_COUNT = "cnl_count";
    const string M_START = "cnl_start";
    const string M_ROLLREQ = "cnl_roll_req";
    const string M_ROLL = "cnl_roll";
    const string M_ENDREQ = "cnl_end_req";
    const string M_END = "cnl_end";
    const string M_MOVEREQ = "cnl_move_req";
    const string M_MOVE = "cnl_move";
    const string M_EAT = "cnl_eat";
    const string M_HAND = "cnl_hand";
    const string M_CARDREQ = "cnl_card_req";
    const string M_CARD = "cnl_card";
    const string M_NAMEREQ = "cnl_name_req";
    const string M_NAMES = "cnl_names";

    public static int MyPlayerIndex = -1;   // 0..3, -1 = jos nije dodijeljen
    public static bool GameStarted = false;

    public int ConnectedCount { get; private set; }  // host: pravi broj, klijent: iz M_COUNT

    readonly Dictionary<ulong, int> indexByClient = new(); // SAMO server
    readonly List<ulong> others = new();                   // reusable buffer
    bool registered;

    // radi li mreza uopce, ako ne igra ide lokalno ko prije
    public static bool NetActive =>
        NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

    // Smijem li JA sada djelovati?
    public static bool CanAct()
    {
        GameManager gm = GameManager.Instance;

        // igra je gotova, nista se vise ne smije. Prije je iza ekrana pobjednika
        // sve i dalje radilo, bot je igro dalje i klikovi su prolazili.
        if (gm != null && gm.IgraGotova) return false;

        if (!NetActive) return true;      // lokalna igra
        if (!GameStarted) return false;   // cekamo 4 igraca
        return gm != null && gm.currentPlayer == MyPlayerIndex;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // Reset statika (ako je Domain Reload iskljucen, stare vrijednosti bi ostale)
        MyPlayerIndex = -1;
        GameStarted = false;
    }

    CustomMessagingManager CM =>
        NetworkManager.Singleton != null ? NetworkManager.Singleton.CustomMessagingManager : null;

    // zove NetLobby odmah nakon StartHost()/StartClient().
    // CustomMessagingManager postoji tek nakon Initialize() pa ne moze ranije.
    public void OnNetStarted()
    {
        if (registered || CM == null) return;
        registered = true;

        CM.RegisterNamedMessageHandler(M_ASSIGN, OnAssign);
        CM.RegisterNamedMessageHandler(M_COUNT, OnCount);
        CM.RegisterNamedMessageHandler(M_START, OnStartMsg);
        CM.RegisterNamedMessageHandler(M_ROLL, OnRollMsg);
        CM.RegisterNamedMessageHandler(M_END, OnEndMsg);
        CM.RegisterNamedMessageHandler(M_MOVE, OnMoveMsg);
        CM.RegisterNamedMessageHandler(M_EAT, OnEatMsg);
        CM.RegisterNamedMessageHandler(M_HAND, OnHandMsg);
        CM.RegisterNamedMessageHandler(M_CARD, OnCardMsg);
        CM.RegisterNamedMessageHandler(M_NAMES, OnNamesMsg);

        if (NetworkManager.Singleton.IsServer)
        {
            CM.RegisterNamedMessageHandler(M_ROLLREQ, OnRollReq);
            CM.RegisterNamedMessageHandler(M_ENDREQ, OnEndReq);
            CM.RegisterNamedMessageHandler(M_MOVEREQ, OnMoveReq);
            CM.RegisterNamedMessageHandler(M_CARDREQ, OnCardReq);
            CM.RegisterNamedMessageHandler(M_NAMEREQ, OnNameReq);
            AssignIndex(NetworkManager.ServerClientId); // host je Igrac 1 (index 0)
        }
    }

    // ---------------- server: dodjela igraca ----------------

    // moze se zvati vise puta, OnClientConnectedCallback za hosta zna doci i prije OnNetStarted
    public void AssignIndex(ulong clientId)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer) return;
        if (indexByClient.ContainsKey(clientId)) return;

        int idx = indexByClient.Count;
        if (idx >= NetLobby.POTREBNO_IGRACA)
        {
            Debug.LogWarning($"[LAN] Klijent {clientId} je peti - nema mjesta (igra je za {NetLobby.POTREBNO_IGRACA}).");
            return;
        }

        indexByClient[clientId] = idx;
        ConnectedCount = indexByClient.Count;

        if (clientId == NetworkManager.ServerClientId)
        {
            MyPlayerIndex = idx;                        // ja sam host
            Imena.Postavi(idx, Imena.Upisano(0));       // hostovo ime je ono iz prvog polja
        }
        else SendInt(M_ASSIGN, clientId, idx);

        BroadcastInt(M_COUNT, ConnectedCount);
        // novi klijent mora dobiti imena onih koji su vec unutra, svoje salje sam
        BroadcastNames();
        Debug.Log($"[LAN] Klijent {clientId} -> Igrac {idx + 1}. Ukupno {ConnectedCount}/{NetLobby.POTREBNO_IGRACA}.");

        // Igra se vise NE pokrece automatski na cetvrtom igracu - inace zadnji igrac
        // ne stigne upisati ime jer mu ekran cekanja odmah nestane. Host je rucno
        // pokrece (HostPokreni) kad su svi spojeni, pa svi imaju vremena za ime.
    }

    // Host pritisne POKRENI IGRU. Duljina rute i broj pijuna putuju SA startom (host
    // odlucuje, svi dobiju isto) - inace bi se rute i pozicije razisle od prvog poteza.
    public void HostPokreni()
    {
        if (!IsServer || GameStarted) return;
        if (ConnectedCount < NetLobby.POTREBNO_IGRACA) return;
        BroadcastStart((int)DuljinaPartije.Izbor, BrojPijuna.Izbor);
        ApplyStart((int)DuljinaPartije.Izbor, BrojPijuna.Izbor);
    }

    // ---------------- bacanje kocke ----------------

    public static void RequestRoll()
    {
        if (Instance == null || !NetActive) return;
        if (NetworkManager.Singleton.IsServer) Instance.ServerRoll(NetworkManager.ServerClientId);
        else Instance.SendEmpty(M_ROLLREQ, NetworkManager.ServerClientId);
    }

    void OnRollReq(ulong sender, FastBufferReader _) => ServerRoll(sender);

    void ServerRoll(ulong sender)
    {
        if (!Dozvoli(sender)) return;
        GameManager gm = GameManager.Instance;
        if (gm.gameState != GameState.BacanjeKockice) return;

        int broj = Random.Range(1, 7); // JEDINO ovdje se odlucuje broj
        BroadcastInt(M_ROLL, broj);
        ApplyRoll(broj);
    }

    void OnRollMsg(ulong _, FastBufferReader r) { r.ReadValueSafe(out int broj); ApplyRoll(broj); }

    void ApplyRoll(int broj)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.dice != null) gm.dice.Baci(broj);
    }

    // ---------------- pomak pijuna ----------------

    public static void RequestMove(int pawnIdx)
    {
        if (Instance == null || !NetActive) return;
        if (NetworkManager.Singleton.IsServer) Instance.ServerMove(NetworkManager.ServerClientId, pawnIdx);
        else Instance.SendInt(M_MOVEREQ, NetworkManager.ServerClientId, pawnIdx);
    }

    void OnMoveReq(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out int pawnIdx);
        ServerMove(sender, pawnIdx);
    }

    void ServerMove(ulong sender, int pawnIdx)
    {
        if (!Dozvoli(sender)) return;

        GameManager gm = GameManager.Instance;
        int p = gm.currentPlayer;
        Player player = gm.players[p];
        if (pawnIdx < 0 || pawnIdx >= player.kepeci.Length) return;

        // JEDINO mjesto gdje se provjerava. Ako host odbije, klijent ne dobije nista.
        if (!gm.MozeLiSePomaknuti(player, player.kepeci[pawnIdx], out int koraci)) return;

        BroadcastMove(p, pawnIdx, koraci);
        gm.PrimijeniPomak(p, pawnIdx, koraci);
    }

    void OnMoveMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int p);
        r.ReadValueSafe(out int pawnIdx);
        r.ReadValueSafe(out int koraci);
        if (GameManager.Instance != null) GameManager.Instance.PrimijeniPomak(p, pawnIdx, koraci);
    }

    // ---------------- jedenje (odlucuje HOST) ----------------

    public static bool IsServer =>
        NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

    // host je izracunao koga se jede pa salje gotovu odluku ostalima
    public static void PosaljiJedenje(int jedac, List<int> kodovi)
    {
        if (Instance == null || !NetActive || !IsServer) return;
        Instance.BroadcastEat(jedac, kodovi);
    }

    void BroadcastEat(int jedac, List<int> kodovi)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int) * (2 + kodovi.Count), Allocator.Temp);
        w.WriteValueSafe(jedac);
        w.WriteValueSafe(kodovi.Count);
        for (int i = 0; i < kodovi.Count; i++) w.WriteValueSafe(kodovi[i]);
        CM.SendNamedMessage(M_EAT, others, w, NetworkDelivery.ReliableSequenced);
    }

    void OnEatMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int jedac);
        r.ReadValueSafe(out int n);
        var kodovi = new List<int>(n);
        for (int i = 0; i < n; i++) { r.ReadValueSafe(out int kod); kodovi.Add(kod); }

        GameManager gm = GameManager.Instance;
        if (gm == null || jedac < 0 || jedac >= gm.players.Count) return;
        gm.players[jedac].PrimijeniPojedene(kodovi);
    }

    // ---------------- karte (host validira, svi primjenjuju) ----------------

    // klijent je lokalno odabrao ciljeve i salje JEDNU poruku (karta + ciljevi),
    // klikovi se ne salju jer je ciljanje bilo cisto UI
    public static void RequestCard(int karta, List<int> ciljevi)
    {
        if (Instance == null || !NetActive) return;
        if (IsServer) Instance.ServerCard(NetworkManager.ServerClientId, karta, ciljevi);
        else Instance.SendCardReq(karta, ciljevi);
    }

    void SendCardReq(int karta, List<int> ciljevi)
    {
        if (CM == null) return;
        using var w = new FastBufferWriter(sizeof(int) * (2 + ciljevi.Count), Allocator.Temp);
        w.WriteValueSafe(karta);
        w.WriteValueSafe(ciljevi.Count);
        for (int i = 0; i < ciljevi.Count; i++) w.WriteValueSafe(ciljevi[i]);
        CM.SendNamedMessage(M_CARDREQ, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
    }

    void OnCardReq(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out int karta);
        r.ReadValueSafe(out int n);
        var ciljevi = new List<int>(n);
        for (int i = 0; i < n; i++) { r.ReadValueSafe(out int k); ciljevi.Add(k); }
        ServerCard(sender, karta, ciljevi);
    }

    void ServerCard(ulong sender, int karta, List<int> ciljevi)
    {
        if (!GameStarted) return;
        if (!indexByClient.TryGetValue(sender, out int idx)) return;

        CardManager cm = CardManager.Instance;
        if (cm == null || !cm.SmijeOdigrati(idx, (CardType)karta)) return;

        BroadcastCard(idx, karta, ciljevi);
        cm.Izvrsi(idx, (CardType)karta, ciljevi);
    }

    void BroadcastCard(int igrac, int karta, List<int> ciljevi)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int) * (3 + ciljevi.Count), Allocator.Temp);
        w.WriteValueSafe(igrac);
        w.WriteValueSafe(karta);
        w.WriteValueSafe(ciljevi.Count);
        for (int i = 0; i < ciljevi.Count; i++) w.WriteValueSafe(ciljevi[i]);
        CM.SendNamedMessage(M_CARD, others, w, NetworkDelivery.ReliableSequenced);
    }

    void OnCardMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int igrac);
        r.ReadValueSafe(out int karta);
        r.ReadValueSafe(out int n);
        var ciljevi = new List<int>(n);
        for (int i = 0; i < n; i++) { r.ReadValueSafe(out int k); ciljevi.Add(k); }
        if (CardManager.Instance != null) CardManager.Instance.Izvrsi(igrac, (CardType)karta, ciljevi);
    }

    // ---------------- ruke karata (spilom vlada HOST) ----------------

    public static void PosaljiRuku(int igrac, List<int> kodovi)
    {
        if (Instance == null || !NetActive || !IsServer) return;
        Instance.BroadcastHand(igrac, kodovi);
    }

    void BroadcastHand(int igrac, List<int> kodovi)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int) * (2 + kodovi.Count), Allocator.Temp);
        w.WriteValueSafe(igrac);
        w.WriteValueSafe(kodovi.Count);
        for (int i = 0; i < kodovi.Count; i++) w.WriteValueSafe(kodovi[i]);
        CM.SendNamedMessage(M_HAND, others, w, NetworkDelivery.ReliableSequenced);
    }

    void OnHandMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int igrac);
        r.ReadValueSafe(out int n);
        var kodovi = new List<int>(n);
        for (int i = 0; i < n; i++) { r.ReadValueSafe(out int k); kodovi.Add(k); }
        if (CardManager.Instance != null) CardManager.Instance.PostaviRuku(igrac, kodovi);
    }

    // ---------------- imena igraca ----------------
    //
    // Ime nije dio stanja igre (nije u StateCheck hashu) pa smije stici kad stigne,
    // za razliku od duljine rute i broja pijuna koji MORAJU biti isti prije prvog
    // poteza. Zato ide posebnom porukom a ne u cnl_start, jer klijent svoj indeks
    // sazna tek iz cnl_assign pa prije toga ni ne zna gdje bi se upisao.

    // Igrac je na ekranu cekanja upisao/promijenio svoje ime (NAKON sto zna koji je).
    // Host postavi svoje i objavi svima; klijent posalje hostu, koji ga po posiljatelju
    // smjesti u tocan slot (ne vjeruje broju iz poruke) i objavi listu svima.
    public static void PostaviMojeIme(string ime)
    {
        if (Instance == null || !NetActive) return;
        if (IsServer)
        {
            Imena.Postavi(MyPlayerIndex, ime);   // host je uvijek svoj slot (0)
            Instance.BroadcastNames();
        }
        else Instance.PosaljiIme(ime);
    }

    // klijent salje hostu svoje ime. Salje se SIROVO upisano jer host bira slot po
    // posiljatelju; ime se cisti tek kod hosta (Imena.Postavi).
    void PosaljiIme(string ime)
    {
        if (CM == null || IsServer) return;
        using var w = new FastBufferWriter(128, Allocator.Temp);
        w.WriteValueSafe(ime ?? "");
        CM.SendNamedMessage(M_NAMEREQ, NetworkManager.ServerClientId, w, NetworkDelivery.ReliableSequenced);
    }

    void OnNameReq(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out string ime);
        // posiljatelj ne bira svoj slot, host ga uzima iz svoje tablice.
        // Inace bi klijent mogao preimenovati bilo koga.
        if (!indexByClient.TryGetValue(sender, out int idx)) return;
        Imena.Postavi(idx, ime);   // Postavi sam cisti string (rich text / ne-ASCII)
        BroadcastNames();
        Debug.Log($"[LAN] Igrac {idx + 1} se zove {Imena.Dohvati(idx)}.");
    }

    void BroadcastNames()
    {
        if (CM == null || Others().Count == 0) return;
        // 4 imena po max 12 znakova, 512 je i vise nego dosta
        using var w = new FastBufferWriter(512, Allocator.Temp);
        for (int i = 0; i < Imena.MAX; i++) w.WriteValueSafe(Imena.Dohvati(i));
        CM.SendNamedMessage(M_NAMES, others, w, NetworkDelivery.ReliableSequenced);
    }

    void OnNamesMsg(ulong _, FastBufferReader r)
    {
        for (int i = 0; i < Imena.MAX; i++)
        {
            r.ReadValueSafe(out string s);
            Imena.Postavi(i, s);
        }
    }

    // ---------------- kraj poteza ----------------

    public static void RequestEndTurn()
    {
        if (Instance == null || !NetActive) return;
        if (NetworkManager.Singleton.IsServer) Instance.ServerEnd(NetworkManager.ServerClientId);
        else Instance.SendEmpty(M_ENDREQ, NetworkManager.ServerClientId);
    }

    void OnEndReq(ulong sender, FastBufferReader _) => ServerEnd(sender);

    void ServerEnd(ulong sender)
    {
        if (!Dozvoli(sender)) return;

        // prvo primijeni kod sebe (tu se rjesava pravilo sestice) pa posalji REZULTAT
        ApplyEnd(-1);
        GameManager gm = GameManager.Instance;
        BroadcastInt(M_END, gm != null ? gm.currentPlayer : 0);
    }

    // Host natjera kraj poteza bez da je itko trazio (npr. KRADA TEMPA nekog preskace).
    // Bez ovog bi svaki klijent sam zvao EndTurn i sam racunao tko je sljedeci, a to
    // radi samo dok se izracun slucajno poklopi kod svih.
    public static void HostForsirajKrajPoteza()
    {
        if (Instance == null || !NetActive || !IsServer) return;
        Instance.ApplyEnd(-1);
        GameManager gm = GameManager.Instance;
        Instance.BroadcastInt(M_END, gm != null ? gm.currentPlayer : 0);
    }

    void OnEndMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int noviIgrac);
        ApplyEnd(noviIgrac);
    }

    void ApplyEnd(int forsiraniIgrac)
    {
        if (GameManager.Instance != null) GameManager.Instance.EndTurn(forsiraniIgrac);
    }

    // Provjera koju rade sve poruke: igra ide, znam tko salje, on je na potezu i
    // nista se trenutno ne animira (da kocka/pijun ne uhvate potez u pola).
    bool Dozvoli(ulong sender)
    {
        if (!GameStarted) return false;
        if (!indexByClient.TryGetValue(sender, out int idx)) return false;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.currentPlayer != idx) return false;
        if (TurnLock.Busy) return false;
        return true;
    }

    // ---------------- poruke koje klijent prima ----------------

    void OnAssign(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int idx);
        MyPlayerIndex = idx;
        Debug.Log($"[LAN] Ja sam Igrac {idx + 1}.");
        // ime se vise ne salje odavde - igrac ga upise na ekranu cekanja, u svojoj
        // boji (NetLobby -> PostaviMojeIme). Prije se slalo prvo polje iz izbornika,
        // pa je onaj tko se spaja pisao u tudji (Igracev 1) slot.
    }

    void OnCount(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int n);
        ConnectedCount = n;
    }

    void OnStartMsg(ulong _, FastBufferReader r)
    {
        r.ReadValueSafe(out int duljina);
        r.ReadValueSafe(out int pijuna);
        ApplyStart(duljina, pijuna);
    }

    void ApplyStart(int duljina, int pijuna)
    {
        DuljinaPartije.Primijeni((DuljinaPartije.Vrsta)duljina);

        // broj pijuna putuje zajedno s duljinom i iz istog razloga, da svaki
        // klijent uzme svoj lokalni izbor hash bi se razisao vec u prvom potezu
        BrojPijuna.Primijeni(pijuna);

        GameStarted = true;
        Debug.Log($"[LAN] IGRA POCELA. Ja sam Igrac {MyPlayerIndex + 1}, na redu je Igrac 1.");

        // svaka instanca je pri ucitavanju scene izvukla SVOJE pocetne ruke,
        // host sad nametne svoje da svi krenu s istim kartama
        if (IsServer && CardManager.Instance != null) CardManager.Instance.SyncSveRuke();
    }

    // ---------------- send helperi ----------------

    void SendInt(string msg, ulong to, int v)
    {
        if (CM == null) return;
        using var w = new FastBufferWriter(sizeof(int), Allocator.Temp);
        w.WriteValueSafe(v);
        CM.SendNamedMessage(msg, to, w, NetworkDelivery.ReliableSequenced);
    }

    void SendEmpty(string msg, ulong to)
    {
        if (CM == null) return;
        using var w = new FastBufferWriter(sizeof(byte), Allocator.Temp);
        w.WriteValueSafe((byte)0); // prazan payload nije dobra ideja, pise se 1 dummy bajt
        CM.SendNamedMessage(msg, to, w, NetworkDelivery.ReliableSequenced);
    }

    // cnl_start nosi dvije postavke, duljinu rute i broj pijuna. Obje su hostove,
    // klijentov lokalni izbor se ignorira.
    void BroadcastStart(int duljina, int pijuna)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int) * 2, Allocator.Temp);
        w.WriteValueSafe(duljina);
        w.WriteValueSafe(pijuna);
        CM.SendNamedMessage(M_START, others, w, NetworkDelivery.ReliableSequenced);
    }

    void BroadcastInt(string msg, int v)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int), Allocator.Temp);
        w.WriteValueSafe(v);
        CM.SendNamedMessage(msg, others, w, NetworkDelivery.ReliableSequenced);
    }

    void BroadcastMove(int p, int pawnIdx, int koraci)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(int) * 3, Allocator.Temp);
        w.WriteValueSafe(p);
        w.WriteValueSafe(pawnIdx);
        w.WriteValueSafe(koraci);
        CM.SendNamedMessage(M_MOVE, others, w, NetworkDelivery.ReliableSequenced);
    }

    void BroadcastEmpty(string msg)
    {
        if (CM == null || Others().Count == 0) return;
        using var w = new FastBufferWriter(sizeof(byte), Allocator.Temp);
        w.WriteValueSafe((byte)0);
        CM.SendNamedMessage(msg, others, w, NetworkDelivery.ReliableSequenced);
    }

    // Svi spojeni OSIM mene (hosta).
    List<ulong> Others()
    {
        others.Clear();
        NetworkManager nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) return others;
        foreach (ulong id in nm.ConnectedClientsIds)
            if (id != nm.LocalClientId) others.Add(id);
        return others;
    }
}
