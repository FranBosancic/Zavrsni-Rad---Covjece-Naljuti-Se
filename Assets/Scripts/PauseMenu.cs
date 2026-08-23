using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

// PAUZA / IZLAZ. ESC otvori preklop preko igre s gumbima NASTAVI i IZLAZ.
//
// Ne dira Time.timeScale: na mrezi bi zamrzavanje samo kod sebe razislo prikaz,
// a igra je ionako na poteze pa iza preklopa nista samo od sebe ne krece. Preklop
// blokira klikove na plocu, sto je za igru na poteze dovoljna "pauza".
//
// Ne otvara se dok je lobby na ekranu - tamo se izlazi zatvaranjem prozora.
public class PauseMenu : MonoBehaviour
{
    public static bool ENABLED = true;

    static readonly Color INK = new Color(0.09f, 0.08f, 0.06f);
    static readonly Color KREM = new Color(0.98f, 0.96f, 0.93f);
    static readonly Color CRVENA = new Color(0.77f, 0.25f, 0.18f);
    static readonly Color ZELENA = new Color(0.24f, 0.52f, 0.32f);

    GameObject panel;
    bool otvoren;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("PauseMenu (auto)").AddComponent<PauseMenu>();
    }

    void Start()
    {
        EnsureEventSystem();
        BuildUI();
    }

    void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (otvoren) Zatvori();
        else if (SmijeOtvoriti()) Otvori();
    }

    // ne iskace preko lobbyja/ekrana cekanja
    bool SmijeOtvoriti()
    {
        NetLobby lobi = NetLobby.Instance;
        return lobi == null || !lobi.LobbyVidljiv;
    }

    void Otvori() { otvoren = true; if (panel != null) panel.SetActive(true); }
    void Zatvori() { otvoren = false; if (panel != null) panel.SetActive(false); }

    void Izadji()
    {
        // cist odlazak s mreze pa gasenje aplikacije
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            NetworkManager.Singleton.Shutdown();
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------- UI (sve kroz kod, isti stil kao NetLobby) ----------------

    void BuildUI()
    {
        var cgo = new GameObject("PauseCanvas");
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;   // iznad svega (ekran pobjednika je 500)
        var sc = cgo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();

        // zatamnjeni preklop preko cijelog ekrana, blokira klikove na plocu
        panel = new GameObject("PausePanel", typeof(RectTransform), typeof(Image));
        var prt = panel.GetComponent<RectTransform>();
        prt.SetParent(cgo.transform, false);
        prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
        prt.offsetMin = prt.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.05f, 0.05f, 0.05f, 0.72f);

        var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
        var crt = card.GetComponent<RectTransform>();
        crt.SetParent(prt, false);
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(560f, 420f);
        crt.anchoredPosition = Vector2.zero;
        card.GetComponent<Image>().color = KREM;
        var ol = card.GetComponent<Outline>();
        ol.effectColor = INK; ol.effectDistance = new Vector2(5f, -5f);

        var naslov = MakeText(crt, "PAUZA", 56, INK, new Vector2(500f, 90f), new Vector2(0f, 120f));
        naslov.fontStyle = FontStyles.Bold;

        MakeButton(crt, "NASTAVI", ZELENA, new Vector2(420f, 74f), new Vector2(0f, 12f), Zatvori);
        MakeButton(crt, "IZLAZ", CRVENA, new Vector2(420f, 74f), new Vector2(0f, -86f), Izadji);

        MakeText(crt, "ESC za nastavak", 18, new Color(0.45f, 0.42f, 0.38f),
                 new Vector2(500f, 26f), new Vector2(0f, -158f));

        panel.SetActive(false);
    }

    static TextMeshProUGUI MakeText(Transform parent, string txt, float size, Color col, Vector2 sz, Vector2 pos)
    {
        var go = new GameObject("txt", typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = sz; rt.anchoredPosition = pos;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = txt;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        bool sitno = size <= 24f;
        CartoonText.Stiliziraj(tmp, size, col, sitno ? 0.06f : 0.18f, !sitno);
        return tmp;
    }

    void MakeButton(Transform parent, string label, Color bg, Vector2 size, Vector2 pos, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("btn_" + label, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size; rt.anchoredPosition = pos;
        go.GetComponent<Image>().color = bg;
        var ol = go.GetComponent<Outline>();
        ol.effectColor = INK; ol.effectDistance = new Vector2(4f, -4f);
        go.GetComponent<Button>().onClick.AddListener(onClick);

        var t = MakeText(go.transform, label, 30, KREM, Vector2.zero, Vector2.zero);
        t.fontStyle = FontStyles.Bold;
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
    }

    static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }
}
