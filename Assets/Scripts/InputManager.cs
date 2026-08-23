using UnityEngine;

// Centralni handler za mis input.
// Jednom po frameu radi raycast i prosljedjuje rezultat (hover + klik)
// odgovarajucem objektu. Zamjenjuje Update()-raycastove koji su prije
// bili razbacani po Kepec, VidljivoPolje i DiceRoll.
//
// Sam se stvara na pocetku scene, pa ga ne treba rucno dodavati u hijerarhiju.
public class InputManager : MonoBehaviour
{
    public static InputManager Instance;

    [Header("Hover feel")]
    public float hoverScale = 1.12f;      // koliko klikabilan objekt naraste na hover
    public float hoverLerpSpeed = 12f;    // brzina animacije
    public float hoverLift = 0.15f;       // koliko se podigne s ploce

    private Camera cam;

    // trenutno hoverani klikabilni objekt (kocka/pijun) + njegovo originalno stanje
    private Transform hovered;
    private Vector3 hoveredBaseScale;
    private Vector3 hoveredBasePos;
    private Vector3 hoveredLastPos;   // gdje smo ga MI zadnji stavili

    // Koji je pijun trenutno pod misem (null ako nijedan). Cita Feel za pregled odredista.
    public Kepec HoveraniKepec { get; private set; }

    // Auto-bootstrap: stvori InputManager cim se scena ucita (bez scene wiringa).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("InputManager (auto)");
            go.AddComponent<InputManager>();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        cam = Camera.main;
    }

    private void Update()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        bool pogodak = Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out RaycastHit hit);
        Transform t = pogodak ? hit.transform : null;

        // --- HOVER HIGHLIGHT na klikabilnom (kocka ili svoj pijun) ---
        Transform newHover = null;
        if (pogodak)
        {
            DiceRoll d = t.GetComponentInParent<DiceRoll>();
            if (d != null && DiceHoverable())
            {
                newHover = d.transform;
            }
            else
            {
                Kepec k = t.GetComponentInParent<Kepec>();
                if (k != null && KepecHoverable(k))
                    newHover = k.transform;
            }
        }
        UpdateHover(newHover);

        // --- KLIK ---
        if (Input.GetMouseButtonDown(0) && pogodak)
        {
            // ne diraj plocu ako je klik na UI (npr. kartica u ruci)
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                return;

            ResetHover(); // vrati skaliranje prije akcije (da rolana kocka / pijun nije naduta)

            DiceRoll kocka = t.GetComponentInParent<DiceRoll>();
            if (kocka != null)
            {
                kocka.PokusajBaciti();
                return;
            }

            Kepec kepec = t.GetComponentInParent<Kepec>();
            if (kepec != null)
            {
                kepec.OnClicked();
                return;
            }
        }
    }

    // Kocka je "klikabilna" kad je faza bacanja (i kad je na mrezi MOJ potez).
    private bool DiceHoverable()
    {
        return GameManager.Instance != null &&
               GameManager.Instance.gameState == GameState.BacanjeKockice &&
               NetGame.CanAct();
    }

    // Pijun je "klikabilan" kad je faza odabira, on je od trenutnog igraca i nije zavrsio.
    private bool KepecHoverable(Kepec k)
    {
        if (!NetGame.CanAct()) return false; // na mrezi: samo kad je moj potez

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.gameState != GameState.OdabirKepeca || !gm.canMove) return false;
        if (k.zavrsio) return false;

        Player p = gm.players[gm.currentPlayer];
        foreach (Kepec kk in p.kepeci)
            if (kk == k) return true;
        return false;
    }

    private void UpdateHover(Transform h)
    {
        if (h != hovered)
        {
            VratiHovered();
            hovered = h;
            if (hovered != null)
            {
                hoveredBaseScale = hovered.localScale;
                hoveredBasePos = hovered.position;
                hoveredLastPos = hovered.position;
                HoveraniKepec = hovered.GetComponent<Kepec>();
            }
        }

        if (hovered != null)
        {
            Vector3 target = hoveredBaseScale * hoverScale;
            hovered.localScale = Vector3.Lerp(hovered.localScale, target, Time.deltaTime * hoverLerpSpeed);

            // lagano podigni s ploce da "izadje naprijed"
            Vector3 pt = hoveredBasePos + Vector3.up * hoverLift;
            hovered.position = Vector3.Lerp(hovered.position, pt, Time.deltaTime * hoverLerpSpeed);
            hoveredLastPos = hovered.position;
        }
    }

    private void VratiHovered()
    {
        if (hovered == null) return;

        // Vrati samo ak je objekt jos tam gdje smo ga MI stavili. Ak ga je preuzela
        // animacija pomaka (pijun je krenuo) ne diramo poziciju, inace trzne natrag.
        if ((hovered.position - hoveredLastPos).sqrMagnitude < 0.0001f)
            hovered.position = hoveredBasePos;

        hovered.localScale = hoveredBaseScale;
        hovered = null;
        HoveraniKepec = null;
    }

    private void ResetHover()
    {
        VratiHovered();
    }
}
