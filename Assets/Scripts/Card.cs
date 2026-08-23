using System.Collections.Generic;

// SET v2 (dogovoren s Franom). Kljucna pravila:
//  * karta koja "napravi sesticu" NE daje dodatni potez (sesticu s kocke da, iz karte ne)
//  * ciljna kolona je nedirljiva
public enum CardType
{
    // common
    PlusJedan, Ponovno, Izlazak, Parno, Neparno, RandomRuka,
    // uncommon
    PlusDva, Duplo, Unatrag, Sigurno, Pozuri,
    // rare
    PlusTri, Dvojnik, Zamjena, KradaTempa,
    // legendary
    Wipe, SviVracaju
}

public enum Rijetkost { Common, Uncommon, Rare, Legendary }

// KADA se karta smije igrati. UI po ovome sivi karte.
public enum Prozor { PrijeBacanja, NakonBacanja, BiloKada }

// STO karta trazi da klikneš.
public enum Cilj
{
    Nista,             // odmah djeluje
    MojPijun,          // klikni svog pijuna
    MojPaProtivnicki,  // klikni svog, pa protivnikovog (Zamjena)
    Protivnik          // klikni protivnickog pijuna = biras IGRACA
}

public static class CardDB
{
    public struct Info
    {
        public string name, desc;
        public Prozor prozor;
        public Cilj cilj;
        public Rijetkost rijetkost;
        public Info(string n, string d, Prozor p, Cilj c, Rijetkost r)
        { name = n; desc = d; prozor = p; cilj = c; rijetkost = r; }
    }

    static readonly Dictionary<CardType, Info> map = new()
    {
        // ---------- COMMON ----------
        // +N karte: sto veci dodatak, to rjedja karta.
        { CardType.PlusJedan,  new("+1",        "Dodaj 1 na bačeni broj",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Common) },
        { CardType.Ponovno,    new("PONOVNO",   "Baci kocku ponovno (ne daje dodatni pomak)",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Common) },
        { CardType.Izlazak,    new("IZLAZAK",   "Ovaj potez izlaziš iz kućice bez 1 ili 6",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Common) },
        { CardType.Parno,      new("PARNO",     "Ako baci PARNO, vrijedi kao 6 (bez dodatnog poteza)",
              Prozor.PrijeBacanja, Cilj.Nista, Rijetkost.Common) },
        { CardType.Neparno,    new("NEPARNO",   "Ako baci NEPARNO, vrijedi kao 6 (bez dodatnog poteza)",
              Prozor.PrijeBacanja, Cilj.Nista, Rijetkost.Common) },
        { CardType.RandomRuka, new("PROMIJEŠAJ","Zamijeni cijelu ruku novim kartama",
              Prozor.PrijeBacanja, Cilj.Nista, Rijetkost.Common) },

        // ---------- UNCOMMON ----------
        { CardType.PlusDva,    new("+2",        "Dodaj 2 na bačeni broj",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Uncommon) },
        { CardType.Duplo,      new("DUPLO",     "Ovaj potez smiješ odigrati još jednu kartu",
              Prozor.BiloKada, Cilj.Nista, Rijetkost.Uncommon) },
        { CardType.Unatrag,    new("UNATRAG",   "Kreni unatrag umjesto naprijed",
              Prozor.NakonBacanja, Cilj.MojPijun, Rijetkost.Uncommon) },
        { CardType.Sigurno,    new("SIGURNO",   "Bacanje ti je najmanje 4",
              Prozor.PrijeBacanja, Cilj.Nista, Rijetkost.Uncommon) },
        { CardType.Pozuri,     new("POŽURI",    "Pijun najbliži cilju ide +3",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Uncommon) },

        // ---------- RARE ----------
        { CardType.PlusTri,    new("+3",        "Dodaj 3 na bačeni broj",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Rare) },
        { CardType.Dvojnik,    new("DVOJNIK",   "Kopiraj zadnju odigranu kartu (ne legendary)",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Rare) },
        { CardType.Zamjena,    new("ZAMJENA",   "Zamijeni svog pijuna s protivničkim",
              Prozor.NakonBacanja, Cilj.MojPaProtivnicki, Rijetkost.Rare) },
        { CardType.KradaTempa, new("KRAĐA TEMPA","Protivnik preskače sljedeće bacanje",
              Prozor.NakonBacanja, Cilj.Protivnik, Rijetkost.Rare) },

        // ---------- LEGENDARY ----------
        { CardType.Wipe,       new("POMOR",     "SVI pijuni sa staze idu kući - i tvoji! (cilj izuzet)",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Legendary) },
        { CardType.SviVracaju, new("POVLAČENJE","Svaki igrač vraća kući svog pijuna najbližeg cilju",
              Prozor.NakonBacanja, Cilj.Nista, Rijetkost.Legendary) },
    };

    public static Info Get(CardType t) => map[t];

    static readonly List<CardType> buffer = new();

    // Izvlacenje ide u dva koraka: prvo RIJETKOST, pa uniformno unutar nje. Tak dodavanje
    // nove karte iste rijetkosti ne mijenja izglede ostalih rijetkosti, samo se dijeli unutra.
    public static CardType Random()
    {
        const int c = 60, u = 30, r = 8, l = 2;

        int roll = UnityEngine.Random.Range(0, c + u + r + l);
        Rijetkost cilj;
        if (roll < c) cilj = Rijetkost.Common;
        else if (roll < c + u) cilj = Rijetkost.Uncommon;
        else if (roll < c + u + r) cilj = Rijetkost.Rare;
        else cilj = Rijetkost.Legendary;

        buffer.Clear();
        foreach (var kv in map)
            if (kv.Value.rijetkost == cilj) buffer.Add(kv.Key);

        if (buffer.Count == 0) return CardType.PlusJedan;   // ne bi smjelo, svaka rijetkost ima karte
        return buffer[UnityEngine.Random.Range(0, buffer.Count)];
    }
}
