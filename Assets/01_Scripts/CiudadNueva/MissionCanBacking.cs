using UnityEngine;
using UnityEngine.UI;

// Die-cut paper behind the transparent 477 x 954 lata flow_0 line art.
// Rows are (left, right, height) in the original sprite's pixel coordinates.
internal sealed class MissionCanBacking : Graphic
{
    static readonly Vector3[] Rows =
    {
        new(118,250,0), new(68,350,31), new(65,419,85), new(86,417,129),
        new(84,380,162), new(67,374,285), new(31,380,405), new(7,405,517),
        new(0,447,622), new(0,477,653), new(3,466,690), new(9,410,731),
        new(17,388,763), new(86,354,806), new(217,335,836),
        new(222,355,895), new(231,333,931), new(238,291,954)
    };

    // The back of the cutout recedes towards the paper. Connect corresponding
    // edges to form a continuous inked bevel, including the lip and the nozzle.
    static Vector2 Edge(int index, bool right, Rect rect, float bleed)
    {
        Vector3 row = Rows[index];
        float u = (right ? row.y : row.x) / 477f;
        var p = new Vector2((u-.5f) * rect.width + (right ? bleed : -bleed),
            (row.z / 954f - .5f) * (rect.height + 2*bleed));
        return MissionStickerDepth.ProjectCan(p, rect.height);
    }

    static void Face(VertexHelper vh, Rect rect, float bleed, Color32 tint, bool enamel)
    {
        int start = vh.currentVertCount;
        for (int i = 0; i < Rows.Length; i++)
        {
            Vector2 a = Edge(i, false, rect, bleed);
            Vector2 b = Edge(i, true, rect, bleed);
            // A narrow white reflection and a dark falloff follow the curved body.
            for (int j=0; j<6; j++)
            {
                float t = j switch { 0 => 0, 1 => .10f, 2 => .19f, 3 => .28f, 4 => .76f, _ => 1 };
                Color32 shade = j switch
                {
                    0 => new Color32(76,200,187,255),
                    1 => new Color32(212,255,225,255),
                    2 => new Color32(255,255,249,255),
                    3 => new Color32(192,255,211,255),
                    4 => new Color32(70,252,205,255),
                    _ => new Color32(23,98,141,255)
                };
                vh.AddVert(Vector2.Lerp(a,b,t), enamel ? shade : tint, Vector2.zero);
                if (i == 0 || j == 0) continue;
                int k = start + i * 6 + j;
                vh.AddTriangle(k-7,k-1,k-6);
                vh.AddTriangle(k-6,k-1,k);
            }
        }
    }

    static void Side(VertexHelper vh, Vector2 a, Vector2 b, Color32 shade)
    {
        int k = vh.currentVertCount;
        Vector2 retreat = new Vector2(13,-20);
        vh.AddVert(a, shade, Vector2.zero);
        vh.AddVert(b, shade, Vector2.zero);
        vh.AddVert(b*.87f + retreat, new Color32(40,12,60,255), Vector2.zero);
        vh.AddVert(a*.87f + retreat, new Color32(40,12,60,255), Vector2.zero);
        vh.AddTriangle(k,k+1,k+2);
        vh.AddTriangle(k,k+2,k+3);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rect = rectTransform.rect;
        if (color != Color.white)
        {
            Face(vh, rect, 6, color, false);
            return;
        }
        for (int i = 1; i < Rows.Length; i++)
        {
            var rim = i is 2 or 10 or 14 ? new Color32(255,191,83,255) : new Color32(251,42,129,255);
            Side(vh, Edge(i-1,true,rect,6), Edge(i,true,rect,6), rim);
            Side(vh, Edge(i-1,false,rect,6), Edge(i,false,rect,6), new Color32(123,65,178,255));
        }
        Side(vh, Edge(0,false,rect,6), Edge(0,true,rect,6), new Color32(122,42,114,255));
        Face(vh, rect, 6, new Color32(23,12,34,255), false);
        Face(vh, rect, 4, new Color32(255,247,218,255), false);
        Face(vh, rect, 0, Color.white, true);
    }
}
