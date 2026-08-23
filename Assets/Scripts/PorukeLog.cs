using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// DNEVNIK POTEZA, 2D traka uz desni rub ekrana.
//
// Prije su poruke karata letjele ko 3D tekst iznad pijuna (TextDisplay.ShowWorldMessage).
// To se vrtilo s kamerom, znalo zavrsiti preko ploce ili jedna preko druge, a kad se
// lancalo vise efekata nije se vidjelo kojim su redom isli. Sad idu tu, jedna ispod
// druge, najnovija na dnu ko u chatu.
//
// Ovdje idu SAMO stvari oko karata (tko je sto odigrao + sto se dogodilo).
// POJEDEN!, U CILJU! i CAP! ostaju 3D iznad pijuna jer im je pola smisla to gdje su.
public class PorukeLog : MonoBehaviour
{
    public static bool ENABLED = true;
    public static PorukeLog Instance;

    const int MAX_REDAKA = 6;
    const float TRAJE = 5f;          // koliko redak stoji prije nego pocne blijedjeti
    const float FADE = 0.7f;
    const float SIRINA = 360f, VISINA = 52f, RAZMAK = 8f;
    const float DESNI_RUB = 24f, VRH = 186f;

    static readonly Color KREM = new Color(0.98f, 0.96f, 0.93f);
    static readonly Color INK = new Color(0.09f, 0.08f, 0.06f);

    class Redak
    {
        public RectTransform rt;
        public CanvasGroup cg;
        public float nestajeU;
        public int frame;
    }

    readonly List<Redak> redci = new();   // [0] = najstariji (gore)
    Transform korijen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("PorukeLog (auto)").AddComponent<PorukeLog>();
    }

    // Canvas se gradi u Awake a ne u Start. CardManager se bootstrapa istim callbackom
    // pa se ne zna tko je prvi, a prva poruka ("Novi krug - svi vuku kartu") zna pasti
    // prije naseg Starta.
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        var go = new GameObject("PorukeCanvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;              // iznad okvira poteza (80), ispod karata (100)
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        korijen = go.transform;
    }

    void Start()
    {
        if (CardManager.Instance != null) CardManager.Instance.OnKartaOdigrana += NaKartu;
    }

    void OnDestroy()
    {
        if (CardManager.Instance != null) CardManager.Instance.OnKartaOdigrana -= NaKartu;
        if (Instance == this) Instance = null;
    }

    // ---------------- upis ----------------

    // CardManager javi "odigrana je karta" tek kad efekt prodje, a efekt je svoje
    // poruke vec ispisao, pa bi naslov ispao ISPOD svog ucinka. Zato se naslov gura
    // ispred svih redaka iz istog framea. Izvrsi() je sinkron pa sve poruke jedne
    // karte padnu u isti frame.
    void NaKartu(int igrac, CardType c)
    {
        GameManager gm = GameManager.Instance;
        string ime = (gm != null && igrac >= 0 && igrac < gm.players.Count)
                   ? gm.players[igrac].getIme() : "?";

        int poz = redci.Count;
        while (poz > 0 && redci[poz - 1].frame == Time.frameCount) poz--;

        Umetni(poz, ime.ToUpperInvariant() + "  igra  " + CardDB.Get(c).name,
               CartoonText.BojaIgraca(igrac));
    }

    public void Dodaj(string tekst) => Dodaj(tekst, BojaZaPoruku(tekst));

    public void Dodaj(string tekst, Color boja) => Umetni(redci.Count, tekst, boja);

    void Umetni(int poz, string tekst, Color boja)
    {
        if (korijen == null || string.IsNullOrEmpty(tekst)) return;

        // najstariji ide van cim se prijedje limit, inace se stog razvuce niz ekran
        while (redci.Count >= MAX_REDAKA) { Makni(0); poz--; }

        poz = Mathf.Clamp(poz, 0, redci.Count);
        Redak r = Napravi(tekst, boja);
        redci.Insert(poz, r);
        r.rt.SetSiblingIndex(poz);
        Posloji(true);
    }

    Redak Napravi(string tekst, Color boja)
    {
        var go = new GameObject("redak", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(CanvasGroup));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(korijen, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(SIRINA, VISINA);

        var img = go.GetComponent<Image>();
        img.color = new Color(KREM.r, KREM.g, KREM.b, 0.93f);
        img.raycastTarget = false;                       // dnevnik ne smije jesti klikove
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK;
        ol.effectDistance = new Vector2(4f, -4f);

        // Boju nosi TRAKA uz lijevi rub, tekst je uvijek ink. Obojan tekst na krem
        // podlozi se ne cita, zuta i zelena skroz nestanu. Isto ko kod ljestvice.
        var traka = new GameObject("traka", typeof(RectTransform), typeof(Image));
        var trt = traka.GetComponent<RectTransform>();
        trt.SetParent(rt, false);
        trt.anchorMin = new Vector2(0f, 0f);
        trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.offsetMin = new Vector2(0f, 3f);
        trt.offsetMax = new Vector2(8f, -3f);
        var timg = traka.GetComponent<Image>();
        timg.color = boja;
        timg.raycastTarget = false;

        var t = new GameObject("txt", typeof(RectTransform));
        var txtRt = t.GetComponent<RectTransform>();
        txtRt.SetParent(rt, false);
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(18f, 2f);
        txtRt.offsetMax = new Vector2(-10f, -2f);
        var tmp = t.AddComponent<TextMeshProUGUI>();
        tmp.text = tekst;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.raycastTarget = false;
        // duge poruke ("KRADA TEMPA - Igrac 3 preskace red") se prelome u dva retka,
        // auto-size je zato da i tad stane u kucicu
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 14f;
        CartoonText.Stiliziraj(tmp, 19f, INK, 0.06f, false);
        tmp.fontSizeMax = 19f;

        // unscaled vrijeme, koliko dugo se poruka moze procitati ne smije ovisiti o
        // Time.timeScale (bot ga digne na 6 pa bi poruke proletjele)
        var r = new Redak
        {
            rt = rt,
            cg = go.GetComponent<CanvasGroup>(),
            nestajeU = Time.unscaledTime + TRAJE + FADE,
            frame = Time.frameCount,
        };
        rt.localScale = Vector3.one * 0.85f;   // pop na ulazu
        return r;
    }

    void Makni(int i)
    {
        if (i < 0 || i >= redci.Count) return;
        if (redci[i].rt != null) Destroy(redci[i].rt.gameObject);
        redci.RemoveAt(i);
    }

    // ---------------- crtanje ----------------

    void Posloji(bool odmah)
    {
        for (int i = 0; i < redci.Count; i++)
        {
            var rt = redci[i].rt;
            if (rt == null) continue;
            Vector2 cilj = new Vector2(-DESNI_RUB, VRH - i * (VISINA + RAZMAK));
            rt.anchoredPosition = odmah
                ? cilj
                : Vector2.Lerp(rt.anchoredPosition, cilj, Time.unscaledDeltaTime * 12f);
        }
    }

    void Update()
    {
        for (int i = redci.Count - 1; i >= 0; i--)
        {
            Redak r = redci[i];
            if (r.rt == null) { redci.RemoveAt(i); continue; }

            float preostalo = r.nestajeU - Time.unscaledTime;
            if (preostalo <= 0f) { Makni(i); continue; }

            if (r.cg != null) r.cg.alpha = Mathf.Clamp01(preostalo / FADE);
            r.rt.localScale = Vector3.Lerp(r.rt.localScale, Vector3.one, Time.unscaledDeltaTime * 14f);
        }

        Posloji(false);
    }

    // isto ko kod 3D poruka: crveno = nesto lose, zeleno = napredak, zlatno = ostalo
    public static Color BojaZaPoruku(string msg)
    {
        string m = msg.ToUpperInvariant();
        if (m.Contains("POJEDEN") || m.Contains("KABOOM") || m.Contains("STOP") || m.Contains("KRAĐA")
            || m.Contains("POMOR") || m.Contains("NE MOŽE") || m.Contains("NEMAŠ"))
            return CartoonText.CRVENA;
        if (m.Contains("CILJU") || m.Contains("POBJED"))
            return CartoonText.ZELENA;
        return CartoonText.ZLATNA;
    }
}
