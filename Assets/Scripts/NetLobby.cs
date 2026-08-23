using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UI;

// LOBBY I SPAJANJE.
// Radi NetworkManager i UnityTransport KROZ KOD (scena se ne dira, isto ko InputManager)
// i pokazuje lobby: HOSTAJ / SPOJI SE + IP. Host vidi koliko se ljudi spojilo.
//
// Host odlucuje sve, klijenti samo salju zahtjeve. Same poteze vodi NetGame.
//
// ENABLED=false ugasi cijeli mrezni sloj pa igra radi lokalno ko prije.
public class NetLobby : MonoBehaviour
{
    public static bool ENABLED = true;
    public const ushort PORT = 7777;
    public const int POTREBNO_IGRACA = 4;

    // paleta (ista kao EndTurnButton2D / Clean2DLook)
    static readonly Color INK = new Color(0.09f, 0.08f, 0.06f);
    static readonly Color KREM = new Color(0.98f, 0.96f, 0.93f);
    static readonly Color CRVENA = new Color(0.77f, 0.25f, 0.18f);
    static readonly Color PLAVA = new Color(0.21f, 0.42f, 0.60f);

    public static NetLobby Instance;

    static readonly Color ZELENA = new Color(0.24f, 0.52f, 0.32f);
    static readonly Color ZLATNA = new Color(0.95f, 0.78f, 0.30f);

    NetworkManager nm;
    GameObject panel;
    GameObject izbornik;      // HOSTAJ / SPOJI SE / IGRAJ LOKALNO
    GameObject cekanje;       // ekran cekanja igraca (nakon hostanja/spajanja)
    TMP_InputField ipField;
    TMP_InputField portField;
    ushort aktivniPort = PORT;    // port na kojem je host stvarno krenuo / na koji se klijent spaja
    readonly TMP_InputField[] imeField = new TMP_InputField[POTREBNO_IGRACA];
    TextMeshProUGUI statusTxt, hudTxt;
    TextMeshProUGUI cekanjeNaslov, cekanjeBroj, cekanjeIP, cekanjeImeLabel, cekanjeUputa, duljinaTxt, pijuniTxt, postavkePod;
    TextMeshProUGUI[] slotTxt = new TextMeshProUGUI[POTREBNO_IGRACA];
    TMP_InputField cekanjeIme;    // polje za vlastito ime, na ekranu cekanja
    Image cekanjeImeTraka;        // traka u boji iznad tog polja
    GameObject pokreniBtnGO;      // gumb "POKRENI IGRU" (samo host, kad su svi spojeni)
    bool postavljamIme;           // guard: prefill teksta ne smije okinuti slanje
    int imePrefillIdx = -1;       // za koji smo slot zadnji put popunili polje
    string zadnjiHud = null;
    string mojaIP = "127.0.0.1";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("NetLobby (auto)").AddComponent<NetLobby>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        nm = EnsureNetworkManager();

        // Mrezni sloj igre stvaram ODAVDE (a ne preko vlastitog bootstrapa) jer je
        // redoslijed dvaju RuntimeInitializeOnLoadMethod-a nedefiniran.
        if (NetGame.Instance == null)
            new GameObject("NetGame (auto)").AddComponent<NetGame>();
    }

    // NetworkManager.Awake() radi NetworkConfig?.InitializePrefabs() (null-safe), a
    // Initialize() iz StartHost/StartClient ga zove ponovno -> dovoljno je da NetworkConfig
    // postoji PRIJE starta. OnEnable() sam postavi Singleton i DontDestroyOnLoad.
    static NetworkManager EnsureNetworkManager()
    {
        if (NetworkManager.Singleton != null) return NetworkManager.Singleton;

        var go = new GameObject("NetworkManager (auto)");
        var manager = go.AddComponent<NetworkManager>();
        var utp = go.AddComponent<UnityTransport>();

        manager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = utp,
            // Jedna scena i svi su vec u njoj -> ne trebamo NGO scene sync
            // (inace bi klijent na spajanju reloadao scenu i pobrisao runtime objekte).
            EnableSceneManagement = false,
            ConnectionApproval = false,
        };
        return manager;
    }

    void Start()
    {
        EnsureEventSystem();
        BuildUI();

        if (nm != null)
        {
            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    void OnDestroy()
    {
        if (nm != null)
        {
            nm.OnClientConnectedCallback -= OnClientConnected;
            nm.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    // ---------------- konekcija ----------------

    public void Hostaj()
    {
        aktivniPort = OdabraniPort();
        var utp = nm.GetComponent<UnityTransport>();
        // listen na 0.0.0.0 -> spajanje radi i s 127.0.0.1 (isti komp) i s drugog PC-a na LAN-u
        if (utp != null) utp.SetConnectionData("127.0.0.1", aktivniPort, "0.0.0.0");

        if (!nm.StartHost()) { Status($"Host nije uspio - port {aktivniPort} zauzet? Upiši drugi PORT."); return; }

        if (NetGame.Instance != null) NetGame.Instance.OnNetStarted();
        PokaziCekanje("ČEKAM IGRAČE");
        Debug.Log($"[LAN] Host pokrenut na portu {aktivniPort}. Moj IP: {mojaIP}");
    }

    public void Spoji()
    {
        string ip = (ipField == null || string.IsNullOrWhiteSpace(ipField.text))
            ? "127.0.0.1" : ipField.text.Trim();

        aktivniPort = OdabraniPort();
        var utp = nm.GetComponent<UnityTransport>();
        if (utp != null) utp.SetConnectionData(ip, aktivniPort);

        if (!nm.StartClient()) { Status("StartClient nije uspio."); return; }

        if (NetGame.Instance != null) NetGame.Instance.OnNetStarted();
        PokaziCekanje("SPAJAM SE...");
        Debug.Log($"[LAN] Klijent se spaja na {ip}:{aktivniPort}");
    }

    // port iz polja (host: slusanje, klijent: spajanje). Prazno/neispravno -> default 7777.
    // Korisno kad default port ostane zauzet (zna curiti nakon restarta editora).
    ushort OdabraniPort()
    {
        if (portField != null && ushort.TryParse(portField.text.Trim(), out ushort p) && p >= 1024)
            return p;
        return PORT;
    }

    // Bez mreze. Prije ovog se igra uopce nije mogla pokrenuti lokalno, lobby je
    // prekrivao plocu a jedini nacin da nestane je bio hostati.
    public void IgrajLokalno()
    {
        DuljinaPartije.Primijeni(DuljinaPartije.Izbor);
        BrojPijuna.Primijeni(BrojPijuna.Izbor);
        // imena su se upisivala dok GameManager mozda jos nije imao igrace,
        // tu se sigurno preslikaju na Player.ime
        Imena.PrimijeniSve();
        panel.SetActive(false);
        Debug.Log("[LAN] Lokalna igra (bez mreze) - svi igraci na ovom kompu.");
    }

    // Obje postavke se biraju prije pocetka. Na mrezi vrijedi HOSTOV izbor i salje
    // ih u cnl_start, jer bi inace svak imao svoju rutu i broj pijuna pa bi se
    // stanje razislo od prvog poteza.
    public void PrebaciDuljinu()
    {
        DuljinaPartije.Izbor = DuljinaPartije.Sljedeca(DuljinaPartije.Izbor);
        OsvjeziPostavke();
    }

    public void PrebaciPijune()
    {
        BrojPijuna.Izbor = BrojPijuna.Sljedeci(BrojPijuna.Izbor);
        OsvjeziPostavke();
    }

    void OsvjeziPostavke()
    {
        if (duljinaTxt != null)
            duljinaTxt.text = "RUTA:  " + DuljinaPartije.Opis(DuljinaPartije.Izbor);

        if (pijuniTxt != null)
            pijuniTxt.text = BrojPijuna.Opis(BrojPijuna.Izbor);

        if (postavkePod != null)
            postavkePod.text = DuljinaPartije.Detalj(DuljinaPartije.Izbor) + "   |   klikni za promjenu";
    }

    void PokaziCekanje(string naslov)
    {
        if (izbornik != null) izbornik.SetActive(false);
        if (cekanje != null) cekanje.SetActive(true);
        if (cekanjeNaslov != null) cekanjeNaslov.text = naslov;
        if (cekanjeIP != null)
            cekanjeIP.text = nm.IsServer ? "tvoj IP za ostale:  " + mojaIP + " : " + aktivniPort : "";
    }

    void NatragNaIzbornik(string poruka)
    {
        if (cekanje != null) cekanje.SetActive(false);
        if (izbornik != null) izbornik.SetActive(true);
        panel.SetActive(true);
        Status(poruka);
        Hud("");
    }

    void OnClientConnected(ulong id)
    {
        if (nm.IsServer)
        {
            Debug.Log($"[LAN] Klijent {id} spojen.");
            if (NetGame.Instance != null) NetGame.Instance.AssignIndex(id); // dodijeli mu Igraca
        }
        else if (id == nm.LocalClientId)
        {
            PokaziCekanje("SPOJEN");
            Debug.Log("[LAN] Spojen na hosta.");
        }
    }

    void OnClientDisconnected(ulong id)
    {
        // Ako se odspoji NAS klijent -> ili je spajanje palo, ili nas je host izbacio.
        if (!nm.IsServer && id == nm.LocalClientId)
        {
            string razlog = string.IsNullOrEmpty(nm.DisconnectReason) ? "nema hosta na toj adresi?" : nm.DisconnectReason;
            NatragNaIzbornik($"Spajanje nije uspjelo: {razlog}");
        }
        else
        {
            Debug.Log($"[LAN] Klijent {id} se odspojio.");
        }
    }

    // vlastita LAN adresa koju host izdiktira ostalima. Bira aktivni WiFi/Ethernet
    // adapter KOJI IMA GATEWAY, a preskace virtualne (VirtualBox 192.168.56.x, VMware,
    // Hyper-V). Prije se uzimala prva adresa iz Dns liste pa je znala ispasti bas
    // virtualna (192.168.56.1), na koju se drugi PC s LAN-a ne moze spojiti.
    static string NadjiMojuIP()
    {
        string rezerva = null;
        try
        {
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;

                var tip = ni.NetworkInterfaceType;
                if (tip != System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 &&
                    tip != System.Net.NetworkInformation.NetworkInterfaceType.Ethernet) continue;

                // preskoci virtualne adaptere (host-only, NAT, kontejneri...)
                string opis = (ni.Description + " " + ni.Name).ToLowerInvariant();
                if (opis.Contains("virtual") || opis.Contains("vmware") ||
                    opis.Contains("hyper-v") || opis.Contains("vethernet") ||
                    opis.Contains("loopback")) continue;

                var props = ni.GetIPProperties();

                // pravi LAN/WiFi adapter ima default gateway; host-only ga nema
                bool imaGateway = false;
                foreach (var g in props.GatewayAddresses)
                    if (g.Address != null &&
                        g.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        !g.Address.Equals(System.Net.IPAddress.Any)) { imaGateway = true; break; }

                foreach (var addr in props.UnicastAddresses)
                {
                    var ip = addr.Address;
                    if (ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    if (System.Net.IPAddress.IsLoopback(ip)) continue;
                    string s = ip.ToString();
                    if (s.StartsWith("169.254.")) continue;   // APIPA - adapter nije stvarno spojen

                    if (imaGateway) return s;                  // adapter s gatewayom = pravi LAN/WiFi
                    if (rezerva == null) rezerva = s;          // bez gatewaya, cuvaj ko rezervu
                }
            }
        }
        catch (System.Exception e) { Debug.LogWarning("[LAN] ne mogu ocitati IP: " + e.Message); }
        return rezerva ?? "127.0.0.1";
    }

    void Update()
    {
        if (nm == null || !nm.IsListening) return;

        // Broj igraca: host ga zna sam, klijent ga dobiva od hosta (M_COUNT).
        int n = (NetGame.Instance != null) ? NetGame.Instance.ConnectedCount : 0;

        string s;
        if (NetGame.GameStarted)
        {
            // svi su tu -> ekran cekanja vise ne treba
            if (panel != null && panel.activeSelf) panel.SetActive(false);

            GameManager gm = GameManager.Instance;
            int naRedu = (gm != null) ? gm.currentPlayer + 1 : 0;
            s = $"Ti si Igrac {NetGame.MyPlayerIndex + 1}   |   na redu: Igrac {naRedu}";
            if (NetGame.CanAct()) s += "   -   TVOJ POTEZ";
        }
        else
        {
            string ko = nm.IsServer ? "HOST" : "KLIJENT";
            s = $"{ko} - {n}/{POTREBNO_IGRACA} igrača - čekam...";
            AzurirajCekanje(n);
        }

        if (s != zadnjiHud) { zadnjiHud = s; Hud(s); }
    }

    void AzurirajCekanje(int spojenih)
    {
        if (cekanje == null || !cekanje.activeSelf) return;

        if (cekanjeBroj != null)
            cekanjeBroj.text = spojenih + " / " + POTREBNO_IGRACA;

        // POKRENI gumb (host) / poruka cekanja: igra krece tek kad host pritisne,
        // da i zadnji igrac stigne upisati ime prije pocetka.
        bool sviTu = spojenih >= POTREBNO_IGRACA;
        if (pokreniBtnGO != null) pokreniBtnGO.SetActive(nm.IsServer && sviTu && !NetGame.GameStarted);
        if (cekanjeUputa != null)
            cekanjeUputa.text = !sviTu ? "igra kreće kad se svi spoje i domaćin pokrene"
                              : (nm.IsServer ? "svi su tu -> pritisni POKRENI IGRU"
                                             : "čeka se da domaćin pokrene igru");

        // polje za vlastito ime: pokazi ga tek kad znam koji sam (klijent to sazna iz
        // dodjele, host odmah), oboji ga u svoju boju i popuni jednom (bez okidanja slanja)
        int mojIdx = NetGame.MyPlayerIndex;
        bool znamKoSam = mojIdx >= 0;
        if (cekanjeIme != null) cekanjeIme.gameObject.SetActive(znamKoSam);
        if (cekanjeImeLabel != null) cekanjeImeLabel.gameObject.SetActive(znamKoSam);
        if (cekanjeImeTraka != null) cekanjeImeTraka.gameObject.SetActive(znamKoSam);
        if (znamKoSam)
        {
            cekanjeImeTraka.color = CartoonText.BojaIgraca(mojIdx);
            cekanjeImeLabel.text = "TVOJE IME  (IGRAČ " + (mojIdx + 1) + ")";
            if (imePrefillIdx != mojIdx)
            {
                imePrefillIdx = mojIdx;
                postavljamIme = true;
                cekanjeIme.text = Imena.Upisano(mojIdx) ?? "";
                postavljamIme = false;
            }
        }

        for (int i = 0; i < slotTxt.Length; i++)
        {
            if (slotTxt[i] == null) continue;
            bool tu = i < spojenih;
            bool ja = i == NetGame.MyPlayerIndex && NetGame.MyPlayerIndex >= 0;
            // Ime stigne porukom cnl_names cim se taj igrac spoji; do tad je "Igrac N".
            slotTxt[i].text = Imena.Dohvati(i) + (tu ? (ja ? "   <- ti" : "   spojen") : "   ...");
            Color b = CartoonText.BojaIgraca(i);
            if (!tu) b.a = 0.30f;
            slotTxt[i].color = b;
        }
    }

    // ---------------- UI (sve kroz kod) ----------------

    void Status(string s) { if (statusTxt != null) statusTxt.text = s; }
    void Hud(string s) { if (hudTxt != null) hudTxt.text = s; }

    // je li lobby (izbornik ili ekran cekanja) trenutno na ekranu - pauza (PauseMenu)
    // se ne otvara dok je vidljiv, jer se tu izlazi zatvaranjem prozora, ne ESC-om
    public bool LobbyVidljiv => panel != null && panel.activeSelf;

    void EnsureEventSystem()
    {
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }

    void BuildUI()
    {
        var cgo = new GameObject("NetLobbyCanvas");
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // iznad End Turn gumba
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        // HUD (ostaje vidljiv nakon sto lobby nestane).
        // Gore lijevo vec stoji ime igraca iz scene (PlayerHUD.imeText, y 1015..1065),
        // a ovaj je bio na 1006..1056, dakle tocno preko njega. Spusten je ispod.
        hudTxt = MakeText(cgo.transform, "", 24, INK, TextAlignmentOptions.TopLeft);
        var hrt = hudTxt.rectTransform;
        hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 1f);
        hrt.pivot = new Vector2(0f, 1f);
        hrt.sizeDelta = new Vector2(700f, 40f);
        hrt.anchoredPosition = new Vector2(36f, -104f);   // 3. redak (1. natpis, 2. uputa iz TurnFrame)

        // --- panel preko cijelog ekrana (blokira klikove na plocu) ---
        panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        var prt = panel.GetComponent<RectTransform>();
        prt.SetParent(cgo.transform, false);
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = prt.offsetMax = Vector2.zero;
        // potpuno neproziran (prije 0.97) - inace se kroz njega naziru ljestvica lijevo,
        // karte dolje i dnevnik desno koji se ucitaju jos prije pocetka igre
        panel.GetComponent<Image>().color = new Color(0.96f, 0.94f, 0.90f, 1f);

        mojaIP = NadjiMojuIP();

        BuildIzbornik(prt);
        BuildCekanje(prt);
    }

    // --- kartica 1: izbornik ---
    //
    // RAZMACI: sitni potpis ispod gumba je prije dodirivao i gumb iznad sebe i donji
    // rub svoje sekcije pa je cijela kartica izgledala zbijeno. Sad se pozicije
    // racunaju od GORNJEG RUBA sekcije prema dolje, tak da se razmak vidi u kodu
    // i ne moze se slucajno pojesti.
    void BuildIzbornik(RectTransform prt)
    {
        var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
        izbornik = card;
        var crt = card.GetComponent<RectTransform>();
        crt.SetParent(prt, false);
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(760f, 1000f);
        crt.anchoredPosition = Vector2.zero;
        card.GetComponent<Image>().color = KREM;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = INK;
        ol.effectDistance = new Vector2(5f, -5f);

        var naslov = MakeText(crt, "ČOVJEČE NALJUTI SE", 46, INK, TextAlignmentOptions.Center);
        Place(naslov.rectTransform, new Vector2(680f, 90f), new Vector2(0f, 438f));
        naslov.fontStyle = FontStyles.Bold;

        // Cetiri sekcije, svaka na svojoj podlozi i sa naslovom. Prije je sve bilo u
        // jednom stupcu pa se nije vidjelo sto ide s cim.
        BuildImena(crt, 360f);
        BuildPostavke(crt, 204f);

        Sekcija(crt, "NA JEDNOM RAČUNALU", 48f, 130f);
        MakeButton(crt, "IGRAJ LOKALNO", ZELENA, new Vector2(620f, 62f), new Vector2(0f, -6f), IgrajLokalno);
        Potpis(crt, "svi igrači na jednom ekranu, bez mreže", -60f);

        Sekcija(crt, "PREKO MREŽE", -108f, 320f);
        MakeButton(crt, "HOSTAJ", CRVENA, new Vector2(620f, 62f), new Vector2(0f, -155f), Hostaj);
        Potpis(crt, "tvoj IP: " + mojaIP + "   (daj ostalima IP i PORT)", -212f);

        // IP (za klijenta) + PORT (za oba). Default 7777; promijeni ako je zauzet.
        ipField = MakeInput(crt, "ipField", "127.0.0.1", "IP hosta...", 26f, 45,
                            new Vector2(420f, 56f), new Vector2(-100f, -262f));
        portField = MakeInput(crt, "portField", PORT.ToString(), "PORT", 26f, 5,
                            new Vector2(170f, 56f), new Vector2(210f, -262f));
        portField.contentType = TMP_InputField.ContentType.IntegerNumber;

        MakeButton(crt, "SPOJI SE", PLAVA, new Vector2(620f, 62f), new Vector2(0f, -336f), Spoji);

        statusTxt = Potpis(crt, $"treba {POTREBNO_IGRACA} igrača", -392f);
    }

    // Imena: cetiri polja, po jedno za svakog igraca, u njegovoj boji.
    // Na mrezi vrijedi samo PRVO (to si ti), ostala tri popune sami klijenti
    // kad se spoje. Lokalno vrijede sva cetiri.
    void BuildImena(RectTransform crt, float vrh)
    {
        Sekcija(crt, "IMENA IGRAČA", vrh, 130f);

        const float SIRINA = 150f, KORAK = 164f;
        for (int i = 0; i < POTREBNO_IGRACA; i++)
        {
            float x = (i - 1.5f) * KORAK;

            // traka u boji iznad polja, bez nje se ne vidi koje polje je ciji igrac
            var traka = new GameObject("boja" + i, typeof(RectTransform), typeof(Image));
            var trt = traka.GetComponent<RectTransform>();
            trt.SetParent(crt, false);
            Place(trt, new Vector2(SIRINA, 6f), new Vector2(x, vrh - 20f));
            var timg = traka.GetComponent<Image>();
            timg.color = CartoonText.BojaIgraca(i);
            timg.raycastTarget = false;

            int idx = i;   // kopija za closure, bez toga bi sva cetiri polja pisala u i=4
            imeField[i] = MakeInput(crt, "ime" + i, "", Imena.Zadano(i), 21f, Imena.MAX_ZNAKOVA,
                                    new Vector2(SIRINA, 52f), new Vector2(x, vrh - 54f));
            imeField[i].onValueChanged.AddListener(s => Imena.Postavi(idx, s));
        }

        Potpis(crt, "imena za igru na jednom računalu; na mreži ime upisuješ nakon spajanja", vrh - 109f);
    }

    void BuildPostavke(RectTransform crt, float vrh)
    {
        Sekcija(crt, "POSTAVKE", vrh, 130f);
        // Dva gumba JEDAN UZ DRUGI da sekcija ostane iste visine kao ostale.
        duljinaTxt = MakeButton(crt, "", ZLATNA, new Vector2(306f, 58f), new Vector2(-160f, vrh - 54f), PrebaciDuljinu, 22f, INK);
        pijuniTxt = MakeButton(crt, "", ZLATNA, new Vector2(306f, 58f), new Vector2(160f, vrh - 54f), PrebaciPijune, 22f, INK);
        postavkePod = Potpis(crt, "", vrh - 108f);
        OsvjeziPostavke();
    }

    // sitni potpis ispod gumba, uvijek iste sirine i visine da se razmaci u
    // sekcijama racunaju po istoj mjeri
    TextMeshProUGUI Potpis(Transform parent, string txt, float y)
    {
        var t = MakeText(parent, txt, 17, SIVA, TextAlignmentOptions.Center);
        Place(t.rectTransform, new Vector2(660f, 22f), new Vector2(0f, y));
        return t;
    }

    static readonly Color SIVA = new Color(0.45f, 0.42f, 0.38f);

    // Blago udubljena podloga + naslov, da se vidi gdje jedna sekcija prestaje.
    // Zadaje se GORNJI RUB a ne sredina, sav sadrzaj se slaze od vrha prema dolje
    // pa se u pozivu odmah vidi koliko je razmaka ostalo do sljedece sekcije.
    void Sekcija(Transform parent, string naslov, float vrh, float visina)
    {
        var go = new GameObject("sekcija_" + naslov, typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Place(rt, new Vector2(680f, visina), new Vector2(0f, vrh - visina * 0.5f));
        var img = go.GetComponent<Image>();
        img.color = new Color(0.09f, 0.08f, 0.06f, 0.07f);
        img.raycastTarget = false;

        var t = MakeText(parent, naslov, 15, new Color(0.50f, 0.47f, 0.43f), TextAlignmentOptions.Center);
        Place(t.rectTransform, new Vector2(680f, 20f), new Vector2(0f, vrh + 2f));
    }

    // --- kartica 2: cekanje igraca ---
    // Prije je lobby jednostavno nestao i ostao samo sitan redak gore lijevo, pa se
    // nije vidjelo koliko ih fali ni koji si ti.
    void BuildCekanje(RectTransform prt)
    {
        var card = new GameObject("Cekanje", typeof(RectTransform), typeof(Image), typeof(Outline));
        cekanje = card;
        var crt = card.GetComponent<RectTransform>();
        crt.SetParent(prt, false);
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(720f, 700f);
        crt.anchoredPosition = Vector2.zero;
        card.GetComponent<Image>().color = KREM;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = INK;
        ol.effectDistance = new Vector2(5f, -5f);

        cekanjeNaslov = MakeText(crt, "ČEKAM IGRAČE", 42, INK, TextAlignmentOptions.Center);
        Place(cekanjeNaslov.rectTransform, new Vector2(640f, 70f), new Vector2(0f, 262f));
        cekanjeNaslov.fontStyle = FontStyles.Bold;

        cekanjeBroj = MakeText(crt, "1 / 4", 68, CRVENA, TextAlignmentOptions.Center);
        Place(cekanjeBroj.rectTransform, new Vector2(640f, 96f), new Vector2(0f, 184f));
        cekanjeBroj.fontStyle = FontStyles.Bold;

        for (int i = 0; i < slotTxt.Length; i++)
        {
            slotTxt[i] = MakeText(crt, "Igrac " + (i + 1), 25, INK, TextAlignmentOptions.Center);
            Place(slotTxt[i].rectTransform, new Vector2(640f, 38f), new Vector2(0f, 96f - i * 44f));
        }

        // Vlastito ime se upisuje TU, nakon sto igrac zna koji je i u svojoj boji.
        // Prije se pisalo u izborniku u PRVO polje, pa je onaj tko se spaja upisivao
        // u tudji (Igracev 1) slot iako to nije njegova boja. Polje se pokaze tek kad
        // stigne dodjela (MyPlayerIndex >= 0), vidi AzurirajCekanje.
        cekanjeImeLabel = MakeText(crt, "TVOJE IME", 18, SIVA, TextAlignmentOptions.Center);
        Place(cekanjeImeLabel.rectTransform, new Vector2(420f, 22f), new Vector2(0f, -84f));

        var traka = new GameObject("imeTraka", typeof(RectTransform), typeof(Image));
        var trt = traka.GetComponent<RectTransform>();
        trt.SetParent(crt, false);
        Place(trt, new Vector2(300f, 6f), new Vector2(0f, -104f));
        cekanjeImeTraka = traka.GetComponent<Image>();
        cekanjeImeTraka.raycastTarget = false;

        cekanjeIme = MakeInput(crt, "cekanjeIme", "", "upiši svoje ime", 24f, Imena.MAX_ZNAKOVA,
                               new Vector2(300f, 52f), new Vector2(0f, -138f));
        cekanjeIme.onValueChanged.AddListener(s => { if (!postavljamIme) NetGame.PostaviMojeIme(s); });

        cekanjeIP = MakeText(crt, "", 22, new Color(0.45f, 0.42f, 0.38f), TextAlignmentOptions.Center);
        Place(cekanjeIP.rectTransform, new Vector2(640f, 34f), new Vector2(0f, -196f));

        cekanjeUputa = MakeText(crt, "", 20, new Color(0.55f, 0.52f, 0.48f), TextAlignmentOptions.Center);
        Place(cekanjeUputa.rectTransform, new Vector2(660f, 30f), new Vector2(0f, -234f));

        // Igra se ne pokrece sama na cetvrtom igracu (zadnji ne bi stigao upisati ime).
        // Host je pokrece ovim gumbom kad su svi spojeni; klijenti vide poruku cekanja.
        var pokreniTxt = MakeButton(crt, "POKRENI IGRU", ZELENA, new Vector2(320f, 56f),
                                    new Vector2(0f, -292f),
                                    () => { if (NetGame.Instance != null) NetGame.Instance.HostPokreni(); });
        pokreniBtnGO = pokreniTxt.transform.parent.gameObject;
        pokreniBtnGO.SetActive(false);

        cekanje.SetActive(false);
    }

    static void Place(RectTransform rt, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    static TextMeshProUGUI MakeText(Transform parent, string txt, float size, Color col, TextAlignmentOptions align)
    {
        var go = new GameObject("txt", typeof(RectTransform));
        go.GetComponent<RectTransform>().SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = txt;
        tmp.alignment = align;
        tmp.raycastTarget = false;

        // sitni tekst (status, placeholder) bez teskog obruba da ostane citljiv
        bool sitno = size <= 24f;
        CartoonText.Stiliziraj(tmp, size, col, sitno ? 0.06f : 0.18f, !sitno);
        return tmp;
    }

    // Varijanta za gumb kojem se tekst mijenja (RUTA / PIJUNA), vraca njegov natpis.
    // Prije se natpis trazio po imenu objekta "btn_" + label, a s dva gumba bez labela
    // oba su se zvala isto i radilo je samo zato sto je trazeni bio zadnji u petlji.
    TextMeshProUGUI MakeButton(Transform parent, string label, Color bg, Vector2 size, Vector2 pos,
                               UnityEngine.Events.UnityAction onClick,
                               float velicina, Color bojaTeksta)
    {
        var natpis = MakeButton(parent, label, bg, size, pos, onClick);
        if (natpis != null) CartoonText.Stiliziraj(natpis, velicina, bojaTeksta, 0.10f, false);
        return natpis;
    }

    TextMeshProUGUI MakeButton(Transform parent, string label, Color bg, Vector2 size, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("btn_" + label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Place(rt, size, pos);

        go.GetComponent<Image>().color = bg;
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK;
        ol.effectDistance = new Vector2(4f, -4f);
        go.GetComponent<Button>().onClick.AddListener(onClick);

        var t = MakeText(go.transform, label, 30, KREM, TextAlignmentOptions.Center);
        t.fontStyle = FontStyles.Bold;
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        return t;
    }

    // TMP_InputField sagradjen rucno: root + "Text Area" (maska) + placeholder + text.
    TMP_InputField MakeInput(Transform parent, string ime, string pocetni, string natuknica,
                             float velicina, int limit, Vector2 size, Vector2 pos)
    {
        var go = new GameObject(ime, typeof(RectTransform), typeof(Image), typeof(Outline));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Place(rt, size, pos);
        go.GetComponent<Image>().color = Color.white;
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK;
        ol.effectDistance = new Vector2(3f, -3f);

        var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        var art = area.GetComponent<RectTransform>();
        art.SetParent(rt, false);
        art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(14f, 6f);
        art.offsetMax = new Vector2(-14f, -6f);

        var ph = MakeText(art, natuknica, velicina, new Color(0.45f, 0.43f, 0.40f), TextAlignmentOptions.Left);
        StretchFull(ph.rectTransform);

        var txt = MakeText(art, "", velicina, INK, TextAlignmentOptions.Left);
        StretchFull(txt.rectTransform);
        txt.richText = false;

        // Tek SAD gasimo objekt: TMP_InputField.OnEnable() bi pukao jer textComponent/
        // textViewport jos nisu spojeni. Djeca su MORALA nastati dok je objekt aktivan
        // jer TMP_Text koji nije prosao Awake() nema materijal pa bi stiliziranje
        // puknulo i prekinulo BuildUI(). Tak je jednom nestao gumb SPOJI SE.
        go.SetActive(false);

        var field = go.AddComponent<TMP_InputField>();
        field.textViewport = art;
        field.textComponent = txt;
        field.placeholder = ph;
        field.lineType = TMP_InputField.LineType.SingleLine;
        field.characterLimit = limit;
        field.text = pocetni;

        go.SetActive(true); // sad je sve spojeno, OnEnable moze proci
        return field;
    }

    static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
