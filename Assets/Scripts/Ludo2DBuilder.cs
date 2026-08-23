using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Svjezi 2D top-down "Covjece ne ljuti se" - gradi se iz koda u praznoj sceni.
// Staza = prsten (border) oko kriza. Pijuni kruze prstenom pa u cilj (sredina).
// Klik na kocku = bacanje (bez fizike). Klik na svog pijuna = kretanje.
// PRVI PLAYABLE PASS - ocekuj da cemo stimati.
public class Ludo2DBuilder : MonoBehaviour
{
    [Header("Layout")]
    public float spacing = 1f;
    public float tileSize = 0.92f;
    public float pawnSize = 0.6f;
    public float diceSize = 1.4f;
    public float camHeight = 20f;
    public float camOrthoSize = 6.4f;
    public Color bgColor = new Color(0.949f, 0.921f, 0.851f);

    [Header("Osjecaj")]
    public float moveTime = 0.16f;   // po polju
    public float hop = 0.25f;

    readonly Color[] playerColors =
    {
        new Color(0.753f,0.345f,0.294f), // crveni
        new Color(0.431f,0.549f,0.627f), // plavi
        new Color(0.498f,0.608f,0.412f), // zeleni
        new Color(0.796f,0.655f,0.353f), // zuti
    };
    readonly string[] pawnSpriteNames = { "pawn_red", "pawn_blue", "pawn_green", "pawn_yellow" };
    readonly Vector2[] homeCorners = { new(2,2), new(8,2), new(2,8), new(8,8) };

    // --- podaci ---
    class PawnData { public GameObject go; public int player; public int steps=-1; public Vector3 homeCellPos; }
    List<Vector2Int> loop = new();
    int[] startIdx = new int[4];
    PawnData[,] pawns = new PawnData[4,4];
    Dictionary<Collider, PawnData> byCol = new();
    Sprite[] pawnSprites = new Sprite[4];
    Sprite[] diceFaces = new Sprite[7]; // 1..6
    Sprite tileSprite;

    GameObject diceGO; Collider diceCol; SpriteRenderer diceSR;
    int current = 0, lastRoll = 0;
    bool rolling = false, moving = false;
    bool awaitingMove = false; // bacio, ceka odabir pijuna
    Camera cam;

    // ISKLJUCEN: odustali smo od full 2D rebuilda (gubio je featuree).
    // Radimo "flat-3D -> 2D vibe" na pravoj igri (vidi Clean2DLook).
    static void Bootstrap()
    {
        if (FindFirstObjectByType<GameManager>() != null) return; // samo u praznoj sceni
        new GameObject("Ludo2D (auto)").AddComponent<Ludo2DBuilder>();
    }

    void Start()
    {
        tileSprite = Resources.Load<Sprite>("Sprites/tile");
        for (int p = 0; p < 4; p++) pawnSprites[p] = Resources.Load<Sprite>("Sprites/" + pawnSpriteNames[p]);
        for (int f = 1; f <= 6; f++) diceFaces[f] = Resources.Load<Sprite>("Sprites/dice_" + f);

        SetupCamera();
        BuildBoard();
        BuildLoop();
        for (int p = 0; p < 4; p++) startIdx[p] = NearestLoopIndex(homeCorners[p]);
        BuildPawns();
        BuildDice();
    }

    Vector3 Cell(float i, float j) => new((i - 5f) * spacing, 0f, (j - 5f) * spacing);

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null) { var g = new GameObject("Main Camera"); g.tag = "MainCamera"; cam = g.AddComponent<Camera>(); }
        cam.orthographic = true; cam.orthographicSize = camOrthoSize;
        cam.transform.SetPositionAndRotation(new Vector3(0, camHeight, 0), Quaternion.Euler(90, 0, 0));
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bgColor;
    }

    static bool Cross(int i, int j) => i >= 0 && i < 11 && j >= 0 && j < 11 && ((i >= 4 && i <= 6) || (j >= 4 && j <= 6));

    void BuildBoard()
    {
        for (int i = 0; i < 11; i++)
            for (int j = 0; j < 11; j++)
            {
                if (!Cross(i, j)) continue;
                if (i == 5 && j == 5) { AddSprite(tileSprite, Cell(i, j), tileSize, 2, new Color(0.11f,0.09f,0.07f)); continue; }
                AddSprite(tileSprite, Cell(i, j), tileSize, 1);
            }
    }

    void BuildLoop()
    {
        var border = new List<Vector2Int>();
        var set = new HashSet<Vector2Int>();
        for (int i = 0; i < 11; i++)
            for (int j = 0; j < 11; j++)
                if (Cross(i, j) && (!Cross(i+1,j) || !Cross(i-1,j) || !Cross(i,j+1) || !Cross(i,j-1)))
                { var v = new Vector2Int(i, j); border.Add(v); set.Add(v); }

        // hodaj po prstenu
        loop.Clear();
        Vector2Int cur = border[0], prev = new Vector2Int(-99, -99);
        Vector2Int[] dirs = { new(1,0), new(-1,0), new(0,1), new(0,-1) };
        do
        {
            loop.Add(cur);
            Vector2Int next = cur;
            foreach (var d in dirs)
            {
                var n = new Vector2Int(cur.x + d.x, cur.y + d.y);
                if (set.Contains(n) && n != prev) { next = n; break; }
            }
            prev = cur; cur = next;
        } while (cur != loop[0] && loop.Count < 200);
    }

    int NearestLoopIndex(Vector2 target)
    {
        int best = 0; float bd = float.MaxValue;
        for (int k = 0; k < loop.Count; k++)
        {
            float d = (new Vector2(loop[k].x, loop[k].y) - target).sqrMagnitude;
            if (d < bd) { bd = d; best = k; }
        }
        return best;
    }

    void BuildPawns()
    {
        for (int p = 0; p < 4; p++)
            for (int k = 0; k < 4; k++)
            {
                float i = homeCorners[p].x + ((k % 2) * 0.7f - 0.35f);
                float j = homeCorners[p].y + ((k / 2) * 0.7f - 0.35f);
                var pd = new PawnData { player = p, steps = -1 };
                pd.go = AddSprite(pawnSprites[p], Cell(i, j), pawnSize, 5);
                pd.homeCellPos = Cell(i, j);
                var bc = pd.go.AddComponent<BoxCollider>();
                bc.size = new Vector3(pawnSprites[p].bounds.size.x, pawnSprites[p].bounds.size.y, 0.3f);
                byCol[bc] = pd;
                pawns[p, k] = pd;
            }
    }

    void BuildDice()
    {
        diceGO = AddSprite(diceFaces[1], new Vector3(7.6f, 0, 0), diceSize, 5);
        diceSR = diceGO.GetComponent<SpriteRenderer>();
        var bc = diceGO.AddComponent<BoxCollider>();
        bc.size = new Vector3(diceFaces[1].bounds.size.x, diceFaces[1].bounds.size.y, 0.3f);
        diceCol = bc;
    }

    GameObject AddSprite(Sprite s, Vector3 pos, float desired, int order, Color? tint = null)
    {
        var go = new GameObject("s2d");
        go.transform.SetPositionAndRotation(pos + Vector3.up * (order * 0.01f), Quaternion.Euler(-90, 0, 0));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.sortingOrder = order;
        if (tint != null) sr.color = tint.Value;
        float w = s.bounds.size.x;
        go.transform.localScale = Vector3.one * (w > 0.0001f ? desired / w : 1f);
        return go;
    }

    void Update()
    {
        if (rolling || moving) return;
        if (!Input.GetMouseButtonDown(0)) return;
        if (!Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit)) return;

        if (hit.collider == diceCol) { if (!awaitingMove) StartCoroutine(RollDice()); return; }
        if (byCol.TryGetValue(hit.collider, out var pd) && awaitingMove && pd.player == current && Movable(pd, lastRoll))
            StartCoroutine(MovePawn(pd));
    }

    bool Movable(PawnData pd, int roll)
    {
        if (pd.steps == -1) return roll == 6;
        return pd.steps >= 0 && pd.steps < loop.Count && pd.steps + roll <= loop.Count;
    }

    bool AnyMovable() { for (int k = 0; k < 4; k++) if (Movable(pawns[current, k], lastRoll)) return true; return false; }

    IEnumerator RollDice()
    {
        rolling = true;
        for (int i = 0; i < 10; i++) { diceSR.sprite = diceFaces[Random.Range(1, 7)]; yield return new WaitForSeconds(0.04f); }
        lastRoll = Random.Range(1, 7);
        diceSR.sprite = diceFaces[lastRoll];
        rolling = false;
        awaitingMove = true;
        if (!AnyMovable()) { yield return new WaitForSeconds(0.5f); EndTurn(); }
    }

    Vector3 WorldOfSteps(int player, int steps)
    {
        if (steps >= loop.Count) return Cell(5, 5) + new Vector3((player % 2) * 0.3f - 0.15f, 0, (player / 2) * 0.3f - 0.15f);
        var c = loop[(startIdx[player] + steps) % loop.Count];
        return Cell(c.x, c.y);
    }

    IEnumerator MovePawn(PawnData pd)
    {
        moving = true; awaitingMove = false;

        if (pd.steps == -1) pd.steps = 0;                 // izlazak iz kucice (bio je roll 6)
        else { int target = pd.steps + lastRoll; yield return Step(pd, pd.steps, target); pd.steps = target; }
        // ako je upravo izasao, samo ga postavi na start polje
        pd.go.transform.position = WorldOfSteps(pd.player, pd.steps) + Vector3.up * 0.05f;

        ResolveEat(pd);
        CheckWin(pd.player);

        moving = false;
        if (lastRoll == 6) awaitingMove = false; else { EndTurn(); yield break; }
        // roll 6 -> baca ponovno
        lastRoll = 0;
    }

    IEnumerator Step(PawnData pd, int from, int to)
    {
        for (int s = from + 1; s <= to; s++)
        {
            Vector3 a = pd.go.transform.position;
            Vector3 b = WorldOfSteps(pd.player, s) + Vector3.up * 0.05f;
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(moveTime, 0.01f);
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y += Mathf.Sin(t * Mathf.PI) * hop;
                pd.go.transform.position = p;
                yield return null;
            }
        }
    }

    void ResolveEat(PawnData me)
    {
        if (me.steps >= loop.Count) return;
        var myCell = loop[(startIdx[me.player] + me.steps) % loop.Count];
        for (int p = 0; p < 4; p++)
        {
            if (p == me.player) continue;
            for (int k = 0; k < 4; k++)
            {
                var o = pawns[p, k];
                if (o.steps < 0 || o.steps >= loop.Count) continue;
                var oc = loop[(startIdx[p] + o.steps) % loop.Count];
                if (oc == myCell) { o.steps = -1; o.go.transform.position = o.homeCellPos + Vector3.up * 0.05f; }
            }
        }
    }

    void CheckWin(int player)
    {
        for (int k = 0; k < 4; k++) if (pawns[player, k].steps < loop.Count) return;
        Debug.Log($"POBJEDNIK: igrac {player + 1}!");
    }

    void EndTurn()
    {
        awaitingMove = false;
        if (lastRoll != 6) current = (current + 1) % 4;
        lastRoll = 0;
    }

    void OnGUI()
    {
        GUI.Label(new Rect(12, 10, 500, 24), $"Igrac {current + 1}   |   {(awaitingMove ? ("bacio " + lastRoll + " - klikni pijuna") : "klikni kocku za bacanje")}");
    }
}
