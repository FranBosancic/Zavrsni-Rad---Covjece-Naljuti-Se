using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// "Flat-3D -> 2D vibe" na PRAVOJ igri (gameScene), ne dira logiku.
// - bijela pozadina, sakrije 3D nered (okvir/baza/pod)
// - CUVA: plocice, pijune, kocku, ZAVRSNA polja (cilj)
// - zavrsna polja: vidljiva + obojena po igracu + blagi pulse (cool). Ako nemaju
//   vizual, stvori kopiju plocice na toj poziciji.
// - End Turn gumb: premjesti (donji desni) + restil u vibe (accent crvena + ink outline)
// Reverzibilno (ENABLED=false).
public class Clean2DLook : MonoBehaviour
{
    public static bool ENABLED = true;
    // obicna bijela pozadina.
    public Color bg = Color.white;
    [Range(0f, 1f)] public float vignetteJacina = 0f;   // 0 = bez vinjete (cista bijela)
    public float pulseAmp = 0.08f, pulseSpeed = 2.5f;

    readonly List<Transform> pulseT = new();
    readonly List<Vector3> pulseBase = new();

    Camera cam;             // za uzivo stimanje podloge u Play modu
    Image vinjetaImg;       // za uzivo stimanje jacine vinjete

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("Clean2DLook (auto)").AddComponent<Clean2DLook>();
    }

    void Start()
    {
        cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg; }

        BuildVignette();

        HashSet<Renderer> keep = new HashSet<Renderer>();
        AddRenderers(keep, TilesRoots());
        AddRenderers(keep, PawnRoots());
        AddRenderers(keep, DiceRoots());
        AddRenderers(keep, FinishRoots());

        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (!keep.Contains(r)) r.enabled = false;

        StyleFinishCells();
        // End Turn gumb se sada stvara kroz kod (EndTurnButton2D), ne dira se scene objekt.
    }

    // Suptilna vinjeta: prozirna u sredini, tamni prema rubovima. Daje dojam dubine i
    // "uokviri" plocu, a prazni kutovi izgledaju namjerno. Radijalna tekstura se razvuce
    // preko cijelog ekrana (postane elipticna, prati omjer) i stoji ISPOD sve UI-a a
    // iznad 3D ploce (sortingOrder 5).
    void BuildVignette()
    {
        const int R = 256;
        var tex = new Texture2D(R, R, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Vector2 sred = new Vector2(0.5f, 0.5f);
        for (int y = 0; y < R; y++)
            for (int x = 0; x < R; x++)
            {
                float d = Vector2.Distance(new Vector2((x + 0.5f) / R, (y + 0.5f) / R), sred) / 0.7071f; // 0 sredina, 1 kut
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, d));  // tamni tek od 55% prema kutu
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        tex.Apply();

        var go = new GameObject("VignetteCanvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;   // iznad 3D ploce, ispod sve UI (TurnFrame 80, karte 100...)

        var imgGo = new GameObject("Vignette", typeof(RectTransform), typeof(Image));
        var rt = imgGo.GetComponent<RectTransform>();
        rt.SetParent(go.transform, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        var img = imgGo.GetComponent<Image>();
        img.sprite = Sprite.Create(tex, new Rect(0, 0, R, R), new Vector2(0.5f, 0.5f));
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, vignetteJacina);   // alpha teksture * ova alpha = jacina na kutu
        img.enabled = vignetteJacina > 0f;
        vinjetaImg = img;                                    // za uzivo stimanje u Play modu
    }

    IEnumerable<GameObject> TilesRoots()
    {
        if (VidljivaPloca.Instance != null)
            foreach (var t in VidljivaPloca.Instance.vidljivaPolja) if (t != null) yield return t.gameObject;
    }
    IEnumerable<GameObject> PawnRoots()
    {
        if (GameManager.Instance != null)
            foreach (var p in GameManager.Instance.players)
                foreach (var k in p.kepeci) if (k != null) yield return k.gameObject;
    }
    IEnumerable<GameObject> DiceRoots()
    {
        var d = FindFirstObjectByType<DiceRoll>(); if (d != null) yield return d.gameObject;
    }
    IEnumerable<GameObject> FinishRoots()
    {
        if (GameManager.Instance != null)
            foreach (var p in GameManager.Instance.players)
                if (p.zavrsniCilj != null)
                    foreach (var z in p.zavrsniCilj.GetComponentsInChildren<ZavrsnoPolje>(true))
                        yield return z.gameObject;
    }

    void AddRenderers(HashSet<Renderer> set, IEnumerable<GameObject> roots)
    {
        foreach (var go in roots)
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) set.Add(r);
    }

    void StyleFinishCells()
    {
        if (GameManager.Instance == null) return;

        // Uzorak prave plocice s ploce: mesh, materijal, world scale i visina gornje plohe.
        Material sMat = null; Vector3 sSize = Vector3.one;
        float plohaY = 0f, polDebljine = 0f; bool imamUzorak = false;
        List<float> vrhovi = new List<float>();

        if (VidljivaPloca.Instance != null)
            foreach (var t in VidljivaPloca.Instance.vidljivaPolja)
            {
                if (t == null) continue;
                var mr = t.GetComponentInChildren<MeshRenderer>(true);
                if (mr == null) continue;

                vrhovi.Add(mr.bounds.max.y);
                if (!imamUzorak)
                {
                    sMat = mr.sharedMaterial;
                    sSize = mr.bounds.size;            // IZMJERENA svjetska velicina plocice
                    polDebljine = mr.bounds.extents.y;
                    imamUzorak = true;
                }
            }

        // MEDIJAN visine, ne prva plocica: u sceni jedno polje stoji nize od ostalih,
        // pa bi uzimanje "prve" poravnalo sva zavrsna polja po krivoj ravnini.
        if (vrhovi.Count > 0) { vrhovi.Sort(); plohaY = vrhovi[vrhovi.Count / 2]; }
        else imamUzorak = false;

        foreach (var p in GameManager.Instance.players)
        {
            if (p.zavrsniCilj == null) continue;

            // U sceni je ZADNJE zavrsno polje kod SVAKOG igraca pomaknuto za (+1,+1)
            // umjesto da nastavi niz (tri su uredno u liniji s razmakom 2, cetvrto iskosi).
            // Poravnavam ih programski da fix vrijedi i ako se scena opet pomakne.
            List<Transform> celije = new List<Transform>();
            foreach (var z in p.zavrsniCilj.GetComponentsInChildren<ZavrsnoPolje>(true))
                celije.Add(z.transform);
            PoravnajUNiz(celije);

            Color tint = Color.Lerp(PlayerColor(p), Color.white, 0.45f);
            foreach (var z in p.zavrsniCilj.GetComponentsInChildren<ZavrsnoPolje>(true))
            {
                // Zavrsna polja su SADA ispravna u sceni: disk istog mesha i scale kao plocice
                // na ploci, materijal u boji igraca, na ravnini ploce. (Ukrasni kameni komadi
                // 'PlocaULAZ' koji su visili pod njima su obrisani iz scene.)
                // Zato koristim POSTOJECI renderer i samo ga toniram, bez dupliranja objekata.
                Transform pt;
                Renderer vlastiti = z.GetComponent<Renderer>();

                if (vlastiti != null)
                {
                    // sigurnosno poravnanje visine (no-op ako je scena ispravna)
                    if (imamUzorak)
                    {
                        Vector3 pos = z.transform.position;
                        pos.y += plohaY - vlastiti.bounds.max.y;
                        z.transform.position = pos;
                    }
                    vlastiti.enabled = true;
                    TintRenderer(vlastiti, tint);
                    pt = z.transform;
                }
                else
                {
                    // rezerva: polje bez vizuala -> nacrtaj plocicu
                    if (!imamUzorak) continue;
                    Vector3 pos = z.transform.position;
                    pos.y = plohaY - polDebljine;
                    pt = CreateTileVisual(pos, z.transform.rotation, sSize, sMat, tint);
                }

                pulseT.Add(pt);
                pulseBase.Add(pt.localScale);
            }
        }
    }

    // Poravna polja na ravnu liniju s jednakim (medijan) razmakom.
    // Ne oslanja se na redoslijed u hijerarhiji: smjer uzima iz para najudaljenijih
    // polja, pa projicira ostala na tu liniju. Jedno odlutalo polje tako ne pokvari nista.
    static void PoravnajUNiz(List<Transform> celije)
    {
        int n = celije.Count;
        if (n < 3) return;

        // 1) Dominantna os. Ploca je poravnata s osima a kolone cilja idu po X ili po Z
        //    (Igrac0/2 po Z, Igrac1/3 po X). NE racunam smjer iz para najudaljenijih
        //    polja jer je jedno od njih bas odlutalo pa bi linija ispala ukosena.
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var c in celije)
        {
            minX = Mathf.Min(minX, c.position.x); maxX = Mathf.Max(maxX, c.position.x);
            minZ = Mathf.Min(minZ, c.position.z); maxZ = Mathf.Max(maxZ, c.position.z);
        }
        bool poZ = (maxZ - minZ) >= (maxX - minX);

        celije.Sort((a, b) =>
            (poZ ? a.position.z : a.position.x).CompareTo(poZ ? b.position.z : b.position.x));

        // 2) Bocna koordinata = medijan (ispravlja bocni pomak odlutalog polja)
        List<float> bok = new List<float>();
        foreach (var c in celije) bok.Add(poZ ? c.position.x : c.position.z);
        bok.Sort();
        float bokMed = bok[bok.Count / 2];

        // 3) Razmak = medijan; popravi SAMO polje koje ne prati niz (uvijek je na jednom kraju),
        //    da tri ispravna polja ostanu tocno gdje su.
        List<float> t = new List<float>();
        foreach (var c in celije) t.Add(poZ ? c.position.z : c.position.x);

        List<float> g = new List<float>();
        for (int i = 1; i < n; i++) g.Add(t[i] - t[i - 1]);
        List<float> gs = new List<float>(g); gs.Sort();
        float korak = gs[gs.Count / 2];
        if (korak <= 0.0001f) return;

        if (Mathf.Abs(g[0] - korak) > 0.01f) t[0] = t[1] - korak;
        else if (Mathf.Abs(g[n - 2] - korak) > 0.01f) t[n - 1] = t[n - 2] + korak;

        for (int i = 0; i < n; i++)
        {
            Vector3 p = celije[i].position;
            if (poZ) { p.x = bokMed; p.z = t[i]; }
            else { p.z = bokMed; p.x = t[i]; }
            celije[i].position = p;   // visinu sredjuje pozivatelj
        }
    }

    // Cube primitiv a NE kopija mesha s plocice. Plocice su static batchane pa im je
    // sharedMesh "Combined Mesh (root: scene)", cijeli batch s pomaknutim centrom.
    // Primitiv je 1x1x1 pa je localScale doslovno svjetska velicina i sve je predvidivo.
    Transform CreateTileVisual(Vector3 pos, Quaternion rot, Vector3 worldSize, Material mat, Color tint)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "FinishVisual";

        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col); // ne smije hvatati klik ni raycast

        go.transform.SetPositionAndRotation(pos, rot);
        go.transform.localScale = worldSize;

        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        TintRenderer(mr, tint);
        return go.transform;
    }

    void TintRenderer(Renderer r, Color c)
    {
        var m = r.material;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
    }

    // Boja se NE cita vise s materijala pijuna: redoslijed Start()-ova prema BojeIgraca
    // nije definiran, pa bi tint ovisio o tome tko je stigao prvi. Paleta je jedini izvor.
    Color PlayerColor(Player p)
    {
        GameManager gm = GameManager.Instance;
        int i = (gm != null) ? gm.players.IndexOf(p) : -1;
        return CartoonText.BojaIgraca(i);
    }

    void StyleEndTurn()
    {
        var go = GameObject.Find("EndTurn");
        if (go == null) return;

        var rt = go.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-40f, 40f);
        }

        var img = go.GetComponent<Image>();
        if (img != null) img.color = new Color(0.77f, 0.25f, 0.18f);

        var ol = go.GetComponent<Outline>();
        if (ol == null) ol = go.AddComponent<Outline>();
        ol.effectColor = new Color(0.09f, 0.08f, 0.06f, 1f);
        ol.effectDistance = new Vector2(4f, -4f);

        foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.color = new Color(0.98f, 0.96f, 0.93f);
        foreach (var t in go.GetComponentsInChildren<Text>(true)) t.color = new Color(0.98f, 0.96f, 0.93f);
    }

    void Update()
    {
        // uzivo primijeni podlogu i vinjetu -> u Play modu odaberi "Clean2DLook (auto)"
        // pa vuci Bg i Vignette Jacina i odmah vidis promjenu
        if (cam != null) cam.backgroundColor = bg;
        if (vinjetaImg != null)
        {
            var vc = vinjetaImg.color; vc.a = vignetteJacina; vinjetaImg.color = vc;
            if (vinjetaImg.enabled != (vignetteJacina > 0f)) vinjetaImg.enabled = vignetteJacina > 0f;
        }

        for (int i = 0; i < pulseT.Count; i++)
        {
            if (pulseT[i] == null) continue;
            float s = 1f + Mathf.Sin(Time.time * pulseSpeed + i * 0.6f) * pulseAmp;
            // samo X/Z: da puls ne mijenja debljinu i ne provlaci polje kroz ravninu ploce
            Vector3 b = pulseBase[i];
            pulseT[i].localScale = new Vector3(b.x * s, b.y, b.z * s);
        }
    }
}
