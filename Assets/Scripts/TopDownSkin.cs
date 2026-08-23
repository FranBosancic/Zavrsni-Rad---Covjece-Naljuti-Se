using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

// Runtime "2D skin": preko postojece 3D scene stavlja flat sprite-ove na pločice i
// pijune (i sakrije 3D mesheve), te postavi kameru top-down ortografski.
// Reuse-a SVU logiku igre (collideri ostaju -> klik radi, pijuni se krecu normalno).
// Potpuno reverzibilno: ENABLED=false vraca 3D. Sam se stvara na startu scene.
public class TopDownSkin : MonoBehaviour
{
    public static bool ENABLED = false; // ISKLJUCEN - gradimo novi 2D (Ludo2DBuilder)

    [Header("Skala / offset (stimaj ako treba)")]
    public float tileScaleMul = 1.05f;   // koliko sprite pločice popuni polje
    public float pawnScaleMul = 0.62f;   // velicina pijuna
    public float spriteYOffset = 0.35f;  // koliko iznad ploce (da se vidi)
    public float pawnYOffset = 0.55f;    // pijun malo iznad pločica

    [Header("Kamera (top-down)")]
    public float camHeight = 25f;
    public float camOrthoSize = 7.5f;
    public float faceXRotation = -90f;   // -90 = sprite gleda gore; ako je nevidljiv probaj 90

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!ENABLED) return;
        GameObject go = new GameObject("TopDownSkin (auto)");
        go.AddComponent<TopDownSkin>();
    }

    Sprite tileSprite;
    Dictionary<string, Sprite> pawnSprites;

    void Start()
    {
        tileSprite = Resources.Load<Sprite>("Sprites/tile");
        pawnSprites = new Dictionary<string, Sprite>
        {
            { "Crvena", Resources.Load<Sprite>("Sprites/pawn_red") },
            { "Plava",  Resources.Load<Sprite>("Sprites/pawn_blue") },
            { "Zelena", Resources.Load<Sprite>("Sprites/pawn_green") },
            { "Siva",   Resources.Load<Sprite>("Sprites/pawn_yellow") },
        };

        SkinTiles();
        SkinPawns();
        SetupCamera();
    }

    void SkinTiles()
    {
        if (VidljivaPloca.Instance == null || tileSprite == null) return;
        foreach (VidljivoPolje t in VidljivaPloca.Instance.vidljivaPolja)
        {
            if (t == null) continue;
            float size = GuessSize(t.gameObject);
            HideMesh(t.gameObject);
            AddFlatSprite(t.transform, tileSprite, size * tileScaleMul, spriteYOffset, false, 0);
        }
    }

    void SkinPawns()
    {
        if (GameManager.Instance == null) return;
        foreach (Player p in GameManager.Instance.players)
        {
            foreach (Kepec k in p.kepeci)
            {
                if (k == null) continue;
                string col = GuessColor(k.gameObject);
                Sprite s = (col != null && pawnSprites.ContainsKey(col)) ? pawnSprites[col] : null;
                if (s == null) continue;
                float size = GuessSize(k.gameObject);
                HideMesh(k.gameObject);
                // pijun sprite je child (prati pijuna), malo vise iznad
                AddFlatSprite(k.transform, s, size * pawnScaleMul, pawnYOffset, true, 5);
            }
        }
    }

    void HideMesh(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            if (!(r is SpriteRenderer)) r.enabled = false;
    }

    float GuessSize(GameObject go)
    {
        Collider col = go.GetComponentInChildren<Collider>();
        if (col != null) return Mathf.Max(col.bounds.size.x, col.bounds.size.z);
        return 1f;
    }

    string GuessColor(GameObject go)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is SpriteRenderer) continue;
            string n = r.sharedMaterial != null ? r.sharedMaterial.name : "";
            foreach (string key in pawnSprites.Keys)
                if (n.Contains(key)) return key;
        }
        return null;
    }

    void AddFlatSprite(Transform parent, Sprite s, float worldSize, float yOff, bool follow, int order)
    {
        GameObject go = new GameObject("skin2d");
        go.transform.SetParent(follow ? parent : null, true);
        go.transform.position = parent.position + Vector3.up * yOff;
        go.transform.rotation = Quaternion.Euler(faceXRotation, 0f, 0f); // lezi ravno, gleda gore

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;

        float spriteW = s.bounds.size.x;
        float sc = (spriteW > 0.0001f) ? worldSize / spriteW : 1f;
        go.transform.localScale = Vector3.one * sc;
    }

    void SetupCamera()
    {
        // ugasi orbit + Cinemachine da mozemo rucno postaviti kameru top-down
        CameraSystem cs = FindFirstObjectByType<CameraSystem>();
        if (cs != null) cs.enabled = false;
        CinemachineBrain brain = FindFirstObjectByType<CinemachineBrain>();
        if (brain != null) brain.enabled = false;

        Camera cam = Camera.main;
        if (cam == null) return;

        cam.orthographic = true;
        cam.orthographicSize = camOrthoSize;
        cam.transform.position = BoardCenter() + Vector3.up * camHeight;
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // gleda ravno dolje
    }

    Vector3 BoardCenter()
    {
        if (VidljivaPloca.Instance == null) return Vector3.zero;
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (VidljivoPolje t in VidljivaPloca.Instance.vidljivaPolja)
        {
            if (t == null) continue;
            sum += t.transform.position;
            n++;
        }
        return n > 0 ? sum / n : Vector3.zero;
    }
}
