using System.Collections;
using UnityEngine;

public class Glow : MonoBehaviour
{
    // Reference na materijal
    private Material mat;

    // Coroutine koja pulsira
    private Coroutine glowCoroutine;

    // Maksimalna vrijednost glow-a (emission)
    public float maxEmission = 0.075f;

    // Brzina pulsiranja
    public float pulseSpeed = 0.1f;

    void Awake()
    {
        // Uzmi instancu materijala da ne dira shared material
        mat = GetComponent<Renderer>().material;

        // Uključi emission keyword
        mat.EnableKeyword("_EMISSION");

        // emisija krece ugasena (crna)
        mat.SetColor("_EmissionColor", Color.black);
    }

    // Pokreni glow
    public void StartGlow()
    {
        if (glowCoroutine != null)
            return; // već radi

        glowCoroutine = StartCoroutine(EmissionLoop());
    }

    // Zaustavi glow
    public void StopGlow()
    {
        if (glowCoroutine == null)
            return;

        StopCoroutine(glowCoroutine);
        glowCoroutine = null;

        // Reset emission na crno
        mat.SetColor("_EmissionColor", Color.black);
    }

    // Coroutine koja pulsira emission
    private IEnumerator EmissionLoop()
    {
        while (true)
        {
            // 0 -> max
            for (float v = 0f; v <= maxEmission; v += Time.deltaTime * pulseSpeed)
            {
                mat.SetColor("_EmissionColor", new Color(v, v, v));
                yield return null;
            }

            // max -> 0
            for (float v = maxEmission; v >= 0f; v -= Time.deltaTime * pulseSpeed)
            {
                mat.SetColor("_EmissionColor", new Color(v, v, v));
                yield return null;
            }
        }
    }
}
