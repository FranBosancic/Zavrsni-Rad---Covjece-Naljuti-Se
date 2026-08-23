using TMPro;
using UnityEngine;

// Jedan stripovski stil za SAV tekst u igri.
// U projektu ima samo LiberationSans pa cartoon dojam radim kroz TMP materijal:
// debeli obrub + pomaknuta sjena + bold + razmaknuta slova. To s krem/ink paletom
// izgleda ko strip i bez dodatnog fonta.
public static class CartoonText
{
    public static readonly Color INK = new Color(0.09f, 0.08f, 0.06f);
    public static readonly Color KREM = new Color(0.98f, 0.96f, 0.93f);
    public static readonly Color ZLATNA = new Color(1f, 0.82f, 0.25f);
    public static readonly Color CRVENA = new Color(0.85f, 0.26f, 0.20f);
    public static readonly Color ZELENA = new Color(0.30f, 0.62f, 0.35f);

    // BOJE IGRACA, jedino mjesto gdje pisu (isti redoslijed ko players lista).
    // Po ovom se boje pijuni, oznake baza, ciljna polja, okvir poteza i ljestvica.
    // Promjena tu mijenja SVE odjednom.
    static readonly Color[] IGRACI =
    {
        new Color(0.82f, 0.28f, 0.22f),   // crvena
        new Color(0.25f, 0.45f, 0.72f),   // plava
        new Color(0.32f, 0.62f, 0.35f),   // zelena
        new Color(0.90f, 0.70f, 0.20f),   // zuta
    };

    public static Color BojaIgraca(int i) => (i >= 0 && i < IGRACI.Length) ? IGRACI[i] : Color.gray;

    // debljinaObruba 0..1, sjena=true za odmaknutu crnu sjenu ispod
    public static void Stiliziraj(TMP_Text t, float velicina, Color boja,
                                  float debljinaObruba = 0.22f, bool sjena = true)
    {
        if (t == null) return;

        t.fontSize = velicina;
        t.fontStyle = FontStyles.Bold;
        t.characterSpacing = 3f;
        t.color = boja;
        t.enableWordWrapping = true;

        // TMP dobije font i materijal tek u Awake(). Na neaktivnom objektu Awake nije
        // prosao pa fontMaterial baci ArgumentNullException i srusi cijelu gradnju UI-a
        // oko sebe. Bolje tekst bez obruba nego pola sagradjen UI. Stiliziraj poslije,
        // kad je objekt aktivan.
        if (t.fontSharedMaterial == null)
        {
            Debug.LogWarning($"[CartoonText] '{t.name}' jos nije prosao Awake (neaktivan objekt) -> bez obruba/sjene.");
            return;
        }

        // fontMaterial vraca INSTANCU materijala, pa ovo ne mijenja shared asset
        Material m = t.fontMaterial;

        if (debljinaObruba > 0f)
        {
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, debljinaObruba);
            m.SetColor(ShaderUtilities.ID_OutlineColor, INK);
        }

        if (sjena)
        {
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.55f);
            m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.08f);
        }
    }

    // pop ulaz, preskoci preko 1 pa se smiri. Vraca skalu za napredak t (0..1).
    public static float PopSkala(float t)
    {
        t = Mathf.Clamp01(t);
        // brzo do 1.15, pa natrag na 1.0
        return t < 0.6f
            ? Mathf.Lerp(0.4f, 1.15f, t / 0.6f)
            : Mathf.Lerp(1.15f, 1f, (t - 0.6f) / 0.4f);
    }
}
