using UnityEngine;
using UnityEngine.UI;

// The overlay Canvas uses parallel projection. Divide the printed face into
// strips before projecting, so the mask, flag and paper stay in registration.
internal sealed class MissionStickerDepth : BaseMeshEffect
{
    internal bool can;

    internal static Vector2 ProjectCan(Vector2 p, float height)
    {
        float perspective = 1f / (1f - .44f * p.y / height);
        return new Vector2(p.x, p.y * 1.06f) * perspective;
    }

    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount != 4) return;
        var bottom = UIVertex.simpleVert;
        var top = UIVertex.simpleVert;
        mesh.PopulateUIVertex(ref bottom, 0);
        mesh.PopulateUIVertex(ref top, 2);
        mesh.Clear();
        const int slices = 24;
        float height = graphic.rectTransform.rect.height;
        for (int i = 0; i <= slices; i++)
        {
            float t = (float)i / slices;
            for (int j = 0; j < 2; j++)
            {
                float u = can ? j : t;
                float v = can ? t : j;
                var pos = new Vector2(Mathf.Lerp(bottom.position.x, top.position.x, u),
                    Mathf.Lerp(bottom.position.y, top.position.y, v));
                if (can) pos = ProjectCan(pos, height);
                else pos.y *= 1f + .44f * (u - .5f);
                var uv = new Vector2(Mathf.Lerp(bottom.uv0.x, top.uv0.x, u),
                    Mathf.Lerp(bottom.uv0.y, top.uv0.y, v));
                mesh.AddVert(pos, bottom.color, uv);
            }
            if (i == 0) continue;
            int k = 2 * i;
            mesh.AddTriangle(k-2, k, k-1);
            mesh.AddTriangle(k-1, k, k+1);
        }
    }
}
