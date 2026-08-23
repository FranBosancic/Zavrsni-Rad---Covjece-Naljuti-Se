using System.Text;
using UnityEngine;

// DESYNC DETEKCIJA. Nakon svake "smirene" tocke igre ispise jednu liniju s hashom
// cijelog stanja + citljivim detaljima. Claude onda usporedi logove sva 4 instancea
// (glavni: %LOCALAPPDATA%\Unity\Editor\Editor.log, ostali: Library/VP/mppm*/Logs/Editor.log)
// i tocno vidi KOJA komanda je razisla stanje, umjesto da nagada iz teksta.
//
// Linije se poravnavaju po "T<numberOfTurns>" + tipu evena, jer je numberOfTurns
// sinkroniziran (EndTurn ga povecava kod svih).
//
// ENABLED=false da se ugasi (npr. za finalnu igru).
public class StateCheck : MonoBehaviour
{
    public static bool ENABLED = true;

    bool bilaBusy;
    int zadnjiIgrac = -99;
    int zadnjiPotez = -99;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (!ENABLED) return;
        if (FindFirstObjectByType<GameManager>() == null) return;
        new GameObject("StateCheck (auto)").AddComponent<StateCheck>();
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        // 1) animacija (kocka/pijun) je upravo zavrsila -> stanje je smireno
        bool busy = TurnLock.Busy;
        if (bilaBusy && !busy) Ispisi(gm, "settle");
        bilaBusy = busy;

        // 2) potez je presao na drugoga
        if (gm.currentPlayer != zadnjiIgrac || gm.numberOfTurns != zadnjiPotez)
        {
            zadnjiIgrac = gm.currentPlayer;
            zadnjiPotez = gm.numberOfTurns;
            Ispisi(gm, "turn");
        }
    }

    void Ispisi(GameManager gm, string tip)
    {
        string detalji = Detalji(gm);
        Debug.Log($"[SUM] T{gm.numberOfTurns} {tip} {Fnv(detalji)} | {detalji}");
    }

    // Sve sto definira stanje igre, u FIKSNOM redoslijedu (lista igraca, pa niz kepeca).
    static string Detalji(GameManager gm)
    {
        var sb = new StringBuilder();
        sb.Append("cur=").Append(gm.currentPlayer);
        sb.Append(" st=").Append(gm.gameState);
        sb.Append(" d=").Append(gm.zadnjiBaceniBroj);
        sb.Append(" mv=").Append(gm.canMove ? 1 : 0);

        for (int i = 0; i < gm.players.Count; i++)
        {
            Player p = gm.players[i];
            sb.Append(" | p").Append(i).Append(':');
            for (int k = 0; k < p.kepeci.Length; k++)
            {
                if (k > 0) sb.Append(',');
                Kepec kep = p.kepeci[k];
                sb.Append(kep.routePosition);
                if (kep.zavrsio) sb.Append('F'); // finished
            }
            // bodovi su izbaceni iz igre -> vise nisu dio stanja koje se provjerava
        }

        // RUKE KARATA su dio stanja koje se mora slagati. Bez ovoga bi desync karata
        // (npr. klijent primio kartu koju host nije poslao) prosao nezapazeno.
        CardManager cm = CardManager.Instance;
        if (cm != null)
        {
            for (int i = 0; i < gm.players.Count; i++)
            {
                sb.Append(" | k").Append(i).Append(':');
                var ruka = cm.RukaZaProvjeru(i);
                for (int j = 0; j < ruka.Count; j++)
                {
                    if (j > 0) sb.Append(',');
                    sb.Append((int)ruka[j]);
                }
            }
        }
        return sb.ToString();
    }

    // FNV-1a. NE koristim string.GetHashCode() jer nije stabilan izmedju procesa
    // (randomizirani seed) -> isti stanje bi dalo razlicit hash na svakom klijentu.
    static string Fnv(string s)
    {
        uint h = 2166136261u;
        foreach (char c in s)
        {
            h ^= c;
            h *= 16777619u;
        }
        return h.ToString("X8");
    }
}
