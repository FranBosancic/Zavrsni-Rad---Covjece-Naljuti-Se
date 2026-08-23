using UnityEngine;

// OZNAKE BAZA. U sceni nema nikakvog objekta za kucicu, pijuni samo stoje na
// svojim pocetnim pozicijama pa se ne vidi kome koja baza pripada.
// Ovdje se pod svaki pijun (dok je jos doma) nacrta disk u boji igraca.
// ENABLED=false gasi.
public class BazeOznake : MonoBehaviour
{
    public static bool ENABLED = true;

    public float promjer = 1.05f;
    public float debljina = 0.04f;

    // disk po pijunu, da BrojPijuna moze maknuti disk pijuna kojeg skloni.
    // Bez toga bi ispod sklonjenog pijuna ostao visjeti disk u boji igraca.
    static readonly System.Collections.Generic.Dictionary<Kepec, GameObject> diskovi = new();

    // Statika prezivi izlazak iz Play modea ako je Domain Reload iskljucen, pa bi
    // rjecnik nosio unistene Kepece iz prosle partije.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDiskova() => diskovi.Clear();

    public static void Sakrij(Kepec k)
    {
        if (k == null) return;
        if (diskovi.TryGetValue(k, out GameObject d))
        {
            if (d != null) Destroy(d);
            diskovi.Remove(k);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("BazeOznake (auto)").AddComponent<BazeOznake>();
    }

    System.Collections.IEnumerator Start()
    {
        // Clean2DLook u svom Start() gasi SVE MeshRenderere osim plocica/pijuna/kocke/cilja.
        // Redoslijed Start()-ova bootstrapanih komponenti nije definiran, pa bi nam mogao
        // ugasiti diskove. Cekamo jedan frame da on sigurno prodje prvi.
        yield return null;

        GameManager gm = GameManager.Instance;
        if (gm == null) yield break;

        Material uzorak = NadjiMaterijal();

        for (int i = 0; i < gm.players.Count; i++)
        {
            // posvijetljeno prema bijelom. Disk je prije bio TOCNO iste boje ko pijun
            // koji na njemu stoji pa se outline pijuna gubio i tesko se vidio na start
            // poljima. Isto ko kod ulaznih polja.
            Color boja = Color.Lerp(CartoonText.BojaIgraca(i), Color.white, 0.45f);
            boja.a = 1f;

            foreach (Kepec k in gm.players[i].kepeci)
            {
                if (k == null) continue;

                // Start() pijuna jos nije nuzno prosao, ali na pocetku scene su svi doma,
                // pa je trenutna pozicija ujedno i pozicija baze.
                Vector3 p = k.transform.position;

                // spusti disk na "stopala" pijuna
                Collider col = k.GetComponent<Collider>();
                float pod = (col != null) ? col.bounds.min.y : p.y;

                diskovi[k] = Napravi(new Vector3(p.x, pod + debljina * 0.5f, p.z), boja, uzorak);
            }
        }
    }

    // Uzmi materijal s neke plocice da disk izgleda kao dio ploce (isti shader/render queue).
    static Material NadjiMaterijal()
    {
        if (VidljivaPloca.Instance != null)
            foreach (var t in VidljivaPloca.Instance.vidljivaPolja)
            {
                if (t == null) continue;
                var r = t.GetComponentInChildren<MeshRenderer>(true);
                if (r != null && r.sharedMaterial != null) return r.sharedMaterial;
            }
        return null;
    }

    GameObject Napravi(Vector3 pos, Color boja, Material uzorak)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "BazaOznaka";

        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);   // ne smije hvatati klik ni raycast iz InputManagera

        go.transform.position = pos;
        // cilindar je 2 jedinice visok -> debljina/2 po Y
        go.transform.localScale = new Vector3(promjer, debljina * 0.5f, promjer);

        var mr = go.GetComponent<MeshRenderer>();
        if (uzorak != null) mr.sharedMaterial = uzorak;

        Material m = mr.material;   // instanca, ne dira shared
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", boja);
        else m.color = boja;

        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }
}
