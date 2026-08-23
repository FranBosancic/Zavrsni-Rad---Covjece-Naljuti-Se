using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player : MonoBehaviour
{
    public string ime;
    public int playerId;
    public Kepec[] kepeci;

    public Route igracevaRuta;

    public ZavrsniCilj zavrsniCilj;


    // Ova metoda se poziva samo kada je igrač na potezu
    public void Move(int steps, int odabranKepec)
    {
        Debug.Log($"[Igrac {playerId}] ide {steps} koraka");
        // Ovdje ide logika kretanja po ploči, animacije itd
        StartCoroutine(MoveCoroutine(steps, odabranKepec));
    }

    IEnumerator MoveCoroutine(int steps, int odabranKepec)
    {
        TurnLock.PawnAnimStart();
        Kepec trenutniKepec = kepeci[odabranKepec];
        trenutniKepec.brojKoraka = 0;   // zvuk koraka krece od najnize visine
        Debug.Log("Pozvan move coroutine sa " + steps + " koraka.");
        while (steps > 0)
        {
            
            int trenutniKepecPozicija = trenutniKepec.routePosition;

            // Ovo je stvarno uzas iskreno mozda, uzima se vidljivoPoljeIndex i onda se preko tog indexa ide na poziciju vidljivogPolja 
            int nextPosIndex = igracevaRuta.childNodeList[trenutniKepecPozicija + 1].vidljivoPoljeIndex;

            // PROVJERA AKO JE POLJE UNISTENO TJ. AKO NE POSTOJI VISE
            // Ne znam koliko je ovo pametno ovako raditi, ali radi
            while (GameManager.Instance.vidljivaPloca.vidljivaPolja[igracevaRuta.childNodeList[trenutniKepecPozicija + 1].vidljivoPoljeIndex] == null)
            {
                Debug.Log("Ne postoji ovo polje!");
                trenutniKepecPozicija++;
                nextPosIndex++;
            }
            Vector3 nextPos = Kepec.GornjaPloha(VidljivaPloca.Instance.vidljivaPolja[nextPosIndex].transform);

            yield return StartCoroutine(kepeci[odabranKepec].MoveWithJump(nextPos, 0.7f, 0.5f));

            trenutniKepecPozicija++;
            trenutniKepec.routePosition = trenutniKepecPozicija;
            steps--;

            yield return new WaitForSeconds(0.1f);
        }

        jelSePojelo(trenutniKepec);
        jelSeDosloDoKraja(trenutniKepec, odabranKepec);
        TurnLock.PawnAnimEnd();
    }

    // Vraca globalni index polja (vidljivoPoljeIndex) na kojem kepec trenutno stoji,
    // ili -1 ako je kepec u kucici ili je zavrsio (nije na stazi).
    // Svaki igrac ima svoju rutu, ali sve rute mapiraju na ista globalna polja,
    // pa dva kepeca dijele polje tocno kad im je vidljivoPoljeIndex jednak.
    public int BoardIndex(Kepec kepec)
    {
        if (kepec.JelKepecNaPocetku() || kepec.zavrsio)
            return -1;
        if (kepec.routePosition < 0 || kepec.routePosition >= igracevaRuta.childNodeList.Count)
            return -1;
        return igracevaRuta.childNodeList[kepec.routePosition].vidljivoPoljeIndex;
    }

    // Prima kepeca koji se STVARNO kretao, umjesto da ga cita iz GameManagera
    // (gm.currentPlayer / gm.odabraniKepec). Ovo se zove na KRAJU animacije, a dotad
    // je potez mogao prijeci na drugog igraca -> provjerio bi se pogresan pijun.
    // JEDENJE JE HOST-AUTHORITATIVE.
    // Prije je svaki klijent sam zakljucivao tko koga jede. To radi samo dok je odluka
    // cisto indeksna; cim u nju ude nesto lokalno (STIT iz ruke, karte), klijenti se raziđu.
    // Sad: host izracuna listu pojedenih i posalje je; klijenti je samo primijene.
    private void jelSePojelo(Kepec mojKepec)
    {
        if (NetGame.NetActive && !NetGame.IsServer)
            return; // klijent ceka cnl_eat od hosta

        List<int> pojedeni = IzracunajPojedene(mojKepec);
        if (pojedeni.Count == 0) return;

        if (NetGame.NetActive) NetGame.PosaljiJedenje(MojIndex(), pojedeni);
        PrimijeniPojedene(pojedeni);
    }

    public int MojIndex() => GameManager.Instance.players.IndexOf(this);

    // Jedenje nakon pomaka koji NIJE isao kroz MoveCoroutine. Karte POZURI, UNATRAG i
    // ZAMJENA samo postave routePosition i teleportiraju pijuna pa nikad nisu prolazile
    // kroz provjeru, moglo se sletjeti tocno na protivnika i nista se ne bi dogodilo.
    // Ostaje host-authoritative jer se svodi na isti jelSePojelo.
    public void ProvjeriJedenje(Kepec mojKepec)
    {
        if (mojKepec == null) return;
        jelSePojelo(mojKepec);
    }

    // Cista provjera, ne mijenja stanje. Kod = igrac * 4 + pijun (stane u jedan int).
    public List<int> IzracunajPojedene(Kepec mojKepec)
    {
        var rezultat = new List<int>();
        GameManager gm = GameManager.Instance;

        int mojIndex = BoardIndex(mojKepec);
        if (mojIndex < 0) return rezultat; // nisam na stazi (npr. upravo zavrsio)

        for (int i = 0; i < gm.players.Count; i++)
        {
            Player protivnikPlayer = gm.players[i];
            if (protivnikPlayer == this) continue; // svoje kepece ne jedem

            for (int k = 0; k < protivnikPlayer.kepeci.Length; k++)
            {
                Kepec protivnik = protivnikPlayer.kepeci[k];
                if (protivnikPlayer.BoardIndex(protivnik) != mojIndex) continue;

                rezultat.Add(i * 4 + k);
            }
        }
        return rezultat;
    }

    // Primjenjuje ODLUKU (svoju ili hostovu). Ne odlucuje nista.
    public void PrimijeniPojedene(List<int> kodovi)
    {
        GameManager gm = GameManager.Instance;
        foreach (int kod in kodovi)
        {
            int i = kod / 4, k = kod % 4;
            if (i < 0 || i >= gm.players.Count) continue;
            Player zrtva = gm.players[i];
            if (k < 0 || k >= zrtva.kepeci.Length) continue;
            Kepec protivnik = zrtva.kepeci[k];

            Debug.Log("KEPEC POJEDEN");
            Zvuk.Jelo();
            if (TextDisplay.Instance != null)
                TextDisplay.Instance.ShowWorldMessage("POJEDEN!", protivnik.transform.position);
            StartCoroutine(protivnik.VratiNaStartAnimirano());

            // Nesreca -> karte (rubber band iz dizajna karata)
            if (CardManager.Instance != null) CardManager.Instance.PijunPojeden(i);
        }
    }

    private void jelSeDosloDoKraja(Kepec trenutniKepec, int odabranKepec)
    {
        int trenutniKepecPozicija = trenutniKepec.routePosition;
        // ako je kepec došao do kraja rute
        if (trenutniKepecPozicija + 1 == igracevaRuta.childNodeList.Count)
        {
            Debug.Log("Kepec je dosao do kraja i ide u zavrsno polje!");
            Debug.Log($"Kepec route position kraja: {kepeci[odabranKepec].routePosition}");

            // ovo je da drugi mogu ici na kraj
            trenutniKepec.routePosition = Kepec.POZICIJA_ZAVRSIO;

            Vector3 nextPos = Kepec.GornjaPloha(zavrsniCilj.childNodeList[zavrsniCilj.sljedeciKojiSePopunjava].transform);
            zavrsniCilj.PovecajZavrsnoPolje();

            if (TextDisplay.Instance != null)
                TextDisplay.Instance.ShowWorldMessage("U CILJU!", trenutniKepec.transform.position);
            Zvuk.UCilju();

            StartCoroutine(kepeci[odabranKepec].MoveWithJump(nextPos, 0.7f, 0.5f));

            trenutniKepec.zavrsio = true;

            bool allFinished = true;
            foreach (Kepec kepec in kepeci)
            {
                if (!kepec.zavrsio)
                {
                    allFinished = false;
                    break;
                }
            }

            if (allFinished)
            {
                Debug.Log($"POBJEDNIK: igrac {playerId} ({ime})! Svi kepeci su zavrsili.");
                GameManager.Instance.ProglasiPobjednika(this);
                return;
            }
        }
    }

    public string getIme()
    {
        return ime;
    }
}
