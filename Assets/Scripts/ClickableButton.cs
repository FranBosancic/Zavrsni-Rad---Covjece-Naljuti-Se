using UnityEngine;
using UnityEngine.UI;

// Da se Image moze kliknuti samo tam gdje je stvarno neproziran, a ne po cijelom
// pravokutniku. Trebalo za kartice/gumbe nepravilnog oblika da klik ne "hvata" prazninu.
public class ClickableButton : MonoBehaviour
{
    public float alphaThreshold = 0.01f;

    void Start()
    {
        GetComponent<Image>().alphaHitTestMinimumThreshold = alphaThreshold;
    }
}
