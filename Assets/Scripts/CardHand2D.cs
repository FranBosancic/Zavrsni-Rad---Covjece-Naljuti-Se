using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Prikaz ruke karata: ruka TRENUTNOG igraca, prelazak misem digne karticu, klik = odigraj.
// - karta koja se SADA ne smije igrati je ZASIVLJENA i pise ZASTO ("samo PRIJE bacanja"...)
// - svaka karta gore ima oznaku prozora: PRIJE / NAKON / REAKCIJA
// - kad karta traži cilj, gore se pojavi traka s uputom (+ desni klik = odustani)
// - TOCNO otvara birac brojeva 1-6
public class CardHand2D : MonoBehaviour
{
    Canvas canvas;
    readonly List<RectTransform> cards = new();
    readonly List<CanvasGroup> groups = new();
    readonly List<Vector2> baseX = new();
    readonly List<TextMeshProUGUI> razlogTxt = new();

    RectTransform promptBar;
    TextMeshProUGUI promptTxt;


    static string SkoCilja(Cilj c)
    {
        switch (c)
        {
            case Cilj.MojPijun: return "traži: klik na tvog pijuna";
            case Cilj.MojPaProtivnicki: return "traži: tvoj pijun, pa protivnikov";
            case Cilj.Protivnik: return "traži: klik na protivnika";
            default: return "djeluje odmah";
        }
    }

    // boja ruba po rijetkosti, odmah se vidi vrijedi li karta nesto
    static Color BojaRijetkosti(Rijetkost r)
    {
        switch (r)
        {
            case Rijetkost.Uncommon: return new Color(0.20f, 0.50f, 0.30f);
            case Rijetkost.Rare: return new Color(0.20f, 0.38f, 0.70f);
            case Rijetkost.Legendary: return new Color(0.80f, 0.55f, 0.10f);
            default: return new Color(0.09f, 0.08f, 0.06f);
        }
    }

    const float CARD_W = 150f, CARD_H = 210f, GAP = 20f;
    const float BASE_Y = 70f, RAISE = 110f, RAISE_SCALE = 1.18f, LERP = 14f;

    static readonly Color KREM = new Color(0.98f, 0.96f, 0.93f);
    static readonly Color INK = new Color(0.09f, 0.08f, 0.06f);
    static readonly Color ZLATNA = new Color(1f, 0.82f, 0.25f);

    void Start()
    {
        BuildCanvas();
        BuildPromptBar();
        if (CardManager.Instance != null) CardManager.Instance.OnHandChanged += Rebuild;
        Rebuild();
    }

    void OnDestroy()
    {
        if (CardManager.Instance != null) CardManager.Instance.OnHandChanged -= Rebuild;
    }

    void BuildCanvas()
    {
        var go = new GameObject("CardsCanvas");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }

    // ---------------- traka s uputom za ciljanje ----------------

    void BuildPromptBar()
    {
        var go = new GameObject("PromptBar", typeof(RectTransform), typeof(Image), typeof(Outline));
        promptBar = go.GetComponent<RectTransform>();
        promptBar.SetParent(canvas.transform, false);
        promptBar.anchorMin = promptBar.anchorMax = new Vector2(0.5f, 1f);
        promptBar.pivot = new Vector2(0.5f, 1f);
        promptBar.sizeDelta = new Vector2(760f, 76f);
        promptBar.anchoredPosition = new Vector2(0f, -110f);
        go.GetComponent<Image>().color = ZLATNA;
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK; ol.effectDistance = new Vector2(4, -4);

        promptTxt = AddText(promptBar, "", 26, FontStyles.Bold,
                            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 60f));

        promptBar.gameObject.SetActive(false);

        BuildDetalj();
    }

    // Uvecani detalj karte pod misem je MAKNUT. Opis ionako vec pise na samoj kartici
    // pa je panel samo prekrivao plocu i ponavljao isto.
    void BuildDetalj()
    {
        BuildProtivnici();
    }

    // LJESTVICA. Ruke su otvorene al se dosad nisu nigdje vidjele.
    // Prije je ovo bio zid teksta u boji igraca, a na krem podlozi se zuta i zelena
    // jedva citaju. Sad boju nosi traka uz rub retka a tekst je uvijek ink,
    // i redak igraca na potezu ima podlogu u njegovoj boji.
    RectTransform protivniciPanel;
    TextMeshProUGUI[] protivniciTxt;
    Image[] protivniciTraka, protivniciPodloga;

    const float RED_H = 54f;

    void BuildProtivnici()
    {
        var go = new GameObject("Ljestvica", typeof(RectTransform), typeof(Image), typeof(Outline));
        protivniciPanel = go.GetComponent<RectTransform>();
        protivniciPanel.SetParent(canvas.transform, false);
        protivniciPanel.anchorMin = protivniciPanel.anchorMax = new Vector2(0f, 0.5f);
        protivniciPanel.pivot = new Vector2(0f, 0.5f);
        protivniciPanel.sizeDelta = new Vector2(320f, 4f * RED_H + 14f);
        protivniciPanel.anchoredPosition = new Vector2(24f, 0f);
        var img = go.GetComponent<Image>();
        img.color = new Color(0.98f, 0.96f, 0.93f, 0.92f);
        img.raycastTarget = false;
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK; ol.effectDistance = new Vector2(4f, -4f);

        protivniciTxt = new TextMeshProUGUI[4];
        protivniciTraka = new Image[4];
        protivniciPodloga = new Image[4];

        for (int i = 0; i < 4; i++)
        {
            var red = NoviRect("red" + i, protivniciPanel);
            red.anchorMin = red.anchorMax = new Vector2(0.5f, 1f);
            red.pivot = new Vector2(0.5f, 1f);
            red.sizeDelta = new Vector2(306f, RED_H - 4f);
            red.anchoredPosition = new Vector2(0f, -7f - i * RED_H);

            protivniciPodloga[i] = red.gameObject.AddComponent<Image>();
            protivniciPodloga[i].raycastTarget = false;

            // traka u boji uz lijevi rub retka
            var traka = NoviRect("traka", red);
            traka.anchorMin = new Vector2(0f, 0f); traka.anchorMax = new Vector2(0f, 1f);
            traka.pivot = new Vector2(0f, 0.5f);
            traka.offsetMin = new Vector2(0f, 3f); traka.offsetMax = new Vector2(7f, -3f);
            protivniciTraka[i] = traka.gameObject.AddComponent<Image>();
            protivniciTraka[i].raycastTarget = false;

            var t = NoviRect("txt", red);
            t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one;
            t.offsetMin = new Vector2(15f, 2f); t.offsetMax = new Vector2(-6f, -2f);
            protivniciTxt[i] = t.gameObject.AddComponent<TextMeshProUGUI>();
            protivniciTxt[i].alignment = TextAlignmentOptions.TopLeft;
            protivniciTxt[i].raycastTarget = false;
            CartoonText.Stiliziraj(protivniciTxt[i], 17f, INK, 0.06f, false);
        }
    }

    static RectTransform NoviRect(string ime, Transform parent)
    {
        var go = new GameObject(ime, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        return rt;
    }

    // Napredak ko trakica pijuna: ■ = u cilju, ● = na stazi, ○ = doma.
    // (ta tri simbola su zapecena u glavni font atlas pa se stiliziraju ko i slova.)
    static string Trakica(int uCilju, int naStazi, int ukupno)
    {
        string s = "";
        for (int i = 0; i < ukupno; i++)
            s += (i < uCilju) ? "■" : (i < uCilju + naStazi) ? "●" : "○";
        return s;
    }

    void AzurirajProtivnike()
    {
        var cm = CardManager.Instance;
        var gm = GameManager.Instance;
        if (cm == null || gm == null || protivniciTxt == null) return;

        for (int i = 0; i < protivniciTxt.Length; i++)
        {
            if (protivniciTxt[i] == null) continue;

            Color boja = CartoonText.BojaIgraca(i);
            bool ima = i < gm.players.Count;
            bool naPotezu = ima && i == gm.currentPlayer;

            protivniciTraka[i].color = ima ? boja : new Color(0, 0, 0, 0);
            // podloga: samo igrac na potezu, blijeda verzija njegove boje
            protivniciPodloga[i].color = naPotezu
                ? new Color(boja.r, boja.g, boja.b, 0.30f)
                : new Color(0f, 0f, 0f, 0f);

            if (!ima) { protivniciTxt[i].text = ""; continue; }

            Player p = gm.players[i];
            int uCilju = 0, naStazi = 0;
            foreach (Kepec k in p.kepeci)
            {
                if (k.zavrsio) uCilju++;
                else if (p.BoardIndex(k) >= 0) naStazi++;
            }

            var ruka = cm.RukaZaProvjeru(i);
            string karte = "";
            for (int j = 0; j < ruka.Count; j++)
                karte += (j > 0 ? ", " : "") + CardDB.Get(ruka[j]).name;
            if (ruka.Count == 0) karte = "-";

            protivniciTxt[i].text =
                (naPotezu ? "> " : "  ") + p.getIme().ToUpper()
                + "   " + Trakica(uCilju, naStazi, p.kepeci.Length)
                + "\n<size=13>" + karte + "</size>";

            // tekst je uvijek ink; tko nije na potezu je samo prigusen
            protivniciTxt[i].color = naPotezu ? INK : new Color(INK.r, INK.g, INK.b, 0.55f);
        }
    }

    // ---------------- ruka ----------------

    void Rebuild()
    {
        foreach (var c in cards) if (c != null) Destroy(c.gameObject);
        cards.Clear(); groups.Clear(); baseX.Clear(); razlogTxt.Clear();

        if (CardManager.Instance == null || canvas == null) return;
        var hand = CardManager.Instance.CurrentHand();
        int n = hand.Count;
        if (n == 0) return;

        float totalW = n * CARD_W + (n - 1) * GAP;
        float startX = -totalW / 2f + CARD_W / 2f;
        for (int i = 0; i < n; i++)
        {
            var info = CardDB.Get(hand[i]);
            float x = startX + i * (CARD_W + GAP);
            var rt = MakeCard(info, x, out TextMeshProUGUI razlog);
            cards.Add(rt);
            groups.Add(rt.GetComponent<CanvasGroup>());
            baseX.Add(new Vector2(x, BASE_Y));
            razlogTxt.Add(razlog);
        }
    }

    RectTransform MakeCard(CardDB.Info info, float x, out TextMeshProUGUI razlog)
    {
        var card = new GameObject("Card_" + info.name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(CanvasGroup));
        var rt = card.GetComponent<RectTransform>();
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.sizeDelta = new Vector2(CARD_W, CARD_H);
        rt.anchoredPosition = new Vector2(x, BASE_Y);

        card.GetComponent<Image>().color = KREM;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = BojaRijetkosti(info.rijetkost);   // rub nosi rijetkost
        ol.effectDistance = new Vector2(5, -5);

        // oznaka prozora + rijetkost gore
        string oznaka = info.prozor == Prozor.PrijeBacanja ? "PRIJE BACANJA"
                        : info.prozor == Prozor.NakonBacanja ? "NAKON BACANJA" : "BILO KADA";
        var oz = AddText(rt, oznaka, 12, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(CARD_W - 12, 18));
        oz.color = new Color(0.45f, 0.42f, 0.38f);

        var rij = AddText(rt, info.rijetkost.ToString().ToUpper(), 11, FontStyles.Bold,
                          new Vector2(0.5f, 0f), new Vector2(0, 48), new Vector2(CARD_W - 12, 16));
        rij.color = BojaRijetkosti(info.rijetkost);

        // dugo ime (PROMIJEŠAJ, KRAĐA TEMPA) se ne smije prelomiti - radije se smanji da stane u red
        var naziv = AddText(rt, info.name, 23, FontStyles.Bold, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(CARD_W - 16, 40));
        naziv.enableWordWrapping = false;
        naziv.enableAutoSizing = true;
        naziv.fontSizeMin = 15;
        naziv.fontSizeMax = 23;
        AddText(rt, info.desc, 14, FontStyles.Normal, new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(CARD_W - 20, CARD_H - 110));

        // razlog zasto se ne moze igrati (dolje, crveno)
        razlog = AddText(rt, "", 13, FontStyles.Italic, new Vector2(0.5f, 0f), new Vector2(0, 10), new Vector2(CARD_W - 12, 40));
        razlog.color = new Color(0.72f, 0.22f, 0.16f);

        return rt;
    }

    TextMeshProUGUI AddText(RectTransform parent, string text, float size, FontStyles style, Vector2 anchor, Vector2 pos, Vector2 sz)
    {
        var go = new GameObject("t", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = sz;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        // sitan tekst na kartici ne trpi debeli obrub pa ide tanji i bez sjene,
        // inace se opis karte pretvori u mrlju
        bool sitno = size <= 16f;
        CartoonText.Stiliziraj(tmp, size, INK, sitno ? 0.06f : 0.14f, !sitno);
        tmp.fontStyle = style;
        return tmp;
    }

    void Update()
    {
        var cm = CardManager.Instance;
        if (cm == null) return;

        bool ciljanje = cm.CekaCilj != null;

        // traka s uputom
        if (promptBar != null)
        {
            promptBar.gameObject.SetActive(ciljanje);
            if (ciljanje)
                promptTxt.text = cm.Prompt + "        (desni klik = odustani)";
        }

        AzurirajProtivnike();

        // Hover se racuna prema MIRNOM polozaju kartice (baza), ne prema animiranom.
        // Prije se testirao pomicni RectTransform pa bi se kartica koja se digne izmaknula
        // ispod misa: hover se ugasi, kartica krene dolje, opet uhvati misa i treperi -
        // najgore pri dnu kartice, tocno odakle se i podize.
        int hovered = -1;
        var canvasRT = canvas != null ? canvas.transform as RectTransform : null;
        if (canvasRT != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, Input.mousePosition, null, out Vector2 lm))
        {
            float halfH = canvasRT.rect.height * 0.5f;
            for (int i = 0; i < cards.Count; i++)
            {
                // zone se dodiruju (sirina CARD_W + GAP) pa nema mrtvog pojasa medu karticama
                var zona = new Rect(baseX[i].x - (CARD_W + GAP) * 0.5f, -halfH + baseX[i].y, CARD_W + GAP, CARD_H);
                if (zona.Contains(lm)) hovered = i;
            }
        }

        for (int i = 0; i < cards.Count; i++)
        {
            string razlog = cm.ZastoNe(i);
            bool moze = razlog == null;

            bool up = (i == hovered) && moze;
            Vector2 tp = baseX[i] + (up ? new Vector2(0, RAISE) : Vector2.zero);
            float ts = up ? RAISE_SCALE : 1f;
            cards[i].anchoredPosition = Vector2.Lerp(cards[i].anchoredPosition, tp, Time.deltaTime * LERP);
            cards[i].localScale = Vector3.Lerp(cards[i].localScale, Vector3.one * ts, Time.deltaTime * LERP);
            if (up) cards[i].SetAsLastSibling();

            // ZASIVLJENA + razlog ispisan na karti
            if (groups[i] != null) groups[i].alpha = moze ? 1f : 0.42f;
            if (razlogTxt[i] != null) razlogTxt[i].text = moze ? "" : razlog;
        }

        if (hovered >= 0 && Input.GetMouseButtonDown(0) && cm.CanPlay(hovered))
            cm.Play(hovered);
    }
}
