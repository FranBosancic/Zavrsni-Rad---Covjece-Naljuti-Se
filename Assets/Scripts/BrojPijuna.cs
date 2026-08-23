using UnityEngine;

// BROJ PIJUNA PO IGRACU (2-4), bira se u lobbyju ko i duljina rute.
// S 4 pijuna igra traje predugo, s 2 zavrsi puno prije i rjedje se jede.
//
// PRAVILA SE NE MIJENJAJU. Nigdje u kodu ne pise "4" kao broj pijuna, sve petlje idu
// po kepeci.Length a pobjeda je "svi MOJI su u cilju". Tak da je dosta skratiti polje
// i sakriti viska pijune.
//
// DVIJE STVARI KOJE SE NE SMIJU "POPRAVITI":
//
//  1) Polje se SKRACUJE, ne postavlja na null. Provjera pobjede radi
//        foreach (Kepec k in kepeci) if (!k.zavrsio) ...
//     pa bi null odmah puknuo. Zato Resize.
//
//  2) Kodiranje pijuna za mrezu (CardManager.Kod / IzKoda) ima ukucan korak 4:
//        Kod    -> p * 4 + j
//        IzKoda -> p = kod / 4, j = kod % 4
//     To radi dok skracujemo polje (j ide 0..N-1, uvijek < 4). Ako se to "pospremi"
//     da koristi N, kodovi razlicitih igraca se pocnu preklapati i karte s ciljem
//     pogadjaju tudje pijune.
public static class BrojPijuna
{
    public const int MIN = 2;
    public const int MAX = 4;

    public static int Izbor = MAX;
    static bool primijenjeno;

    public static int Sljedeci(int n) => (n >= MAX) ? MIN : n + 1;

    public static string Opis(int n) => "PIJUNA:  " + n;

    // Zove se TOCNO JEDNOM na pocetku, lokalno iz lobbyja a na mrezi iz NetGame
    // s onim sto je poslao host. Mora biti prije prvog poteza dok su svi doma.
    //
    // NA MREZI ovo mora doci od hosta. Da svaki klijent uzme svoj lokalni izbor,
    // imali bi razlicit broj pijuna -> hash stanja se razilazi od prvog poteza.
    // Isto ko kod DuljinaPartije.
    public static void Primijeni(int n)
    {
        if (primijenjeno) return;
        primijenjeno = true;

        n = Mathf.Clamp(n, MIN, MAX);
        Izbor = n;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        int sklonjeno = 0;

        foreach (Player p in gm.players)
        {
            if (p == null || p.kepeci == null || p.kepeci.Length <= n) continue;

            // drzimo PRVIH n (0..n-1) da j u kodiranju ostane < 4
            for (int i = n; i < p.kepeci.Length; i++)
            {
                Kepec k = p.kepeci[i];
                if (k == null) continue;

                BazeOznake.Sakrij(k);          // makni i disk ispod njega
                k.gameObject.SetActive(false); // neaktivan nema collider pa se ne moze kliknuti
                sklonjeno++;
            }

            System.Array.Resize(ref p.kepeci, n);
        }

        Debug.Log("[PIJUNI] " + n + " po igracu (sklonjeno " + sklonjeno + " pijuna).");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        primijenjeno = false;
        Izbor = MAX;
    }
}
