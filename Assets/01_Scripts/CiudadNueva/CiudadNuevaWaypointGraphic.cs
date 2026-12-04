using UnityEngine;
using UnityEngine.UI;

public sealed class CiudadNuevaWaypointGraphic : Graphic
{
    static readonly Color32 Ink = new Color32(21, 13, 29, 255);
    static readonly Vector2[] Chevron =
    {
        new Vector2(-30f, 17f), new Vector2(-24f, 26f), new Vector2(0f, 9f),
        new Vector2(24f, 26f), new Vector2(30f, 17f), new Vector2(0f, -5f)
    };

    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        AddChevron(vertices, 1f, Ink, Ink);
        AddChevron(vertices, 0.76f, Color.Lerp(color, Color.white, 0.35f), color);
    }

    static void AddChevron(VertexHelper vertices, float scale, Color armColor, Color tipColor)
    {
        int start = vertices.currentVertCount;
        var center = new Vector2(0f, 10f);
        for (int i = 0; i < Chevron.Length; i++)
        {
            Vector2 point = Vector2.LerpUnclamped(center, Chevron[i], scale);
            vertices.AddVert(point, i == 2 || i == 5 ? tipColor : armColor, Vector2.zero);
        }

        vertices.AddTriangle(start, start + 1, start + 2);
        vertices.AddTriangle(start, start + 2, start + 5);
        vertices.AddTriangle(start + 5, start + 2, start + 3);
        vertices.AddTriangle(start + 5, start + 3, start + 4);
    }
}
