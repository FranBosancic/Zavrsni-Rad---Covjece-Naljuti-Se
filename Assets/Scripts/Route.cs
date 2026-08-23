using System.Collections.Generic;
using UnityEngine;

public class Route : MonoBehaviour
{
    public List<RouteNode> childNodeList = new List<RouteNode>();

    public void Start()
    {
        FillNodes();
    }

    /*
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;

        for (int i = 0; i < childNodeList.Count; i++)
        {
            Vector3 currentPos = childNodeList[i].position;
            if (i > 0)
            {
                Vector3 prevPos = childNodeList[i - 1].position;
                Gizmos.DrawLine(prevPos, currentPos);
            }
        }
    }
    */

    void FillNodes()
    {
        childNodeList.Clear();
        RouteNode[] nodes = GetComponentsInChildren<RouteNode>();
        foreach (RouteNode node in nodes)
        {
            if (node.transform != this.transform)
                childNodeList.Add(node);
        }
    }
}
