using System;
using System.Collections.Generic;
using NUnit.Framework;

// Testovi PRAVILA KARATA. Namjerno ne diraju scenu ni Play mode — sve su ovo
// ciste staticke provjere nad CardDB, pa se vrte u EditMode u milisekundama.
//
// Svaki test ovdje cuva invarijantu koja je u ovom projektu VEC JEDNOM pukla.
// Ako neki padne, to nije "test je zastario" nego se vratio stari bug.
public class KarteTest
{
    static IEnumerable<CardType> SveKarte()
    {
        foreach (CardType c in Enum.GetValues(typeof(CardType))) yield return c;
    }

    // CardDB.Get radi map[t] -> nepostojeci unos baca KeyNotFoundException usred
    // partije. Dodas kartu u enum, zaboravis je u mapi, i igra pukne tek kad je netko izvuce.
    [Test]
    public void SvakaKartaImaZapisUBazi()
    {
        foreach (CardType c in SveKarte())
        {
            CardDB.Info info = CardDB.Get(c);
            Assert.IsFalse(string.IsNullOrEmpty(info.name), "karta " + c + " nema ime");
            Assert.IsFalse(string.IsNullOrEmpty(info.desc), "karta " + c + " nema opis");
        }
    }

    // Karta s ciljem trazi da igrac klikne pijuna. Prije bacanja kocke to nema smisla
    // (ne zna se ni koliko se ide), a i ciljanje se vrti kroz BacioJeKocku.
    [Test]
    public void KarteSCiljemIduTekNakonBacanja()
    {
        foreach (CardType c in SveKarte())
        {
            CardDB.Info info = CardDB.Get(c);
            if (info.cilj != Cilj.Nista)
                Assert.AreEqual(Prozor.NakonBacanja, info.prozor,
                    "karta " + c + " trazi cilj, a smije se igrati prije bacanja");
        }
    }

    // Izvlacenje bira PRVO rijetkost pa kartu unutar nje. Ako neka rijetkost ostane
    // bez ijedne karte, Random tiho padne na zamjensku kartu i raspodjela vise ne
    // odgovara zadanim postotcima.
    [Test]
    public void SvakaRijetkostImaBaremJednuKartu()
    {
        foreach (Rijetkost r in Enum.GetValues(typeof(Rijetkost)))
        {
            bool ima = false;
            foreach (CardType c in SveKarte())
                if (CardDB.Get(c).rijetkost == r) { ima = true; break; }

            Assert.IsTrue(ima, "rijetkost " + r + " nema nijednu kartu");
        }
    }

    // Random() mora uvijek vratiti kartu koja postoji u bazi, i nakon puno izvlacenja.
    // Cuva zamjensku granu u Random() (buffer prazan) da ne vrati smece.
    [Test]
    public void RandomUvijekVracaKartuIzBaze()
    {
        for (int i = 0; i < 5000; i++)
        {
            CardType c = CardDB.Random();
            Assert.IsFalse(string.IsNullOrEmpty(CardDB.Get(c).name),
                "Random je vratio kartu bez zapisa u bazi: " + c);
        }
    }
}
