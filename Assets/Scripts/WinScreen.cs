using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// EKRAN POBJEDNIKA. Do sad je pobjeda bila samo Debug.Log, igra doslovno nije imala kraj.
// Slusa GameManager.OnPobjednik. Svaki klijent to izracuna isto pa ne treba ici preko mreze.
// Pokazuje poredak i zavrsene pijune, sortirano (neodluceno se lomi po skrivenom napretku).
public class WinScreen : MonoBehaviour
{
    public static bool ENABLED = true;

    Canvas canvas;
    RectTransform panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("WinScreen (auto)").AddComponent<WinScreen>();
    }

    void Start()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnPobjednik += Prikazi;
    }

    void OnDestroy()
    {
        if (GameManager.Instance != null) GameManager.Instance.OnPobjednik -= Prikazi;
    }

    void Prikazi(Player pobjednik)
    {
        if (canvas != null) return;   // vec prikazan

        GameManager gm = GameManager.Instance;
        int idxPobjednika = gm.players.IndexOf(pobjednik);
        Color boja = CartoonText.BojaIgraca(idxPobjednika);

        // --- canvas iznad svega ---
        var go = new GameObject("WinCanvas");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var sc = go.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        // zatamnjenje preko cijelog ekrana (blokira i klikove na plocu)
        var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        var drt = dim.GetComponent<RectTransform>();
        drt.SetParent(canvas.transform, false);
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
        drt.offsetMin = drt.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.04f, 0.72f);

        // --- kartica ---
        var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
        panel = card.GetComponent<RectTransform>();
        panel.SetParent(canvas.transform, false);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(900f, 620f);
        card.GetComponent<Image>().color = CartoonText.KREM;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = CartoonText.INK;
        ol.effectDistance = new Vector2(7f, -7f);

        // traka u boji pobjednika
        var traka = new GameObject("Traka", typeof(RectTransform), typeof(Image));
        var trt = traka.GetComponent<RectTransform>();
        trt.SetParent(panel, false);
        trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.sizeDelta = new Vector2(0f, 130f);
        trt.anchoredPosition = Vector2.zero;
        traka.GetComponent<Image>().color = boja;

        var naslov = Tekst(trt, "POBJEDA!", 68f, CartoonText.KREM, new Vector2(0f, -20f), new Vector2(860f, 90f));
        naslov.alignment = TextAlignmentOptions.Center;

        var ime = Tekst(panel, pobjednik.getIme(), 46f, boja, new Vector2(0f, 160f), new Vector2(840f, 60f));
        ime.alignment = TextAlignmentOptions.Center;

        // --- poredak ---
        // Bodovi su izbaceni iz igre (rasli su +1 po koraku, pa su mjerili samo koliko
        // se hodalo, ne tko je blizi pobjedi). Neodluceno se sad lomi po NAPRETKU:
        // koliko su pijuni stvarno odmakli po ruti.
        List<Player> poredak = new List<Player>(gm.players);
        poredak.Sort((a, b) =>
        {
            int fa = Zavrseni(a), fb = Zavrseni(b);
            if (fa != fb) return fb.CompareTo(fa);
            return Napredak(b).CompareTo(Napredak(a));
        });

        for (int i = 0; i < poredak.Count; i++)
        {
            Player p = poredak[i];
            int pi = gm.players.IndexOf(p);
            string red = $"{i + 1}.  {p.getIme()}      {Zavrseni(p)}/{p.kepeci.Length} u cilju";
            var t = Tekst(panel, red, 30f, CartoonText.BojaIgraca(pi),
                          new Vector2(0f, 70f - i * 52f), new Vector2(820f, 46f));
            t.alignment = TextAlignmentOptions.Center;
        }

        Zvuk.Pobjeda();
        StartCoroutine(PopUlaz());
    }

    static int Zavrseni(Player p)
    {
        int n = 0;
        foreach (Kepec k in p.kepeci) if (k.zavrsio) n++;
        return n;
    }

    // Koliko su pijuni ukupno odmakli po ruti (pijun u cilju = cijela ruta).
    static int Napredak(Player p)
    {
        int duljina = (p.igracevaRuta != null) ? p.igracevaRuta.childNodeList.Count : 0;
        int n = 0;
        foreach (Kepec k in p.kepeci)
        {
            if (k.zavrsio) n += duljina;
            else if (k.routePosition >= 0 && k.routePosition < duljina) n += k.routePosition + 1;
        }
        return n;
    }

    TextMeshProUGUI Tekst(Transform parent, string s, float velicina, Color boja, Vector2 pos, Vector2 size)
    {
        var go = new GameObject("t", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = s;
        t.raycastTarget = false;
        CartoonText.Stiliziraj(t, velicina, boja);
        return t;
    }

    IEnumerator PopUlaz()
    {
        float trajanje = 0.45f, vrijeme = 0f;
        while (vrijeme < trajanje)
        {
            vrijeme += Time.unscaledDeltaTime;   // radi i ako je timeScale promijenjen
            panel.localScale = Vector3.one * CartoonText.PopSkala(vrijeme / trajanje);
            yield return null;
        }
        panel.localScale = Vector3.one;
    }
}
