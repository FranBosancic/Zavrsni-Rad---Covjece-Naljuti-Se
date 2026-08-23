using System.Collections;
using UnityEngine;

// NE-FIZICKA kocka. Broj se odlucuje UNAPRIJED, animacija je scriptana:
//   zamah (anticipacija) -> let uz brzi tumble -> 2-3 odskoka od poda, svaki
//   sparen s prevrtanjem po 90° oko VODORAVNE osi u istom smjeru -> mali "thud".
// Kljuc: zadnja prevrtanja su planirana UNATRAG od tocne strane, pa kocka sleti
// egzaktno na traženi broj bez ruznog snapa na kraju.
// LAN: host ce zvati Baci(broj); klijenti samo odigraju animaciju.
public class DiceRoll : MonoBehaviour
{
    public int diceFaceNum;
    public event System.Action<int> OnDiceRollComplete;

    [Header("Zamah (anticipacija)")]
    public float windupTime = 0.09f;
    public float windupBack = 0.30f;   // koliko se povuce nazad
    public float windupUp = 0.12f;

    [Header("Let")]
    public float airTime = 0.42f;
    public float hopHeight = 0.85f;
    public int airRevs = 3;            // punih okreta u zraku (MORA biti cijeli broj!)

    [Header("Odskoci po podu")]
    public int groundTumbles = 3;      // 90° prevrtanja pri dolasku (max 4)
    public float tumbleDur = 0.11f;    // trajanje prvog prevrtanja
    public float tumbleDecel = 0.35f;  // svako iduce traje duze
    public float bounceHeight = 0.26f; // visina prvog odskoka
    public float bounceDamp = 0.5f;    // gusenje odskoka

    bool isRolling = false;
    Rigidbody body;
    Transform[] faces = new Transform[7]; // markeri "1".."6"

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
        CacheFaces();
    }

    void CacheFaces()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (int.TryParse(t.name, out int n) && n >= 1 && n <= 6)
                faces[n] = t;
    }

    public void PokusajBaciti()
    {
        if (isRolling) return;
        if (GameManager.Instance != null && GameManager.Instance.gameState != GameState.BacanjeKockice) return;

        // Na mrezi broj odlucuje SAMO host: posalji zahtjev, on ga vraca svima preko Baci(broj).
        if (NetGame.NetActive)
        {
            if (NetGame.CanAct()) NetGame.RequestRoll();
            return;
        }

        Baci(Random.Range(1, 7)); // lokalna igra
    }

    public void Baci(int broj)
    {
        if (isRolling) return;
        StartCoroutine(RollAnim(Mathf.Clamp(broj, 1, 6)));
    }

    IEnumerator RollAnim(int broj)
    {
        isRolling = true;
        TurnLock.DiceRolling = true;
        diceFaceNum = broj;
        Zvuk.Kocka();

        // Kojem potezu ovo bacanje pripada. Ako se potez promijeni dok animacija ide
        // (na mrezi klijent jos vrti kocku kad stigne kraj poteza), rezultat se NE
        // smije primijeniti jer bi se broj pripisao sljedecem igracu.
        int potezNaPocetku = (GameManager.Instance != null) ? GameManager.Instance.numberOfTurns : 0;

        Vector3 home = transform.position;          // tu kocka i pocinje i zavrsava (nema drifta)
        Quaternion startRot = transform.rotation;
        Quaternion target = TargetRotation(broj);

        // Kocka se po podu kotrlja oko JEDNE vodoravne osi i u JEDNOM smjeru (kao prava).
        Vector3 rollAxis = (Random.value < 0.5f) ? Vector3.right : Vector3.forward;
        float sign = (Random.value < 0.5f) ? 1f : -1f;
        Vector3 travelDir = sign * Vector3.Cross(rollAxis, Vector3.up); // kamo putuje pri kotrljanju

        // Planiraj prevrtanja UNATRAG od tocne strane -> zadnje sleti egzaktno na target.
        int k = Mathf.Clamp(groundTumbles, 1, 4);
        Quaternion[] o = new Quaternion[k + 1];
        o[k] = target;
        for (int i = k; i > 0; i--)
            o[i - 1] = Quaternion.AngleAxis(-90f * sign, rollAxis) * o[i];

        // --- 1) zamah: povuci nazad i lagano nagni ---
        Vector3 windupPos = home - travelDir * windupBack + Vector3.up * windupUp;
        Quaternion windupRot = Quaternion.AngleAxis(-14f * sign, rollAxis) * startRot;
        yield return Tween(windupTime, t =>
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(home, windupPos, e);
            transform.rotation = Quaternion.Slerp(startRot, windupRot, e);
        });

        // --- 2) let: luk do home + brzi tumble koji zavrsi tocno na o[0] ---
        // AngleAxis(360*revs*t) je identitet na t=1, pa rotacija sjedne na o[0] bez snapa.
        Vector3 spinAxis = (rollAxis * sign * 1f + Vector3.up * 0.30f + travelDir * 0.15f).normalized;
        yield return Tween(airTime, t =>
        {
            transform.position = Vector3.Lerp(windupPos, home, t)
                               + Vector3.up * (Mathf.Sin(t * Mathf.PI) * hopHeight);
            transform.rotation = Quaternion.AngleAxis(360f * Mathf.Max(1, airRevs) * t, spinAxis)
                               * Quaternion.Slerp(windupRot, o[0], t);
        });

        // --- 3) odskoci: svaki odskok = jedno 90° prevrtanje, sve slabije i sporije ---
        for (int i = 0; i < k; i++)
        {
            Quaternion a = o[i], b = o[i + 1];
            float dur = tumbleDur * (1f + i * tumbleDecel);
            float h = bounceHeight * Mathf.Pow(bounceDamp, i);
            yield return Tween(dur, t =>
            {
                transform.rotation = Quaternion.Slerp(a, b, t * (2f - t)); // ease-out: brzo krene, sjedne
                transform.position = home + Vector3.up * (Mathf.Sin(t * Mathf.PI) * h);
            });
        }

        // --- 4) thud: sitni zadnji dosjed, bez rotacije ---
        transform.rotation = target;
        yield return Tween(0.07f, t =>
            transform.position = home + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.035f));

        transform.position = home;
        transform.rotation = target;
        Zvuk.KockaPala();

        yield return new WaitForSeconds(0.08f);

        isRolling = false;
        TurnLock.DiceRolling = false;

        int potezSad = (GameManager.Instance != null) ? GameManager.Instance.numberOfTurns : potezNaPocetku;
        if (potezSad != potezNaPocetku)
        {
            Debug.Log($"[LAN] Zastarjelo bacanje ({broj}): potez se promijenio tijekom animacije, ignoriram.");
            yield break;
        }

        OnDiceRollComplete?.Invoke(broj);
    }

    // Mali helper: pusti 'apply' s normaliziranim t (0..1) kroz 'dur' sekundi.
    IEnumerator Tween(float dur, System.Action<float> apply)
    {
        if (dur <= 0f) { apply(1f); yield break; }
        float s = 0f;
        while (s < dur)
        {
            s += Time.deltaTime;
            apply(Mathf.Clamp01(s / dur));
            yield return null;
        }
        apply(1f);
    }

    // Apsolutna rotacija u kojoj je 'broj' gore.
    // Marker "broj" je na SUPROTNOJ strani od pipsa -> okreni taj marker DOLJE.
    Quaternion TargetRotation(int broj)
    {
        if (broj < 1 || broj > 6 || faces[broj] == null) return transform.rotation;

        // lokalni smjer markera (neovisan o trenutnoj rotaciji)
        Vector3 localDir = transform.InverseTransformDirection(
            (faces[broj].position - transform.position).normalized);
        if (localDir.sqrMagnitude < 0.0001f) return transform.rotation;

        Quaternion baseRot = Quaternion.FromToRotation(localDir, Vector3.down);
        float yaw = 90f * Random.Range(0, 4); // random okret oko Y da ne sleti uvijek isto
        return Quaternion.AngleAxis(yaw, Vector3.up) * baseRot;
    }
}
