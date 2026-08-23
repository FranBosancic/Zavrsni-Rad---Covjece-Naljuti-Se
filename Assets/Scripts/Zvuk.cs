using UnityEngine;

// PROCEDURALNI ZVUK, nema nijednog audio filea nego se sve radi u kodu.
// U projektu nema zvucnih assetova, a kratki blip zvukovi ionako bolje pasu
// cartoon stilu nego skinuti realisticni sampleovi. Generira se jednom pri startu.
//
// ENABLED=false gasi sve.
public class Zvuk : MonoBehaviour
{
    public static bool ENABLED = true;
    public static float Glasnoca = 0.35f;

    static Zvuk I;
    AudioSource src;

    // generirani clipovi
    AudioClip kocka, kockaPala, jelo, karta, potez, cilj, pobjeda, odbijeno;
    AudioClip[] koraci;   // rastuca visina po koraku

    enum Oblik { Sinus, Kvadrat, Sum }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("Zvuk (auto)").AddComponent<Zvuk>();
    }

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;

        src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;   // 2D, cuje se svugdje jednako

        Generiraj();
    }

    void Generiraj()
    {
        kocka     = Ton("kocka",     900f, 500f, 0.16f, Oblik.Sum,     0.5f);
        kockaPala = Ton("kockaPala", 260f, 120f, 0.14f, Oblik.Kvadrat, 0.2f);
        jelo      = Ton("jelo",      520f,  90f, 0.34f, Oblik.Kvadrat, 0.15f);
        karta     = Ton("karta",     700f, 1350f, 0.13f, Oblik.Sinus,  0f);
        potez     = Ton("potez",     440f,  660f, 0.12f, Oblik.Sinus,  0f);
        cilj      = Ton("cilj",      520f, 1180f, 0.30f, Oblik.Sinus,  0f);
        pobjeda   = Ton("pobjeda",   392f, 1568f, 0.75f, Oblik.Sinus,  0f);
        odbijeno  = Ton("odbijeno",  180f,  130f, 0.18f, Oblik.Kvadrat, 0.1f);

        // korak: svaki sljedeci malo visi -> niz koraka zvuci kao penjanje
        koraci = new AudioClip[6];
        for (int i = 0; i < koraci.Length; i++)
        {
            float f = 480f + i * 70f;
            koraci[i] = Ton("korak" + i, f, f * 1.25f, 0.07f, Oblik.Sinus, 0f);
        }
    }

    // f0 -> f1 sweep kroz 'trajanje', s attack/decay omotnicom.
    // sum = koliko se bijelog suma umijesa (za udarce i kotrljanje).
    static AudioClip Ton(string ime, float f0, float f1, float trajanje, Oblik oblik, float sum)
    {
        const int rate = 44100;
        int n = Mathf.Max(16, Mathf.RoundToInt(rate * trajanje));
        float[] d = new float[n];

        float faza = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            float f = Mathf.Lerp(f0, f1, t);
            faza += f / rate;

            float s;
            if (oblik == Oblik.Sinus) s = Mathf.Sin(faza * Mathf.PI * 2f);
            else if (oblik == Oblik.Kvadrat) s = Mathf.Sin(faza * Mathf.PI * 2f) >= 0f ? 1f : -1f;
            else s = Random.Range(-1f, 1f);

            if (sum > 0f) s = Mathf.Lerp(s, Random.Range(-1f, 1f), sum);

            // brzi attack, pa kvadratni pad -> "blip" bez klika na kraju
            float attack = Mathf.Clamp01(t / 0.02f);
            float decay = (1f - t) * (1f - t);
            d[i] = s * attack * decay * 0.9f;
        }

        AudioClip c = AudioClip.Create(ime, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    static void Sviraj(AudioClip c, float glasnoca = 1f, float visina = 1f)
    {
        if (!ENABLED || I == null || I.src == null || c == null) return;
        I.src.pitch = visina;
        I.src.PlayOneShot(c, Glasnoca * glasnoca);
    }

    // ---------------- javni pozivi ----------------

    public static void Kocka() => Sviraj(I != null ? I.kocka : null, 0.8f);
    public static void KockaPala() => Sviraj(I != null ? I.kockaPala : null, 1f);
    public static void Jelo() => Sviraj(I != null ? I.jelo : null, 1f);
    public static void Karta() => Sviraj(I != null ? I.karta : null, 0.9f);
    public static void Potez() => Sviraj(I != null ? I.potez : null, 0.7f);
    public static void UCilju() => Sviraj(I != null ? I.cilj : null, 1f);
    public static void Pobjeda() => Sviraj(I != null ? I.pobjeda : null, 1f);
    public static void Odbijeno() => Sviraj(I != null ? I.odbijeno : null, 0.8f);

    // indeks koraka -> visina raste dok pijun hoda
    public static void Korak(int indeks)
    {
        if (I == null || I.koraci == null) return;
        Sviraj(I.koraci[Mathf.Clamp(indeks, 0, I.koraci.Length - 1)], 0.55f);
    }
}
