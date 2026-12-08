using Maro.UILineDrawer;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class CreaterTree : MonoBehaviour
{
    [SerializeField] List<Node> Nodes = new();
    Dictionary<(Node parent, Node child), UILineDrawer> Comunication = new();

    [SerializeField] private UILineDrawer connectionPrefab;
    [SerializeField] private RectTransform connectionsContainer;


    private UILineDrawer CreateNodeComunication(Node parent, Node child)
    {
        UILineDrawer newLine = Instantiate(connectionPrefab, connectionsContainer);

        Vector2 start = newLine.transform.InverseTransformPoint(
            parent.transform.position);

        Vector2 end = newLine.transform.InverseTransformPoint(
            child.transform.position);

        BezierKnot2D perentPoint = new BezierKnot2D(new float2(start.x, start.y), float2.zero, float2.zero);
        BezierKnot2D childPoint = new BezierKnot2D(new float2(end.x, end.y), float2.zero, float2.zero);

        newLine.UpdatePoint(0, perentPoint);
        newLine.UpdatePoint(1, childPoint);
        return newLine;
    }

    [ContextMenu("Test Spawn")]
    private void CreateAllComunication()
    {
        for (int i = 0; i < Nodes.Count; i++)
        {
            Node parent = Nodes[i];
            var childs = Nodes[i].children;

            for (int j = 0; j < childs.Count; j++)
            {
                Node child = childs[j];
                UILineDrawer newCom = CreateNodeComunication(parent, child);
                Comunication.Add((parent, child), newCom);
            }
        }

    }
    private void Start()
    {
        CreateAllComunication();
    }
}
