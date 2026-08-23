using System.Collections.Generic;
using UnityEngine;

public class VidljivaPloca : MonoBehaviour
{
    public static VidljivaPloca Instance;
    VidljivoPolje[] childObjects;
    public List<VidljivoPolje> vidljivaPolja = new List<VidljivoPolje>();

    void Start()
    {
        FillNodes();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }
    void FillNodes()
    {
        vidljivaPolja.Clear();
        childObjects = GetComponentsInChildren<VidljivoPolje>();

        foreach (VidljivoPolje child in childObjects)
        {
            if (child != this.transform)
            {
                vidljivaPolja.Add(child);
            }
        }
    }
}
