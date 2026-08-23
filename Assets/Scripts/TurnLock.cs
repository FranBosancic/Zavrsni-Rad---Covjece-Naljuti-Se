// Globalni lock. Dok se kocka vrti ILI se pijun animira sve je zakljucano,
// ne moze se bacati, birati pijuna, igrati karta ni zavrsiti potez.
public static class TurnLock
{
    public static bool DiceRolling;

    // BROJAC a ne bool jer istovremeno mogu ici dvije animacije pijuna, onaj koji
    // hoda i onaj kojeg je upravo pojeo pa se vraca kuci. S boolom bi prva koja
    // zavrsi otkljucala potez dok druga jos traje.
    static int pawnAnims;

    public static void PawnAnimStart() => pawnAnims++;
    public static void PawnAnimEnd() { if (pawnAnims > 0) pawnAnims--; }

    public static bool PawnMoving => pawnAnims > 0;
    public static bool Busy => DiceRolling || PawnMoving;

    // Ako je Domain Reload iskljucen, zaostali brojac bi trajno zakljucao igru.
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        DiceRolling = false;
        pawnAnims = 0;
    }
}
