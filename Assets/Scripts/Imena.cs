using UnityEngine;

// IMENA IGRACA. Prije su bila zakucana "Igrac 1".."Igrac 4" u GameManageru,
// sad se upisuju u lobbyju.
//
// lokalno: sva 4 polja su 4 igraca za ovim kompom
// mreza: svak upise svoje ime na ekranu cekanja (u svojoj boji) nakon sto sazna koji
//        je; klijent ga posalje hostu, host razasalje cijelu listu svima. host je prvi.
//
// Ime nije dio stanja igre (nije u StateCheck hashu) pa smije stici i kad igra vec ide.
public static class Imena
{
    public const int MAX = 4;
    public const int MAX_ZNAKOVA = 12;

    // null = nije nista upisano, onda vrijedi "Igrac N"
    static readonly string[] sva = new string[MAX];

    public static string Zadano(int i) => "Igrač " + (i + 1);

    public static string Dohvati(int i)
    {
        if (i < 0 || i >= MAX) return "?";
        return string.IsNullOrEmpty(sva[i]) ? Zadano(i) : sva[i];
    }

    // Ono sto je stvarno upisano, moze biti null. Klijent salje OVO a ne Dohvati,
    // jer bi inace iz praznog polja poslao "Igrac 1" pa bi ga host tako nazvao
    // iako je taj klijent mozda Igrac 3.
    public static string Upisano(int i) => (i >= 0 && i < MAX) ? sva[i] : null;

    public static void Postavi(int i, string ime)
    {
        if (i < 0 || i >= MAX) return;
        sva[i] = Ocisti(ime);
        Primijeni(i);
    }

    public static void PrimijeniSve()
    {
        for (int i = 0; i < MAX; i++) Primijeni(i);
    }

    static void Primijeni(int i)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.players == null || i >= gm.players.Count) return;
        if (gm.players[i] != null) gm.players[i].ime = Dohvati(i);
    }

    // Ime dolazi s TUDJEG kompa i zavrsi u TMP tekstu, pa se mora ocistiti.
    // TMP cita rich text, tak da bi "<b>" ili nezatvoren tag razvalio cijeli natpis
    // (ljestvicu, traku poteza, ekran pobjednika) a ne samo to ime. Zato pustam samo
    // slova (i hrvatska), brojke, razmak, crticu i podvlaku - "<" i ">" nikad ne produ.
    const string HR = "čćžšđČĆŽŠĐ";
    public static string Ocisti(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;

        var sb = new System.Text.StringBuilder(MAX_ZNAKOVA);
        foreach (char c in s.Trim())
        {
            if (sb.Length >= MAX_ZNAKOVA) break;
            bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')
                   || (c >= '0' && c <= '9') || c == ' ' || c == '-' || c == '_'
                   || HR.IndexOf(c) >= 0;
            if (ok) sb.Append(c);
        }

        string r = sb.ToString().Trim();
        return string.IsNullOrEmpty(r) ? null : r;
    }

    // Statika prezivi izlazak iz Play modea ako je Domain Reload iskljucen.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        for (int i = 0; i < MAX; i++) sva[i] = null;
    }
}
