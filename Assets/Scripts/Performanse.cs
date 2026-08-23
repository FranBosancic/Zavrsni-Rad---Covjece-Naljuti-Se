using UnityEngine;

// OGRANICENJE FPS-a.
//
// Igra je isla s vSyncCount = 0 i targetFrameRate = -1, znaci skroz neograniceno.
// Scena je mala (40k trisa, 98 renderera) pa se crtala koliko god CPU stigne, tisuce
// slicica u sekundi. To zabije jednu jezgru po prozoru, a sa 4 prozora za LAN test to
// je 4 jezgre na 100% i ventilatori do daske dok GPU spava na 50%.
//
// Ovo je igra na poteze, animira se samo kocka, hodanje pijuna i UI. 60 je i vise
// nego dosta a CPU padne s 100% na nista.
//
// Za editor: Game view ima SVOJ VSync prekidac koji zna pregaziti targetFrameRate.
// Ak i dalje vrti ko lud, ugasi ga u Game viewu. U buildu ovo uvijek vrijedi.
public class Performanse : MonoBehaviour
{
    public static bool ENABLED = true;
    public static int CILJANI_FPS = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Postavi()
    {
        if (!ENABLED) return;

        // Radi i kad prozor NIJE u fokusu. Bez ovoga standalone build stane cim ga ne
        // gledas, pa s 4 builda na istom kompu (LAN test) rade samo fokusirani prozor -
        // ostali se zamrznu, ne obraduju mreznu poruku i potez zapne. MPPM/editor to nema.
        Application.runInBackground = true;

        // VSync uskladi slike s osvjezenjem monitora -> glatko pacanje, bez trzanja
        // i bez tearinga. Blokira na vblank pa CPU spava izmedju slika (ne pega jezgru
        // ko neograniceno). Na 120/144Hz build sad ide punom brzinom monitora umjesto
        // da je zakovan na 60, sto je izgledalo "lagano".
        QualitySettings.vSyncCount = 1;
        // granica koja vrijedi SAMO ako je VSync negdje ugasen (npr. Game view prekidac)
        Application.targetFrameRate = CILJANI_FPS;

        Debug.Log("[PERF] vSyncCount = " + QualitySettings.vSyncCount
                  + " (targetFrameRate fallback = " + Application.targetFrameRate + ")");
    }
}
