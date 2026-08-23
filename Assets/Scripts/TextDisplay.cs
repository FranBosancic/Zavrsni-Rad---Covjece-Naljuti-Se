using System.Collections;
using TMPro;
using UnityEngine;

public class TextDisplay : MonoBehaviour
{
    public static TextDisplay Instance;
    public TMP_Text imeText;
    public TMP_Text gameStateText;
    public TMP_Text numberOfTurnsText;
    public Camera mainCamera; // kamera prema kojoj tekst gleda
    public GameObject prefabText;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        GameManager.Instance.OnTurnChanged += PromijeniText;
        GameManager.Instance.OnGameStateChanged += PromijeniGameState;

        if (mainCamera == null)
            mainCamera = Camera.main;

        StilizirajHud();
        PopraviSkaliranjeCanvasa();
        SakrijCanvaseIzScene();
    }

    // HUD iz scene (PlayerHUD + Canvas) je izbacen: sve sto je pokazivao ili je
    // suvisno ili je nestalo.
    //   ime igraca      -> TurnFrame (okvir ekrana u boji + traka "tko je na potezu")
    //   sto sada radim  -> TurnFrame (uputa ispod trake)
    //   broj poteza     -> TurnFrame (gore desno)
    //   BODOVI          -> izbaceni iz igre (rasli +1 po koraku, nisu znacili nista)
    // Gasi se KOMPONENTA Canvas, ne GameObject, da eventualne skripte na tom objektu
    // i dalje mogu odraditi svoj Start().
    public static bool SAKRIJ_SCENE_UI = true;

    static void SakrijCanvaseIzScene()
    {
        if (!SAKRIJ_SCENE_UI) return;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.name == "PlayerHUD" || c.name == "Canvas") c.enabled = false;
    }

    // Canvasi iz scene (PlayerHUD, Canvas) su bili ConstantPixelSize s referencom
    // 800x600, dakle uopce se nisu skalirali s rezolucijom. Na 4K sitni, na maloj
    // rezoluciji se prelijevaju. Svi canvasi iz koda vec koriste ScaleWithScreenSize
    // 1920x1080 pa ih ovo izjednaci.
    static void PopraviSkaliranjeCanvasa()
    {
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;

            var s = c.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (s == null) s = c.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();

            s.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);
            s.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 0.5f;
        }
    }

    // HUD tekstovi su reference iz scene. Stiliziraju se i dalje da SAKRIJ_SCENE_UI=false
    // vrati stari HUD u pristojnom stanju, a ne u originalnom neuskladenom.
    void StilizirajHud()
    {
        // reference su iz scene i mogu biti maknute (npr. broj poteza je izbacen),
        // pa svaka ide null-safe da ne rusi Awake
        if (imeText != null) CartoonText.Stiliziraj(imeText, 40f, CartoonText.KREM);
        if (gameStateText != null) CartoonText.Stiliziraj(gameStateText, 28f, CartoonText.KREM);
        if (numberOfTurnsText != null) CartoonText.Stiliziraj(numberOfTurnsText, 22f, new Color(0.75f, 0.72f, 0.68f), 0.10f);
    }

    void PromijeniText(Player igrac)
    {
        if (imeText != null)
        {
            imeText.text = igrac.getIme();
            // ime u boji igraca -> ista boja kao okvir ekrana (TurnFrame)
            int idx = GameManager.Instance.players.IndexOf(igrac);
            imeText.color = CartoonText.BojaIgraca(idx);
            StartCoroutine(PopTeksta(imeText.transform));
        }
        PromijeniNumberOfTurns(GameManager.Instance.numberOfTurns);
    }

    // kratki poskok imena na promjenu poteza, inace se promjena lako previdi
    IEnumerator PopTeksta(Transform t)
    {
        float trajanje = 0.28f, v = 0f;
        while (v < trajanje)
        {
            v += Time.unscaledDeltaTime;
            t.localScale = Vector3.one * CartoonText.PopSkala(v / trajanje);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    void PromijeniGameState(GameState gameState)
    {
        if (gameStateText == null) return;
        gameStateText.text = gameState.ToString();
        switch (gameState)
        {
            case GameState.BacanjeKockice:
                gameStateText.text = "Bacanje kockice!";
                break;
            case GameState.OdabirKepeca:
                gameStateText.text = "Odaberi pijuna!";
                break;
            default:
                break;
        }
    }
    
    void PromijeniNumberOfTurns(int numberOfTurns)
    {
        if (numberOfTurnsText != null) numberOfTurnsText.text = $"potez {numberOfTurns}";
    }

    // Broji poruke u kratkom razmaku da se vise njih ne preklopi na istom mjestu.
    int uzastopne;
    float zadnjaPoruka;

    public void ShowWorldMessage(string msg, Vector3 position)
    {
        ShowWorldMessage(msg, position, BojaZaPoruku(msg));
    }

    public void ShowWorldMessage(string msg, Vector3 position, Color boja)
    {
        if (prefabText == null) return;

        // razmakni poruke koje dolaze jedna za drugom (npr. lancano jedenje)
        if (Time.time - zadnjaPoruka < 0.8f) uzastopne++; else uzastopne = 0;
        zadnjaPoruka = Time.time;
        Vector3 odmak = new Vector3(Random.Range(-0.6f, 0.6f), uzastopne * 0.8f, Random.Range(-0.4f, 0.4f));

        GameObject go = Instantiate(prefabText, position + Vector3.up * 2.4f + odmak, Quaternion.identity);
        TMP_Text tmpText = go.GetComponent<TMP_Text>();
        if (tmpText == null) { Debug.LogError("Prefab nema TMP_Text komponentu!"); Destroy(go); return; }

        tmpText.text = msg;
        tmpText.alignment = TextAlignmentOptions.Center;
        CartoonText.Stiliziraj(tmpText, tmpText.fontSize, boja);

        LookAtCamera look = go.AddComponent<LookAtCamera>();
        look.cam = mainCamera;

        StartCoroutine(PopIFade(go.transform, tmpText));
    }

    // Boja nosi znacenje: crveno = nesto lose, zlatno = karta, zeleno = napredak.
    static Color BojaZaPoruku(string msg)
    {
        string m = msg.ToUpperInvariant();
        if (m.Contains("POJEDEN") || m.Contains("KABOOM") || m.Contains("STOP") || m.Contains("KRAĐA"))
            return CartoonText.CRVENA;
        if (m.Contains("CILJU") || m.Contains("POBJED"))
            return CartoonText.ZELENA;
        return CartoonText.ZLATNA;
    }

    // Pop ulaz s preskokom + lagano dizanje + fade van. Puno zivlje od linearnog fadea.
    IEnumerator PopIFade(Transform t, TMP_Text text)
    {
        Color c = text.color;
        Vector3 baza = t.localScale;

        float ulaz = 0.22f, stoji = 1.1f, izlaz = 0.45f;
        float v = 0f;
        while (v < ulaz)
        {
            v += Time.deltaTime;
            t.localScale = baza * CartoonText.PopSkala(v / ulaz);
            c.a = Mathf.Clamp01(v / ulaz); text.color = c;
            t.position += Vector3.up * Time.deltaTime * 0.5f;
            yield return null;
        }
        t.localScale = baza;
        c.a = 1f; text.color = c;

        yield return new WaitForSeconds(stoji);

        v = 0f;
        while (v < izlaz)
        {
            v += Time.deltaTime;
            c.a = 1f - (v / izlaz); text.color = c;
            t.position += Vector3.up * Time.deltaTime * 0.9f;   // ubrza pri nestajanju
            yield return null;
        }
        Destroy(t.gameObject);
    }

    IEnumerator FadeText(TMP_Text text, float fadeIn, float stay, float fadeOut)
    {
        Color c = text.color;
        c.a = 0f;
        text.color = c;

        // FADE IN
        float t = 0f;
        while (t < fadeIn)
        {
            t += Time.deltaTime;
            c.a = Mathf.Lerp(0f, 1f, t / fadeIn);
            text.color = c;
            text.transform.position += Vector3.up * Time.deltaTime * 0.3f;
            yield return null;
        }

        // OSTANI
        yield return new WaitForSeconds(stay);

        // FADE OUT
        t = 0f;
        while (t < fadeOut)
        {
            t += Time.deltaTime;
            c.a = Mathf.Lerp(1f, 0f, t / fadeOut);
            text.color = c;
            text.transform.position += Vector3.up * Time.deltaTime * 0.3f;
            yield return null;
        }

        Destroy(text.gameObject);
    }
}

// Pomoćna skripta koja rotira tekst prema kameri
public class LookAtCamera : MonoBehaviour
{
    public Camera cam;

    void Update()
    {
        if (cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
