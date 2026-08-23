using System.Collections.Generic;
using UnityEngine;

public class ZavrsniCilj : MonoBehaviour
{
    ZavrsnoPolje[] childObjects;
    public List<ZavrsnoPolje> childNodeList = new List<ZavrsnoPolje>();
    public int sljedeciKojiSePopunjava = 0;

    void Start()
    {
        FillNodes();
    }
    void FillNodes()
    {
        childNodeList.Clear();
        childObjects = GetComponentsInChildren<ZavrsnoPolje>();

        foreach (ZavrsnoPolje child in childObjects)
        {
            if (child != this.transform)
            {
                childNodeList.Add(child);
            }
        }
    }

    public void PovecajZavrsnoPolje()
    {
        sljedeciKojiSePopunjava++;
    }
}
