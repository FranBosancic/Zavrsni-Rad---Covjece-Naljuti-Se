using NUnit.Framework;

// Testovi CISCENJA IMENA. Ime jedini je podatak u igri koji igrac upisuje slobodnim
// tekstom i koji zatim putuje s tudjeg kompa u nas TMP tekst — dakle jedini ulaz
// kojem se ne smije vjerovati. Sve su ovo ciste staticke provjere (bez scene).
public class ImenaTest
{
    // TMP cita rich text. Da je "<b>" proslo, natpis bi se razvalio SVIMA (ljestvica,
    // traka poteza, ekran pobjednika), ne samo tom igracu.
    [Test]
    public void RichTextOznakeSeNePropustaju()
    {
        foreach (string zlocest in new[] { "<b>Ivo", "Ivo</color>", "<color=#ff0000>Ivo", "Ivo<size=200>" })
        {
            string cisto = Imena.Ocisti(zlocest);
            Assert.IsFalse(cisto.Contains("<"), "proslo je '<' u: " + cisto);
            Assert.IsFalse(cisto.Contains(">"), "proslo je '>' u: " + cisto);
        }
    }

    // Hrvatska slova sad prolaze (font ih crta), ali "<" i ">" i dalje ne — to je
    // jedini stvarni rizik jer bi rich-text tag razvalio cijeli natpis.
    [Test]
    public void HrvatskaSlovaProlaze()
    {
        Assert.AreEqual("Željko", Imena.Ocisti("Željko"));
        Assert.AreEqual("Ćiro", Imena.Ocisti("Ćiro"));
        Assert.AreEqual("Žubki", Imena.Ocisti("Žu<b>ki"));   // tag ispadne, slova ostanu
    }

    // Predugo ime bi se u ljestvici i traci poteza prelilo preko susjednog stupca.
    [Test]
    public void DuljinaJeOgranicena()
    {
        string dugo = Imena.Ocisti(new string('A', 100));
        Assert.AreEqual(Imena.MAX_ZNAKOVA, dugo.Length);
    }

    // Prazno polje mora dati null, a ne "" — Dohvati po tome zna vratiti zadano
    // "Igrac N". Da vraca "", igrac bi u igri ostao bezimen.
    [Test]
    public void PraznoImeDajeZadano()
    {
        Assert.IsNull(Imena.Ocisti(""));
        Assert.IsNull(Imena.Ocisti("   "));
        Assert.IsNull(Imena.Ocisti("<<<>>>"), "ime od samih zabranjenih znakova mora ispasti prazno");
        Assert.AreEqual("Igrač 3", Imena.Zadano(2));
    }

    // Normalno ime mora proci netaknuto — inace bi ciscenje bilo prestrogo.
    [Test]
    public void NormalnoImeProlaziNetaknuto()
    {
        Assert.AreEqual("Fran", Imena.Ocisti("Fran"));
        Assert.AreEqual("Ana-Marija", Imena.Ocisti("Ana-Marija"));
        Assert.AreEqual("Igrac 1", Imena.Ocisti("Igrac 1"));
    }
}
