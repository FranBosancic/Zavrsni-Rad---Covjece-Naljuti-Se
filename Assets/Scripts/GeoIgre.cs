using System.Collections.Generic;
using UnityEngine;

// VLASTITA GEOMETRIJA PIJUNA I KOCKE, sve se generira u kodu i nista se ne uvozi.
//
// U sceni su bili gotovi modeli BlackGameFigure1 (894 tris / 608 verts PO PIJUNU,
// x16 = 14 304 trisa) i Dice (300 tris). Za figure velike par desetaka piksela na
// ekranu to je bezveze, a i skinuti su s neta.
//
// Novi pijun je lathe (profil zavrten oko osi) s 10 segmenata: ~200 trisa.
// Nova kocka je kocka + tockice kao sitni quadovi u drugom submeshu: ~54 trisa.
//
// KLJUCNO: obje se generiraju tako da im se granice (bounds) POKLAPAJU sa starim meshom.
// Tako collideri, visine na plocicama, Dosjed squash i TeleportTo rade bez ijedne izmjene.
// Pijun je Z-up (stari model je bio takav), pa transform rotacija iz scene i dalje vrijedi.
//
// ENABLED=false vraca originalne modele.
public class GeoIgre : MonoBehaviour
{
    public static bool ENABLED = true;

    public const int SEGMENATA = 10;   // radijalna podjela pijuna

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("GeoIgre (auto)").AddComponent<GeoIgre>();
    }

    void Start()
    {
        ZamijeniPijune();
        ZamijeniKocku();
    }

    // ---------------- pijun ----------------

    void ZamijeniPijune()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        Mesh novi = null;

        foreach (Player p in gm.players)
        {
            if (p.kepeci == null) continue;
            foreach (Kepec k in p.kepeci)
            {
                if (k == null) continue;
                var mf = k.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                // Vec generiran (npr. upecen u scenu) -> ne diraj. Bez ovoga bi se kocka
                // svaki put uklapala u SVOJE nove granice, koje su vece jer ukljucuju
                // ispupcene tockice, pa bi rasla sa svakim pokretanjem.
                if (JeGeneriran(mf.sharedMesh)) continue;

                // svi pijuni dijele isti model -> jedan generirani mesh za sve
                if (novi == null) novi = NapraviPijuna(mf.sharedMesh.bounds);
                mf.sharedMesh = novi;
            }
        }
    }

    // PROFIL PIJUNA: (radijus 0..0.5, visina 0..1), zavrten oko osi.
    //
    // Brojevi nisu izmisljeni nego izmjereni sa starog modela BlackGameFigure1
    // (608 vrhova slozenih u 16 visinskih slojeva, u svakom najveci radijus), tak da
    // je silueta ista ko prije: siroka baza, stozasto tijelo, kuglasta glava.
    //
    // Mjerenje je moralo ici u EDITORU i biti zapeceno tu, jer uvezeni modeli imaju
    // isReadable = false pa u Play modeu mesh.vertices vrati prazno polje i pijun
    // ispadne degeneriran. Ovak generirana figura uopce ne ovisi o skinutom paketu.
    //
    // Slojevi izmedju 0.16 i 0.47 su bili PRAZNI (tijelo je jedan stozac bez podjela
    // pa tam nema nijednog vrha) pa su te tocke interpolirane izmedju baze i vrata.
    static readonly Vector2[] PROFIL =
    {
        new Vector2(0.000f, 0.000f),   // dno, sredina (zatvara bazu)
        new Vector2(0.500f, 0.000f),   // rub baze
        new Vector2(0.500f, 0.094f),   // vrh baze
        new Vector2(0.431f, 0.200f),   // \
        new Vector2(0.367f, 0.300f),   //  > stozasto tijelo (interpolirano)
        new Vector2(0.302f, 0.400f),   // /
        new Vector2(0.240f, 0.490f),
        new Vector2(0.217f, 0.531f),   // vrat, najuze mjesto
        new Vector2(0.300f, 0.594f),   // \
        new Vector2(0.392f, 0.656f),   //  \
        new Vector2(0.416f, 0.719f),   //   > glava
        new Vector2(0.424f, 0.781f),   //  /  (najsira na 0.78)
        new Vector2(0.416f, 0.844f),   // /
        new Vector2(0.353f, 0.906f),
        new Vector2(0.236f, 0.969f),
        new Vector2(0.000f, 1.000f),   // tjeme
    };

    public const string OZNAKA = " (generiran)";

    // Prepoznaje i mesh napravljen u letu ("Pijun (generiran)") i onaj UPECEN u scenu
    // preko Alati > Covjece: `AssetDatabase.CreateAsset` preimenuje mesh po imenu filea,
    // pa upeceni ostane samo "Pijun" / "Kocka". Bez oba oblika bi se upecena kocka
    // svako pokretanje ponovno uklapala u svoje (vece) granice i rasla.
    public static bool JeGeneriran(Mesh m) =>
        m != null && (m.name.EndsWith(OZNAKA) || m.name == "Pijun" || m.name == "Kocka");

    public static Mesh NapraviPijuna(Bounds cilj)
    {
        int prstenova = PROFIL.Length;
        var v = new List<Vector3>();
        var t = new List<int>();

        // vrhovi: za svaki prsten SEGMENATA tocaka, i za one radijusa 0 jer je onda
        // indeksiranje jednostavnije a par duplih vrhova gore/dolje nije nikakav trosak
        for (int r = 0; r < prstenova; r++)
            for (int s = 0; s < SEGMENATA; s++)
            {
                float kut = (s / (float)SEGMENATA) * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(kut) * PROFIL[r].x,
                                  Mathf.Sin(kut) * PROFIL[r].x,
                                  PROFIL[r].y));   // visina po Z, stari model je Z-up
            }

        for (int r = 0; r < prstenova - 1; r++)
            for (int s = 0; s < SEGMENATA; s++)
            {
                int s2 = (s + 1) % SEGMENATA;
                int a = r * SEGMENATA + s, b = r * SEGMENATA + s2;
                int c = (r + 1) * SEGMENATA + s, d = (r + 1) * SEGMENATA + s2;
                // Namotavanje mora gledati VAN. S obrnutim redoslijedom Unity culla
                // prednje plohe i vidi se unutrasnjost pijuna (izgleda kao kriva, mutna
                // figura jer je osvjetljenje po normalama koje gledaju unutra).
                t.Add(a); t.Add(b); t.Add(c);
                t.Add(b); t.Add(d); t.Add(c);
            }

        var m = new Mesh { name = "Pijun" + OZNAKA };
        UklopiUGranice(v, new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(1f, 1f, 1f)), cilj);
        m.SetVertices(v);
        m.SetTriangles(t, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ---------------- kocka ----------------

    void ZamijeniKocku()
    {
        var dice = FindFirstObjectByType<DiceRoll>();
        if (dice == null) return;
        var mf = dice.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        if (!JeGeneriran(mf.sharedMesh))
        {
            // Rotacija se racuna iz markera djece ("1".."6"). DiceRoll okrene kocku tak
            // da marker izbacenog broja gleda DOLJE, znaci tockice za broj n idu na
            // stranu NASUPROT markeru n jer ta strana zavrsi gore i igrac je vidi.
            var smjer = StraneKocke(dice.transform);
            if (smjer.Count < 6) { Debug.LogWarning("[GEO] kocka nema svih 6 markera, ne diram je."); return; }
            mf.sharedMesh = NapraviKocku(mf.sharedMesh.bounds, smjer);
        }

        // UVIJEK, i za vec upecenu kocku: bez drugog materijala se submesh s tockicama
        // ne crta u svojoj boji i tockice se izgube (bas to se dogodilo nakon upecivanja).
        PostaviMaterijale(dice.GetComponent<MeshRenderer>(), mf.sharedMesh);
    }

    // tijelo + tockice su dva submesha, pa trebaju dva materijala
    public static void PostaviMaterijale(MeshRenderer mr, Mesh m)
    {
        if (mr == null || m == null || m.subMeshCount < 2) return;
        if (mr.sharedMaterials.Length >= 2 && mr.sharedMaterials[1] != null) return;   // vec sredeno

        Material osnova = mr.sharedMaterial != null
            ? new Material(mr.sharedMaterial)
            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
        osnova.name = "KockaTijelo (auto)";
        BojeIgraca.Oboji(osnova, CartoonText.KREM);

        Material tocke = new Material(osnova);
        tocke.name = "KockaTocke (auto)";
        BojeIgraca.Oboji(tocke, CartoonText.INK);

        mr.sharedMaterials = new[] { osnova, tocke };
    }

    // Za svaki broj vrati smjer strane koja mora nositi njegove tockice.
    // DiceRoll okrene kocku tako da marker izbacenog broja gleda DOLJE, pa tockice
    // za n idu NASUPROT markeru n jer ta strana zavrsi gore i igrac je vidi.
    public static Dictionary<int, Vector3> StraneKocke(Transform kocka)
    {
        var smjer = new Dictionary<int, Vector3>();
        foreach (Transform ch in kocka)
        {
            if (!int.TryParse(ch.name, out int n) || n < 1 || n > 6) continue;
            Vector3 lok = kocka.InverseTransformPoint(ch.position);
            if (lok.sqrMagnitude > 0.0001f) smjer[n] = -lok.normalized;
        }
        return smjer;
    }

    // razmjestaj tockica po strani, u koordinatama strane (-1..1)
    static readonly Vector2[][] TOCKE =
    {
        null,
        new[] { new Vector2(0, 0) },
        new[] { new Vector2(-1, -1), new Vector2(1, 1) },
        new[] { new Vector2(-1, -1), new Vector2(0, 0), new Vector2(1, 1) },
        new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(1, 1) },
        new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(0, 0), new Vector2(1, -1), new Vector2(1, 1) },
        new[] { new Vector2(-1, -1), new Vector2(-1, 0), new Vector2(-1, 1),
                new Vector2(1, -1),  new Vector2(1, 0),  new Vector2(1, 1) },
    };

    public static Mesh NapraviKocku(Bounds cilj, Dictionary<int, Vector3> stranaZaBroj)
    {
        var v = new List<Vector3>();
        var tijelo = new List<int>();
        var tocke = new List<int>();

        // 6 strana kocke, svaka svoja 4 vrha (da bridovi ostanu ostri)
        Vector3[] normale = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 n in normale)
        {
            Osi(n, out Vector3 u, out Vector3 w);
            int b = v.Count;
            v.Add((n + u + w) * 0.5f);
            v.Add((n + u - w) * 0.5f);
            v.Add((n - u - w) * 0.5f);
            v.Add((n - u + w) * 0.5f);
            // isti razlog kao kod pijuna: ovako plohe gledaju VAN (inace se vidi kroz kocku)
            tijelo.Add(b); tijelo.Add(b + 2); tijelo.Add(b + 1);
            tijelo.Add(b); tijelo.Add(b + 3); tijelo.Add(b + 2);
        }

        // tockice: sitni quadovi malo iznad plohe
        // ODMAK mora biti OSJETNO iznad plohe (0.5). Na 0.505 su tockice prakticki
        // koplanarne sa stranom kocke pa se bore za dubinu (z-fighting) i nestaju.
        const float RAZMAK = 0.26f, VELICINA = 0.085f, ODMAK = 0.53f;
        foreach (var par in stranaZaBroj)
        {
            Vector3 n = par.Value.normalized;
            Osi(n, out Vector3 u, out Vector3 w);
            foreach (Vector2 p in TOCKE[par.Key])
            {
                Vector3 sredina = n * ODMAK + u * (p.x * RAZMAK) + w * (p.y * RAZMAK);
                int b = v.Count;
                v.Add(sredina + (u + w) * VELICINA);
                v.Add(sredina + (u - w) * VELICINA);
                v.Add(sredina + (-u - w) * VELICINA);
                v.Add(sredina + (-u + w) * VELICINA);
                tocke.Add(b); tocke.Add(b + 2); tocke.Add(b + 1);
                tocke.Add(b); tocke.Add(b + 3); tocke.Add(b + 2);
            }
        }

        var m = new Mesh { name = "Kocka" + OZNAKA };
        UklopiUGranice(v, new Bounds(Vector3.zero, Vector3.one), cilj);
        m.SetVertices(v);
        m.subMeshCount = 2;
        m.SetTriangles(tijelo, 0);
        m.SetTriangles(tocke, 1);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // dvije osi okomite na normalu
    static void Osi(Vector3 n, out Vector3 u, out Vector3 w)
    {
        u = Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up;
        w = Vector3.Cross(n, u).normalized;
        u = Vector3.Cross(w, n).normalized;
    }

    // Preslika vrhove iz kanonskih granica u granice starog mesha da nova geometrija
    // stane tocno na mjesto stare, tak da collider i visine ostanu netaknuti.
    static void UklopiUGranice(List<Vector3> v, Bounds iz, Bounds u)
    {
        for (int i = 0; i < v.Count; i++)
        {
            Vector3 p = v[i];
            p.x = u.center.x + (p.x - iz.center.x) / iz.size.x * u.size.x;
            p.y = u.center.y + (p.y - iz.center.y) / iz.size.y * u.size.y;
            p.z = u.center.z + (p.z - iz.center.z) / iz.size.z * u.size.z;
            v[i] = p;
        }
    }
}
