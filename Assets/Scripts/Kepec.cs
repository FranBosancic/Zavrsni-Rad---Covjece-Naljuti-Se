using System.Collections;
using UnityEngine;

public class Kepec : MonoBehaviour
{
    // Posebne vrijednosti za routePosition
    public const int POZICIJA_START = -1;    // kepec je jos u kucici (nije izasao)
    public const int POZICIJA_ZAVRSIO = 999; // kepec je stigao u cilj

    public float moveSpeed = 5f;
    public bool zavrsio = false;

    private Vector3 pocetniPolozaj;
    public int routePosition = POZICIJA_START;

    // brojac koraka unutar jednog poteza, zvuk ga koristi da visina raste dok pijun hoda
    [System.NonSerialized] public int brojKoraka;

    void Start()
    {
        pocetniPolozaj = transform.position;
    }

    // Klik na kepeca sada ide preko InputManager-a, koji zove OnClicked().

    // Tocka na GORNJOJ PLOHI polja.
    // Prije se visina racunala od pivota polja, a pivot je u sredini plocice
    // (polje: pivot y=0, debljina 0.5 -> ploha na 0.25), pa je pijun tonuo
    // u plocicu za pola njene debljine. Sad se uzima stvarni vrh.
    public static Vector3 GornjaPloha(Transform polje)
    {
        if (polje == null) return Vector3.zero;
        Vector3 p = polje.position;

        // UPALJENI renderer je mjerodavan: na zavrsnim poljima Clean2DLook ugasi staru
        // debelu kocku i nacrta pravu plocicu, pa collider stare kocke daje krivu visinu.
        foreach (Renderer r in polje.GetComponentsInChildren<Renderer>(true))
            if (r.enabled) return new Vector3(p.x, r.bounds.max.y, p.z);

        foreach (Collider c in polje.GetComponentsInChildren<Collider>(true))
            if (c.enabled) return new Vector3(p.x, c.bounds.max.y, p.z);

        // Nema ni renderera ni collidera (zavrsna polja nakon Clean2DLook):
        // tada je sam transform postavljen na plohu.
        return p;
    }

    // Koliko pivot pijuna stoji IZNAD njegovog VIDLJIVOG dna.
    // Prije se za ovo uzimao collider (bounds.extents.y). Collider je ostao od starih
    // uvezenih figura i seze ~0.12 nize od nove generirane mrezice, pa je collider
    // sjedao na plocicu a vidljivi pijun je lebdio iznad nje. U kucici se nije vidjelo
    // jer ondje pijun nikad ne prolazi kroz TeleportTo/MoveWithJump.
    float OdmakDoDna()
    {
        bool ima = false;
        Bounds b = new Bounds();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!ima) { b = r.bounds; ima = true; }
            else b.Encapsulate(r.bounds);
        }
        if (ima) return transform.position.y - b.min.y;

        Collider c = GetComponent<Collider>();
        return (c != null) ? c.bounds.extents.y : 0f;
    }

    public void TeleportTo(Vector3 goal)
    {
        float halfHeight = OdmakDoDna();

        Vector3 target = new Vector3(
            goal.x,
            goal.y + halfHeight,
            goal.z
        );

        transform.position = target;
    }


    public IEnumerator VratiNaStartAnimirano()
    {
        // LOGICKO stanje se mijenja ODMAH, animacija je samo vizual.
        // Prije se routePosition postavljao tek NA KRAJU hodanja kuci, pa je pojedeni
        // pijun jos cijeli sljedeci potez logicki stajao na starom polju: mogao je biti
        // pojeden drugi put ili blokirati tude polje. Na mrezi je to jos gore jer
        // trajanje animacije ovisi o frameovima, pa bi se klijenti razisli.
        routePosition = POZICIJA_START;

        TurnLock.PawnAnimStart(); // potez ne smije zavrsiti dok pijun jos leti kuci
        while (Vector3.Distance(transform.position, pocetniPolozaj) > 0.01f)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                pocetniPolozaj,
                moveSpeed * Time.deltaTime
            );

            yield return null;
        }

        transform.position = pocetniPolozaj;
        TurnLock.PawnAnimEnd();
    }

    public void OnClicked()
    {
        Debug.Log("Kepec clicked: " + name);

        GameManager gm = GameManager.Instance;

        // ako karta ceka cilj onda klik pripada njoj i pijun se ne pomice.
        // Mora biti PRIJE provjere faze jer se npr. protivnicki pijun klika ko cilj.
        if (CardManager.Instance != null && CardManager.Instance.KlikNaPijuna(this))
            return;

        // dopusti klik ako je aktivna karta-pomak ILI ako je faza odabira kepeca
        if (gm.kartaKorakaZaPomak <= 0 && gm.gameState != GameState.OdabirKepeca)
        {
            // najcesca situacija za novog igraca, prije se nije dogadjalo NISTA
            gm.PokaziOdbijanje(this, "prvo baci kocku");
            return;
        }

        // Na mrezi ne pomicemo lokalno: posalji zahtjev hostu, on validira i vrati
        // pomak svima. Inace bi se stanje razislo izmedju klijenata.
        if (NetGame.NetActive)
        {
            if (!NetGame.CanAct()) { gm.PokaziOdbijanje(this, "nije tvoj potez"); return; }
            int idx = System.Array.IndexOf(gm.players[gm.currentPlayer].kepeci, this);
            if (idx < 0) { Debug.Log("nije tvoj kepec"); return; }
            NetGame.RequestMove(idx);
            return;
        }

        gm.OnKepecClicked(this);
    }

    public IEnumerator MoveWithJump(Vector3 goal, float jumpHeight = 0.5f, float duration = 0.3f)
    {
        float halfHeight = OdmakDoDna();

        Vector3 startPos = transform.position;
        Vector3 targetPos = new Vector3(
            goal.x,
            goal.y + halfHeight,
            goal.z
        );

        float time = 0f;

        while (time < duration)
        {
            float t = time / duration;

            // Linearno kretanje po XZ
            Vector3 horizontal = Vector3.Lerp(startPos, targetPos, t);

            // Sinusni skok (luk)
            float height = Mathf.Sin(t * Mathf.PI) * jumpHeight;

            transform.position = new Vector3(
                horizontal.x,
                horizontal.y + height,
                horizontal.z
            );

            time += Time.deltaTime;
            yield return null;
        }

        transform.position = targetPos;
        Zvuk.Korak(brojKoraka++);   // svaki sljedeci korak malo visi -> zvuci kao penjanje
        yield return Dosjed();
    }

    // kratki squash na doskoku da pijun dobije tezinu umjesto da samo stane.
    // Vraca skalu TOCNO na pocetnu da hover (koji pamti base scale) ne poludi.
    IEnumerator Dosjed(float trajanje = 0.12f, float jacina = 0.18f)
    {
        Vector3 baza = transform.localScale;
        float t = 0f;
        while (t < trajanje)
        {
            t += Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(t / trajanje) * Mathf.PI); // 0 -> 1 -> 0
            transform.localScale = new Vector3(
                baza.x * (1f + jacina * k * 0.6f),
                baza.y * (1f - jacina * k),
                baza.z * (1f + jacina * k * 0.6f));
            yield return null;
        }
        transform.localScale = baza;
    }


    public bool JelKepecNaPocetku()
    {
        return routePosition == POZICIJA_START;
    }


}


