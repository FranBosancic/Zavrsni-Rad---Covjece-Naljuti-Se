using UnityEngine;

// AUTO-JOIN ZA MPPM LAN TEST. Virtualni igraci (projekt im je u Library/VP/mppm*)
// se sami spoje na hosta (127.0.0.1) i sami upale bota pa se test s 4 instance moze
// voziti bez ijednog klika u njihovim prozorima. Glavni editor nije virtualan, njega
// ovo ne dira, host i njegov bot se pale rucno.
// ENABLED=false gasi. Isti obrazac ko AutoPlay.
public class MppmAutoJoin : MonoBehaviour
{
    // UGASENO jer je vise smetalo nego pomagalo:
    //  1) palilo je AutoPlay.AUTOSTART jos PRIJE spajanja pa je svaki virtualni igrac
    //     zavrtio SVOJU lokalnu igru (u logovima su im razliciti T6/T7/T10 i razlicite
    //     ruke) i tek se onda pokusao spojiti, dakle spajala se instanca koja je vec
    //     bila usred druge igre;
    //  2) retry je izmedju pokusaja radio NetworkManager.Shutdown(), a to ostavi
    //     mrezni sloj u stanju koje nije isto ko cist start.
    // Za pravi test se hosta i joina RUCNO. Ostavljeno tu jer bi bilo korisno za
    // automatizaciju kad se ovo dvoje rijesi.
    public static bool ENABLED = false;

    static bool JeVirtualni =>
        Application.dataPath.Replace('\\', '/').Contains("/Library/VP/");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED || !JeVirtualni) return;
        // NE provjeravaj NetLobby tu. I on se bootstrapa ovim istim callbackom a
        // redoslijed nije definiran, pa kad nas pozovu prije njega Find vrati null i
        // tiho odustanemo. Tocno se to i dogodilo. GameManager je u SCENI pa je siguran
        // znak da je ovo prava scena, isti trik ko u AutoPlay.
        if (FindFirstObjectByType<GameManager>() == null) return;

        // bootstrap svih komponenti prodje PRIJE prvog Start()-a pa AutoPlay svoj
        // AUTOSTART jos nije procitao, tu ga stignemo upaliti bez utrke
        AutoPlay.AUTOSTART = true;

        new GameObject("MppmAutoJoin (auto)").AddComponent<MppmAutoJoin>();
    }

    const float INTERVAL = 2.5f;
    float t;
    int pokusaj;

    void Update()
    {
        // igra je krenula, gotovi smo
        if (NetGame.GameStarted) { enabled = false; return; }

        var nm = Unity.Netcode.NetworkManager.Singleton;

        // stvarno smo spojeni, cekamo ostale i ne diramo nista
        if (nm != null && nm.IsConnectedClient) return;

        t += Time.unscaledDeltaTime;
        if (t < INTERVAL) return;
        t = 0f;

        // TU JE BIO BUG. Uvjet je bio "if (NetGame.NetActive) enabled = false", a
        // NetActive postane true cim StartClient() formalno prodje, pa i kad se veza
        // NIKAD ne uspostavi jer host jos nije bio gore. Skripta bi se ugasila nakon
        // prvog pokusaja i retry ne bi ni krenuo, u logu je bilo tocno jedno
        // "spaja se" po igracu. Sad se gleda IsConnectedClient.
        //
        // Neuspjeli pokusaj ostavi NetworkManager upaljen al nespojen, a StartClient
        // na takvom nece raditi, pa prvo Shutdown i onda sljedeci ciklus novi pokusaj.
        if (nm != null && (nm.IsListening || nm.IsClient))
        {
            Debug.Log("[MPPM] Prethodni pokusaj nije prosao, gasim NetworkManager pa opet...");
            nm.Shutdown();
            return;
        }

        NetLobby lobby = FindFirstObjectByType<NetLobby>();
        if (lobby == null) { enabled = false; return; }

        pokusaj++;
        Debug.Log("[MPPM] Spajanje na 127.0.0.1, pokusaj " + pokusaj + "...");
        lobby.Spoji();
    }
}
