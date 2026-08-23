using TMPro;
using UnityEngine;
using UnityEngine.UI;

// CIJI JE RED, okvir po rubu ekrana u boji igraca na potezu.
// Prije je to bio sitan tekst gore lijevo, a s 4 igraca to se lako promasi.
// Kad je TVOJ potez okvir je deblji i pulsira pa se ne moze ne primijetiti.
public class TurnFrame : MonoBehaviour
{
    public static bool ENABLED = true;

    const float DEBLJINA = 10f, DEBLJINA_MOJ = 22f;

    Image[] rubovi = new Image[4];
    TextMeshProUGUI natpis;
    int zadnjiIgrac = -1;
    bool zadnjiMoj;          // da se natpis osvjezi i kad se "moj" promijeni (npr. kad mreza krene)

    // veliki broj bacene kocke (na kocku se mora zaskiljiti da se procita)
    TextMeshProUGUI brojKocke;
    int zadnjiBroj = -1;
    float brojDo;

    // Traka "tko je sto odigrao" je PRESELILA u PorukeLog (dnevnik desno) jer su
    // to bila dva popisa na istom rubu ekrana koji su se otimala za isto mjesto.
    // Preuzeto od HUD-a iz scene (PlayerHUD/Canvas) koji je izbacen:
    // sto igrac sada treba napraviti + koji je potez.
    TextMeshProUGUI uputa, brojPoteza;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("TurnFrame (auto)").AddComponent<TurnFrame>();
    }

    void Start()
    {
        var go = new GameObject("TurnFrameCanvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;          // ispod karata i lobbyja, iznad igre
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;

        // 4 trake: gore, dolje, lijevo, desno.
        // PIVOT mora biti na rubu a ne u sredini trake, inace je pola debljine izvan
        // ekrana i okvir izgleda upola tanji nego sto je zadano.
        rubovi[0] = Traka(canvas.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, DEBLJINA), new Vector2(0.5f, 1f));
        rubovi[1] = Traka(canvas.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, DEBLJINA), new Vector2(0.5f, 0f));
        rubovi[2] = Traka(canvas.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(DEBLJINA, 0f), new Vector2(0f, 0.5f));
        rubovi[3] = Traka(canvas.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(DEBLJINA, 0f), new Vector2(1f, 0.5f));

        // Natpis "tko je na potezu" ide GORE LIJEVO jer je tam prije stajalo ime igraca
        // iz HUD-a scene pa igrac tam i gleda. Dolje ne moze, ruka karata pocinje na
        // y=70 i s punom rukom bi ga prekrila.
        var t = new GameObject("natpis", typeof(RectTransform));
        var rt = t.GetComponent<RectTransform>();
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(760f, 46f);
        rt.anchoredPosition = new Vector2(34f, -20f);
        natpis = t.AddComponent<TextMeshProUGUI>();
        natpis.alignment = TextAlignmentOptions.Left;
        natpis.raycastTarget = false;
        CartoonText.Stiliziraj(natpis, 34f, CartoonText.KREM);

        // veliki broj bacene kocke, gore u sredini
        brojKocke = Natpis(canvas.transform, new Vector2(0.5f, 1f), new Vector2(0f, -120f),
                           new Vector2(260f, 150f), 120f, CartoonText.KREM);
        brojKocke.text = "";

        // Uputa "sto sada" (baci kocku / odaberi pijuna / nemas poteza...) MAKNUTA na
        // zelju - ostaje samo natpis "tko je na potezu". 'uputa' ostaje null, a
        // AzurirajUputu je null-safe pa jednostavno ne radi nista.

        // broj poteza gore desno (tamo je prije stajalo "Bodovi:")
        // var pt = new GameObject("potez", typeof(RectTransform));
        // var prt2 = pt.GetComponent<RectTransform>();
        // prt2.SetParent(canvas.transform, false);
        // prt2.anchorMin = prt2.anchorMax = new Vector2(1f, 1f);
        // prt2.pivot = new Vector2(1f, 1f);
        // prt2.sizeDelta = new Vector2(240f, 34f);
        // prt2.anchoredPosition = new Vector2(-34f, -26f);
        // brojPoteza = pt.AddComponent<TextMeshProUGUI>();
        // brojPoteza.alignment = TextAlignmentOptions.Right;
        // brojPoteza.raycastTarget = false;
        // CartoonText.Stiliziraj(brojPoteza, 22f, CartoonText.KREM);
    }

    TextMeshProUGUI Natpis(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float vel, Color boja)
    {
        var go = new GameObject("natpis", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        CartoonText.Stiliziraj(t, vel, boja);
        return t;
    }

    static Image Traka(Transform parent, Vector2 aMin, Vector2 aMax, Vector2 velicina, Vector2 pivot)
    {
        var go = new GameObject("rub", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.sizeDelta = velicina;
        rt.anchoredPosition = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || natpis == null) return;

        int cur = gm.currentPlayer;
        Color boja = CartoonText.BojaIgraca(cur);

        // je li to MOJ potez (lokalno uvijek da; na mrezi samo kad je stvarno moj)
        bool moj = !NetGame.NetActive || cur == NetGame.MyPlayerIndex;

        if (cur != zadnjiIgrac || moj != zadnjiMoj)
        {
            zadnjiIgrac = cur;
            zadnjiMoj = moj;
            natpis.text = moj ? "TVOJ POTEZ" : gm.players[cur].getIme() + " je na potezu";
            natpis.color = boja;
        }

        // moj potez -> deblji okvir koji dise; tudji -> tanka mirna linija
        float puls = moj ? (1f + Mathf.Sin(Time.time * 4.5f) * 0.35f) : 1f;
        float d = (moj ? DEBLJINA_MOJ : DEBLJINA) * puls;
        Color c = boja;
        c.a = moj ? 0.95f : 0.45f;

        for (int i = 0; i < rubovi.Length; i++)
        {
            if (rubovi[i] == null) continue;
            rubovi[i].color = c;
            var rt = rubovi[i].rectTransform;
            bool vodoravna = i < 2;
            rt.sizeDelta = vodoravna ? new Vector2(0f, d) : new Vector2(d, 0f);
        }

        AzurirajBrojKocke(gm, boja);
        AzurirajUputu(gm, moj);
    }

    // "Sto sada", jedina stvar sa starog HUD-a koja je stvarno trebala.
    // Pise samo kad je TVOJ potez, za tudji potez ne treba uputa.
    void AzurirajUputu(GameManager gm, bool moj)
    {
        if (brojPoteza != null) brojPoteza.text = "potez " + gm.numberOfTurns;
        if (uputa == null) return;

        if (gm.IgraGotova) { uputa.text = ""; return; }
        if (!moj) { uputa.text = ""; return; }

        if (TurnLock.Busy) { uputa.text = "čekaj..."; return; }

        switch (gm.gameState)
        {
            case GameState.BacanjeKockice:
                uputa.text = "baci kocku";
                break;
            case GameState.OdabirKepeca:
                if (gm.canMove && gm.ImaLegalanPotez())
                    uputa.text = "odaberi pijuna";
                else if (gm.canMove && !NetGame.NetActive)
                    uputa.text = "nemaš poteza - pritisni KRAJ POTEZA";  // na mrezi se ne pise "nemaš poteza"
                else
                    uputa.text = "pritisni KRAJ POTEZA";
                break;
            default:
                uputa.text = "";
                break;
        }
    }

    // broj na kocki se tesko procita odozgo pa ga pokazi veliko
    void AzurirajBrojKocke(GameManager gm, Color boja)
    {
        if (brojKocke == null) return;

        int broj = gm.zadnjiBaceniBroj;
        if (broj != zadnjiBroj)
        {
            zadnjiBroj = broj;
            if (broj > 0)
            {
                brojKocke.text = broj.ToString();
                brojKocke.color = boja;
                brojDo = Time.time + 1.6f;
                brojKocke.transform.localScale = Vector3.one * 0.5f;
            }
            else brojKocke.text = "";
        }

        if (string.IsNullOrEmpty(brojKocke.text)) return;

        float preostalo = brojDo - Time.time;
        if (preostalo <= 0f) { brojKocke.text = ""; return; }

        // pop na pojavu, pa blijedi pri kraju
        Vector3 s = brojKocke.transform.localScale;
        brojKocke.transform.localScale = Vector3.Lerp(s, Vector3.one, Time.deltaTime * 12f);
        Color k = brojKocke.color;
        k.a = Mathf.Clamp01(preostalo / 0.5f);
        brojKocke.color = k;
    }

}
