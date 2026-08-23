using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// UPECI generiranu geometriju u SCENU, da se nova figura i kocka vide i u Scene viewu
// (a ne samo u Play modeu, gdje ih GeoIgre zamijeni u letu).
//
// Namjerno je RUCNA naredba iz izbornika, a ne nesto automatsko: mijenja scenu i stvara
// asset fileove, pa neka to bude Franova odluka. Scena se NE snima sama — oznaci se
// prljavom, pa ju spremi (Ctrl+S) ako ti se svidi, ili odbaci ako ne.
//
// Alati > Covjece > Upeci pijune i kocku u scenu
public static class GeoIgreBake
{
    const string MAPA = "Assets/Generirano";

    [MenuItem("Alati/Covjece/Upeci pijune i kocku u scenu")]
    static void Upeci()
    {
        var gm = Object.FindFirstObjectByType<GameManager>();
        if (gm == null) { EditorUtility.DisplayDialog("Nema scene", "Otvori gameScene pa pokreni opet.", "OK"); return; }

        if (!AssetDatabase.IsValidFolder(MAPA))
            AssetDatabase.CreateFolder("Assets", "Generirano");

        int pijuna = 0;
        Mesh pijunAsset = null;

        for (int i = 0; i < gm.players.Count; i++)
        {
            Player p = gm.players[i];
            if (p == null || p.kepeci == null) continue;

            // Boja igraca i u Scene viewu. Sigurno je: BojeIgraca u igri samo napravi
            // ekvivalentnu instancu i dodijeli je, pa se nista ne duplicira.
            Material boja = null;

            foreach (Kepec k in p.kepeci)
            {
                if (k == null) continue;
                var mf = k.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                if (!GeoIgre.JeGeneriran(mf.sharedMesh))
                {
                    if (pijunAsset == null)
                        pijunAsset = Spremi(GeoIgre.NapraviPijuna(mf.sharedMesh.bounds), "Pijun");
                    Undo.RecordObject(mf, "Upeci pijuna");
                    mf.sharedMesh = pijunAsset;
                    EditorUtility.SetDirty(mf);
                }
                pijuna++;

                var mr = k.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                if (boja == null)
                {
                    Shader sh = mr.sharedMaterial != null ? mr.sharedMaterial.shader
                                                          : Shader.Find("Universal Render Pipeline/Lit");
                    boja = SpremiMaterijal("Igrac" + i, sh, CartoonText.BojaIgraca(i));
                }
                Undo.RecordObject(mr, "Boja pijuna");
                mr.sharedMaterial = boja;
                EditorUtility.SetDirty(mr);
            }
        }

        string kockaPoruka = "kocka: nema je u sceni";
        var dice = Object.FindFirstObjectByType<DiceRoll>();
        var dmf = dice != null ? dice.GetComponent<MeshFilter>() : null;
        if (dmf != null && dmf.sharedMesh != null)
        {
            if (!GeoIgre.JeGeneriran(dmf.sharedMesh))
            {
                Dictionary<int, Vector3> strane = GeoIgre.StraneKocke(dice.transform);
                if (strane.Count == 6)
                {
                    Mesh kockaAsset = Spremi(GeoIgre.NapraviKocku(dmf.sharedMesh.bounds, strane), "Kocka");
                    Undo.RecordObject(dmf, "Upeci kocku");
                    dmf.sharedMesh = kockaAsset;
                    EditorUtility.SetDirty(dmf);
                    kockaPoruka = "kocka: upecena";
                }
                else kockaPoruka = "kocka: nema svih 6 markera, preskocena";
            }
            else kockaPoruka = "kocka: vec upecena";

            // materijali se sredjuju UVIJEK — inace kocka koja je vec upecena ostane
            // s jednim materijalom i submesh s tockicama se ne vidi
            MaterijaliKocke(dice.GetComponent<MeshRenderer>(), dmf.sharedMesh);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

        Debug.Log($"[GEO] Upeceno: pijuna {pijuna}, {kockaPoruka}. Meshevi su u {MAPA}. "
                + "Scena je oznacena prljavom - spremi (Ctrl+S) ako ti odgovara.");
    }

    // Tockice su drugi submesh -> trebaju drugi materijal. U Scene viewu to moraju biti
    // pravi ASSETI, jer materijal napravljen u letu ne prezivi spremanje scene.
    static void MaterijaliKocke(MeshRenderer mr, Mesh m)
    {
        if (mr == null || m == null || m.subMeshCount < 2) return;

        Shader sh = mr.sharedMaterial != null ? mr.sharedMaterial.shader : Shader.Find("Universal Render Pipeline/Lit");
        Material tijelo = SpremiMaterijal("KockaTijelo", sh, CartoonText.KREM);
        Material tocke = SpremiMaterijal("KockaTocke", sh, CartoonText.INK);

        Undo.RecordObject(mr, "Materijali kocke");
        mr.sharedMaterials = new[] { tijelo, tocke };
        EditorUtility.SetDirty(mr);
    }

    static Material SpremiMaterijal(string ime, Shader sh, Color boja)
    {
        string put = $"{MAPA}/{ime}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(put);
        if (m == null)
        {
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, put);
        }
        BojeIgraca.Oboji(m, boja);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Mesh Spremi(Mesh m, string ime)
    {
        string put = $"{MAPA}/{ime}.asset";
        AssetDatabase.DeleteAsset(put);
        AssetDatabase.CreateAsset(m, put);
        return AssetDatabase.LoadAssetAtPath<Mesh>(put);
    }
}
