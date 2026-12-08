using UnityEngine;
using UnityEngine.UI;

[AddComponentMenu("UI/Effects/Backpack Outline")]
public sealed class BackpackOutline : Outline
{
    float focus;
    float phase;

    public void SetSweep(float focus, float phase)
    {
        if (this.focus == focus && this.phase == phase) return;
        this.focus = focus;
        this.phase = phase;
        graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vertices)
    {
        if (!IsActive()) return;

        int artworkIndexCount = vertices.currentIndexCount;
        base.ModifyMesh(vertices);

        // Outline places the original artwork triangles after all four silhouette copies.
        int outlineVertexCount = vertices.currentVertCount - artworkIndexCount;
        var vertex = new UIVertex();
        for (int i = 0; i < outlineVertexCount; i++)
        {
            vertices.PopulateUIVertex(ref vertex, i);
            vertex.uv1 = new Vector4(1f, focus, phase, 0f);
            vertices.SetUIVertex(vertex, i);
        }
    }
}
