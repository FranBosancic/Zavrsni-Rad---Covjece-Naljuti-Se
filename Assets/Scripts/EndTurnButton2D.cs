using TMPro;
using UnityEngine;
using UnityEngine.UI;

// End Turn gumb stvoren KROZ KOD (ne moze se slucajno obrisati iz hijerarhije).
// Donji desni kut, u vibe (accent crvena + ink outline + krem tekst). Zove GameManager.EndTurn().
// Runtime, bootstrap u gameScene. ENABLED=false da se ugasi.
public class EndTurnButton2D : MonoBehaviour
{
    public static bool ENABLED = true;
    Button btn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("EndTurnButton2D (auto)").AddComponent<EndTurnButton2D>();
    }

    void Start()
    {
        EnsureEventSystem();
        Canvas canvas = MakeCanvas();
        MakeButton(canvas.transform);
    }

    void EnsureEventSystem()
    {
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }
    }

    Canvas MakeCanvas()
    {
        var go = new GameObject("EndTurnCanvas");
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 90;
        var s = go.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    void MakeButton(Transform parent)
    {
        var go = new GameObject("EndTurnBtn", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.sizeDelta = new Vector2(210f, 84f);
        rt.anchoredPosition = new Vector2(-40f, 40f);

        go.GetComponent<Image>().color = new Color(0.77f, 0.25f, 0.18f); // accent crvena
        var ol = go.GetComponent<Outline>();
        ol.effectColor = new Color(0.09f, 0.08f, 0.06f, 1f);
        ol.effectDistance = new Vector2(4f, -4f);

        btn = go.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            // Na mrezi kraj poteza potvrdjuje host (pa ga svi primijene istovremeno).
            if (NetGame.NetActive) NetGame.RequestEndTurn();
            else if (GameManager.Instance != null) GameManager.Instance.EndTurn();
        });

        var t = new GameObject("txt", typeof(RectTransform));
        var trt = t.GetComponent<RectTransform>();
        trt.SetParent(rt, false);
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var tmp = t.AddComponent<TextMeshProUGUI>();
        tmp.text = "KRAJ POTEZA";
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        CartoonText.Stiliziraj(tmp, 30f, CartoonText.KREM);

        btnRT = rt;
        btn.onClick.AddListener(() => StartCoroutine(Pritisak()));
    }

    RectTransform btnRT;

    // kratki punch na klik, da gumb odgovori na dodir a ne samo odradi akciju
    System.Collections.IEnumerator Pritisak()
    {
        if (btnRT == null) yield break;
        float trajanje = 0.16f, v = 0f;
        while (v < trajanje)
        {
            v += Time.unscaledDeltaTime;
            float k = v / trajanje;
            float s = Mathf.Lerp(0.9f, 1f, k * k);   // stisne pa se vrati
            btnRT.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        btnRT.localScale = Vector3.one;
    }

    void Update()
    {
        // dok se kocka vrti ili pijun hoda -> ne moze se End Turn; na mrezi ni kad nije tvoj potez
        if (btn != null) btn.interactable = !TurnLock.Busy && NetGame.CanAct();
    }
}
