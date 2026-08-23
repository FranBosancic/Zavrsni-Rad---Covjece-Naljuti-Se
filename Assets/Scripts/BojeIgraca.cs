using UnityEngine;

// JEDAN IZVOR ISTINE ZA BOJU IGRACA: CartoonText.BojaIgraca(i).
//
// Prije su postojala TRI nepovezana sustava boja i nijedan se nije slagao:
//   pijuni iz scene : igrac0 = materijal "vjesala" #FBF7EC (gotovo boja pozadine!),
//                     1 = zelena, 2 = crvena, 3 = plava
//   ciljna polja    : tint iz boje pijuna (Clean2DLook)
//   UI + baze       : tvrdo kodirana paleta crvena/plava/zelena/zuta
// Zato se cinilo da se boje mijesaju: pijun igraca 1 je zelen, a njegov okvir i
// oznaka baze plavi. Ovdje se pijuni prebojaju po paleti, pa su pijun, kucica,
// ciljno polje i sav UI konacno iste boje.
//
// ENABLED=false vraca materijale iz scene.
public class BojeIgraca : MonoBehaviour
{
    public static bool ENABLED = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("BojeIgraca (auto)").AddComponent<BojeIgraca>();
    }

    System.Collections.IEnumerator Start()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) yield break;

        ObojiPijune(gm);

        // Ulazna polja tek nakon jednog framea: Clean2DLook u svom Start() gasi i pali
        // renderere i tonira ciljna polja, a redoslijed Start()-ova nije definiran.
        yield return null;
        ObojiUlaznaPolja(gm);
    }

    // Polje na koje igrac izlazi iz kucice (ruta[0]) je jos vuklo originalne materijale
    // iz scene, igrac 0 kremasto, igrac 1 zeleno iako je plav i tak dalje. Isto ko sto
    // su i pijuni prije bili u krivim bojama.
    void ObojiUlaznaPolja(GameManager gm)
    {
        if (VidljivaPloca.Instance == null) return;

        for (int i = 0; i < gm.players.Count; i++)
        {
            Player p = gm.players[i];
            if (p.igracevaRuta == null || p.igracevaRuta.childNodeList.Count == 0) continue;

            int glob = p.igracevaRuta.childNodeList[0].vidljivoPoljeIndex;
            var polja = VidljivaPloca.Instance.vidljivaPolja;
            if (glob < 0 || glob >= polja.Count || polja[glob] == null) continue;

            // malo posvijetljeno, da pijun iste boje na njemu i dalje odskace
            Color boja = Color.Lerp(CartoonText.BojaIgraca(i), Color.white, 0.35f);

            foreach (Renderer r in polja[glob].GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                Oboji(r.material, boja);
            }
        }
    }

    void ObojiPijune(GameManager gm)
    {
        for (int i = 0; i < gm.players.Count; i++)
        {
            Player p = gm.players[i];
            if (p.kepeci == null) continue;

            Color boja = CartoonText.BojaIgraca(i);

            // JEDNA instanca materijala po igracu (ne po pijunu): 4 pijuna dijele
            // materijal kao i prije, samo s nasom bojom. Uzorak cuva shader i teksturu.
            Material moj = null;

            foreach (Kepec k in p.kepeci)
            {
                if (k == null) continue;
                foreach (Renderer r in k.GetComponentsInChildren<Renderer>(true))
                {
                    if (moj == null)
                    {
                        moj = (r.sharedMaterial != null)
                            ? new Material(r.sharedMaterial)
                            : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                        moj.name = "Igrac" + i + " (auto)";
                        Oboji(moj, boja);
                    }
                    r.sharedMaterial = moj;
                }
            }
        }
    }

    // URP koristi _BaseColor, ugradjeni shaderi _Color. Postavi sto god postoji.
    public static void Oboji(Material m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }
}
